using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using IOPath = System.IO.Path;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Windowing;
using Windows.Graphics;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using Microsoft.UI.Text;
using Windows.Foundation;
using Windows.UI;
using QandilW;

namespace QandilW.WinUI
{
    public sealed partial class MainWindow : Window
    {
        private readonly SettingsStore _store;
        private readonly OpenMeteoService _weatherService;
        private readonly UpdateService _updateService;
        private readonly DispatcherQueueTimer _refreshTimer;
        private AppSettings _settings;
        private WeatherSnapshot _snapshot;
        private bool _suppressCityChange;
        private CancellationTokenSource _refreshCancellation;
        private bool _startupUpdateCheckStarted;
        private bool _compactLayout;

        public MainWindow()
        {
            InitializeComponent();
            // WinUI 3 window dimensions are controlled through AppWindow.
            if (AppWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.PreferredMinimumWidth = 760;
                presenter.PreferredMinimumHeight = 520;
            }
            AppWindow.Resize(new SizeInt32(1140, 720));
            BrandImage.Source = new BitmapImage(new Uri(IOPath.Combine(AppContext.BaseDirectory, "Assets", "qandil-android-launcher.webp")));

            _store = new SettingsStore();
            _settings = _store.Load();
            _weatherService = new OpenMeteoService(_store);
            _updateService = new UpdateService();

            ApplyLocalization();
            LoadCitiesToCombo();

            _refreshTimer = DispatcherQueue.GetForCurrentThread().CreateTimer();
            _refreshTimer.IsRepeating = true;
            _refreshTimer.Tick += async (sender, args) => await RefreshWeatherAsync();
            UpdateRefreshTimer();

            PageRoot.ActualThemeChanged += (sender, args) => DrawTemperatureChart();
            PageRoot.SizeChanged += (sender, args) => ApplyResponsiveLayout();
            PageRoot.Loaded += async (sender, args) =>
            {
                ApplyResponsiveLayout();
                ApplyDirectionalTextAlignment();
                await RefreshWeatherAsync();
                _ = CheckForUpdatesSilentlyAsync();
            };
            Closed += (sender, args) =>
            {
                try { _refreshCancellation?.Cancel(); }
                catch (ObjectDisposedException) { }
            };
        }

        private void LoadCitiesToCombo()
        {
            _suppressCityChange = true;
            CityCombo.ItemsSource = null;
            CityCombo.ItemsSource = _settings.SavedCities.ToList();
            var selected = _settings.SavedCities.FirstOrDefault(city =>
                city.CacheKey == _settings.SelectedCity.CacheKey);
            if (selected == null)
            {
                selected = _settings.SavedCities.FirstOrDefault() ?? CityPlace.Piranshahr();
                _settings.SelectedCity = selected;
            }
            CityCombo.SelectedItem = selected;
            _suppressCityChange = false;
        }

        private async Task RefreshWeatherAsync()
        {
            var selected = _settings.SelectedCity ?? CityPlace.Piranshahr();
            var city = new CityPlace
            {
                Id = selected.Id,
                Name = selected.Name,
                Admin1 = selected.Admin1,
                Country = selected.Country,
                Latitude = selected.Latitude,
                Longitude = selected.Longitude
            };
            // Snapshot only the request-relevant settings so an in-flight call cannot
            // observe units being changed while its response is being processed.
            var requestSettings = new AppSettings
            {
                TemperatureUnit = _settings.TemperatureUnit,
                WindUnit = _settings.WindUnit,
                PrecipitationUnit = _settings.PrecipitationUnit
            };

            var request = new CancellationTokenSource();
            var previous = _refreshCancellation;
            _refreshCancellation = request;
            try { previous?.Cancel(); }
            catch (ObjectDisposedException) { }

            RefreshButton.IsEnabled = false;
            CurrentConditionText.Text = Localization.Get(_settings.Language, "Loading");
            InfoText.Text = Localization.Get(_settings.Language, "Loading");

            try
            {
                var snapshot = await _weatherService.FetchWeatherAsync(city, requestSettings, request.Token);
                if (request.IsCancellationRequested || !ReferenceEquals(_refreshCancellation, request))
                    return;

                _snapshot = snapshot;
                ApplyWeather(_snapshot);
            }
            catch (OperationCanceledException) when (request.IsCancellationRequested)
            {
                // A newer refresh superseded this one; it owns the UI now.
            }
            catch (Exception ex)
            {
                if (!ReferenceEquals(_refreshCancellation, request))
                    return;

                DiagnosticLogger.Warning("Could not refresh the WinUI weather dashboard.", ex);
                CurrentConditionText.Text = Localization.Get(_settings.Language, "WeatherFailed");
                InfoText.Text = ex.Message;
            }
            finally
            {
                if (ReferenceEquals(_refreshCancellation, request))
                {
                    _refreshCancellation = null;
                    RefreshButton.IsEnabled = true;
                }
                request.Dispose();
            }
        }

        private void ApplyWeather(WeatherSnapshot snapshot)
        {
            if (snapshot == null)
                return;

            var language = _settings.Language ?? "fa";
            var condition = Localization.Condition(snapshot.WeatherCode, snapshot.IsDay);
            CityNameText.Text = snapshot.City == null ? "" : snapshot.City.Name;
            CurrentDateText.Text = FormatDate(snapshot.CurrentTime, language);
            CurrentConditionText.Text = condition.GetDescription(language);
            WeatherIconText.Text = condition.Icon;
            TemperatureText.Text = FormatNumber(snapshot.Temperature, "0");
            TemperatureUnitText.Text = _settings.TemperatureUnit == "f" ? "°F" : "°C";
            FeelsLikeText.Text = Localization.Get(language, "FeelsLike") + ": " +
                                 FormatNumber(snapshot.FeelsLike, "0") + TemperatureUnitText.Text;
            DayNightText.Text = Localization.Get(language, snapshot.IsDay ? "Day" : "Night");

            HumidityValue.Text = snapshot.Humidity.ToString(CultureInfo.InvariantCulture) + "%";
            WindValue.Text = FormatNumber(snapshot.WindSpeed, "0.#") + " " + WindUnitSuffix();
            PressureValue.Text = _settings.PressureUnit == "inhg"
                ? FormatNumber(snapshot.Pressure * 0.0295299830714, "0.00") + " inHg"
                : FormatNumber(snapshot.Pressure, "0") + " hPa";
            AirQualityValue.Text = snapshot.AirQuality.HasValue
                ? snapshot.AirQuality.Value.ToString(CultureInfo.InvariantCulture)
                : "—";

            var firstHour = snapshot.Hourly.FirstOrDefault();
            RainAlertText.Text = firstHour == null ? "" :
                Localization.Get(language, "Rain") + ": " +
                firstHour.RainProbability.ToString(CultureInfo.InvariantCulture) + "% · " +
                FormatPrecipitation(firstHour.PrecipitationMm);

            HourlyItemsPanel.Children.Clear();
            foreach (var hour in snapshot.Hourly.Take(24))
                HourlyItemsPanel.Children.Add(CreateHourlyCard(hour));

            DailyItemsPanel.Children.Clear();
            foreach (var day in snapshot.Daily.Take(7))
                DailyItemsPanel.Children.Add(CreateDailyRow(day, language));

            var today = snapshot.Daily.FirstOrDefault();
            SunriseValue.Text = today == null ? "--:--" : FormatHour(today.Sunrise);
            SunsetValue.Text = today == null ? "--:--" : FormatHour(today.Sunset);
            UvValueText.Text = Localization.Get(language, "UV") + ": " +
                               (today == null ? "—" : FormatNumber(today.UvIndex, "0.#"));

            InfoText.Text = Localization.Get(language, snapshot.IsCached ? "Cached" : "Ready");
            LastUpdatedText.Text = Localization.Get(language, "UpdatedAt") + " " +
                                   snapshot.FetchedAt.ToString("HH:mm", CultureInfo.InvariantCulture);
            ApplyDirectionalTextAlignment();
            DrawTemperatureChart();
        }

        private Border CreateHourlyCard(HourForecast hour)
        {
            var condition = Localization.Condition(hour.WeatherCode, true);
            var card = new Border
            {
                Background = GetBrush("SurfaceAltBrush"),
                BorderBrush = GetBrush("BorderBrushSoft"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(12, 10, 12, 10),
                MinWidth = 82
            };
            var content = new StackPanel { Spacing = 5, HorizontalAlignment = HorizontalAlignment.Center };
            content.Children.Add(new TextBlock
            {
                Text = FormatHour(hour.Time),
                FontSize = 11,
                Foreground = GetBrush("TextMutedBrush"),
                HorizontalAlignment = HorizontalAlignment.Center
            });
            content.Children.Add(new TextBlock
            {
                Text = condition.Icon,
                FontSize = 24,
                HorizontalAlignment = HorizontalAlignment.Center
            });
            content.Children.Add(new TextBlock
            {
                Text = FormatNumber(hour.Temperature, "0") + "°",
                FontSize = 17,
                FontWeight = FontWeights.SemiBold,
                Foreground = GetBrush("TextPrimaryBrush"),
                HorizontalAlignment = HorizontalAlignment.Center
            });
            content.Children.Add(new TextBlock
            {
                Text = hour.RainProbability.ToString(CultureInfo.InvariantCulture) + "%",
                FontSize = 10,
                Foreground = GetBrush("AccentBrush"),
                HorizontalAlignment = HorizontalAlignment.Center
            });
            content.Children.Add(new TextBlock
            {
                Text = FormatPrecipitation(hour.PrecipitationMm),
                FontSize = 9,
                Foreground = GetBrush("TextMutedBrush"),
                HorizontalAlignment = HorizontalAlignment.Center
            });
            card.Child = content;
            return card;
        }

        private Border CreateDailyRow(DayForecast day, string language)
        {
            var parsed = DateTime.TryParseExact(day.Date, "yyyy-MM-dd",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var date);
            var dayLabel = parsed ? Localization.DayName(date, language) : day.Date;
            var condition = Localization.Condition(day.WeatherCode, true);

            var row = new Grid { ColumnSpacing = 8 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.2, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var dayText = new TextBlock
            {
                Text = dayLabel,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = GetBrush("TextPrimaryBrush"),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            var icon = new TextBlock
            {
                Text = condition.Icon,
                FontSize = 21,
                VerticalAlignment = VerticalAlignment.Center
            };
            var temp = new TextBlock
            {
                Text = FormatNumber(day.MaxTemperature, "0") + "° / " +
                       FormatNumber(day.MinTemperature, "0") + "°",
                FontSize = 11,
                Foreground = GetBrush("TextPrimaryBrush"),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            var rain = new TextBlock
            {
                Text = day.RainProbability.ToString(CultureInfo.InvariantCulture) + "%",
                FontSize = 10,
                Foreground = GetBrush("AccentBrush"),
                VerticalAlignment = VerticalAlignment.Center
            };
            var precipitation = new TextBlock
            {
                Text = FormatPrecipitation(day.PrecipitationSumMm),
                FontSize = 9,
                Foreground = GetBrush("TextMutedBrush"),
                VerticalAlignment = VerticalAlignment.Center
            };
            var rainDetails = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
            rainDetails.Children.Add(rain);
            rainDetails.Children.Add(precipitation);

            Grid.SetColumn(dayText, 0);
            Grid.SetColumn(icon, 1);
            Grid.SetColumn(temp, 2);
            Grid.SetColumn(rainDetails, 3);
            row.Children.Add(dayText);
            row.Children.Add(icon);
            row.Children.Add(temp);
            row.Children.Add(rainDetails);
            return new Border
            {
                Background = GetBrush("SurfaceAltBrush"),
                BorderBrush = GetBrush("BorderBrushSoft"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(10, 9, 10, 9),
                Child = row
            };
        }

        private void TemperatureChartCanvas_SizeChanged(object sender, SizeChangedEventArgs e) => DrawTemperatureChart();

        private void DrawTemperatureChart()
        {
            if (TemperatureChartCanvas == null)
                return;

            TemperatureChartCanvas.Children.Clear();
            var values = _snapshot == null
                ? new List<HourForecast>()
                : _snapshot.Hourly.Take(24).Where(item =>
                    !double.IsNaN(item.Temperature) && !double.IsInfinity(item.Temperature)).ToList();

            var width = TemperatureChartCanvas.ActualWidth;
            var height = TemperatureChartCanvas.ActualHeight;
            if (values.Count < 2 || width < 180 || height < 90)
            {
                ChartRangeText.Text = "—";
                return;
            }

            var minValue = values.Min(item => item.Temperature);
            var maxValue = values.Max(item => item.Temperature);
            var rangeFloor = Math.Floor(minValue - 1);
            var rangeCeiling = Math.Ceiling(maxValue + 1);
            if (rangeCeiling - rangeFloor < 4)
            {
                rangeFloor -= 2;
                rangeCeiling += 2;
            }

            var plotLeft = 40.0;
            var plotRight = width - 18.0;
            var plotTop = 13.0;
            var plotBottom = height - 31.0;
            var plotWidth = plotRight - plotLeft;
            var plotHeight = plotBottom - plotTop;
            var range = rangeCeiling - rangeFloor;

            var gridBrush = GetBrush("ChartGridBrush");
            var mutedBrush = GetBrush("TextMutedBrush");
            var accent = GetBrush("AccentBrush");
            var areaFill = new SolidColorBrush(Color.FromArgb(34, 28, 180, 163));

            for (var tick = 0; tick <= 4; tick++)
            {
                var value = rangeFloor + range * tick / 4.0;
                var y = plotBottom - plotHeight * tick / 4.0;
                TemperatureChartCanvas.Children.Add(new Line
                {
                    X1 = plotLeft, X2 = plotRight, Y1 = y, Y2 = y,
                    Stroke = gridBrush, StrokeThickness = 1
                });
                var label = new TextBlock
                {
                    Text = FormatNumber(value, "0") + "°",
                    FontSize = 10,
                    Foreground = mutedBrush
                };
                Canvas.SetLeft(label, 1);
                Canvas.SetTop(label, Math.Max(0, y - 8));
                TemperatureChartCanvas.Children.Add(label);
            }

            var points = new PointCollection();
            for (var i = 0; i < values.Count; i++)
            {
                var x = plotLeft + plotWidth * i / (values.Count - 1.0);
                var y = plotBottom - ((values[i].Temperature - rangeFloor) / range) * plotHeight;
                points.Add(new Point(x, y));
            }

            var areaFigure = new PathFigure
            {
                StartPoint = new Point(points[0].X, plotBottom),
                IsClosed = true,
                IsFilled = true
            };
            areaFigure.Segments.Add(new LineSegment { Point = points[0] });
            var areaLine = new PolyLineSegment();
            for (var i = 1; i < points.Count; i++)
                areaLine.Points.Add(points[i]);
            areaFigure.Segments.Add(areaLine);
            areaFigure.Segments.Add(new LineSegment
            {
                Point = new Point(points[points.Count - 1].X, plotBottom)
            });
            var areaGeometry = new PathGeometry();
            areaGeometry.Figures.Add(areaFigure);
            TemperatureChartCanvas.Children.Add(new Microsoft.UI.Xaml.Shapes.Path
            {
                Data = areaGeometry,
                Fill = areaFill,
                StrokeThickness = 0
            });

            TemperatureChartCanvas.Children.Add(new Polyline
            {
                Points = points,
                Stroke = accent,
                StrokeThickness = 3,
                StrokeLineJoin = PenLineJoin.Round
            });

            for (var i = 0; i < points.Count; i++)
            {
                if (i % 3 != 0 && i != points.Count - 1)
                    continue;
                var marker = new Ellipse
                {
                    Width = 8,
                    Height = 8,
                    Fill = accent,
                    Stroke = GetBrush("SurfaceBrush"),
                    StrokeThickness = 2
                };
                Canvas.SetLeft(marker, points[i].X - 4);
                Canvas.SetTop(marker, points[i].Y - 4);
                TemperatureChartCanvas.Children.Add(marker);
            }

            var labelIndexes = new SortedSet<int> { 0, values.Count - 1 };
            for (var i = 4; i < values.Count - 1; i += 4)
                labelIndexes.Add(i);

            foreach (var index in labelIndexes)
            {
                var label = new TextBlock
                {
                    Text = FormatHour(values[index].Time),
                    FontSize = 10,
                    Foreground = mutedBrush
                };
                Canvas.SetLeft(label, Math.Max(plotLeft, Math.Min(plotRight - 34, points[index].X - 18)));
                Canvas.SetTop(label, plotBottom + 7);
                TemperatureChartCanvas.Children.Add(label);
            }

            ChartRangeText.Text = FormatNumber(minValue, "0.#") + "° — " +
                                  FormatNumber(maxValue, "0.#") + "° " +
                                  (_settings.TemperatureUnit == "f" ? "F" : "C");
        }

        private async void CityCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppressCityChange || CityCombo.SelectedItem is not CityPlace city)
                return;
            _settings.SelectedCity = city;
            SaveSettings();
            await RefreshWeatherAsync();
        }

        private async void SearchButton_Click(object sender, RoutedEventArgs e) => await SearchCitiesAsync();

        private async void SearchBox_KeyDown(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
        {
            if (e.Key == Windows.System.VirtualKey.Enter)
                await SearchCitiesAsync();
        }

        private async Task SearchCitiesAsync()
        {
            var query = (SearchBox.Text ?? "").Trim();
            if (query.Length < 2)
            {
                SearchResultsBorder.Visibility = Visibility.Visible;
                SearchResultsHint.Text = Localization.Get(_settings.Language, "SearchHint");
                SearchResultsList.ItemsSource = null;
                return;
            }

            SearchButton.IsEnabled = false;
            SearchResultsBorder.Visibility = Visibility.Visible;
            SearchResultsHint.Text = Localization.Get(_settings.Language, "Loading");
            try
            {
                var results = await _weatherService.SearchCitiesAsync(query, _settings.Language);
                SearchResultsList.ItemsSource = null;
                SearchResultsList.ItemsSource = results;
                SearchResultsHint.Text = results.Count == 0
                    ? Localization.Get(_settings.Language, "NoResults")
                    : Localization.Get(_settings.Language, "Search");
            }
            catch (Exception ex)
            {
                DiagnosticLogger.Warning("City search failed in WinUI.", ex);
                SearchResultsHint.Text = Localization.Get(_settings.Language, "SearchFailed");
                SearchResultsList.ItemsSource = null;
            }
            finally
            {
                SearchButton.IsEnabled = true;
            }
        }

        private async void SearchResultsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (SearchResultsList.SelectedItem is not CityPlace city)
                return;

            var existing = _settings.SavedCities.FirstOrDefault(item => item.CacheKey == city.CacheKey);
            if (existing == null)
            {
                if (_settings.SavedCities.Count >= 12)
                {
                    await ShowMessageAsync(
                        Localization.Get(_settings.Language, "SavedCities"),
                        Localization.Get(_settings.Language, "CityLimit"));
                    SearchResultsList.SelectedItem = null;
                    return;
                }
                _settings.SavedCities.Add(city);
                existing = city;
            }

            _settings.SelectedCity = existing;
            SaveSettings();
            LoadCitiesToCombo();
            SearchResultsBorder.Visibility = Visibility.Collapsed;
            SearchBox.Text = "";
            await RefreshWeatherAsync();
            SearchResultsList.SelectedItem = null;
        }

        private async void RefreshButton_Click(object sender, RoutedEventArgs e) => await RefreshWeatherAsync();

        private async void Settings_Click(object sender, RoutedEventArgs e)
        {
            var panel = new StackPanel { Spacing = 12, MinWidth = 330 };
            var language = CreateCombo(_settings.Language,
                ("fa", "فارسی"), ("ckb", "کوردی"), ("en", "English"), ("ar", "العربية"));
            var temperature = CreateCombo(_settings.TemperatureUnit,
                ("c", Localization.Get(_settings.Language, "Celsius")),
                ("f", Localization.Get(_settings.Language, "Fahrenheit")));
            var wind = CreateCombo(_settings.WindUnit,
                ("kmh", Localization.Get(_settings.Language, "Kmh")),
                ("ms", Localization.Get(_settings.Language, "Ms")),
                ("mph", Localization.Get(_settings.Language, "Mph")));
            var precipitation = CreateCombo(_settings.PrecipitationUnit,
                ("mm", Localization.Get(_settings.Language, "Millimeter")),
                ("inch", Localization.Get(_settings.Language, "Inch")));
            var pressure = CreateCombo(_settings.PressureUnit,
                ("hpa", Localization.Get(_settings.Language, "Hpa")),
                ("inhg", Localization.Get(_settings.Language, "Inhg")));
            var interval = CreateCombo(_settings.RefreshIntervalMinutes.ToString(CultureInfo.InvariantCulture),
                ("5", Localization.Get(_settings.Language, "Minute5")),
                ("10", Localization.Get(_settings.Language, "Minute10")),
                ("15", Localization.Get(_settings.Language, "Minute15")),
                ("30", Localization.Get(_settings.Language, "Minute30")));

            AddSetting(panel, Localization.Get(_settings.Language, "Language"), language);
            AddSetting(panel, Localization.Get(_settings.Language, "TemperatureUnit"), temperature);
            AddSetting(panel, Localization.Get(_settings.Language, "WindUnit"), wind);
            AddSetting(panel, Localization.Get(_settings.Language, "PrecipitationUnit"), precipitation);
            AddSetting(panel, Localization.Get(_settings.Language, "PressureUnit"), pressure);
            AddSetting(panel, Localization.Get(_settings.Language, "RefreshInterval"), interval);

            var dialog = new ContentDialog
            {
                Title = Localization.Get(_settings.Language, "Settings"),
                Content = panel,
                PrimaryButtonText = Localization.Get(_settings.Language, "Save"),
                CloseButtonText = Localization.Get(_settings.Language, "Close"),
                DefaultButton = ContentDialogButton.Primary,
                XamlRoot = PageRoot.XamlRoot
            };
            if (await dialog.ShowAsync() != ContentDialogResult.Primary)
                return;

            _settings.Language = ReadTag(language, "fa");
            _settings.TemperatureUnit = ReadTag(temperature, "c");
            _settings.WindUnit = ReadTag(wind, "kmh");
            _settings.PrecipitationUnit = ReadTag(precipitation, "mm");
            _settings.PressureUnit = ReadTag(pressure, "hpa");
            _settings.RefreshIntervalMinutes = int.TryParse(ReadTag(interval, "5"), out var minutes) ? minutes : 5;
            SaveSettings();
            ApplyLocalization();
            UpdateRefreshTimer();
            await RefreshWeatherAsync();
        }

        private async void ManageCities_Click(object sender, RoutedEventArgs e)
        {
            var cityList = new ListView
            {
                ItemsSource = _settings.SavedCities.ToList(),
                DisplayMemberPath = "DisplayName",
                SelectedItem = _settings.SelectedCity,
                MinWidth = 330,
                Height = 250
            };
            var dialog = new ContentDialog
            {
                Title = Localization.Get(_settings.Language, "SavedCities"),
                Content = cityList,
                PrimaryButtonText = Localization.Get(_settings.Language, "RemoveCity"),
                CloseButtonText = Localization.Get(_settings.Language, "Close"),
                DefaultButton = ContentDialogButton.None,
                XamlRoot = PageRoot.XamlRoot
            };
            if (await dialog.ShowAsync() != ContentDialogResult.Primary)
                return;

            if (cityList.SelectedItem is not CityPlace selected)
                return;
            if (_settings.SavedCities.Count <= 1)
            {
                await ShowMessageAsync(
                    Localization.Get(_settings.Language, "SavedCities"),
                    Localization.Get(_settings.Language, "CannotRemoveLastCity"));
                return;
            }

            _settings.SavedCities.RemoveAll(city => city.CacheKey == selected.CacheKey);
            if (_settings.SelectedCity.CacheKey == selected.CacheKey)
                _settings.SelectedCity = _settings.SavedCities[0];
            SaveSettings();
            LoadCitiesToCombo();
            await RefreshWeatherAsync();
        }

        private async void About_Click(object sender, RoutedEventArgs e)
        {
            var text = Localization.Get(_settings.Language, "AboutText") + "\n\n" +
                       Localization.Get(_settings.Language, "Version") + ": " +
                       UpdateService.GetCurrentVersion().ToString(3);
            await ShowMessageAsync(Localization.Get(_settings.Language, "About"), text);
        }

        private async void CheckUpdates_Click(object sender, RoutedEventArgs e)
        {
            InfoText.Text = Localization.Get(_settings.Language, "CheckingUpdates");
            try
            {
                var check = await _updateService.CheckLatestReleaseAsync(UpdateService.GetCurrentVersion());
                if (check.Status == UpdateCheckStatus.NoOfficialRelease ||
                    check.Status == UpdateCheckStatus.UpToDate)
                {
                    UpdateAvailableDot.Visibility = Visibility.Collapsed;
                    await ShowMessageAsync(
                        Localization.Get(_settings.Language, "UpdateDialogTitle"),
                        Localization.Get(_settings.Language,
                            check.Status == UpdateCheckStatus.UpToDate ? "NoUpdates" : "NoOfficialRelease"));
                    return;
                }

                var release = check.Release;
                UpdateAvailableDot.Visibility = Visibility.Visible;
                ToolTipService.SetToolTip(MenuButton, Localization.Get(_settings.Language, "UpdateAvailableHint"));
                var content = new StackPanel { Spacing = 8, MinWidth = 370 };
                content.Children.Add(new TextBlock
                {
                    Text = Localization.Get(_settings.Language, "LatestVersion") + ": " + release.Version,
                    FontWeight = FontWeights.SemiBold
                });
                content.Children.Add(new TextBlock
                {
                    Text = string.IsNullOrWhiteSpace(release.Notes)
                        ? Localization.Get(_settings.Language, "NoReleaseNotes")
                        : release.Notes,
                    TextWrapping = TextWrapping.Wrap,
                    MaxHeight = 210
                });
                var dialog = new ContentDialog
                {
                    Title = Localization.Get(_settings.Language, "UpdateAvailable"),
                    Content = content,
                    PrimaryButtonText = Localization.Get(_settings.Language, "DownloadUpdate"),
                    CloseButtonText = Localization.Get(_settings.Language, "Close"),
                    DefaultButton = ContentDialogButton.Primary,
                    XamlRoot = PageRoot.XamlRoot
                };
                if (await dialog.ShowAsync() != ContentDialogResult.Primary)
                    return;

                InfoText.Text = Localization.Get(_settings.Language, "DownloadingUpdate");
                var progress = new Progress<UpdateDownloadProgress>(value =>
                {
                    DispatcherQueue.TryEnqueue(() =>
                    {
                        var percent = value.TotalBytes <= 0 ? 0 :
                            value.BytesReceived * 100.0 / value.TotalBytes;
                        InfoText.Text = Localization.Get(_settings.Language, "DownloadingUpdate") +
                            " " + percent.ToString("0", CultureInfo.InvariantCulture) + "%";
                    });
                });
                var installerPath = await _updateService.DownloadInstallerAsync(release, progress, default);
                UpdateService.LaunchInstallerAndRestart(installerPath, Environment.ProcessPath);
                Close();
            }
            catch (Exception ex)
            {
                DiagnosticLogger.Warning("The in-app WinUI update flow failed.", ex);
                await ShowMessageAsync(
                    Localization.Get(_settings.Language, "UpdateDialogTitle"),
                    Localization.Get(_settings.Language, "UpdateCheckFailed") + "\n" + ex.Message);
            }
        }

        private async Task ShowMessageAsync(string title, string message)
        {
            var dialog = new ContentDialog
            {
                Title = title,
                Content = message,
                CloseButtonText = Localization.Get(_settings.Language, "Close"),
                XamlRoot = PageRoot.XamlRoot
            };
            await dialog.ShowAsync();
        }

        private void SaveSettings()
        {
            _settings.SelectedCity ??= CityPlace.Piranshahr();
            _store.Save(_settings);
        }

        private void ApplyLocalization()
        {
            var language = _settings.Language ?? "fa";
            Title = Localization.Get(language, "WindowTitle");
            PageRoot.FlowDirection = Localization.IsRightToLeft(language)
                ? FlowDirection.RightToLeft
                : FlowDirection.LeftToRight;
            BrandText.Text = Localization.Get(language, "Brand");
            SearchBox.PlaceholderText = Localization.Get(language, "SearchHint");
            SearchButton.Content = Localization.Get(language, "SearchButton");
            ToolTipService.SetToolTip(RefreshButton, Localization.Get(language, "Refresh"));
            SettingsMenuItem.Text = Localization.Get(language, "Settings");
            ManageCitiesMenuItem.Text = Localization.Get(language, "ManageCities");
            UpdateMenuItem.Text = Localization.Get(language, "CheckUpdates");
            AboutMenuItem.Text = Localization.Get(language, "About");
            CurrentWeatherTitle.Text = Localization.Get(language, "CurrentWeather");
            FeelsLikeText.Text = Localization.Get(language, "FeelsLike") + ": --";
            HumidityLabel.Text = Localization.Get(language, "Humidity");
            WindLabel.Text = Localization.Get(language, "Wind");
            PressureLabel.Text = Localization.Get(language, "Pressure");
            AirQualityLabel.Text = Localization.Get(language, "AirQuality");
            HourlyTitleText.Text = Localization.Get(language, "Hourly");
            HourlySubtitleText.Text = Localization.Get(language, "Next24Hours");
            DailyTitleText.Text = Localization.Get(language, "Weekly");
            SunriseLabel.Text = Localization.Get(language, "Sunrise");
            SunDetailsTitleText.Text = Localization.Get(language, "SunDetails");
            SunsetLabel.Text = Localization.Get(language, "Sunset");
            TemperatureTrendTitle.Text = Localization.Get(language, "TemperatureTrend");
            ChartSubtitleText.Text = Localization.Get(language, "ChartSubtitle");
            BuildFooterLinks(language);
            ApplyDirectionalTextAlignment();
            if (_snapshot != null)
                ApplyWeather(_snapshot);
        }

        private void UpdateRefreshTimer()
        {
            _refreshTimer.Stop();
            _refreshTimer.Interval = TimeSpan.FromMinutes(_settings.RefreshIntervalMinutes);
            _refreshTimer.Start();
        }

        private string FormatPrecipitation(double value)
        {
            // The API returns the unit requested in the forecast URL: mm or inch.
            var numberFormat = Math.Abs(value) >= 10 ? "0.#" : "0.##";
            var unit = _settings.PrecipitationUnit == "inch" ? "in" : "mm";
            return FormatNumber(Math.Max(0, value), numberFormat) + " " + unit;
        }

        private void BuildFooterLinks(string language)
        {
            FooterText.Inlines.Clear();

            var weatherSource = new Hyperlink { NavigateUri = new Uri("https://open-meteo.com/") };
            weatherSource.Inlines.Add(new Run { Text = "Open-Meteo" });
            FooterText.Inlines.Add(weatherSource);
            FooterText.Inlines.Add(new Run { Text = "  ·  " });

            var airSource = new Hyperlink { NavigateUri = new Uri("https://atmosphere.copernicus.eu/") };
            airSource.Inlines.Add(new Run { Text = "CAMS ENSEMBLE" });
            FooterText.Inlines.Add(airSource);
            FooterText.Inlines.Add(new Run
            {
                Text = "   |   " + Localization.Get(language, "Author")
            });
        }

        private void ApplyDirectionalTextAlignment()
        {
            var isRightToLeft = PageRoot.FlowDirection == FlowDirection.RightToLeft;
            var textAlignment = isRightToLeft ? TextAlignment.Right : TextAlignment.Left;
            var horizontalAlignment = isRightToLeft ? HorizontalAlignment.Right : HorizontalAlignment.Left;

            void Visit(DependencyObject parent)
            {
                var count = VisualTreeHelper.GetChildrenCount(parent);
                for (var index = 0; index < count; index++)
                {
                    var child = VisualTreeHelper.GetChild(parent, index);
                    if (child is TextBlock textBlock)
                    {
                        if (textBlock.HorizontalAlignment == HorizontalAlignment.Center ||
                            textBlock.TextAlignment == TextAlignment.Center)
                        {
                            textBlock.TextAlignment = TextAlignment.Center;
                        }
                        else
                        {
                            textBlock.TextAlignment = textAlignment;
                            if (textBlock.HorizontalAlignment == HorizontalAlignment.Left ||
                                textBlock.HorizontalAlignment == HorizontalAlignment.Right)
                                textBlock.HorizontalAlignment = horizontalAlignment;
                        }
                    }

                    // Keep button glyphs and ComboBox templates intact, but align editable text with the page.
                    if (child is TextBox textBox)
                    {
                        textBox.TextAlignment = textAlignment;
                        continue;
                    }
                    if (child is Button || child is ComboBox)
                        continue;

                    Visit(child);
                }
            }

            Visit(PageRoot);
        }

        private void ApplyResponsiveLayout()
        {
            var compact = PageRoot.ActualWidth > 0 && PageRoot.ActualWidth < 1040;
            if (compact == _compactLayout &&
                HeaderGrid.ColumnDefinitions.Count == (compact ? 3 : 5) &&
                DashboardGrid.ColumnDefinitions.Count == (compact ? 1 : 2))
                return;

            _compactLayout = compact;
            HeaderGrid.ColumnDefinitions.Clear();
            HeaderGrid.RowDefinitions.Clear();

            if (compact)
            {
                HeaderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2.2, GridUnitType.Star) });
                HeaderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) });
                HeaderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                HeaderGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                HeaderGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

                Grid.SetRow(BrandPanel, 0);
                Grid.SetColumn(BrandPanel, 0);
                Grid.SetRow(CityCombo, 0);
                Grid.SetColumn(CityCombo, 1);
                Grid.SetRow(RefreshButton, 0);
                Grid.SetColumn(RefreshButton, 2);
                Grid.SetRow(SearchPanel, 1);
                Grid.SetColumn(SearchPanel, 0);
                Grid.SetColumnSpan(SearchPanel, 2);
                Grid.SetRow(MenuButton, 1);
                Grid.SetColumn(MenuButton, 2);
            }
            else
            {
                HeaderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.25, GridUnitType.Star) });
                HeaderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.05, GridUnitType.Star) });
                HeaderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2.2, GridUnitType.Star) });
                HeaderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                HeaderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                HeaderGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

                Grid.SetRow(BrandPanel, 0);
                Grid.SetColumn(BrandPanel, 0);
                Grid.SetRow(CityCombo, 0);
                Grid.SetColumn(CityCombo, 1);
                Grid.SetRow(SearchPanel, 0);
                Grid.SetColumn(SearchPanel, 2);
                Grid.SetColumnSpan(SearchPanel, 1);
                Grid.SetRow(RefreshButton, 0);
                Grid.SetColumn(RefreshButton, 3);
                Grid.SetRow(MenuButton, 0);
                Grid.SetColumn(MenuButton, 4);
            }

            DashboardGrid.ColumnDefinitions.Clear();
            DashboardGrid.RowDefinitions.Clear();
            if (compact)
            {
                DashboardGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                DashboardGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                DashboardGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                Grid.SetColumn(MainDashboardPanel, 0);
                Grid.SetRow(MainDashboardPanel, 0);
                Grid.SetColumn(SideDashboardPanel, 0);
                Grid.SetRow(SideDashboardPanel, 1);
            }
            else
            {
                DashboardGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                DashboardGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                Grid.SetColumn(MainDashboardPanel, 0);
                Grid.SetRow(MainDashboardPanel, 0);
                Grid.SetColumn(SideDashboardPanel, 1);
                Grid.SetRow(SideDashboardPanel, 0);
            }
        }

        private async Task CheckForUpdatesSilentlyAsync()
        {
            if (_startupUpdateCheckStarted)
                return;
            _startupUpdateCheckStarted = true;

            try
            {
                var result = await _updateService.CheckLatestReleaseAsync(UpdateService.GetCurrentVersion());
                var available = result.Status == UpdateCheckStatus.UpdateAvailable;
                DispatcherQueue.TryEnqueue(() =>
                {
                    UpdateAvailableDot.Visibility = available ? Visibility.Visible : Visibility.Collapsed;
                    ToolTipService.SetToolTip(
                        MenuButton,
                        available
                            ? Localization.Get(_settings.Language, "UpdateAvailableHint")
                            : Localization.Get(_settings.Language, "CheckUpdates"));
                    if (available)
                    {
                        InfoText.Text = Localization.Get(_settings.Language, "UpdateAvailableHint") +
                            " (" + result.Release.Version + ")";
                    }
                });
            }
            catch (Exception ex)
            {
                DiagnosticLogger.Warning("Automatic startup update check failed.", ex);
            }
        }

        private static ComboBox CreateCombo(string selected, params (string Tag, string Label)[] options)
        {
            var combo = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
            foreach (var option in options)
            {
                var item = new ComboBoxItem { Tag = option.Tag, Content = option.Label };
                combo.Items.Add(item);
                if (option.Tag == selected)
                    combo.SelectedItem = item;
            }
            if (combo.SelectedItem == null && combo.Items.Count > 0)
                combo.SelectedIndex = 0;
            return combo;
        }

        private static string ReadTag(ComboBox combo, string fallback)
        {
            return (combo.SelectedItem as ComboBoxItem)?.Tag as string ?? fallback;
        }

        private static void AddSetting(StackPanel panel, string label, Control control)
        {
            panel.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.FromArgb(255, 112, 128, 145))
            });
            panel.Children.Add(control);
        }

        private Brush GetBrush(string key)
        {
            var dark = PageRoot.ActualTheme == ElementTheme.Dark;
            Color color;
            switch (key)
            {
                case "SurfaceBrush": color = dark ? Color.FromArgb(255, 24, 36, 49) : Color.FromArgb(255, 255, 255, 255); break;
                case "SurfaceAltBrush": color = dark ? Color.FromArgb(255, 29, 43, 57) : Color.FromArgb(255, 247, 249, 252); break;
                case "TextPrimaryBrush": color = dark ? Color.FromArgb(255, 236, 243, 248) : Color.FromArgb(255, 23, 37, 54); break;
                case "TextMutedBrush": color = dark ? Color.FromArgb(255, 168, 184, 199) : Color.FromArgb(255, 110, 127, 145); break;
                case "BorderBrushSoft": color = dark ? Color.FromArgb(255, 42, 58, 73) : Color.FromArgb(255, 227, 234, 241); break;
                case "AccentBrush": color = dark ? Color.FromArgb(255, 69, 203, 184) : Color.FromArgb(255, 14, 159, 145); break;
                default: color = dark ? Color.FromArgb(255, 42, 58, 73) : Color.FromArgb(255, 230, 237, 243); break;
            }
            return new SolidColorBrush(color);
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

        private static string FormatNumber(double value, string format) =>
            value.ToString(format, CultureInfo.InvariantCulture);

        private static string FormatHour(string value)
        {
            return DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
                ? time.ToString("HH:mm", CultureInfo.InvariantCulture)
                : "--:--";
        }

        private static string FormatDate(string value, string language)
        {
            if (!DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                return value;
            return Localization.DayName(date, language) + " · " +
                   date.ToString("dd MMMM yyyy", Localization.Culture(language));
        }
    }
}
