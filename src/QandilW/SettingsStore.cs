using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace QandilW
{
    public sealed class WeatherCachePayload
    {
        public string ForecastJson { get; set; }
        public int? AirQuality { get; set; }
        public long SavedAtUnixSeconds { get; set; }
    }

    public sealed class SettingsStore
    {
        private readonly JavaScriptSerializer _serializer;
        public string RootDirectory { get; private set; }

        public SettingsStore(string rootDirectory = null)
        {
            RootDirectory = string.IsNullOrWhiteSpace(rootDirectory)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Qandil-W")
                : rootDirectory;

            _serializer = new JavaScriptSerializer
            {
                MaxJsonLength = 4 * 1024 * 1024,
                RecursionLimit = 64
            };
        }

        public AppSettings Load()
        {
            var path = Path.Combine(RootDirectory, "settings.json");
            if (!File.Exists(path))
                return new AppSettings();

            try
            {
                var settings = _serializer.Deserialize<AppSettings>(File.ReadAllText(path));
                if (settings == null)
                    return new AppSettings();

                if (string.IsNullOrWhiteSpace(settings.Language) ||
                    !new[] { "fa", "ckb", "en", "ar" }.Contains(settings.Language))
                    settings.Language = "fa";

                if (!new[] { "c", "f" }.Contains(settings.TemperatureUnit))
                    settings.TemperatureUnit = "c";
                if (!new[] { "kmh", "ms", "mph" }.Contains(settings.WindUnit))
                    settings.WindUnit = "kmh";
                if (!new[] { "mm", "inch" }.Contains(settings.PrecipitationUnit))
                    settings.PrecipitationUnit = "mm";
                if (!new[] { "hpa", "inhg" }.Contains(settings.PressureUnit))
                    settings.PressureUnit = "hpa";

                if (settings.RefreshIntervalMinutes != 5 &&
                    settings.RefreshIntervalMinutes != 10 &&
                    settings.RefreshIntervalMinutes != 15 &&
                    settings.RefreshIntervalMinutes != 30)
                    settings.RefreshIntervalMinutes = 5;

                if (settings.SelectedCity == null ||
                    !IsValidCity(settings.SelectedCity))
                    settings.SelectedCity = CityPlace.Piranshahr();

                settings.SavedCities = (settings.SavedCities ?? new List<CityPlace>())
                    .Where(IsValidCity)
                    .GroupBy(c => c.CacheKey)
                    .Select(g => g.First())
                    .Take(12)
                    .ToList();

                if (!settings.SavedCities.Any(c => c.CacheKey == settings.SelectedCity.CacheKey))
                    settings.SavedCities.Insert(0, settings.SelectedCity);

                if (settings.SavedCities.Count == 0)
                    settings.SavedCities.Add(CityPlace.Piranshahr());

                return settings;
            }
            catch
            {
                return new AppSettings();
            }
        }

        public void Save(AppSettings settings)
        {
            Directory.CreateDirectory(RootDirectory);
            var path = Path.Combine(RootDirectory, "settings.json");
            var temporary = path + ".tmp";
            File.WriteAllText(temporary, _serializer.Serialize(settings));
            if (File.Exists(path))
                File.Delete(path);
            File.Move(temporary, path);
        }

        public void SaveWeatherCache(CityPlace city, string forecastJson, int? airQuality)
        {
            if (city == null || string.IsNullOrWhiteSpace(forecastJson))
                return;

            Directory.CreateDirectory(RootDirectory);
            var payload = new WeatherCachePayload
            {
                ForecastJson = forecastJson,
                AirQuality = airQuality,
                SavedAtUnixSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
            };
            File.WriteAllText(CacheFilePath(city), _serializer.Serialize(payload));
        }

        public WeatherCachePayload LoadWeatherCache(CityPlace city)
        {
            if (city == null)
                return null;

            var path = CacheFilePath(city);
            if (!File.Exists(path))
                return null;

            try
            {
                var payload = _serializer.Deserialize<WeatherCachePayload>(File.ReadAllText(path));
                if (payload == null || string.IsNullOrWhiteSpace(payload.ForecastJson))
                    return null;

                var ageSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - payload.SavedAtUnixSeconds;
                if (ageSeconds < 0 || ageSeconds > 7L * 24L * 60L * 60L)
                    return null;

                return payload;
            }
            catch
            {
                return null;
            }
        }

        private string CacheFilePath(CityPlace city)
        {
            var key = city.CacheKey.Replace("-", "m").Replace(".", "_");
            return Path.Combine(RootDirectory, "weather_" + key + ".json");
        }

        private static bool IsValidCity(CityPlace city)
        {
            return city != null &&
                   !string.IsNullOrWhiteSpace(city.Name) &&
                   !double.IsNaN(city.Latitude) &&
                   !double.IsNaN(city.Longitude) &&
                   city.Latitude >= -90 && city.Latitude <= 90 &&
                   city.Longitude >= -180 && city.Longitude <= 180;
        }
    }
}
