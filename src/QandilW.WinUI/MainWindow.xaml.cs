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
        private UpdateReleaseInfo _availableUpdate;
        private bool _updateCheckFailed;
        private bool _updateOperationInProgress;
        private bool _updateInstallFailed;
        private Task<UpdateCheckResult> _startupUpdateCheckTask;
        private DispatcherQueueTimer _sunTimer;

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
            CityCombo.DropDownOpened += (sender, args) =>
                DispatcherQueue.TryEnqueue(() => ApplyDirectionalTextAlignment());

            _refreshTimer = DispatcherQueue.GetForCurrentThread().CreateTimer();
            _refreshTimer.IsRepeating = true;
            _refreshTimer.Tick += async (sender, args) => await RefreshWeatherAsync();
            UpdateRefreshTimer();

            _sunTimer = DispatcherQueue.GetForCurrentThread().CreateTimer();
            _sunTimer.Interval = TimeSpan.FromMinutes(1);
            _sunTimer.IsRepeating = true;
            _sunTimer.Tick += (sender, args) => DrawSolarPath();
            _sunTimer.Start();

            PageRoot.ActualThemeChanged += (sender, args) =>
            {
                DrawTemperatureChart();
                DrawRainProbabilityChart();
                DrawAirQualityIndicator();
            };
            PageRoot.SizeChanged += (sender, args) => ApplyResponsiveLayout();
            PageRoot.Loaded += async (sender, args) =>
            {
                ApplyResponsiveLayout();
                ApplyDirectionalTextAlignment();

                var commandLine = Environment.GetCommandLineArgs();
                if (commandLine.Any(value => string.Equals(value, "--rtl-layout-smoke-test", StringComparison.OrdinalIgnoreCase)))
                {
                    try
                    {
                        RunRtlLayoutSmokeTest();
                        Environment.Exit(0);
                    }
                    catch (Exception ex)
                    {
                        File.WriteAllText(
                            IOPath.Combine(IOPath.GetTempPath(), "Qandil-rtl-layout-smoke-test-error.txt"),
                            ex.ToString());
                        Environment.Exit(1);
                    }
                    return;
                }
                if (commandLine.Any(value => string.Equals(value, "--update-banner-smoke-test", StringComparison.OrdinalIgnoreCase)))
                {
                    ShowUpdateAvailableBanner(new UpdateReleaseInfo { Version = new Version(99, 0, 0) });
                    return;
                }
                if (commandLine.Any(value => string.Equals(value, "--update-banner-error-smoke-test", StringComparison.OrdinalIgnoreCase)))
                {
                    ShowUpdateCheckErrorBanner();
                    return;
                }
                if (commandLine.Any(value => string.Equals(value, "--update-install-failed", StringComparison.OrdinalIgnoreCase)))
                {
                    ShowUpdateInstallErrorBanner();
                    return;
                }
                if (commandLine.Any(value => string.Equals(value, "--update-install-error-smoke-test", StringComparison.OrdinalIgnoreCase)))
                {
                    ShowUpdateInstallErrorBanner();
                    return;
                }

                _ = CheckForUpdatesSilentlyAsync();
                await RefreshWeatherAsync();
            };
            Closed += (sender, args) =>
            {
                try { _refreshCancellation?.Cancel(); }
                catch (ObjectDisposedException) { }
                _sunTimer?.Stop();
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
            DrawAirQualityIndicator();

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
            DrawSolarPath();

            InfoText.Text = Localization.Get(language, snapshot.IsCached ? "Cached" : "Ready");
            LastUpdatedText.Text = Localization.Get(language, "UpdatedAt") + " " +
                                   snapshot.FetchedAt.ToString("HH:mm", CultureInfo.InvariantCulture);
            ApplyDirectionalTextAlignment();
            DrawTemperatureChart();
            DrawRainProbabilityChart();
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
        private void RainTrendCanvas_SizeChanged(object sender, SizeChangedEventArgs e) => DrawRainProbabilityChart();
        private void AirQualityBarCanvas_SizeChanged(object sender, SizeChangedEventArgs e) => DrawAirQualityIndicator();
        private void SunPathCanvas_SizeChanged(object sender, SizeChangedEventArgs e) => DrawSolarPath();

        private static void AddSmoothSegments(PathFigure figure, IList<Point> points)
        {
            for (var index = 0; index < points.Count - 1; index++)
            {
                var start = points[index];
                var end = points[index + 1];
                var offset = (end.X - start.X) * 0.42;
                figure.Segments.Add(new BezierSegment
                {
                    Point1 = new Point(start.X + offset, start.Y),
                    Point2 = new Point(end.X - offset, end.Y),
                    Point3 = end
                });
            }
        }

        private void DrawTemperatureChart()
        {
            if (TemperatureChartCanvas == null)
                return;

            TemperatureChartCanvas.FlowDirection = FlowDirection.LeftToRight;
            TemperatureChartCanvas.Children.Clear();
            var hours = _settings?.ChartRangeHours == 12 ? 12 : 24;
            var values = _snapshot == null
                ? new List<HourForecast>()
                : _snapshot.Hourly.Take(hours).Where(item =>
                    !double.IsNaN(item.Temperature) && !double.IsInfinity(item.Temperature)).ToList();

            var width = TemperatureChartCanvas.ActualWidth;
            var height = TemperatureChartCanvas.ActualHeight;
            if (values.Count < 2 || width < 220 || height < 110)
            {
                ChartRangeText.Text = "—";
                return;
            }

            var minValue = values.Min(item => item.Temperature);
            var maxValue = values.Max(item => item.Temperature);
            var floor = Math.Floor(minValue - 1);
            var ceiling = Math.Ceiling(maxValue + 1);
            if (ceiling - floor < 4)
            {
                floor -= 2;
                ceiling += 2;
            }

            const double left = 48;
            const double rightInset = 18;
            const double top = 16;
            const double bottomInset = 34;
            var right = width - rightInset;
            var bottom = height - bottomInset;
            var plotWidth = right - left;
            var plotHeight = bottom - top;
            var temperatureRange = ceiling - floor;
            var rtl = PageRoot.FlowDirection == FlowDirection.RightToLeft;
            var grid = GetBrush("ChartGridBrush");
            var muted = GetBrush("TextMutedBrush");
            var accent = GetBrush("AccentBrush");

            var fill = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, 1)
            };
            fill.GradientStops.Add(new GradientStop { Color = Color.FromArgb(100, 40, 190, 170), Offset = 0 });
            fill.GradientStops.Add(new GradientStop { Color = Color.FromArgb(12, 40, 190, 170), Offset = 1 });

            for (var tick = 0; tick <= 4; tick++)
            {
                var value = floor + temperatureRange * tick / 4.0;
                var y = bottom - plotHeight * tick / 4.0;
                TemperatureChartCanvas.Children.Add(new Line
                {
                    X1 = left, X2 = right, Y1 = y, Y2 = y,
                    Stroke = grid, StrokeThickness = 1, Opacity = tick == 0 ? 0.9 : 0.65
                });
                var label = new TextBlock
                {
                    Text = FormatNumber(value, "0") + "°",
                    FontSize = 10,
                    Foreground = muted,
                    Width = 42,
                    TextAlignment = TextAlignment.Right,
                    FlowDirection = FlowDirection.LeftToRight
                };
                Canvas.SetLeft(label, 0);
                Canvas.SetTop(label, Math.Max(0, y - 8));
                TemperatureChartCanvas.Children.Add(label);
            }

            var points = new PointCollection();
            for (var index = 0; index < values.Count; index++)
            {
                var progress = index / (values.Count - 1.0);
                var x = rtl ? right - plotWidth * progress : left + plotWidth * progress;
                var y = bottom - ((values[index].Temperature - floor) / temperatureRange) * plotHeight;
                points.Add(new Point(x, y));
            }

            var areaFigure = new PathFigure
            {
                StartPoint = new Point(points[0].X, bottom),
                IsClosed = true,
                IsFilled = true
            };
            areaFigure.Segments.Add(new LineSegment { Point = points[0] });
            AddSmoothSegments(areaFigure, points.ToList());
            areaFigure.Segments.Add(new LineSegment
            {
                Point = new Point(points[points.Count - 1].X, bottom)
            });
            var areaGeometry = new PathGeometry();
            areaGeometry.Figures.Add(areaFigure);
            TemperatureChartCanvas.Children.Add(new Microsoft.UI.Xaml.Shapes.Path
            {
                Data = areaGeometry,
                Fill = fill,
                StrokeThickness = 0,
                IsHitTestVisible = false
            });

            var lineFigure = new PathFigure { StartPoint = points[0], IsFilled = false };
            AddSmoothSegments(lineFigure, points.ToList());
            var lineGeometry = new PathGeometry();
            lineGeometry.Figures.Add(lineFigure);
            TemperatureChartCanvas.Children.Add(new Microsoft.UI.Xaml.Shapes.Path
            {
                Data = lineGeometry,
                Stroke = accent,
                StrokeThickness = 3.2,
                StrokeLineJoin = PenLineJoin.Round,
                IsHitTestVisible = false
            });

            var currentLocal = DateTime.UtcNow.AddSeconds(_snapshot?.UtcOffsetSeconds ?? 0);
            var currentIndex = -1;
            var nearestMinutes = double.MaxValue;
            for (var index = 0; index < values.Count; index++)
            {
                if (!DateTime.TryParse(values[index].Time, CultureInfo.InvariantCulture,
                        DateTimeStyles.None, out var hourTime))
                    continue;
                var delta = Math.Abs((hourTime - currentLocal).TotalMinutes);
                if (delta < nearestMinutes)
                {
                    nearestMinutes = delta;
                    currentIndex = index;
                }
            }

            if (currentIndex >= 0 && nearestMinutes <= 90)
            {
                var point = points[currentIndex];
                TemperatureChartCanvas.Children.Add(new Line
                {
                    X1 = point.X, X2 = point.X, Y1 = top, Y2 = bottom,
                    Stroke = accent, StrokeThickness = 1.2, Opacity = 0.55
                });
                var halo = new Ellipse
                {
                    Width = 20,
                    Height = 20,
                    Fill = new SolidColorBrush(Color.FromArgb(42, 50, 190, 170)),
                    IsHitTestVisible = false
                };
                Canvas.SetLeft(halo, point.X - 10);
                Canvas.SetTop(halo, point.Y - 10);
                TemperatureChartCanvas.Children.Add(halo);
            }

            var lowIndex = values.FindIndex(item => Math.Abs(item.Temperature - minValue) < 0.0001);
            var highIndex = values.FindIndex(item => Math.Abs(item.Temperature - maxValue) < 0.0001);
            var markerIndexes = new SortedSet<int> { 0, values.Count - 1, lowIndex, highIndex };
            var markerStep = Math.Max(1, values.Count / 8);
            for (var index = 0; index < values.Count; index += markerStep)
                markerIndexes.Add(index);
            if (currentIndex >= 0)
                markerIndexes.Add(currentIndex);

            foreach (var index in markerIndexes)
            {
                if (index < 0 || index >= points.Count)
                    continue;
                var point = points[index];
                var emphasized = index == lowIndex || index == highIndex;
                var markerSize = emphasized ? 10.0 : 7.0;
                var marker = new Ellipse
                {
                    Width = markerSize,
                    Height = markerSize,
                    Fill = accent,
                    Stroke = GetBrush("SurfaceBrush"),
                    StrokeThickness = 2,
                    IsHitTestVisible = true
                };
                ToolTipService.SetToolTip(marker,
                    FormatHour(values[index].Time) + " · " +
                    FormatNumber(values[index].Temperature, "0.#") +
                    (_settings.TemperatureUnit == "f" ? " °F" : " °C"));
                Canvas.SetLeft(marker, point.X - markerSize / 2);
                Canvas.SetTop(marker, point.Y - markerSize / 2);
                TemperatureChartCanvas.Children.Add(marker);
            }

            var labelIndexes = new SortedSet<int> { 0, values.Count - 1 };
            var labelStep = Math.Max(1, values.Count / 6);
            for (var index = labelStep; index < values.Count - 1; index += labelStep)
                labelIndexes.Add(index);
            foreach (var index in labelIndexes)
            {
                var point = points[index];
                var label = new TextBlock
                {
                    Text = FormatHour(values[index].Time),
                    FontSize = 10,
                    Foreground = muted,
                    Width = 42,
                    TextAlignment = TextAlignment.Center,
                    FlowDirection = FlowDirection.LeftToRight
                };
                Canvas.SetLeft(label, Math.Max(left, Math.Min(right - 42, point.X - 21)));
                Canvas.SetTop(label, bottom + 8);
                TemperatureChartCanvas.Children.Add(label);
            }

            ChartRangeText.Text = FormatNumber(minValue, "0.#") + "° – " +
                                  FormatNumber(maxValue, "0.#") + "°";
            ChartSummaryText.Text = Localization.Get(_settings.Language, "ChartPeakSummary") +
                " · " + (hours == 12
                    ? Localization.Get(_settings.Language, "Hours12")
                    : Localization.Get(_settings.Language, "Hours24"));
        }

        private void DrawRainProbabilityChart()
        {
            if (RainTrendCanvas == null)
                return;

            RainTrendCanvas.FlowDirection = FlowDirection.LeftToRight;
            RainTrendCanvas.Children.Clear();
            RainTrendCard.Visibility = _settings.ShowPrecipitationChart
                ? Visibility.Visible
                : Visibility.Collapsed;

            var hours = _settings.ChartRangeHours == 12 ? 12 : 24;
            var values = _snapshot == null ? new List<HourForecast>() : _snapshot.Hourly.Take(hours).ToList();
            var width = RainTrendCanvas.ActualWidth;
            var height = RainTrendCanvas.ActualHeight;
            if (values.Count < 2 || width < 180 || height < 80)
            {
                RainTrendSummaryText.Text = "—";
                return;
            }

            const double left = 26;
            const double rightInset = 10;
            const double top = 8;
            const double bottomInset = 27;
            var right = width - rightInset;
            var bottom = height - bottomInset;
            var plotHeight = bottom - top;
            var step = (right - left) / values.Count;
            var rtl = PageRoot.FlowDirection == FlowDirection.RightToLeft;

            foreach (var level in new[] { 25, 50, 75, 100 })
            {
                var y = bottom - plotHeight * level / 100.0;
                RainTrendCanvas.Children.Add(new Line
                {
                    X1 = left, X2 = right, Y1 = y, Y2 = y,
                    Stroke = GetBrush("ChartGridBrush"),
                    StrokeThickness = 1,
                    Opacity = 0.7
                });
            }

            for (var index = 0; index < values.Count; index++)
            {
                var probability = Math.Max(0, Math.Min(100, values[index].RainProbability));
                var barHeight = Math.Max(3, plotHeight * probability / 100.0);
                var x = rtl
                    ? right - step * (index + 0.5)
                    : left + step * (index + 0.5);
                var barWidth = Math.Max(5, Math.Min(16, step * 0.58));
                var color = probability < 25
                    ? Color.FromArgb(255, 69, 203, 184)
                    : probability < 60
                        ? Color.FromArgb(255, 225, 177, 75)
                        : Color.FromArgb(255, 232, 112, 82);
                var bar = new Border
                {
                    Width = barWidth,
                    Height = barHeight,
                    CornerRadius = new CornerRadius(5, 5, 1, 1),
                    Background = new SolidColorBrush(color),
                    IsHitTestVisible = true
                };
                ToolTipService.SetToolTip(bar,
                    FormatHour(values[index].Time) + " · " +
                    probability.ToString(CultureInfo.InvariantCulture) + "% · " +
                    FormatPrecipitation(values[index].PrecipitationMm));
                Canvas.SetLeft(bar, x - barWidth / 2);
                Canvas.SetTop(bar, bottom - barHeight);
                RainTrendCanvas.Children.Add(bar);
            }

            var labelIndexes = new SortedSet<int> { 0, values.Count / 2, values.Count - 1 };
            foreach (var index in labelIndexes)
            {
                var x = rtl
                    ? right - step * (index + 0.5)
                    : left + step * (index + 0.5);
                var label = new TextBlock
                {
                    Text = FormatHour(values[index].Time),
                    FontSize = 10,
                    Foreground = GetBrush("TextMutedBrush"),
                    Width = 42,
                    TextAlignment = TextAlignment.Center,
                    FlowDirection = FlowDirection.LeftToRight
                };
                Canvas.SetLeft(label, Math.Max(left, Math.Min(right - 42, x - 21)));
                Canvas.SetTop(label, bottom + 7);
                RainTrendCanvas.Children.Add(label);
            }

            RainTrendSummaryText.Text = values.Max(item => item.RainProbability)
                .ToString(CultureInfo.InvariantCulture) + "%";
        }

        private void DrawAirQualityIndicator()
        {
            if (AirQualityBarCanvas == null || AirQualityValue == null)
                return;

            AirQualityBarCanvas.Children.Clear();
            if (_snapshot == null || !_snapshot.AirQuality.HasValue)
            {
                AirQualityStatusText.Text = "—";
                return;
            }

            var value = Math.Max(0, _snapshot.AirQuality.Value);
            var band = EuropeanAirQualityScale.GetBand(value);
            var colors = new[]
            {
                Color.FromArgb(255, 48, 190, 160),
                Color.FromArgb(255, 128, 196, 96),
                Color.FromArgb(255, 226, 202, 74),
                Color.FromArgb(255, 236, 151, 66),
                Color.FromArgb(255, 222, 91, 83),
                Color.FromArgb(255, 150, 88, 174)
            };
            var keys = new[]
            {
                "AirQualityGood", "AirQualityFair", "AirQualityModerate",
                "AirQualityPoor", "AirQualityVeryPoor", "AirQualityExtremelyPoor"
            };
            var bandIndex = (int)band;
            AirQualityStatusText.Text = Localization.Get(_settings.Language, keys[bandIndex]);
            AirQualityValue.Foreground = new SolidColorBrush(colors[bandIndex]);

            var width = AirQualityBarCanvas.ActualWidth;
            if (width < 30)
                return;
            const double gap = 2;
            var segmentWidth = (width - gap * 5) / 6;
            for (var index = 0; index < 6; index++)
            {
                var segment = new Border
                {
                    Width = segmentWidth,
                    Height = 10,
                    CornerRadius = new CornerRadius(4),
                    Background = new SolidColorBrush(colors[index]),
                    IsHitTestVisible = false
                };
                Canvas.SetLeft(segment, index * (segmentWidth + gap));
                Canvas.SetTop(segment, 3);
                AirQualityBarCanvas.Children.Add(segment);
            }

            var progress = EuropeanAirQualityScale.GetProgress(value);
            var marker = new Ellipse
            {
                Width = 16,
                Height = 16,
                Fill = GetBrush("SurfaceBrush"),
                Stroke = new SolidColorBrush(colors[bandIndex]),
                StrokeThickness = 3,
                IsHitTestVisible = true
            };
            Canvas.SetLeft(marker, Math.Max(0, Math.Min(width - 16, progress * width - 8)));
            Canvas.SetTop(marker, 0);
            ToolTipService.SetToolTip(marker, value.ToString(CultureInfo.InvariantCulture) +
                " · " + Localization.Get(_settings.Language, keys[bandIndex]));
            AirQualityBarCanvas.Children.Add(marker);
        }

        private void DrawSolarPath()
        {
            if (SunPathCanvas == null)
                return;

            SunPathCanvas.FlowDirection = FlowDirection.LeftToRight;
            SunPathCanvas.Children.Clear();
            var today = _snapshot?.Daily?.FirstOrDefault();
            if (today == null ||
                !DateTime.TryParse(today.Sunrise, CultureInfo.InvariantCulture, DateTimeStyles.None, out var sunrise) ||
                !DateTime.TryParse(today.Sunset, CultureInfo.InvariantCulture, DateTimeStyles.None, out var sunset) ||
                sunset <= sunrise)
            {
                SunPositionText.Text = "—";
                return;
            }

            var width = SunPathCanvas.ActualWidth;
            var height = SunPathCanvas.ActualHeight;
            if (width < 160 || height < 55)
                return;

            var now = DateTime.UtcNow.AddSeconds(_snapshot.UtcOffsetSeconds);
            var t = Math.Max(0, Math.Min(1, (now - sunrise).TotalSeconds /
                (sunset - sunrise).TotalSeconds));
            var x0 = 18.0;
            var x3 = width - 18.0;
            var y0 = height - 18.0;
            var p0 = new Point(x0, y0);
            var p1 = new Point(x0 + (x3 - x0) * 0.22, 7);
            var p2 = new Point(x0 + (x3 - x0) * 0.78, 7);
            var p3 = new Point(x3, y0);

            Point Lerp(Point a, Point b, double amount) =>
                new Point(a.X + (b.X - a.X) * amount, a.Y + (b.Y - a.Y) * amount);
            var q0 = Lerp(p0, p1, t);
            var q1 = Lerp(p1, p2, t);
            var q2 = Lerp(p2, p3, t);
            var r0 = Lerp(q0, q1, t);
            var r1 = Lerp(q1, q2, t);
            var current = Lerp(r0, r1, t);

            var track = new PathFigure { StartPoint = p0, IsFilled = false };
            track.Segments.Add(new BezierSegment { Point1 = p1, Point2 = p2, Point3 = p3 });
            var trackGeometry = new PathGeometry();
            trackGeometry.Figures.Add(track);
            SunPathCanvas.Children.Add(new Microsoft.UI.Xaml.Shapes.Path
            {
                Data = trackGeometry,
                Stroke = GetBrush("ChartGridBrush"),
                StrokeThickness = 5,
                StrokeLineJoin = PenLineJoin.Round,
                IsHitTestVisible = false
            });

            if (now > sunrise)
            {
                var progress = new PathFigure { StartPoint = p0, IsFilled = false };
                progress.Segments.Add(new BezierSegment { Point1 = q0, Point2 = r0, Point3 = current });
                var progressGeometry = new PathGeometry();
                progressGeometry.Figures.Add(progress);
                SunPathCanvas.Children.Add(new Microsoft.UI.Xaml.Shapes.Path
                {
                    Data = progressGeometry,
                    Stroke = new SolidColorBrush(Color.FromArgb(255, 244, 177, 76)),
                    StrokeThickness = 5,
                    StrokeLineJoin = PenLineJoin.Round,
                    IsHitTestVisible = false
                });
            }

            var markerPoint = now < sunrise ? p0 : now > sunset ? p3 : current;
            var glow = new Ellipse
            {
                Width = 28,
                Height = 28,
                Fill = new SolidColorBrush(Color.FromArgb(42, 255, 184, 70)),
                IsHitTestVisible = false
            };
            Canvas.SetLeft(glow, markerPoint.X - 14);
            Canvas.SetTop(glow, markerPoint.Y - 14);
            SunPathCanvas.Children.Add(glow);

            var sun = new Ellipse
            {
                Width = 14,
                Height = 14,
                Fill = new SolidColorBrush(Color.FromArgb(255, 255, 190, 86)),
                Stroke = GetBrush("SurfaceBrush"),
                StrokeThickness = 2,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(sun, markerPoint.X - 7);
            Canvas.SetTop(sun, markerPoint.Y - 7);
            SunPathCanvas.Children.Add(sun);

            if (now < sunrise)
                SunPositionText.Text = Localization.Get(_settings.Language, "SunPositionBeforeRise") +
                    " · " + now.ToString("HH:mm", CultureInfo.InvariantCulture);
            else if (now > sunset)
                SunPositionText.Text = Localization.Get(_settings.Language, "SunPositionAfterSet") +
                    " · " + now.ToString("HH:mm", CultureInfo.InvariantCulture);
            else
                SunPositionText.Text = Localization.Get(_settings.Language, "SunPositionDay") +
                    " · " + now.ToString("HH:mm", CultureInfo.InvariantCulture);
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
                DispatcherQueue.TryEnqueue(() => ApplyDirectionalTextAlignment());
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
            var languageCode = _settings.Language ?? "fa";
            var panel = new StackPanel
            {
                Spacing = 10,
                MinWidth = 430,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                FlowDirection = PageRoot.FlowDirection
            };

            var theme = CreateCombo(_settings.ThemeMode,
                ("system", Localization.Get(languageCode, "ThemeSystem")),
                ("light", Localization.Get(languageCode, "ThemeLight")),
                ("dark", Localization.Get(languageCode, "ThemeDark")));
            var density = CreateCombo(_settings.DashboardDensity,
                ("comfortable", Localization.Get(languageCode, "DensityComfortable")),
                ("compact", Localization.Get(languageCode, "DensityCompact")));
            var language = CreateCombo(_settings.Language,
                ("fa", "فارسی"), ("ckb", "کوردی"), ("en", "English"), ("ar", "العربية"));
            var temperature = CreateCombo(_settings.TemperatureUnit,
                ("c", Localization.Get(languageCode, "Celsius")),
                ("f", Localization.Get(languageCode, "Fahrenheit")));
            var wind = CreateCombo(_settings.WindUnit,
                ("kmh", Localization.Get(languageCode, "Kmh")),
                ("ms", Localization.Get(languageCode, "Ms")),
                ("mph", Localization.Get(languageCode, "Mph")));
            var precipitation = CreateCombo(_settings.PrecipitationUnit,
                ("mm", Localization.Get(languageCode, "Millimeter")),
                ("inch", Localization.Get(languageCode, "Inch")));
            var pressure = CreateCombo(_settings.PressureUnit,
                ("hpa", Localization.Get(languageCode, "Hpa")),
                ("inhg", Localization.Get(languageCode, "Inhg")));
            var chartRange = CreateCombo(_settings.ChartRangeHours.ToString(CultureInfo.InvariantCulture),
                ("12", Localization.Get(languageCode, "Hours12")),
                ("24", Localization.Get(languageCode, "Hours24")));
            var interval = CreateCombo(_settings.RefreshIntervalMinutes.ToString(CultureInfo.InvariantCulture),
                ("5", Localization.Get(languageCode, "Minute5")),
                ("10", Localization.Get(languageCode, "Minute10")),
                ("15", Localization.Get(languageCode, "Minute15")),
                ("30", Localization.Get(languageCode, "Minute30")),
                ("60", Localization.Get(languageCode, "Minute60")));
            var showRain = new CheckBox
            {
                Content = Localization.Get(languageCode, "ShowPrecipitationChart"),
                IsChecked = _settings.ShowPrecipitationChart,
                FlowDirection = PageRoot.FlowDirection,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left
            };

            AddSettingsSection(panel, Localization.Get(languageCode, "AppearanceSection"));
            AddSetting(panel, Localization.Get(languageCode, "ThemeMode"), theme);
            AddSetting(panel, Localization.Get(languageCode, "DashboardDensity"), density);
            AddSetting(panel, Localization.Get(languageCode, "Language"), language);

            AddSettingsSection(panel, Localization.Get(languageCode, "WeatherUnitsSection"));
            AddSetting(panel, Localization.Get(languageCode, "TemperatureUnit"), temperature);
            AddSetting(panel, Localization.Get(languageCode, "WindUnit"), wind);
            AddSetting(panel, Localization.Get(languageCode, "PrecipitationUnit"), precipitation);
            AddSetting(panel, Localization.Get(languageCode, "PressureUnit"), pressure);

            AddSettingsSection(panel, Localization.Get(languageCode, "ForecastSection"));
            AddSetting(panel, Localization.Get(languageCode, "ChartRange"), chartRange);
            panel.Children.Add(showRain);

            AddSettingsSection(panel, Localization.Get(languageCode, "DataSection"));
            AddSetting(panel, Localization.Get(languageCode, "RefreshInterval"), interval);

            var scroll = new ScrollViewer
            {
                Content = panel,
                MaxHeight = 520,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                FlowDirection = PageRoot.FlowDirection
            };
            var dialog = new ContentDialog
            {
                Title = Localization.Get(languageCode, "Settings"),
                Content = scroll,
                PrimaryButtonText = Localization.Get(languageCode, "Save"),
                CloseButtonText = Localization.Get(languageCode, "Close"),
                DefaultButton = ContentDialogButton.Primary,
                XamlRoot = PageRoot.XamlRoot,
                FlowDirection = PageRoot.FlowDirection
            };
            dialog.Opened += (sender, args) =>
                DispatcherQueue.TryEnqueue(() => ApplyDirectionalTextAlignment(dialog));
            if (await dialog.ShowAsync() != ContentDialogResult.Primary)
                return;

            _settings.ThemeMode = ReadTag(theme, "system");
            _settings.DashboardDensity = ReadTag(density, "comfortable");
            _settings.Language = ReadTag(language, "fa");
            _settings.TemperatureUnit = ReadTag(temperature, "c");
            _settings.WindUnit = ReadTag(wind, "kmh");
            _settings.PrecipitationUnit = ReadTag(precipitation, "mm");
            _settings.PressureUnit = ReadTag(pressure, "hpa");
            _settings.ChartRangeHours = int.TryParse(ReadTag(chartRange, "24"), out var hours) ? hours : 24;
            _settings.ShowPrecipitationChart = showRain.IsChecked == true;
            _settings.RefreshIntervalMinutes = int.TryParse(ReadTag(interval, "5"), out var minutes) ? minutes : 5;
            SaveSettings();
            ApplyLocalization();
            ApplyAppearanceSettings();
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
                Height = 250,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                FlowDirection = PageRoot.FlowDirection
            };
            var dialog = new ContentDialog
            {
                Title = Localization.Get(_settings.Language, "SavedCities"),
                Content = cityList,
                PrimaryButtonText = Localization.Get(_settings.Language, "RemoveCity"),
                CloseButtonText = Localization.Get(_settings.Language, "Close"),
                DefaultButton = ContentDialogButton.None,
                XamlRoot = PageRoot.XamlRoot,
                FlowDirection = PageRoot.FlowDirection
            };
            dialog.Opened += (sender, args) =>
                DispatcherQueue.TryEnqueue(() => ApplyDirectionalTextAlignment(dialog));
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
            await RunUpdateFlowAsync(null);
        }

        private async void UpdateBannerAction_Click(object sender, RoutedEventArgs e)
        {
            // Reuse the already validated startup release; do not make a duplicate GitHub request.
            await RunUpdateFlowAsync(_availableUpdate);
        }

        private async Task RunUpdateFlowAsync(UpdateReleaseInfo knownRelease)
        {
            if (_updateOperationInProgress)
                return;

            _updateOperationInProgress = true;
            UpdateMenuItem.IsEnabled = false;
            UpdateBannerActionButton.IsEnabled = false;

            var release = knownRelease;
            var stage = "check";
            try
            {
                if (release == null)
                {
                    InfoText.Text = Localization.Get(_settings.Language, "CheckingUpdates");
                    UpdateBannerBorder.Visibility = Visibility.Visible;
                    UpdateBannerBorder.BorderBrush = GetBrush("AccentBrush");
                    UpdateBannerTitleText.Text = Localization.Get(_settings.Language, "CheckingUpdates");
                    UpdateBannerMessageText.Text = "";
                    UpdateAvailableDot.Visibility = Visibility.Collapsed;

                    var pendingStartupCheck = _startupUpdateCheckTask;
                    var check = pendingStartupCheck != null && !pendingStartupCheck.IsCompleted
                        ? await pendingStartupCheck
                        : await _updateService.CheckLatestReleaseAsync(UpdateService.GetCurrentVersion());

                    if (check.Status == UpdateCheckStatus.NoOfficialRelease ||
                        check.Status == UpdateCheckStatus.UpToDate)
                    {
                        HideUpdateBanner();
                        await ShowMessageAsync(
                            Localization.Get(_settings.Language, "UpdateDialogTitle"),
                            Localization.Get(_settings.Language,
                                check.Status == UpdateCheckStatus.UpToDate ? "NoUpdates" : "NoOfficialRelease"));
                        return;
                    }

                    release = check.Release;
                }

                if (release == null)
                    throw new InvalidDataException("The update service returned an empty release.");

                ShowUpdateAvailableBanner(release);

                var content = new StackPanel
                {
                    Spacing = 8,
                    MinWidth = 370,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    FlowDirection = PageRoot.FlowDirection
                };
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
                    XamlRoot = PageRoot.XamlRoot,
                    FlowDirection = PageRoot.FlowDirection
                };
                dialog.Opened += (dialogSender, args) =>
                    DispatcherQueue.TryEnqueue(() => ApplyDirectionalTextAlignment(dialog));
                if (await dialog.ShowAsync() != ContentDialogResult.Primary)
                    return;

                stage = "download";
                InfoText.Text = Localization.Get(_settings.Language, "DownloadingUpdate");
                UpdateBannerMessageText.Text = Localization.Get(_settings.Language, "DownloadingUpdate");
                UpdateBannerActionButton.IsEnabled = false;
                var progress = new Progress<UpdateDownloadProgress>(value =>
                {
                    DispatcherQueue.TryEnqueue(() =>
                    {
                        var percent = value.TotalBytes <= 0 ? 0 :
                            value.BytesReceived * 100.0 / value.TotalBytes;
                        var progressText = Localization.Get(_settings.Language, "DownloadingUpdate") +
                            " " + percent.ToString("0", CultureInfo.InvariantCulture) + "%";
                        InfoText.Text = progressText;
                        UpdateBannerMessageText.Text = progressText;
                    });
                });

                var installerPath = await _updateService.DownloadInstallerAsync(release, progress, default);
                stage = "launch";
                UpdateBannerTitleText.Text = Localization.Get(_settings.Language, "InstallingUpdate");
                UpdateBannerMessageText.Text = Localization.Get(_settings.Language, "InstallingUpdate");
                InfoText.Text = Localization.Get(_settings.Language, "InstallingUpdate");
                UpdateService.LaunchInstallerAndRestart(installerPath, Environment.ProcessPath);
                Close();
            }
            catch (Exception ex)
            {
                DiagnosticLogger.Warning("The in-app WinUI update flow failed during " + stage + ".", ex);
                var errorKey = stage switch
                {
                    "download" => "UpdateDownloadFailed",
                    "launch" => "UpdateInstallFailed",
                    _ => "UpdateCheckFailed"
                };

                if (stage == "check" || release == null)
                {
                    ShowUpdateCheckErrorBanner();
                }
                else
                {
                    ShowUpdateAvailableBanner(release);
                    UpdateBannerMessageText.Text = Localization.Get(_settings.Language, errorKey);
                }

                await ShowMessageAsync(
                    Localization.Get(_settings.Language, "UpdateDialogTitle"),
                    Localization.Get(_settings.Language, errorKey) + "\n" + ex.Message);
            }
            finally
            {
                _updateOperationInProgress = false;
                UpdateMenuItem.IsEnabled = true;
                if (UpdateBannerBorder.Visibility == Visibility.Visible)
                {
                    UpdateBannerActionButton.IsEnabled = true;
                    if (_availableUpdate != null)
                        UpdateBannerActionButton.Content = Localization.Get(_settings.Language, "DownloadUpdate");
                }
            }
        }

        private void DismissUpdateBanner_Click(object sender, RoutedEventArgs e)
        {
            UpdateBannerBorder.Visibility = Visibility.Collapsed;
        }

        private void ShowUpdateAvailableBanner(UpdateReleaseInfo release)
        {
            if (release == null)
            {
                HideUpdateBanner();
                return;
            }

            _availableUpdate = release;
            _updateCheckFailed = false;
            _updateInstallFailed = false;
            UpdateBannerBorder.Visibility = Visibility.Visible;
            UpdateBannerBorder.Background = GetBrush("SurfaceAltBrush");
            UpdateBannerBorder.BorderBrush = GetBrush("AccentBrush");
            UpdateBannerStatusDot.Fill = GetBrush("AccentBrush");
            UpdateBannerTitleText.Text = Localization.Get(_settings.Language, "UpdateAvailable");
            UpdateBannerMessageText.Text = Localization.Get(_settings.Language, "LatestVersion") + ": " +
                release.Version + " · " + Localization.Get(_settings.Language, "UpdateAvailableHint");
            UpdateBannerActionButton.Content = Localization.Get(_settings.Language, "DownloadUpdate");
            UpdateBannerActionButton.IsEnabled = !_updateOperationInProgress;
            UpdateAvailableDot.Visibility = Visibility.Visible;
            ToolTipService.SetToolTip(MenuButton, Localization.Get(_settings.Language, "UpdateAvailableHint"));
        }

        private void ShowUpdateCheckErrorBanner()
        {
            _availableUpdate = null;
            _updateCheckFailed = true;
            _updateInstallFailed = false;
            UpdateBannerBorder.Visibility = Visibility.Visible;
            UpdateBannerBorder.Background = GetBrush("SurfaceAltBrush");
            UpdateBannerBorder.BorderBrush = new SolidColorBrush(Color.FromArgb(255, 207, 135, 45));
            UpdateBannerStatusDot.Fill = new SolidColorBrush(Color.FromArgb(255, 230, 153, 55));
            UpdateBannerTitleText.Text = Localization.Get(_settings.Language, "UpdateCheckFailed");
            UpdateBannerMessageText.Text = Localization.Get(_settings.Language, "UpdateCheckRetryHint");
            UpdateBannerActionButton.Content = Localization.Get(_settings.Language, "CheckUpdates");
            UpdateBannerActionButton.IsEnabled = !_updateOperationInProgress;
            UpdateAvailableDot.Visibility = Visibility.Collapsed;
            ToolTipService.SetToolTip(MenuButton, Localization.Get(_settings.Language, "CheckUpdates"));
        }

        private void ShowUpdateInstallErrorBanner()
        {
            _availableUpdate = null;
            _updateCheckFailed = false;
            _updateInstallFailed = true;
            UpdateBannerBorder.Visibility = Visibility.Visible;
            UpdateBannerBorder.Background = GetBrush("SurfaceAltBrush");
            UpdateBannerBorder.BorderBrush = new SolidColorBrush(Color.FromArgb(255, 207, 135, 45));
            UpdateBannerStatusDot.Fill = new SolidColorBrush(Color.FromArgb(255, 230, 153, 55));
            UpdateBannerTitleText.Text = Localization.Get(_settings.Language, "UpdateInstallFailed");
            UpdateBannerMessageText.Text = Localization.Get(_settings.Language, "UpdateInstallRetryHint");
            UpdateBannerActionButton.Content = Localization.Get(_settings.Language, "CheckUpdates");
            UpdateBannerActionButton.IsEnabled = !_updateOperationInProgress;
            UpdateAvailableDot.Visibility = Visibility.Collapsed;
            ToolTipService.SetToolTip(MenuButton, Localization.Get(_settings.Language, "CheckUpdates"));
        }

        private void HideUpdateBanner()
        {
            _availableUpdate = null;
            _updateCheckFailed = false;
            _updateInstallFailed = false;
            UpdateBannerBorder.Visibility = Visibility.Collapsed;
            UpdateAvailableDot.Visibility = Visibility.Collapsed;
            ToolTipService.SetToolTip(MenuButton, Localization.Get(_settings.Language, "CheckUpdates"));
        }

        private async Task ShowMessageAsync(string title, string message)
        {
            var dialog = new ContentDialog
            {
                Title = title,
                Content = message,
                CloseButtonText = Localization.Get(_settings.Language, "Close"),
                XamlRoot = PageRoot.XamlRoot,
                FlowDirection = PageRoot.FlowDirection
            };
            dialog.Opened += (sender, args) =>
                DispatcherQueue.TryEnqueue(() => ApplyDirectionalTextAlignment(dialog));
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
            SunPathHintText.Text = Localization.Get(language, "SolarPathHint");
            SunsetLabel.Text = Localization.Get(language, "Sunset");
            TemperatureTrendTitle.Text = Localization.Get(language, "TemperatureTrend");
            ChartSubtitleText.Text = Localization.Get(language, "ChartSubtitle");
            ChartSummaryText.Text = Localization.Get(language, "ChartSummary");
            PrecipitationTrendTitle.Text = Localization.Get(language, "PrecipitationTrend");
            PrecipitationTrendSubtitleText.Text = Localization.Get(language, "PrecipitationTrendSubtitle");
            BuildFooterLinks(language);
            if (UpdateBannerBorder.Visibility == Visibility.Visible)
            {
                if (_availableUpdate != null)
                    ShowUpdateAvailableBanner(_availableUpdate);
                else if (_updateInstallFailed)
                    ShowUpdateInstallErrorBanner();
                else if (_updateCheckFailed)
                    ShowUpdateCheckErrorBanner();
                else
                {
                    UpdateBannerTitleText.Text = Localization.Get(language, "CheckingUpdates");
                    UpdateBannerActionButton.Content = Localization.Get(language, "CheckUpdates");
                }
            }
            ApplyDirectionalTextAlignment();
            ApplyAppearanceSettings();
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

        private void ApplyDirectionalTextAlignment(DependencyObject targetRoot = null)
        {
            var root = targetRoot as FrameworkElement ?? PageRoot;
            var direction = root.FlowDirection;

            // WinUI mirrors physical Left/Right for RightToLeft. Use logical Left
            // for the reading start in every language instead of mirroring twice.
            var textAlignment = TextAlignment.Left;
            var contentAlignment = HorizontalAlignment.Left;

            void Visit(DependencyObject parent, bool centeredByContainer)
            {
                var count = VisualTreeHelper.GetChildrenCount(parent);
                for (var index = 0; index < count; index++)
                {
                    var child = VisualTreeHelper.GetChild(parent, index);

                    // Chart canvases deliberately keep left-to-right coordinates,
                    // tick labels and numeric values regardless of the UI language.
                    if (child is Canvas)
                        continue;

                    var centerContext = centeredByContainer || child is Button;

                    if (child is TextBlock textBlock)
                    {
                        textBlock.FlowDirection = direction;
                        var centered = centerContext ||
                            textBlock.HorizontalAlignment == HorizontalAlignment.Center ||
                            textBlock.TextAlignment == TextAlignment.Center;
                        textBlock.TextAlignment = centered ? TextAlignment.Center : textAlignment;
                    }
                    else if (child is TextBox textBox)
                    {
                        textBox.FlowDirection = direction;
                        textBox.TextAlignment = textAlignment;
                        textBox.HorizontalContentAlignment = contentAlignment;
                    }
                    else if (child is ComboBox combo)
                    {
                        combo.FlowDirection = direction;
                        combo.HorizontalContentAlignment = contentAlignment;
                    }
                    else if (child is ContentControl contentControl && !(child is Button))
                    {
                        contentControl.FlowDirection = direction;
                        contentControl.HorizontalContentAlignment = contentAlignment;
                    }
                    else if (child is FrameworkElement element)
                    {
                        element.FlowDirection = direction;
                    }

                    Visit(child, centerContext);
                }
            }

            Visit(root, false);
            if (!ReferenceEquals(root, PageRoot))
                return;

            SearchBox.FlowDirection = direction;
            SearchBox.TextAlignment = textAlignment;
            SearchBox.HorizontalContentAlignment = contentAlignment;
            CityCombo.FlowDirection = direction;
            CityCombo.HorizontalContentAlignment = contentAlignment;
            SearchResultsList.FlowDirection = direction;
            foreach (var item in SearchResultsList.Items)
            {
                if (SearchResultsList.ContainerFromItem(item) is ListViewItem container)
                {
                    container.FlowDirection = direction;
                    container.HorizontalContentAlignment = contentAlignment;
                }
            }

            if (MenuButton.Flyout is MenuFlyout menu)
            {
                foreach (var item in menu.Items)
                {
                    if (item is FrameworkElement element)
                        element.FlowDirection = direction;
                    if (item is Control control && !(item is Button))
                        control.HorizontalContentAlignment = contentAlignment;
                }
            }
        }

        private void RunRtlLayoutSmokeTest()
        {
            foreach (var language in new[] { "fa", "ckb", "ar", "en" })
            {
                _settings.Language = language;
                ApplyLocalization();

                var expectedDirection = Localization.IsRightToLeft(language)
                    ? FlowDirection.RightToLeft
                    : FlowDirection.LeftToRight;
                if (PageRoot.FlowDirection != expectedDirection)
                    throw new InvalidOperationException("The page flow direction is incorrect for " + language + ".");
                if (SearchBox.FlowDirection != expectedDirection ||
                    SearchBox.TextAlignment != TextAlignment.Left ||
                    SearchBox.HorizontalContentAlignment != HorizontalAlignment.Left)
                    throw new InvalidOperationException("The search field is not aligned to the logical reading start for " + language + ".");
                if (CityCombo.FlowDirection != expectedDirection ||
                    CityCombo.HorizontalContentAlignment != HorizontalAlignment.Left)
                    throw new InvalidOperationException("The city selector is not aligned to the logical reading start for " + language + ".");
                if (BrandText.FlowDirection != expectedDirection ||
                    BrandText.TextAlignment != TextAlignment.Left)
                    throw new InvalidOperationException("The dashboard text direction is incorrect for " + language + ".");
                if (SettingsMenuItem.FlowDirection != expectedDirection ||
                    ManageCitiesMenuItem.FlowDirection != expectedDirection ||
                    UpdateMenuItem.FlowDirection != expectedDirection ||
                    AboutMenuItem.FlowDirection != expectedDirection)
                    throw new InvalidOperationException("The main menu direction is incorrect for " + language + ".");

                var panel = new StackPanel
                {
                    Spacing = 8,
                    FlowDirection = expectedDirection,
                    HorizontalAlignment = HorizontalAlignment.Stretch
                };
                AddSettingsSection(panel, "Appearance");
                var combo = CreateCombo("c", ("c", "سانتی‌گراد"), ("f", "فارنهایت"));
                AddSetting(panel, "Temperature unit", combo);
                var checkBox = new CheckBox
                {
                    Content = "Show precipitation chart",
                    FlowDirection = expectedDirection,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Left
                };
                panel.Children.Add(checkBox);
                ApplyDirectionalTextAlignment(panel);

                var sectionTitle = panel.Children.OfType<TextBlock>().FirstOrDefault();
                var settingLabel = panel.Children.OfType<StackPanel>().LastOrDefault()?
                    .Children.OfType<TextBlock>().FirstOrDefault();
                var selectedItem = combo.SelectedItem as ComboBoxItem;
                if (sectionTitle == null || sectionTitle.FlowDirection != expectedDirection ||
                    sectionTitle.TextAlignment != TextAlignment.Left)
                    throw new InvalidOperationException("Settings section headings are not aligned to the logical reading start for " + language + ".");
                if (settingLabel == null || settingLabel.FlowDirection != expectedDirection ||
                    settingLabel.TextAlignment != TextAlignment.Left)
                    throw new InvalidOperationException("Settings labels are not aligned to the logical reading start for " + language + ".");
                if (combo.FlowDirection != expectedDirection ||
                    combo.HorizontalContentAlignment != HorizontalAlignment.Left ||
                    selectedItem == null ||
                    selectedItem.FlowDirection != expectedDirection ||
                    selectedItem.HorizontalContentAlignment != HorizontalAlignment.Left)
                    throw new InvalidOperationException("Settings options are not aligned to the logical reading start for " + language + ".");
                if (checkBox.FlowDirection != expectedDirection ||
                    checkBox.HorizontalContentAlignment != HorizontalAlignment.Left)
                    throw new InvalidOperationException("Settings checkboxes are not aligned to the logical reading start for " + language + ".");
            }

            if (TemperatureChartCanvas.FlowDirection != FlowDirection.LeftToRight ||
                RainTrendCanvas.FlowDirection != FlowDirection.LeftToRight ||
                SunPathCanvas.FlowDirection != FlowDirection.LeftToRight)
                throw new InvalidOperationException("The numeric chart canvases must remain left-to-right.");
        }

        private void ApplyAppearanceSettings()
        {
            if (_settings == null || PageRoot == null)
                return;

            PageRoot.RequestedTheme = _settings.ThemeMode switch
            {
                "light" => ElementTheme.Light,
                "dark" => ElementTheme.Dark,
                _ => ElementTheme.Default
            };

            var compact = _settings.DashboardDensity == "compact";
            DashboardLayoutPanel.Padding = compact ? new Thickness(12) : new Thickness(20);
            DashboardLayoutPanel.Spacing = compact ? 12 : 16;
            HeaderCard.Padding = compact ? new Thickness(11) : new Thickness(14);
            HeroWeatherCard.Padding = compact ? new Thickness(17) : new Thickness(22);
            MainDashboardPanel.Spacing = compact ? 10 : 14;
            SideDashboardPanel.Spacing = compact ? 10 : 14;
            DashboardGrid.ColumnSpacing = compact ? 12 : 16;
            DashboardGrid.RowSpacing = compact ? 12 : 16;

            DrawTemperatureChart();
            DrawRainProbabilityChart();
            DrawAirQualityIndicator();
            DrawSolarPath();
        }

        private void AddSettingsSection(StackPanel panel, string title)
        {
            panel.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = GetBrush("AccentBrush"),
                TextAlignment = TextAlignment.Left,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                FlowDirection = PageRoot.FlowDirection,
                Margin = new Thickness(0, 9, 0, 1)
            });
            panel.Children.Add(new Border
            {
                Height = 1,
                Background = GetBrush("BorderBrushSoft"),
                Opacity = 0.9,
                Margin = new Thickness(0, 0, 0, 3)
            });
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
                _startupUpdateCheckTask = _updateService.CheckLatestReleaseAsync(UpdateService.GetCurrentVersion());
                var result = await _startupUpdateCheckTask;
                DispatcherQueue.TryEnqueue(() =>
                {
                    if (result.Status == UpdateCheckStatus.UpdateAvailable)
                    {
                        ShowUpdateAvailableBanner(result.Release);
                        InfoText.Text = Localization.Get(_settings.Language, "UpdateAvailableHint") +
                            " (" + result.Release.Version + ")";
                    }
                    else
                    {
                        HideUpdateBanner();
                    }
                });
            }
            catch (Exception ex)
            {
                DiagnosticLogger.Warning("Automatic startup update check failed.", ex);
                DispatcherQueue.TryEnqueue(() => ShowUpdateCheckErrorBanner());
            }
        }

        private ComboBox CreateCombo(string selected, params (string Tag, string Label)[] options)
        {
            var combo = new ComboBox
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                FlowDirection = PageRoot.FlowDirection,
                HorizontalContentAlignment = HorizontalAlignment.Left
            };
            foreach (var option in options)
            {
                var item = new ComboBoxItem
                {
                    Tag = option.Tag,
                    Content = option.Label,
                    FlowDirection = PageRoot.FlowDirection,
                    HorizontalContentAlignment = HorizontalAlignment.Left
                };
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

        private void AddSetting(StackPanel panel, string label, Control control)
        {
            control.FlowDirection = PageRoot.FlowDirection;
            control.HorizontalContentAlignment = HorizontalAlignment.Left;

            var row = new StackPanel
            {
                Spacing = 5,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                FlowDirection = PageRoot.FlowDirection
            };
            row.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 12,
                Foreground = GetBrush("TextMutedBrush"),
                TextAlignment = TextAlignment.Left,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                FlowDirection = PageRoot.FlowDirection
            });
            row.Children.Add(control);
            panel.Children.Add(row);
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
