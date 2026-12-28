using System;
using System.IO;
using System.Text;
using QandilW;

namespace QandilW.WinUI
{
    internal static class CoreSmokeTests
    {
        public static int Run()
        {
            var root = Path.Combine(Path.GetTempPath(), "Qandil-winui-smoke-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                var store = new SettingsStore(root);
                var settings = new AppSettings
                {
                    Language = "fa",
                    TemperatureUnit = "c",
                    WindUnit = "kmh",
                    RefreshIntervalMinutes = 10,
                    ThemeMode = "dark",
                    DashboardDensity = "compact",
                    ChartRangeHours = 12,
                    ShowPrecipitationChart = false,
                    SelectedCity = CityPlace.Piranshahr()
                };
                settings.SavedCities.Add(new CityPlace
                {
                    Name = "ارومیه", Admin1 = "آذربایجان غربی", Country = "ایران",
                    Latitude = 37.5527, Longitude = 45.0761
                });
                store.Save(settings);
                var loaded = store.Load();
                Assert(loaded.Language == "fa", "Persian settings were not preserved.");
                Assert(loaded.SavedCities.Count == 2, "Saved cities did not survive serialization.");
                Assert(loaded.SelectedCity.Name == "پیرانشهر", "Selected city did not survive serialization.");
                Assert(loaded.ThemeMode == "dark" && loaded.DashboardDensity == "compact",
                    "Advanced appearance settings did not survive serialization.");
                Assert(loaded.ChartRangeHours == 12 && !loaded.ShowPrecipitationChart,
                    "Advanced forecast display settings did not survive serialization.");

                Assert(EuropeanAirQualityScale.GetBand(0) == EuropeanAirQualityBand.Good &&
                       EuropeanAirQualityScale.GetBand(19) == EuropeanAirQualityBand.Good &&
                       EuropeanAirQualityScale.GetBand(20) == EuropeanAirQualityBand.Fair &&
                       EuropeanAirQualityScale.GetBand(40) == EuropeanAirQualityBand.Moderate &&
                       EuropeanAirQualityScale.GetBand(60) == EuropeanAirQualityBand.Poor &&
                       EuropeanAirQualityScale.GetBand(80) == EuropeanAirQualityBand.VeryPoor &&
                       EuropeanAirQualityScale.GetBand(100) == EuropeanAirQualityBand.ExtremelyPoor,
                    "European AQI band classification failed.");

                var forecast = OpenMeteoService.ParseForecastJson(
                    BuildForecastFixture(), CityPlace.Piranshahr(), 42);
                Assert(Math.Abs(forecast.Temperature - 18.5) < 0.001, "Current temperature parsing failed.");
                Assert(forecast.Hourly.Count > 0 && forecast.Hourly.Count <= 24,
                    "Hourly forecast did not produce chart-ready data.");
                Assert(forecast.Daily.Count == 2, "Daily forecast parsing failed.");
                Assert(Math.Abs(forecast.Hourly[0].PrecipitationMm - 1.25) < 0.001,
                    "Hourly precipitation amount parsing failed.");
                Assert(Math.Abs(forecast.Daily[0].PrecipitationSumMm - 2.4) < 0.001,
                    "Daily precipitation total parsing failed.");
                Assert(forecast.AirQuality == 42, "Air quality was not preserved.");
                Assert(forecast.UtcOffsetSeconds == 12600,
                    "City-local UTC offset was not parsed for the solar position indicator.");
                foreach (var hour in forecast.Hourly)
                    Assert(!double.IsNaN(hour.Temperature) && !double.IsInfinity(hour.Temperature),
                        "The temperature chart data contains an invalid value.");

                store.SaveWeatherCache(CityPlace.Piranshahr(), BuildForecastFixture(), 42, settings);
                Assert(store.LoadWeatherCache(CityPlace.Piranshahr(), settings) != null,
                    "Weather cache did not round-trip.");

                Assert(Localization.Get("en", "TemperatureTrend") == "Temperature trend · next 24 hours",
                    "Chart title is missing from English localization.");
                Assert(Localization.IsRightToLeft("fa") && !Localization.IsRightToLeft("en"),
                    "Right-to-left layout detection failed.");
                Assert(Localization.Get("fa", "WindowTitle") == "قندیل" &&
                       Localization.Get("en", "WindowTitle") == "Qandil",
                    "The app title still contains a legacy or descriptive suffix.");
                Assert(Localization.Condition(95, true).Icon == "⛈️",
                    "Thunderstorm icon mapping failed.");

                var currentVersion = UpdateService.GetCurrentVersion();
                var versionText = currentVersion.ToString(3);
                var previousVersion = new Version(
                    currentVersion.Major,
                    currentVersion.Minor,
                    Math.Max(0, currentVersion.Build - 1));
                var assetName = "Qandil-v" + versionText + "-win-x64-Setup.exe";
                var releasePage = "https://github.com/Mobinshr/Qandil/releases/tag/v" + versionText;
                var assetUrl = "https://github.com/Mobinshr/Qandil/releases/download/v" +
                    versionText + "/" + assetName;
                var digest = "sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
                var updateJson = "{\"tag_name\":\"v" + versionText +
                    "\",\"name\":\"Qandil " + versionText +
                    "\",\"draft\":false,\"prerelease\":false,\"html_url\":\"" +
                    releasePage + "\",\"body\":\"Update banner fix\",\"assets\":[{\"name\":\"" +
                    assetName + "\",\"browser_download_url\":\"" + assetUrl +
                    "\",\"size\":12000000,\"digest\":\"" + digest + "\"}]}";
                var update = UpdateService.ParseLatestReleaseJson(updateJson, previousVersion);
                Assert(update.Status == UpdateCheckStatus.UpdateAvailable &&
                       update.Release.Version == currentVersion,
                    "The updater did not detect the current build from the previous patch version.");
                Assert(update.Release.AssetName == assetName,
                    "The updater selected an unexpected installer.");
                Assert(UpdateService.ParseLatestReleaseJson(updateJson, currentVersion).Status == UpdateCheckStatus.UpToDate,
                    "The updater did not recognize an installation already at the latest version.");
                Assert(UpdateService.ParseLatestReleaseJson(
                    updateJson.Replace("\"draft\":false", "\"draft\":true"),
                    previousVersion).Status == UpdateCheckStatus.NoOfficialRelease,
                    "Draft releases must not be offered as updates.");
                Assert(UpdateService.ParseLatestReleaseJson(
                    updateJson.Replace("\"prerelease\":false", "\"prerelease\":true"),
                    previousVersion).Status == UpdateCheckStatus.NoOfficialRelease,
                    "Prereleases must not be offered as updates.");
                var untrustedAssetJson = updateJson.Replace(
                    "https://github.com/Mobinshr/Qandil/releases/download/",
                    "https://example.com/Mobinshr/Qandil/releases/download/");
                AssertThrows<InvalidDataException>(
                    () => UpdateService.ParseLatestReleaseJson(untrustedAssetJson, previousVersion),
                    "The updater accepted a non-GitHub installer URL.");

                foreach (var language in new[] { "fa", "ckb", "en", "ar" })
                {
                    Assert(Localization.Culture(language) != null, "Culture lookup failed: " + language);
                    Assert(!string.IsNullOrWhiteSpace(Localization.Get(language, "WeatherUnitsSection")),
                        "Weather units section is missing: " + language);
                    Assert(!string.IsNullOrWhiteSpace(Localization.Get(language, "AirQualityExtremelyPoor")),
                        "Air-quality categories are missing: " + language);
                    Assert(!string.IsNullOrWhiteSpace(Localization.Get(language, "Minute60")),
                        "The 60-minute refresh option is missing: " + language);
                    Assert(!string.IsNullOrWhiteSpace(Localization.Get(language, "UpdateAvailableHint")),
                        "The update banner text is missing: " + language);
                    Assert(!string.IsNullOrWhiteSpace(Localization.Get(language, "UpdateCheckRetryHint")),
                        "The update retry text is missing: " + language);
                    Assert(!string.IsNullOrWhiteSpace(Localization.Get(language, "InstallingUpdate")),
                        "The update-installing text is missing: " + language);
                    Assert(!string.IsNullOrWhiteSpace(Localization.Get(language, "UpdateInstallFailed")),
                        "The update-install failure text is missing: " + language);
                    Assert(!string.IsNullOrWhiteSpace(Localization.Get(language, "UpdateInstallRetryHint")),
                        "The update-install retry text is missing: " + language);
                    Assert(!string.IsNullOrWhiteSpace(Localization.Get(language, "ThemeSystem")),
                        "Theme options are missing: " + language);
                }
                return 0;
            }
            finally
            {
                try { Directory.Delete(root, true); } catch { }
            }
        }

        private static string BuildForecastFixture()
        {
            var builder = new StringBuilder();
            builder.Append("{\"utc_offset_seconds\":12600,\"current\":{");
            builder.Append("\"temperature_2m\":18.5,\"apparent_temperature\":17.8,");
            builder.Append("\"relative_humidity_2m\":54,\"wind_speed_10m\":8.2,");
            builder.Append("\"pressure_msl\":1012.4,\"weather_code\":2,\"is_day\":1,");
            builder.Append("\"time\":\"2026-12-17T10:00\"},");
            builder.Append("\"hourly\":{\"time\":[");
            for (var i = 0; i < 24; i++)
            {
                if (i > 0) builder.Append(",");
                builder.Append("\"2026-12-17T").Append(i.ToString("00")).Append(":00\"");
            }
            builder.Append("],\"temperature_2m\":[");
            for (var i = 0; i < 24; i++) { if (i > 0) builder.Append(","); builder.Append(18 + i * 0.1); }
            builder.Append("],\"precipitation_probability\":[");
            for (var i = 0; i < 24; i++) { if (i > 0) builder.Append(","); builder.Append(i % 5 == 0 ? 20 : 5); }
            builder.Append("],\"precipitation\":[");
            for (var i = 0; i < 24; i++)
            {
                if (i > 0) builder.Append(",");
                builder.Append(i == 10 ? "1.25" : "0");
            }
            builder.Append("],\"weather_code\":[");
            for (var i = 0; i < 24; i++) { if (i > 0) builder.Append(","); builder.Append("2"); }
            builder.Append("]},\"daily\":{");
            builder.Append("\"time\":[\"2026-12-17\",\"2026-12-18\"],");
            builder.Append("\"temperature_2m_min\":[10,11],\"temperature_2m_max\":[20,21],");
            builder.Append("\"precipitation_probability_max\":[10,15],\"weather_code\":[2,3],");
            builder.Append("\"uv_index_max\":[2.4,2.7],");
            builder.Append("\"sunrise\":[\"2026-12-17T07:15\",\"2026-12-18T07:16\"],");
            builder.Append("\"sunset\":[\"2026-12-17T16:45\",\"2026-12-18T16:45\"],");
            builder.Append("\"precipitation_sum\":[2.4,0]}}");
            return builder.ToString();
        }

        private static void AssertThrows<TException>(Action action, string message)
            where TException : Exception
        {
            try { action(); }
            catch (TException) { return; }
            throw new InvalidOperationException(message);
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
