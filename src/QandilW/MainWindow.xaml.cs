using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace QandilW
{
    public partial class MainWindow : Window
    {
        private readonly SettingsStore _settingsStore;
        private readonly OpenMeteoService _weatherService;
        private readonly UpdateService _updateService;
        private readonly AppSettings _settings;
        private readonly ObservableCollection<CityPlace> _savedCities;
        private readonly ObservableCollection<CityPlace> _searchResults;
        private readonly ObservableCollection<HourlyDisplay> _hourlyItems;
        private readonly ObservableCollection<DailyDisplay> _dailyItems;
        private readonly DispatcherTimer _refreshTimer;
        private readonly DispatcherTimer _searchTimer;

        private CityPlace _activeCity;
        private WeatherSnapshot _weather;
        private string _weatherTemperatureUnit;
        private string _weatherWindUnit;
        private string _weatherPrecipitationUnit;
        private bool _suppressCitySelection;
        private bool _isLoading;
        private bool _reloadWeatherAfterCurrent;
        private bool _isSearching;
        private bool _updateCheckInProgress;
        private bool _closing;
        private bool _isCompactLayout;
        private DesktopWidgetWindow _desktopWidget;

        public MainWindow()
        {
            InitializeComponent();

            // Fit the initial window inside the usable desktop area, including high-DPI laptop displays.
            var workArea = SystemParameters.WorkArea;
            var availableWidth = Math.Max(540, workArea.Width - 32);
            var availableHeight = Math.Max(440, workArea.Height - 32);
            MinWidth = Math.Min(MinWidth, availableWidth);
            MinHeight = Math.Min(MinHeight, availableHeight);
            Width = Math.Min(Width, availableWidth);
            Height = Math.Min(Height, availableHeight);
            Left = workArea.Left + (workArea.Width - Width) / 2;
            Top = workArea.Top + (workArea.Height - Height) / 2;

            _settingsStore = new SettingsStore();
            _weatherService = new OpenMeteoService(_settingsStore);
            _updateService = new UpdateService();
            _settings = _settingsStore.Load();

            _savedCities = new ObservableCollection<CityPlace>(_settings.SavedCities ?? new System.Collections.Generic.List<CityPlace>());
            if (_savedCities.Count == 0)
                _savedCities.Add(CityPlace.Piranshahr());

            _activeCity = _settings.SelectedCity ?? _savedCities[0];
            if (!_savedCities.Any(c => c.CacheKey == _activeCity.CacheKey))
                _savedCities.Insert(0, _activeCity);

            _searchResults = new ObservableCollection<CityPlace>();
            _hourlyItems = new ObservableCollection<HourlyDisplay>();
            _dailyItems = new ObservableCollection<DailyDisplay>();

            CityCombo.ItemsSource = _savedCities;
            SearchResultsList.ItemsSource = _searchResults;
            ManagedCityList.ItemsSource = _savedCities;
            HourlyList.ItemsSource = _hourlyItems;
            DailyList.ItemsSource = _dailyItems;

            _suppressCitySelection = true;
            CityCombo.SelectedItem = _savedCities.FirstOrDefault(c => c.CacheKey == _activeCity.CacheKey) ?? _savedCities[0];
            _activeCity = (CityPlace)CityCombo.SelectedItem;
            _suppressCitySelection = false;

            _refreshTimer = new DispatcherTimer();
            _refreshTimer.Tick += async (sender, args) => await LoadWeatherAsync(true);

            _searchTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
            _searchTimer.Tick += async (sender, args) =>
            {
                _searchTimer.Stop();
                await SearchCitiesAsync();
            };

            PopulateSettingsControls();
            ApplyLocalization();
            UpdateRefreshTimer();
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            await LoadWeatherAsync(false);
            _refreshTimer.Start();

            if (_settings.DesktopWidgetEnabled)
                ShowDesktopWidget(false);

            await CheckForUpdatesAsync(false);
        }

        private void DashboardGrid_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            var compact = e.NewSize.Width < 1040;
            if (compact != _isCompactLayout)
            {
                _isCompactLayout = compact;
                if (compact)
                {
                    MainPanelColumn.Width = new GridLength(1, GridUnitType.Star);
                    DetailsPanelColumn.Width = new GridLength(0);
                    Grid.SetColumn(SecondaryPanel, 0);
                    Grid.SetRow(SecondaryPanel, 1);
                    PrimaryPanel.Margin = new Thickness(0);
                    SecondaryPanel.Margin = new Thickness(0, 14, 0, 0);
                    DashboardMainRow.Height = GridLength.Auto;
                    DashboardDetailsRow.Height = GridLength.Auto;
                }
                else
                {
                    MainPanelColumn.Width = new GridLength(1.62, GridUnitType.Star);
                    DetailsPanelColumn.Width = new GridLength(1, GridUnitType.Star);
                    Grid.SetColumn(SecondaryPanel, 1);
                    Grid.SetRow(SecondaryPanel, 0);
                    PrimaryPanel.Margin = new Thickness(0, 0, 10, 0);
                    SecondaryPanel.Margin = new Thickness(10, 0, 0, 0);
                    DashboardMainRow.Height = new GridLength(1, GridUnitType.Star);
                    DashboardDetailsRow.Height = new GridLength(0);
                }
            }

            MetricsGrid.Columns = e.NewSize.Width < 720 ? 2 : 4;
        }

        private void Window_Closing(object sender, CancelEventArgs e)
        {
            _closing = true;
            _refreshTimer.Stop();
            _searchTimer.Stop();
            if (_desktopWidget != null)
                _desktopWidget.Close();
            SaveCurrentSettings();
        }

        private async Task LoadWeatherAsync(bool forced)
        {
            if (_closing || _isLoading || _activeCity == null)
                return;

            var requestedCity = _activeCity;
            var requestedTemperatureUnit = _settings.TemperatureUnit ?? "c";
            var requestedWindUnit = _settings.WindUnit ?? "kmh";
            var requestedPrecipitationUnit = _settings.PrecipitationUnit ?? "mm";

            if (_weather == null || _weather.City == null ||
                _weather.City.CacheKey != requestedCity.CacheKey ||
                _weatherTemperatureUnit != requestedTemperatureUnit ||
                _weatherWindUnit != requestedWindUnit ||
                _weatherPrecipitationUnit != requestedPrecipitationUnit)
            {
                ClearWeatherDisplay(requestedCity);
            }

            _isLoading = true;
            RefreshButton.IsEnabled = false;
            StatusText.Text = Localization.Get(_settings.Language, "Loading");
            StatusDot.Fill = new SolidColorBrush(Color.FromRgb(246, 190, 83));

            try
            {
                var snapshot = await _weatherService.FetchWeatherAsync(requestedCity, _settings);
                if (_closing)
                    return;
                if (_activeCity == null || _activeCity.CacheKey != requestedCity.CacheKey ||
                    _settings.TemperatureUnit != requestedTemperatureUnit ||
                    _settings.WindUnit != requestedWindUnit ||
                    _settings.PrecipitationUnit != requestedPrecipitationUnit)
                {
                    _reloadWeatherAfterCurrent = true;
                    return;
                }

                _weather = snapshot;
                _weatherTemperatureUnit = requestedTemperatureUnit;
                _weatherWindUnit = requestedWindUnit;
                _weatherPrecipitationUnit = requestedPrecipitationUnit;
                ApplyWeather(snapshot);

                if (snapshot.IsCached)
                {
                    StatusText.Text = Localization.Get(_settings.Language, "Cached");
                    StatusDot.Fill = new SolidColorBrush(Color.FromRgb(246, 190, 83));
                }
                else
                {
                    StatusText.Text = Localization.Get(_settings.Language, "Ready");
                    StatusDot.Fill = new SolidColorBrush(Color.FromRgb(32, 198, 180));
                }

                LastUpdatedText.Text = Localization.Get(_settings.Language, "LastUpdated") +
                                       " · " + snapshot.FetchedAt.ToString("HH:mm", CultureInfo.InvariantCulture);
                SaveCurrentSettings();
            }
            catch (Exception weatherError)
            {
                DiagnosticLogger.Warning("The weather refresh failed.", weatherError);
                if (_activeCity == null || _activeCity.CacheKey != requestedCity.CacheKey ||
                    _settings.TemperatureUnit != requestedTemperatureUnit ||
                    _settings.WindUnit != requestedWindUnit ||
                    _settings.PrecipitationUnit != requestedPrecipitationUnit)
                {
                    _reloadWeatherAfterCurrent = true;
                    return;
                }

                StatusText.Text = Localization.Get(_settings.Language, "WeatherFailed");
                StatusDot.Fill = new SolidColorBrush(Color.FromRgb(235, 119, 105));
                if (_weather == null || _weather.City == null || _weather.City.CacheKey != requestedCity.CacheKey)
                {
                    CurrentConditionText.Text = Localization.Get(_settings.Language, "WeatherFailed");
                    TemperatureText.Text = "--";
                }
            }
            finally
            {
                _isLoading = false;
                RefreshButton.IsEnabled = true;

                if (_reloadWeatherAfterCurrent && !_closing)
                {
                    _reloadWeatherAfterCurrent = false;
                    await LoadWeatherAsync(false);
                }
            }
        }

        private void RequestWeatherReload()
        {
            if (_closing)
                return;

            if (_isLoading)
            {
                _reloadWeatherAfterCurrent = true;
                return;
            }

            _ = LoadWeatherAsync(false);
        }

        private void ClearWeatherDisplay(CityPlace city)
        {
            _weather = null;
            CityNameText.Text = city == null ? "" : city.DisplayName;
            CurrentDateText.Text = "—";
            CurrentConditionText.Text = Localization.Get(_settings.Language, "Loading");
            WeatherIconText.Text = "🌡️";
            DayNightText.Text = "—";
            TemperatureText.Text = "--";
            TemperatureUnitText.Text = _settings.TemperatureUnit == "f" ? "°F" : "°C";
            FeelsLikeText.Text = "";
            HumidityValue.Text = "—";
            WindValue.Text = "—";
            PressureValue.Text = "—";
            AirQualityValue.Text = "—";
            SunriseValue.Text = "—";
            SunsetValue.Text = "—";
            UVValue.Text = "—";
            RainAlertText.Text = "";
            LastUpdatedText.Text = "";
            _hourlyItems.Clear();
            _dailyItems.Clear();
            UpdateDesktopWidget(null);
        }

        private void ApplyWeather(WeatherSnapshot snapshot)
        {
            var language = _settings.Language;
            var condition = Localization.Condition(snapshot.WeatherCode, snapshot.IsDay);

            CityNameText.Text = snapshot.City.DisplayName;
            CurrentDateText.Text = FormatCityDate(snapshot.CurrentTime, language);
            CurrentConditionText.Text = condition.GetDescription(language);
            WeatherIconText.Text = condition.Icon;
            DayNightText.Text = Localization.Get(language, snapshot.IsDay ? "Day" : "Night");
            TemperatureText.Text = FormatNumber(snapshot.Temperature, "0");
            TemperatureUnitText.Text = _settings.TemperatureUnit == "f" ? "°F" : "°C";
            FeelsLikeText.Text = Localization.Get(language, "FeelsLike") + ": " +
                                 FormatNumber(snapshot.FeelsLike, "0") + TemperatureUnitText.Text;

            HumidityValue.Text = snapshot.Humidity.ToString(CultureInfo.InvariantCulture) + "%";
            WindValue.Text = FormatNumber(snapshot.WindSpeed, "0.#") + " " + WindUnitSuffix();
            PressureValue.Text = FormatPressure(snapshot.Pressure);
            AirQualityValue.Text = snapshot.AirQuality.HasValue
                ? snapshot.AirQuality.Value.ToString(CultureInfo.InvariantCulture)
                : "—";

            var today = snapshot.Daily.FirstOrDefault();
            SunriseValue.Text = FormatClock(today == null ? "" : today.Sunrise);
            SunsetValue.Text = FormatClock(today == null ? "" : today.Sunset);
            UVValue.Text = today == null ? "—" : FormatNumber(today.UvIndex, "0.#");

            var nextSix = snapshot.Hourly.Take(6).ToList();
            var rainChance = nextSix.Count == 0 ? 0 : nextSix.Max(h => h.RainProbability);
            RainAlertText.Text = rainChance >= 60
                ? Localization.Get(language, "Rain") + ": " + rainChance.ToString(CultureInfo.InvariantCulture) + "%"
                : "";

            _hourlyItems.Clear();
            foreach (var hour in snapshot.Hourly.Take(24))
            {
                var hourCondition = Localization.Condition(hour.WeatherCode, IsDaylightAtTime(snapshot, hour.Time));
                _hourlyItems.Add(new HourlyDisplay
                {
                    TimeLabel = FormatHour(hour.Time),
                    Icon = hourCondition.Icon,
                    TemperatureLabel = FormatNumber(hour.Temperature, "0") + "°",
                    RainLabel = hour.RainProbability.ToString(CultureInfo.InvariantCulture) + "%"
                });
            }

            _dailyItems.Clear();
            foreach (var day in snapshot.Daily.Take(7))
            {
                DateTime date;
                var dayLabel = DateTime.TryParseExact(day.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out date)
                    ? Localization.DayName(date, language)
                    : day.Date;

                if (snapshot.Daily.IndexOf(day) == 0)
                    dayLabel = Localization.Get(language, "Today");

                var dayCondition = Localization.Condition(day.WeatherCode, true);
                _dailyItems.Add(new DailyDisplay
                {
                    DayLabel = dayLabel,
                    Icon = dayCondition.Icon,
                    TemperatureRange = FormatNumber(day.MaxTemperature, "0") + "° / " +
                                       FormatNumber(day.MinTemperature, "0") + "°",
                    RainLabel = day.RainProbability.ToString(CultureInfo.InvariantCulture) + "% · " +
                                FormatNumber(day.PrecipitationSumMm, "0.#") +
                                (_settings.PrecipitationUnit == "inch" ? " in" : " mm"),
                    Condition = dayCondition.GetDescription(language)
                });
            }

            UpdateDesktopWidget(snapshot);
        }

        private async void RefreshButton_Click(object sender, RoutedEventArgs e)
        {
            await LoadWeatherAsync(true);
        }

        private void CityCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppressCitySelection || CityCombo.SelectedItem == null)
                return;

            var selected = CityCombo.SelectedItem as CityPlace;
            if (selected == null)
                return;

            _activeCity = selected;
            _settings.SelectedCity = selected;
            SaveCurrentSettings();
            RequestWeatherReload();
        }

        private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            _searchTimer.Stop();
            _searchResults.Clear();

            if (SearchBox.Text.Trim().Length < 2)
            {
                SearchPopup.IsOpen = false;
                return;
            }

            _searchTimer.Start();
        }

        private async void SearchButton_Click(object sender, RoutedEventArgs e)
        {
            _searchTimer.Stop();
            await SearchCitiesAsync();
        }

        private async void SearchBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                _searchTimer.Stop();
                await SearchCitiesAsync();
            }
        }

        private async Task SearchCitiesAsync()
        {
            if (_isSearching || SearchBox.Text.Trim().Length < 2)
                return;

            var query = SearchBox.Text.Trim();
            _isSearching = true;
            SearchButton.IsEnabled = false;

            try
            {
                var results = await _weatherService.SearchCitiesAsync(query, _settings.Language);
                if (_closing || SearchBox.Text.Trim() != query)
                    return;

                _searchResults.Clear();
                foreach (var city in results)
                    _searchResults.Add(city);

                SearchPopup.IsOpen = _searchResults.Count > 0;
                if (_searchResults.Count == 0)
                    StatusText.Text = Localization.Get(_settings.Language, "NoResults");
            }
            catch (Exception searchError)
            {
                DiagnosticLogger.Warning("City search failed.", searchError);
                if (!_closing && SearchBox.Text.Trim() == query)
                {
                    StatusText.Text = Localization.Get(_settings.Language, "SearchFailed");
                    StatusDot.Fill = new SolidColorBrush(Color.FromRgb(235, 119, 105));
                    SearchPopup.IsOpen = false;
                }
            }
            finally
            {
                _isSearching = false;
                SearchButton.IsEnabled = true;

                // If the user typed a newer query while this request was running, process it next.
                if (!_closing && SearchBox.Text.Trim().Length >= 2 && SearchBox.Text.Trim() != query)
                    _searchTimer.Start();
            }
        }

        private void SearchResultsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var city = SearchResultsList.SelectedItem as CityPlace;
            if (city == null)
                return;

            if (!_savedCities.Any(c => c.CacheKey == city.CacheKey))
            {
                if (_savedCities.Count >= 12)
                {
                    StatusText.Text = Localization.Get(_settings.Language, "CityLimit");
                    SearchResultsList.SelectedItem = null;
                    return;
                }
                _savedCities.Add(city);
            }

            _activeCity = _savedCities.First(c => c.CacheKey == city.CacheKey);
            _settings.SelectedCity = _activeCity;
            _suppressCitySelection = true;
            CityCombo.SelectedItem = _activeCity;
            _suppressCitySelection = false;

            SearchBox.Text = "";
            SearchPopup.IsOpen = false;
            SearchResultsList.SelectedItem = null;
            SaveCurrentSettings();
            RequestWeatherReload();
        }

        private void MenuButton_Click(object sender, RoutedEventArgs e)
        {
            MenuPopup.IsOpen = !MenuPopup.IsOpen;
        }

        private void DesktopWidgetButton_Click(object sender, RoutedEventArgs e)
        {
            MenuPopup.IsOpen = false;
            if (_desktopWidget != null && _desktopWidget.IsVisible)
                DisableDesktopWidget();
            else
                ShowDesktopWidget(true);
        }

        private void ShowDesktopWidget(bool savePreference)
        {
            if (_desktopWidget == null)
            {
                _desktopWidget = new DesktopWidgetWindow(this);
                _desktopWidget.Closed += DesktopWidget_Closed;
            }

            _desktopWidget.UpdateWeather(_weather, _settings.Language, _settings.TemperatureUnit, _settings.WindUnit);
            if (!_desktopWidget.IsVisible)
                _desktopWidget.Show();
            _desktopWidget.Activate();

            if (savePreference)
            {
                _settings.DesktopWidgetEnabled = true;
                SaveCurrentSettings();
            }
            UpdateDesktopWidgetButtonText();
        }

        internal void DisableDesktopWidget()
        {
            _settings.DesktopWidgetEnabled = false;
            SaveCurrentSettings();
            if (_desktopWidget != null)
                _desktopWidget.Close();
            UpdateDesktopWidgetButtonText();
        }

        private void DesktopWidget_Closed(object sender, EventArgs e)
        {
            if (ReferenceEquals(sender, _desktopWidget))
                _desktopWidget = null;
            UpdateDesktopWidgetButtonText();
        }

        private void UpdateDesktopWidget(WeatherSnapshot snapshot)
        {
            if (_desktopWidget != null && _desktopWidget.IsVisible)
                _desktopWidget.UpdateWeather(snapshot, _settings.Language, _settings.TemperatureUnit, _settings.WindUnit);
        }

        private void UpdateDesktopWidgetButtonText()
        {
            if (DesktopWidgetButton == null)
                return;
            var key = _desktopWidget != null && _desktopWidget.IsVisible ? "HideWidget" : "ShowWidget";
            DesktopWidgetButton.Content = Localization.Get(_settings.Language, key);
        }

        internal void RefreshWeatherFromWidget()
        {
            if (!_closing)
                _ = LoadWeatherAsync(true);
        }

        internal void ActivateMainWindowFromWidget()
        {
            if (_closing)
                return;
            if (WindowState == WindowState.Minimized)
                WindowState = WindowState.Normal;
            Show();
            Activate();
        }

        private async void UpdatesButton_Click(object sender, RoutedEventArgs e)
        {
            MenuPopup.IsOpen = false;
            await CheckForUpdatesAsync(true);
        }

        private async Task CheckForUpdatesAsync(bool showInformation)
        {
            if (_updateCheckInProgress || _closing)
                return;

            _updateCheckInProgress = true;
            try
            {
                var currentVersion = UpdateService.GetCurrentVersion();
                var result = await _updateService.CheckLatestReleaseAsync(currentVersion);

                if (result.Status == UpdateCheckStatus.UpdateAvailable)
                {
                    var dialog = new UpdateWindow(result.Release, currentVersion, _settings.Language);
                    dialog.Owner = this;
                    dialog.ShowDialog();
                }
                else if (showInformation)
                {
                    var key = result.Status == UpdateCheckStatus.NoOfficialRelease
                        ? "NoOfficialRelease"
                        : "NoUpdates";
                    ShowNotice(
                        Localization.Get(_settings.Language, "UpdateDialogTitle"),
                        Localization.Get(_settings.Language, key));
                }
            }
            catch (Exception updateError)
            {
                DiagnosticLogger.Warning("Automatic/manual update check failed.", updateError);
                if (showInformation)
                {
                    ShowNotice(
                        Localization.Get(_settings.Language, "UpdateDialogTitle"),
                        Localization.Get(_settings.Language, "UpdateCheckFailed"));
                }
            }
            finally
            {
                _updateCheckInProgress = false;
            }
        }

        private void ManageCitiesButton_Click(object sender, RoutedEventArgs e)
        {
            MenuPopup.IsOpen = false;
            ManagedCityList.SelectedItem = _activeCity;
            ManageCitiesPopup.IsOpen = true;
        }

        private void SettingsButton_Click(object sender, RoutedEventArgs e)
        {
            MenuPopup.IsOpen = false;
            PopulateSettingsControls();
            SettingsPopup.IsOpen = true;
        }

        private void SourceLink_RequestNavigate(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
            }
            catch
            {
                StatusText.Text = Localization.Get(_settings.Language, "SourceLinkFailed");
            }

            e.Handled = true;
        }

        private void AboutButton_Click(object sender, RoutedEventArgs e)
        {
            MenuPopup.IsOpen = false;
            var assemblyVersion = typeof(MainWindow).Assembly.GetName().Version;
            AboutTitleText.Text = Localization.Get(_settings.Language, "About");
            AboutDescriptionText.Text = Localization.Get(_settings.Language, "AboutText");
            AboutVersionLabel.Text = Localization.Get(_settings.Language, "Version");
            AboutVersionValue.Text = assemblyVersion == null ? "—" : assemblyVersion.ToString(3);
            AboutSourceText.Text = Localization.Get(_settings.Language, "Source");
            AboutCloseButton.Content = Localization.Get(_settings.Language, "Close");
            AboutPopup.IsOpen = true;
        }

        private void AboutCloseButton_Click(object sender, RoutedEventArgs e)
        {
            AboutPopup.IsOpen = false;
        }

        private void NoticeCloseButton_Click(object sender, RoutedEventArgs e)
        {
            NoticePopup.IsOpen = false;
        }

        private void ShowNotice(string title, string message)
        {
            NoticeTitleText.Text = title ?? Localization.Get(_settings.Language, "WindowTitle");
            NoticeMessageText.Text = message ?? string.Empty;
            NoticeCloseButton.Content = Localization.Get(_settings.Language, "Close");
            NoticePopup.IsOpen = true;
        }

        private void RemoveCityButton_Click(object sender, RoutedEventArgs e)
        {
            var selected = ManagedCityList.SelectedItem as CityPlace;
            if (selected == null)
                return;

            if (_savedCities.Count <= 1)
            {
                StatusText.Text = Localization.Get(_settings.Language, "CannotRemoveLastCity");
                return;
            }

            var wasActive = selected.CacheKey == _activeCity.CacheKey;
            _savedCities.Remove(selected);

            if (wasActive)
            {
                _activeCity = _savedCities[0];
                _settings.SelectedCity = _activeCity;
                _suppressCitySelection = true;
                CityCombo.SelectedItem = _activeCity;
                _suppressCitySelection = false;
                RequestWeatherReload();
            }

            SaveCurrentSettings();
            ManageCitiesPopup.IsOpen = false;
            StatusText.Text = Localization.Get(_settings.Language, "CityRemoved");
        }

        private void SaveSettingsButton_Click(object sender, RoutedEventArgs e)
        {
            var nextTemperatureUnit = SelectedTag(TemperatureUnitCombo, "c");
            var nextWindUnit = SelectedTag(WindUnitCombo, "kmh");
            var nextPrecipitationUnit = SelectedTag(PrecipitationUnitCombo, "mm");
            var unitsChanged = _settings.TemperatureUnit != nextTemperatureUnit ||
                               _settings.WindUnit != nextWindUnit ||
                               _settings.PrecipitationUnit != nextPrecipitationUnit;

            _settings.Language = SelectedTag(LanguageCombo, "fa");
            _settings.TemperatureUnit = nextTemperatureUnit;
            _settings.WindUnit = nextWindUnit;
            _settings.PrecipitationUnit = nextPrecipitationUnit;
            _settings.PressureUnit = SelectedTag(PressureUnitCombo, "hpa");
            int interval;
            if (!int.TryParse(SelectedTag(RefreshIntervalCombo, "5"), out interval))
                interval = 5;
            _settings.RefreshIntervalMinutes = interval;

            SaveCurrentSettings();
            ApplyLocalization(!unitsChanged);
            PopulateSettingsControls();
            UpdateRefreshTimer();
            SettingsPopup.IsOpen = false;

            if (unitsChanged)
            {
                ClearWeatherDisplay(_activeCity);
                RequestWeatherReload();
            }
        }

        private void PopulateSettingsControls()
        {
            SelectCombo(LanguageCombo, _settings.Language);
            SelectCombo(TemperatureUnitCombo, _settings.TemperatureUnit);
            SelectCombo(WindUnitCombo, _settings.WindUnit);
            SelectCombo(PrecipitationUnitCombo, _settings.PrecipitationUnit);
            SelectCombo(PressureUnitCombo, _settings.PressureUnit);
            SelectCombo(RefreshIntervalCombo, _settings.RefreshIntervalMinutes.ToString(CultureInfo.InvariantCulture));
        }

        private static void SelectCombo(ComboBox combo, string tag)
        {
            foreach (ComboBoxItem item in combo.Items)
            {
                if (string.Equals(Convert.ToString(item.Tag, CultureInfo.InvariantCulture), tag, StringComparison.OrdinalIgnoreCase))
                {
                    combo.SelectedItem = item;
                    return;
                }
            }
            if (combo.Items.Count > 0)
                combo.SelectedIndex = 0;
        }

        private static string SelectedTag(ComboBox combo, string fallback)
        {
            var item = combo.SelectedItem as ComboBoxItem;
            return item == null ? fallback : Convert.ToString(item.Tag, CultureInfo.InvariantCulture);
        }

        private void ApplyLocalization(bool applyCurrentWeather = true)
        {
            var language = _settings.Language ?? "fa";
            var isRtl = Localization.IsRightToLeft(language);
            FlowDirection = isRtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

            Title = Localization.Get(language, "WindowTitle");
            BrandText.Text = Localization.Get(language, "Brand");
            SourceText.ToolTip = Localization.Get(language, "Source");
            AuthorText.Text = Localization.Get(language, "Author");
            SearchBox.ToolTip = Localization.Get(language, "SearchHint");
            SearchButton.Content = Localization.Get(language, "SearchButton");
            RefreshButton.ToolTip = Localization.Get(language, "Refresh");
            MenuButton.ToolTip = Localization.Get(language, "Settings");

            ManageCitiesButton.Content = Localization.Get(language, "ManageCities");
            UpdatesButton.Content = Localization.Get(language, "CheckUpdates");
            UpdateDesktopWidgetButtonText();
            if (_desktopWidget != null)
                _desktopWidget.UpdateWeather(_weather, language, _settings.TemperatureUnit, _settings.WindUnit);
            SettingsButton.Content = Localization.Get(language, "Settings");
            AboutButton.Content = Localization.Get(language, "About");
            SettingsTitle.Text = Localization.Get(language, "Settings");
            ManageCitiesTitle.Text = Localization.Get(language, "ManageCities");

            HumidityLabel.Text = Localization.Get(language, "Humidity");
            WindLabel.Text = Localization.Get(language, "Wind");
            PressureLabel.Text = Localization.Get(language, "Pressure");
            AirQualityLabel.Text = Localization.Get(language, "AirQuality");
            HourlyTitle.Text = Localization.Get(language, "Hourly");
            WeeklyTitle.Text = Localization.Get(language, "Weekly");
            SunriseLabel.Text = Localization.Get(language, "Sunrise");
            SunsetLabel.Text = Localization.Get(language, "Sunset");
            UVLabel.Text = Localization.Get(language, "UV");
            RemoveCityButton.Content = Localization.Get(language, "RemoveCity");

            LanguageLabel.Text = Localization.Get(language, "Language");
            TemperatureUnitLabel.Text = Localization.Get(language, "TemperatureUnit");
            WindUnitLabel.Text = Localization.Get(language, "WindUnit");
            PrecipitationUnitLabel.Text = Localization.Get(language, "PrecipitationUnit");
            PressureUnitLabel.Text = Localization.Get(language, "PressureUnit");
            RefreshIntervalLabel.Text = Localization.Get(language, "RefreshInterval");
            SaveSettingsButton.Content = Localization.Get(language, "Save");

            RefreshIntervalCombo.Items[0] = LocalizedComboItem("5", Localization.Get(language, "Minute5"));
            RefreshIntervalCombo.Items[1] = LocalizedComboItem("10", Localization.Get(language, "Minute10"));
            RefreshIntervalCombo.Items[2] = LocalizedComboItem("15", Localization.Get(language, "Minute15"));
            RefreshIntervalCombo.Items[3] = LocalizedComboItem("30", Localization.Get(language, "Minute30"));

            TemperatureUnitCombo.Items[0] = LocalizedComboItem("c", Localization.Get(language, "Celsius"));
            TemperatureUnitCombo.Items[1] = LocalizedComboItem("f", Localization.Get(language, "Fahrenheit"));
            WindUnitCombo.Items[0] = LocalizedComboItem("kmh", Localization.Get(language, "Kmh"));
            WindUnitCombo.Items[1] = LocalizedComboItem("ms", Localization.Get(language, "Ms"));
            WindUnitCombo.Items[2] = LocalizedComboItem("mph", Localization.Get(language, "Mph"));
            PrecipitationUnitCombo.Items[0] = LocalizedComboItem("mm", Localization.Get(language, "Millimeter"));
            PrecipitationUnitCombo.Items[1] = LocalizedComboItem("inch", Localization.Get(language, "Inch"));
            PressureUnitCombo.Items[0] = LocalizedComboItem("hpa", Localization.Get(language, "Hpa"));
            PressureUnitCombo.Items[1] = LocalizedComboItem("inhg", Localization.Get(language, "Inhg"));

            if (_weather != null && applyCurrentWeather)
            {
                ApplyWeather(_weather);
                StatusText.Text = Localization.Get(language, _weather.IsCached ? "Cached" : "Ready");
                StatusDot.Fill = new SolidColorBrush(_weather.IsCached
                    ? Color.FromRgb(246, 190, 83)
                    : Color.FromRgb(32, 198, 180));
                LastUpdatedText.Text = Localization.Get(language, "LastUpdated") +
                                       " · " + _weather.FetchedAt.ToString("HH:mm", CultureInfo.InvariantCulture);
            }
            else if (_isLoading)
            {
                StatusText.Text = Localization.Get(language, "Loading");
            }
            else if (_weather == null && applyCurrentWeather)
            {
                StatusText.Text = Localization.Get(language, "NoData");
            }
        }

        private static ComboBoxItem LocalizedComboItem(string tag, string content)
        {
            return new ComboBoxItem { Tag = tag, Content = content };
        }

        private void UpdateRefreshTimer()
        {
            _refreshTimer.Interval = TimeSpan.FromMinutes(Math.Max(5, _settings.RefreshIntervalMinutes));
        }

        private void SaveCurrentSettings()
        {
            _settings.SavedCities = _savedCities.ToList();
            _settings.SelectedCity = _activeCity;
            try
            {
                _settingsStore.Save(_settings);
            }
            catch (Exception settingsError)
            {
                DiagnosticLogger.Error("Could not save application settings.", settingsError);
                // A failed preference write must not interrupt weather updates.
            }
        }

        private string FormatPressure(double hPa)
        {
            if (_settings.PressureUnit == "inhg")
                return FormatNumber(hPa * 0.0295299831, "0.00") + " inHg";
            return FormatNumber(hPa, "0") + " hPa";
        }

        private string WindUnitSuffix()
        {
            switch (_settings.WindUnit)
            {
                case "ms": return "m/s";
                case "mph": return "mph";
                default: return "km/h";
            }
        }

        private static string FormatNumber(double value, string format)
        {
            return value.ToString(format, CultureInfo.InvariantCulture);
        }

        private static bool IsDaylightAtTime(WeatherSnapshot snapshot, string localTime)
        {
            DateTime hourTime;
            if (!TryParseCityLocalDateTime(localTime, out hourTime))
                return snapshot.IsDay;

            var dateKey = hourTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var forecastDay = snapshot.Daily.FirstOrDefault(d => d.Date == dateKey);
            if (forecastDay == null)
                return snapshot.IsDay;

            DateTime sunrise;
            DateTime sunset;
            if (!TryParseCityLocalDateTime(forecastDay.Sunrise, out sunrise) ||
                !TryParseCityLocalDateTime(forecastDay.Sunset, out sunset))
                return snapshot.IsDay;

            return hourTime >= sunrise && hourTime < sunset;
        }

        internal static bool TryParseCityLocalDateTime(string value, out DateTime localDateTime)
        {
            localDateTime = DateTime.MinValue;
            if (string.IsNullOrWhiteSpace(value))
                return false;

            var localPart = value.Trim();
            if (localPart.Length < 16)
                return false;

            // Open-Meteo returns local ISO-8601 timestamps with a fixed UTC offset.
            // Keep the local wall-clock portion; do not convert it to the PC's timezone.
            localPart = localPart.Substring(0, 16);
            return DateTime.TryParseExact(
                localPart,
                "yyyy-MM-dd'T'HH:mm",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out localDateTime);
        }

        private static string FormatCityDate(string cityLocalTime, string language)
        {
            DateTime cityDate;
            if (!TryParseCityLocalDateTime(cityLocalTime, out cityDate))
                cityDate = DateTime.Now;

            var formatted = cityDate.ToString("dddd, dd MMMM yyyy", Localization.Culture(language));
            var characters = formatted.ToCharArray();
            for (var i = 0; i < characters.Length; i++)
            {
                if (characters[i] >= '\u06F0' && characters[i] <= '\u06F9')
                    characters[i] = (char)('0' + characters[i] - '\u06F0');
                else if (characters[i] >= '\u0660' && characters[i] <= '\u0669')
                    characters[i] = (char)('0' + characters[i] - '\u0660');
            }
            return new string(characters);
        }

        private static string FormatClock(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return "—";

            var separator = value.IndexOf('T');
            return separator >= 0 && value.Length >= separator + 6
                ? value.Substring(separator + 1, 5)
                : value;
        }

        private static string FormatHour(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return "—";

            var separator = value.IndexOf('T');
            return separator >= 0 && value.Length >= separator + 6
                ? value.Substring(separator + 1, 5)
                : value;
        }
    }
}
