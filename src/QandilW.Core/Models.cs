using System;
using System.Collections.Generic;
using System.Globalization;

namespace QandilW
{
    public sealed class CityPlace
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Admin1 { get; set; }
        public string Country { get; set; }
        public double Latitude { get; set; }
        public double Longitude { get; set; }

        public CityPlace()
        {
            Name = "";
            Admin1 = "";
            Country = "";
        }

        public string DisplayName
        {
            get
            {
                var place = (Name ?? "").Trim();
                var region = (Admin1 ?? "").Trim();
                var country = (Country ?? "").Trim();
                var detail = string.Join("، ", new[] { region, country }.WhereNotEmpty());
                return string.IsNullOrEmpty(detail) ? place : place + "  ·  " + detail;
            }
        }

        public string CacheKey
        {
            get
            {
                return Latitude.ToString("0.0000", CultureInfo.InvariantCulture) + "_" +
                       Longitude.ToString("0.0000", CultureInfo.InvariantCulture);
            }
        }

        public static CityPlace Piranshahr()
        {
            return new CityPlace
            {
                Id = 0,
                Name = "پیرانشهر",
                Admin1 = "آذربایجان غربی",
                Country = "ایران",
                Latitude = 36.6959,
                Longitude = 45.1413
            };
        }
    }

    internal static class StringArrayExtensions
    {
        public static IEnumerable<string> WhereNotEmpty(this IEnumerable<string> values)
        {
            foreach (var value in values)
            {
                if (!string.IsNullOrWhiteSpace(value))
                    yield return value;
            }
        }
    }

    public sealed class AppSettings
    {
        public string Language { get; set; }
        public string TemperatureUnit { get; set; }
        public string WindUnit { get; set; }
        public string PrecipitationUnit { get; set; }
        public string PressureUnit { get; set; }
        public int RefreshIntervalMinutes { get; set; }
        public string ThemeMode { get; set; }
        public string DashboardDensity { get; set; }
        public int ChartRangeHours { get; set; }
        public bool ShowPrecipitationChart { get; set; }
        public bool DesktopWidgetEnabled { get; set; }
        public CityPlace SelectedCity { get; set; }
        public List<CityPlace> SavedCities { get; set; }

        public AppSettings()
        {
            Language = "fa";
            TemperatureUnit = "c";
            WindUnit = "kmh";
            PrecipitationUnit = "mm";
            PressureUnit = "hpa";
            RefreshIntervalMinutes = 5;
            ThemeMode = "system";
            DashboardDensity = "comfortable";
            ChartRangeHours = 24;
            ShowPrecipitationChart = true;
            SelectedCity = CityPlace.Piranshahr();
            SavedCities = new List<CityPlace> { CityPlace.Piranshahr() };
        }
    }

    public enum EuropeanAirQualityBand
    {
        Good,
        Fair,
        Moderate,
        Poor,
        VeryPoor,
        ExtremelyPoor
    }

    public static class EuropeanAirQualityScale
    {
        public static EuropeanAirQualityBand GetBand(int value)
        {
            if (value < 20) return EuropeanAirQualityBand.Good;
            if (value < 40) return EuropeanAirQualityBand.Fair;
            if (value < 60) return EuropeanAirQualityBand.Moderate;
            if (value < 80) return EuropeanAirQualityBand.Poor;
            if (value < 100) return EuropeanAirQualityBand.VeryPoor;
            return EuropeanAirQualityBand.ExtremelyPoor;
        }

        public static double GetProgress(int value)
        {
            return Math.Max(0, Math.Min(1, value / 120.0));
        }
    }

    public sealed class WeatherSnapshot
    {
        public CityPlace City { get; set; }
        public double Temperature { get; set; }
        public double FeelsLike { get; set; }
        public int Humidity { get; set; }
        public double WindSpeed { get; set; }
        public double Pressure { get; set; }
        public int WeatherCode { get; set; }
        public bool IsDay { get; set; }
        public string CurrentTime { get; set; }
        public int UtcOffsetSeconds { get; set; }
        public int? AirQuality { get; set; }
        public double? CurrentPrecipitationMm { get; set; }
        public List<HourForecast> Hourly { get; set; }
        public List<DayForecast> Daily { get; set; }
        public DateTime FetchedAt { get; set; }
        public bool IsCached { get; set; }

        public WeatherSnapshot()
        {
            CurrentTime = "";
            Hourly = new List<HourForecast>();
            Daily = new List<DayForecast>();
            FetchedAt = DateTime.Now;
        }
    }

    public sealed class HourForecast
    {
        public string Time { get; set; }
        public double Temperature { get; set; }
        public int RainProbability { get; set; }
        public int WeatherCode { get; set; }
        public double PrecipitationMm { get; set; }
    }

    public sealed class DayForecast
    {
        public string Date { get; set; }
        public double MinTemperature { get; set; }
        public double MaxTemperature { get; set; }
        public int RainProbability { get; set; }
        public int WeatherCode { get; set; }
        public double UvIndex { get; set; }
        public string Sunrise { get; set; }
        public string Sunset { get; set; }
        public double PrecipitationSumMm { get; set; }
    }

    public sealed class HourlyDisplay
    {
        public string TimeLabel { get; set; }
        public string Icon { get; set; }
        public string TemperatureLabel { get; set; }
        public string RainLabel { get; set; }
    }

    public sealed class DailyDisplay
    {
        public string DayLabel { get; set; }
        public string Icon { get; set; }
        public string TemperatureRange { get; set; }
        public string RainLabel { get; set; }
        public string Condition { get; set; }
    }

    public sealed class WeatherCondition
    {
        public string Icon { get; set; }
        public string Persian { get; set; }
        public string English { get; set; }
        public string Arabic { get; set; }
        public string Sorani { get; set; }

        public string GetDescription(string language)
        {
            switch (language)
            {
                case "en": return English;
                case "ar": return Arabic;
                case "ckb": return Sorani;
                default: return Persian;
            }
        }
    }
}
