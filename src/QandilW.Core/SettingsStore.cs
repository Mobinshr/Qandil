using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace QandilW
{
    public sealed class WeatherCachePayload
    {
        public string ForecastJson { get; set; }
        public int? AirQuality { get; set; }
        public string TemperatureUnit { get; set; }
        public string WindUnit { get; set; }
        public string PrecipitationUnit { get; set; }
        public long SavedAtUnixSeconds { get; set; }
    }

    public sealed class SettingsStore
    {
        private readonly JsonSerializerSettings _jsonSettings;
        public string RootDirectory { get; private set; }

        public SettingsStore(string rootDirectory = null)
        {
            RootDirectory = string.IsNullOrWhiteSpace(rootDirectory)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Qandil-W")
                : rootDirectory;

            _jsonSettings = new JsonSerializerSettings
            {
                Formatting = Formatting.None,
                MaxDepth = 64,
                MissingMemberHandling = MissingMemberHandling.Ignore
            };
        }

        public AppSettings Load()
        {
            var path = Path.Combine(RootDirectory, "settings.json");
            if (!File.Exists(path))
                return new AppSettings();

            try
            {
                var settings = JsonConvert.DeserializeObject<AppSettings>(File.ReadAllText(path), _jsonSettings);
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
                    settings.RefreshIntervalMinutes != 30 &&
                    settings.RefreshIntervalMinutes != 60)
                    settings.RefreshIntervalMinutes = 5;

                if (!new[] { "system", "light", "dark" }.Contains(settings.ThemeMode))
                    settings.ThemeMode = "system";
                if (!new[] { "comfortable", "compact" }.Contains(settings.DashboardDensity))
                    settings.DashboardDensity = "comfortable";
                if (settings.ChartRangeHours != 12 && settings.ChartRangeHours != 24)
                    settings.ChartRangeHours = 24;

                if (settings.SelectedCity == null || !IsValidCity(settings.SelectedCity))
                    settings.SelectedCity = CityPlace.Piranshahr();

                settings.SavedCities = (settings.SavedCities ?? new List<CityPlace>())
                    .Where(IsValidCity)
                    .GroupBy(c => c.CacheKey)
                    .Select(g => g.First())
                    .Take(12)
                    .ToList();

                if (!settings.SavedCities.Any(c => c.CacheKey == settings.SelectedCity.CacheKey))
                {
                    if (settings.SavedCities.Count >= 12)
                        settings.SavedCities.RemoveAt(settings.SavedCities.Count - 1);
                    settings.SavedCities.Insert(0, settings.SelectedCity);
                }

                if (settings.SavedCities.Count == 0)
                    settings.SavedCities.Add(CityPlace.Piranshahr());

                return settings;
            }
            catch (Exception ex)
            {
                DiagnosticLogger.Warning("Could not read settings.json; defaults will be used.", ex);
                return new AppSettings();
            }
        }

        public void Save(AppSettings settings)
        {
            if (settings == null)
                throw new ArgumentNullException("settings");

            Directory.CreateDirectory(RootDirectory);
            var path = Path.Combine(RootDirectory, "settings.json");
            var temporary = path + ".tmp";
            File.WriteAllText(temporary, JsonConvert.SerializeObject(settings, _jsonSettings));
            ReplaceFileAtomically(temporary, path);
        }

        public void SaveWeatherCache(CityPlace city, string forecastJson, int? airQuality, AppSettings settings)
        {
            if (city == null || string.IsNullOrWhiteSpace(forecastJson) || settings == null)
                return;

            Directory.CreateDirectory(RootDirectory);
            var payload = new WeatherCachePayload
            {
                ForecastJson = forecastJson,
                AirQuality = airQuality,
                TemperatureUnit = NormalizeTemperatureUnit(settings),
                WindUnit = NormalizeWindUnit(settings),
                PrecipitationUnit = NormalizePrecipitationUnit(settings),
                SavedAtUnixSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
            };
            var path = CacheFilePath(city, settings);
            var temporary = path + ".tmp";
            File.WriteAllText(temporary, JsonConvert.SerializeObject(payload, _jsonSettings));
            ReplaceFileAtomically(temporary, path);
        }

        public WeatherCachePayload LoadWeatherCache(CityPlace city, AppSettings settings)
        {
            if (city == null || settings == null)
                return null;

            var path = CacheFilePath(city, settings);
            if (!File.Exists(path))
                return null;

            try
            {
                var payload = JsonConvert.DeserializeObject<WeatherCachePayload>(File.ReadAllText(path), _jsonSettings);
                if (payload == null || string.IsNullOrWhiteSpace(payload.ForecastJson))
                    return null;

                if (!string.Equals(payload.TemperatureUnit, NormalizeTemperatureUnit(settings), StringComparison.Ordinal) ||
                    !string.Equals(payload.WindUnit, NormalizeWindUnit(settings), StringComparison.Ordinal) ||
                    !string.Equals(payload.PrecipitationUnit, NormalizePrecipitationUnit(settings), StringComparison.Ordinal))
                    return null;

                var ageSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - payload.SavedAtUnixSeconds;
                if (ageSeconds < 0 || ageSeconds > 7L * 24L * 60L * 60L)
                    return null;

                return payload;
            }
            catch (Exception ex)
            {
                DiagnosticLogger.Warning("Could not read the weather cache.", ex);
                return null;
            }
        }

        private string CacheFilePath(CityPlace city, AppSettings settings)
        {
            var key = city.CacheKey.Replace("-", "m").Replace(".", "_");
            var units = NormalizeTemperatureUnit(settings) + "_" +
                        NormalizeWindUnit(settings) + "_" +
                        NormalizePrecipitationUnit(settings);
            return Path.Combine(RootDirectory, "weather_" + key + "_" + units + ".json");
        }

        private static string NormalizeTemperatureUnit(AppSettings settings)
        {
            return settings != null && settings.TemperatureUnit == "f" ? "f" : "c";
        }

        private static string NormalizeWindUnit(AppSettings settings)
        {
            var value = settings == null ? null : settings.WindUnit;
            return value == "ms" || value == "mph" ? value : "kmh";
        }

        private static string NormalizePrecipitationUnit(AppSettings settings)
        {
            return settings != null && settings.PrecipitationUnit == "inch" ? "inch" : "mm";
        }

        private static void ReplaceFileAtomically(string temporary, string destination)
        {
            if (File.Exists(destination))
            {
                var backup = destination + ".bak";
                try
                {
                    if (File.Exists(backup))
                        File.Delete(backup);
                    File.Replace(temporary, destination, backup, true);
                    if (File.Exists(backup))
                        File.Delete(backup);
                    return;
                }
                catch (Exception ex)
                {
                    DiagnosticLogger.Warning("Atomic settings/cache replacement failed; attempting fallback.", ex);
                    if (File.Exists(backup) && !File.Exists(destination))
                        File.Move(backup, destination);
                }
            }

            if (File.Exists(destination))
                File.Delete(destination);
            File.Move(temporary, destination);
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
