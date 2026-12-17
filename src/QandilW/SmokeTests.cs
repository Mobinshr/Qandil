using System;
using System.IO;
using System.Text;

namespace QandilW
{
    internal static class SmokeTests
    {
        public static int Run()
        {
            var root = Path.Combine(Path.GetTempPath(), "Qandil-W-smoke-" + Guid.NewGuid().ToString("N"));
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
                    DesktopWidgetEnabled = true,
                    SelectedCity = CityPlace.Piranshahr()
                };
                settings.SavedCities.Add(new CityPlace
                {
                    Name = "ارومیه",
                    Admin1 = "آذربایجان غربی",
                    Country = "ایران",
                    Latitude = 37.5527,
                    Longitude = 45.0761
                });

                store.Save(settings);
                var loaded = store.Load();
                Assert(loaded.Language == "fa", "Persian must be the default language.");
                Assert(loaded.SavedCities.Count == 2, "Saved cities must survive settings serialization.");
                Assert(loaded.SelectedCity.Name == "پیرانشهر", "Selected city must survive settings serialization.");
                Assert(loaded.DesktopWidgetEnabled, "Desktop widget preference must survive settings serialization.");

                var maximumCitiesSettings = new AppSettings();
                maximumCitiesSettings.SavedCities.Clear();
                for (var i = 0; i < 12; i++)
                {
                    maximumCitiesSettings.SavedCities.Add(new CityPlace
                    {
                        Name = "City " + i,
                        Country = "Test",
                        Latitude = 10 + i,
                        Longitude = 30 + i
                    });
                }
                maximumCitiesSettings.SelectedCity = new CityPlace
                {
                    Name = "Selected city outside saved list",
                    Country = "Test",
                    Latitude = 36.6959,
                    Longitude = 45.1413
                };
                store.Save(maximumCitiesSettings);
                var cappedCities = store.Load();
                Assert(cappedCities.SavedCities.Count == 12,
                    "Loading settings must never exceed the 12-city limit.");
                Assert(cappedCities.SavedCities[0].CacheKey == cappedCities.SelectedCity.CacheKey,
                    "The selected city must be preserved when the saved-city list is capped.");

                var corruptRoot = Path.Combine(root, "corrupt-settings");
                Directory.CreateDirectory(corruptRoot);
                File.WriteAllText(Path.Combine(corruptRoot, "settings.json"), "{ this is not valid JSON ");
                var recoveredSettings = new SettingsStore(corruptRoot).Load();
                Assert(recoveredSettings != null && recoveredSettings.Language == "fa",
                    "Corrupt settings must safely fall back to Persian defaults.");

                var forecastJson = BuildForecastFixture();
                var parsed = OpenMeteoService.ParseForecastJson(forecastJson, CityPlace.Piranshahr(), 42);
                Assert(Math.Abs(parsed.Temperature - 18.5) < 0.001, "Current temperature parsing failed.");
                Assert(parsed.Humidity == 54, "Humidity parsing failed.");
                Assert(parsed.Hourly.Count > 0, "Hourly forecast parsing failed.");
                Assert(parsed.Daily.Count == 2, "Daily forecast parsing failed.");
                Assert(parsed.AirQuality == 42, "Air-quality value was not preserved.");

                store.SaveWeatherCache(CityPlace.Piranshahr(), forecastJson, 42, settings);
                var cached = store.LoadWeatherCache(CityPlace.Piranshahr(), settings);
                Assert(cached != null && !string.IsNullOrWhiteSpace(cached.ForecastJson), "Weather cache round-trip failed.");

                var fahrenheitSettings = new AppSettings
                {
                    TemperatureUnit = "f",
                    WindUnit = settings.WindUnit,
                    PrecipitationUnit = settings.PrecipitationUnit
                };
                Assert(store.LoadWeatherCache(CityPlace.Piranshahr(), fahrenheitSettings) == null,
                    "A cached Celsius forecast must not be reused for Fahrenheit settings.");
                store.SaveWeatherCache(CityPlace.Piranshahr(), forecastJson, 42, fahrenheitSettings);
                Assert(store.LoadWeatherCache(CityPlace.Piranshahr(), fahrenheitSettings) != null,
                    "Fahrenheit cache round-trip failed.");
                Assert(store.LoadWeatherCache(CityPlace.Piranshahr(), settings) != null,
                    "Saving Fahrenheit cache must not overwrite Celsius cache.");

                Assert(Localization.Condition(95, true).Icon == "⛈️", "Thunderstorm icon mapping failed.");
                Assert(!string.IsNullOrWhiteSpace(Localization.Condition(65, true).GetDescription("ckb")), "Sorani weather translation is missing.");
                Assert(Localization.Get("en", "Weekly") == "7-day forecast", "English localization failed.");
                Assert(Localization.IsRightToLeft("fa") &&
                       Localization.IsRightToLeft("ckb") &&
                       Localization.IsRightToLeft("ar") &&
                       !Localization.IsRightToLeft("en"),
                    "Layout direction mapping failed.");
                Assert(Localization.Get("fa", "Day") == "روز" &&
                       Localization.Get("ckb", "Night") == "شەو" &&
                       Localization.Get("ar", "Day") == "نهار" &&
                       Localization.Get("en", "Night") == "Night",
                    "Day/night localization failed.");

                var updateJson = "{\"tag_name\":\"v1.0.1\",\"name\":\"Qandil-W 1.0.1\",\"draft\":false,\"prerelease\":false,\"html_url\":\"https://github.com/Mobinshr/Qandil-W/releases/tag/v1.0.1\",\"body\":\"Bug fixes\",\"assets\":[{\"name\":\"Qandil-W-v1.0.1-win-x64-Setup.exe\",\"browser_download_url\":\"https://github.com/Mobinshr/Qandil-W/releases/download/v1.0.1/Qandil-W-v1.0.1-win-x64-Setup.exe\",\"size\":12000000,\"digest\":\"sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef\"}]}";
                var updateResult = UpdateService.ParseLatestReleaseJson(updateJson, new Version(1, 0, 0));
                Assert(updateResult.Status == UpdateCheckStatus.UpdateAvailable &&
                       updateResult.Release.Version == new Version(1, 0, 1),
                    "A newer official release must be detected.");
                Assert(updateResult.Release.AssetName == "Qandil-W-v1.0.1-win-x64-Setup.exe",
                    "The updater must select the exact Windows Setup asset.");
                Assert(UpdateService.ParseLatestReleaseJson(updateJson, new Version(1, 0, 1)).Status ==
                       UpdateCheckStatus.UpToDate,
                    "The updater must not offer the installed version again.");
                var prereleaseJson = updateJson.Replace("\"prerelease\":false", "\"prerelease\":true");
                Assert(UpdateService.ParseLatestReleaseJson(prereleaseJson, new Version(1, 0, 0)).Status ==
                       UpdateCheckStatus.NoOfficialRelease,
                    "The updater must reject prerelease builds.");

                var untrustedAssetJson = updateJson.Replace(
                    "https://github.com/Mobinshr/Qandil-W/releases/download/",
                    "https://updates.example.invalid/");
                var rejectedUntrustedAsset = false;
                try { UpdateService.ParseLatestReleaseJson(untrustedAssetJson, new Version(1, 0, 0)); }
                catch (InvalidDataException) { rejectedUntrustedAsset = true; }
                Assert(rejectedUntrustedAsset,
                    "The updater must reject asset URLs outside the official GitHub repository.");

                foreach (var language in new[] { "fa", "ckb", "en", "ar" })
                    Assert(Localization.Culture(language) != null,
                        "A configured language culture is not available on this Windows system: " + language);

                DateTime parsedLocalTime;
                Assert(MainWindow.TryParseCityLocalDateTime("2026-12-17T10:00+03:30", out parsedLocalTime) &&
                       parsedLocalTime.Hour == 10 && parsedLocalTime.Minute == 0,
                    "ISO-8601 city time with a UTC offset must preserve the city's local wall-clock time.");
                Assert(MainWindow.TryParseCityLocalDateTime("2026-12-17T10:00", out parsedLocalTime) &&
                       parsedLocalTime.Hour == 10,
                    "ISO-8601 city time without an offset must remain supported.");
                Assert(!MainWindow.TryParseCityLocalDateTime("not-a-timestamp", out parsedLocalTime),
                    "Invalid city timestamps must be rejected.");
                Assert(Localization.Get("fa", "CannotRemoveLastCity") != "CannotRemoveLastCity" &&
                       Localization.Get("ckb", "CannotRemoveLastCity") != "CannotRemoveLastCity" &&
                       Localization.Get("ar", "CannotRemoveLastCity") != "CannotRemoveLastCity",
                    "Last-city validation message is missing a translation.");
                foreach (var language in new[] { "fa", "ckb", "en", "ar" })
                {
                    Assert(Localization.Get(language, "SourceLinkFailed") != "SourceLinkFailed",
                        "Source-link error text is missing a translation: " + language);
                    Assert(Localization.Get(language, "UpdateAvailable") != "UpdateAvailable",
                        "Update-available text is missing a translation: " + language);
                }

                foreach (var language in new[] { "fa", "ckb", "en", "ar" })
                {
                    foreach (var key in new[] { "Weekly", "CityLimit", "Minute5", "Minute10", "Minute15", "Minute30" })
                    {
                        var value = Localization.Get(language, key);
                        foreach (var character in value)
                        {
                            Assert(!(character >= '\u0660' && character <= '\u0669') &&
                                   !(character >= '\u06F0' && character <= '\u06F9'),
                                "Localized numeric text must use Latin digits: " + language + "/" + key);
                        }
                    }
                }

                File.WriteAllText(Path.Combine(root, "SMOKE_TEST_OK.txt"), "Qandil-W smoke tests passed.");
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
            builder.Append("{");
            builder.Append("\"current\":{");
            builder.Append("\"temperature_2m\":18.5,");
            builder.Append("\"apparent_temperature\":17.8,");
            builder.Append("\"relative_humidity_2m\":54,");
            builder.Append("\"wind_speed_10m\":8.2,");
            builder.Append("\"pressure_msl\":1012.4,");
            builder.Append("\"weather_code\":2,");
            builder.Append("\"is_day\":1,");
            builder.Append("\"time\":\"2026-12-17T10:00\"");
            builder.Append("},");
            builder.Append("\"hourly\":{");
            builder.Append("\"time\":[");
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
            for (var i = 0; i < 24; i++) { if (i > 0) builder.Append(","); builder.Append("0"); }
            builder.Append("],\"weather_code\":[");
            for (var i = 0; i < 24; i++) { if (i > 0) builder.Append(","); builder.Append("2"); }
            builder.Append("]},");
            builder.Append("\"daily\":{");
            builder.Append("\"time\":[\"2026-12-17\",\"2026-12-18\"],");
            builder.Append("\"temperature_2m_min\":[10,11],");
            builder.Append("\"temperature_2m_max\":[20,21],");
            builder.Append("\"precipitation_probability_max\":[10,15],");
            builder.Append("\"weather_code\":[2,3],");
            builder.Append("\"uv_index_max\":[2.4,2.7],");
            builder.Append("\"sunrise\":[\"2026-12-17T07:15\",\"2026-12-18T07:16\"],");
            builder.Append("\"sunset\":[\"2026-12-17T16:45\",\"2026-12-18T16:45\"],");
            builder.Append("\"precipitation_sum\":[0,0]");
            builder.Append("}}");
            return builder.ToString();
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
