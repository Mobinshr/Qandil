using System;
using System.Globalization;
using System.Windows;
using System.Windows.Input;

namespace QandilW
{
    public partial class DesktopWidgetWindow : Window
    {
        private readonly MainWindow _mainWindow;
        public DesktopWidgetWindow(MainWindow mainWindow)
        {
            if (mainWindow == null) throw new ArgumentNullException("mainWindow");
            InitializeComponent();
            _mainWindow = mainWindow;
            var area = SystemParameters.WorkArea;
            Left = Math.Max(area.Left + 8, area.Right - Width - 22);
            Top = Math.Max(area.Top + 8, area.Bottom - Height - 22);
        }

        public void UpdateWeather(WeatherSnapshot snapshot, string language, string temperatureUnit, string windUnit)
        {
            language = language ?? "fa";
            FlowDirection = Localization.IsRightToLeft(language) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            WidgetTitleText.Text = Localization.Get(language, "WidgetTitle");
            OpenMainButton.Content = Localization.Get(language, "OpenMain");
            RefreshWidgetButton.ToolTip = Localization.Get(language, "Refresh");
            if (snapshot == null)
            {
                CityText.Text = "";
                WeatherIconText.Text = "🌤️";
                TemperatureText.Text = "--";
                ConditionText.Text = Localization.Get(language, "WidgetUnavailable");
                DetailsText.Text = "";
                UpdatedText.Text = "";
                return;
            }

            var condition = Localization.Condition(snapshot.WeatherCode, snapshot.IsDay);
            CityText.Text = snapshot.City == null ? "" : snapshot.City.DisplayName;
            WeatherIconText.Text = condition.Icon;
            TemperatureText.Text = snapshot.Temperature.ToString("0", CultureInfo.InvariantCulture) + (temperatureUnit == "f" ? "°F" : "°C");
            ConditionText.Text = condition.GetDescription(language);
            var windSuffix = windUnit == "ms" ? "m/s" : (windUnit == "mph" ? "mph" : "km/h");
            DetailsText.Text = Localization.Get(language, "Humidity") + " " +
                snapshot.Humidity.ToString(CultureInfo.InvariantCulture) + "%   ·   " +
                Localization.Get(language, "Wind") + " " +
                snapshot.WindSpeed.ToString("0.#", CultureInfo.InvariantCulture) + " " + windSuffix;
            UpdatedText.Text = Localization.Get(language, "UpdatedAt") + " · " + snapshot.FetchedAt.ToString("HH:mm", CultureInfo.InvariantCulture);
        }

        private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed) DragMove();
        }
        private void CloseWidgetButton_Click(object sender, RoutedEventArgs e) { _mainWindow.DisableDesktopWidget(); }
        private void OpenMainButton_Click(object sender, RoutedEventArgs e) { _mainWindow.ActivateMainWindowFromWidget(); }
        private void RefreshWidgetButton_Click(object sender, RoutedEventArgs e) { _mainWindow.RefreshWeatherFromWidget(); }
    }
}