using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace QandilW
{
    public sealed class OpenMeteoService
    {
        private static readonly HttpClient Client = CreateClient();
        private readonly SettingsStore _store;

        public OpenMeteoService(SettingsStore store)
        {
            _store = store ?? throw new ArgumentNullException("store");
        }

        private static HttpClient CreateClient()
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            var client = new HttpClient();
            client.Timeout = TimeSpan.FromSeconds(22);
            var assemblyVersion = typeof(OpenMeteoService).Assembly.GetName().Version;
            var versionText = assemblyVersion == null ? "1.0.0" : assemblyVersion.ToString(3);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Qandil-W/" + versionText);
            return client;
        }

        public async Task<WeatherSnapshot> FetchWeatherAsync(CityPlace city, AppSettings settings, CancellationToken cancellationToken = default)
        {
            if (city == null)
                throw new ArgumentNullException("city");
            if (settings == null)
                throw new ArgumentNullException("settings");

            var latitude = city.Latitude.ToString("0.####", CultureInfo.InvariantCulture);
            var longitude = city.Longitude.ToString("0.####", CultureInfo.InvariantCulture);
            var temperatureUnit = settings.TemperatureUnit == "f" ? "fahrenheit" : "celsius";
            var windUnit = settings.WindUnit == "ms" || settings.WindUnit == "mph" ? settings.WindUnit : "kmh";
            var precipitationUnit = settings.PrecipitationUnit == "inch" ? "inch" : "mm";
            var cacheSettings = new AppSettings
            {
                TemperatureUnit = settings.TemperatureUnit == "f" ? "f" : "c",
                WindUnit = windUnit,
                PrecipitationUnit = precipitationUnit
            };

            var url = "https://api.open-meteo.com/v1/forecast" +
                      "?latitude=" + latitude +
                      "&longitude=" + longitude +
                      "&current=temperature_2m,apparent_temperature,relative_humidity_2m,weather_code,wind_speed_10m,pressure_msl,is_day" +
                      "&hourly=temperature_2m,precipitation_probability,precipitation,weather_code" +
                      "&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max,precipitation_sum,uv_index_max,sunrise,sunset" +
                      "&temperature_unit=" + temperatureUnit +
                      "&wind_speed_unit=" + Uri.EscapeDataString(windUnit) +
                      "&precipitation_unit=" + precipitationUnit +
                      "&timezone=auto&forecast_days=7";

            try
            {
                var forecastTask = Client.GetStringAsync(url, cancellationToken);
                var airQualityTask = FetchAirQualityAsync(latitude, longitude, cancellationToken);
                await Task.WhenAll(forecastTask, airQualityTask).ConfigureAwait(false);

                var forecastJson = await forecastTask.ConfigureAwait(false);
                var airQuality = await airQualityTask.ConfigureAwait(false);
                var snapshot = ParseForecastJson(forecastJson, city, airQuality);
                try
                {
                    _store.SaveWeatherCache(city, forecastJson, airQuality, cacheSettings);
                }
                catch (Exception cacheError)
                {
                    DiagnosticLogger.Warning("Could not save the latest weather cache.", cacheError);
                    // A cache write failure must not discard a valid live forecast.
                }
                return snapshot;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // A superseded city/units request must not fall back to stale cache data.
                throw;
            }
            catch (Exception networkError)
            {
                DiagnosticLogger.Warning("Weather request failed; trying the saved cache.", networkError);
                var cached = _store.LoadWeatherCache(city, cacheSettings);
                if (cached != null)
                {
                    var snapshot = ParseForecastJson(cached.ForecastJson, city, cached.AirQuality);
                    snapshot.IsCached = true;
                    if (cached.SavedAtUnixSeconds > 0)
                        snapshot.FetchedAt = DateTimeOffset.FromUnixTimeSeconds(cached.SavedAtUnixSeconds).LocalDateTime;
                    return snapshot;
                }

                throw new InvalidOperationException(
                    networkError is HttpRequestException
                        ? "اتصال به سرویس هواشناسی برقرار نشد."
                        : "دریافت اطلاعات آب‌وهوا ناموفق بود.",
                    networkError);
            }
        }

        public async Task<List<CityPlace>> SearchCitiesAsync(string query, string language)
        {
            var clean = (query ?? "").Trim();
            if (clean.Length < 2)
                return new List<CityPlace>();

            var apiLanguage = language == "ckb" ? "en" : (language ?? "fa");
            if (apiLanguage != "fa" && apiLanguage != "ar" && apiLanguage != "en")
                apiLanguage = "en";

            var url = "https://geocoding-api.open-meteo.com/v1/search?name=" +
                      Uri.EscapeDataString(clean) +
                      "&count=10&language=" + apiLanguage + "&format=json";

            var json = await Client.GetStringAsync(url).ConfigureAwait(false);
            var root = JObject.Parse(json);
            var results = root["results"] as JArray ?? new JArray();
            var cities = new List<CityPlace>();

            foreach (var token in results)
            {
                var result = token as JObject;
                if (result == null)
                    continue;

                var name = Text(result, "name");
                var latitude = Number(result, "latitude", double.NaN);
                var longitude = Number(result, "longitude", double.NaN);
                if (string.IsNullOrWhiteSpace(name) ||
                    double.IsNaN(latitude) || double.IsNaN(longitude))
                    continue;

                var city = new CityPlace
                {
                    Id = Integer(result, "id", 0),
                    Name = name,
                    Admin1 = Text(result, "admin1"),
                    Country = Text(result, "country"),
                    Latitude = latitude,
                    Longitude = longitude
                };

                if (!cities.Any(c => c.CacheKey == city.CacheKey))
                    cities.Add(city);
            }

            return cities;
        }

        private static async Task<int?> FetchAirQualityAsync(string latitude, string longitude, CancellationToken cancellationToken)
        {
            try
            {
                var url = "https://air-quality-api.open-meteo.com/v1/air-quality" +
                          "?latitude=" + latitude +
                          "&longitude=" + longitude +
                          "&current=european_aqi&timezone=auto";
                var json = await Client.GetStringAsync(url, cancellationToken).ConfigureAwait(false);
                var root = JObject.Parse(json);
                var current = root["current"] as JObject;
                var value = Number(current, "european_aqi", double.NaN);
                return double.IsNaN(value) ? (int?)null : (int)Math.Round(value);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                // Air quality coverage is not available for every location; weather remains usable.
                return null;
            }
        }

        public static WeatherSnapshot ParseForecastJson(string json, CityPlace city, int? airQuality)
        {
            if (string.IsNullOrWhiteSpace(json))
                throw new ArgumentException("Forecast JSON cannot be empty.", "json");

            var root = JObject.Parse(json);
            if ((bool?)root["error"] == true)
                throw new InvalidOperationException(Text(root, "reason"));

            var current = root["current"] as JObject;
            var hourly = root["hourly"] as JObject;
            var daily = root["daily"] as JObject;
            if (current == null || hourly == null || daily == null)
                throw new InvalidOperationException("پاسخ سرویس هواشناسی کامل نیست.");

            var temperature = Number(current, "temperature_2m", double.NaN);
            if (double.IsNaN(temperature))
                throw new InvalidOperationException("دمای فعلی در پاسخ سرویس معتبر نیست.");

            var snapshot = new WeatherSnapshot
            {
                City = city,
                Temperature = temperature,
                FeelsLike = Number(current, "apparent_temperature", temperature),
                Humidity = (int)Math.Max(0, Math.Min(100, Math.Round(Number(current, "relative_humidity_2m", 0)))),
                WindSpeed = Math.Max(0, Number(current, "wind_speed_10m", 0)),
                Pressure = Number(current, "pressure_msl", 0),
                WeatherCode = Integer(current, "weather_code", -1),
                IsDay = Integer(current, "is_day", 1) == 1,
                CurrentTime = Text(current, "time"),
                UtcOffsetSeconds = (int)Number(root, "utc_offset_seconds", 0),
                AirQuality = airQuality,
                FetchedAt = DateTime.Now
            };

            var times = AsArray(hourly["time"]);
            var hourlyTemperatures = AsArray(hourly["temperature_2m"]);
            var probabilities = AsArray(hourly["precipitation_probability"]);
            var precipitation = AsArray(hourly["precipitation"]);
            var codes = AsArray(hourly["weather_code"]);

            var currentHour = snapshot.CurrentTime.Length >= 13
                ? snapshot.CurrentTime.Substring(0, 13)
                : DateTime.Now.ToString("yyyy-MM-ddTHH", CultureInfo.InvariantCulture);

            var startIndex = 0;
            for (var i = 0; i < times.Count; i++)
            {
                var time = TokenText(times[i]);
                if (time.Length >= 13 && string.CompareOrdinal(time.Substring(0, 13), currentHour) >= 0)
                {
                    startIndex = i;
                    break;
                }
            }

            for (var i = startIndex; i < times.Count && snapshot.Hourly.Count < 24; i++)
            {
                if (i >= hourlyTemperatures.Count || i >= probabilities.Count || i >= codes.Count)
                    break;

                var time = TokenText(times[i]);
                var temp = TokenNumber(hourlyTemperatures[i], double.NaN);
                if (time.Length < 13 || double.IsNaN(temp))
                    continue;

                snapshot.Hourly.Add(new HourForecast
                {
                    Time = time,
                    Temperature = temp,
                    RainProbability = (int)Math.Max(0, Math.Min(100, Math.Round(TokenNumber(probabilities[i], 0)))),
                    WeatherCode = (int)TokenNumber(codes[i], -1),
                    PrecipitationMm = i < precipitation.Count ? Math.Max(0, TokenNumber(precipitation[i], 0)) : 0
                });
            }

            var dates = AsArray(daily["time"]);
            var minTemps = AsArray(daily["temperature_2m_min"]);
            var maxTemps = AsArray(daily["temperature_2m_max"]);
            var rainProbabilities = AsArray(daily["precipitation_probability_max"]);
            var dayCodes = AsArray(daily["weather_code"]);
            var uvValues = AsArray(daily["uv_index_max"]);
            var sunrises = AsArray(daily["sunrise"]);
            var sunsets = AsArray(daily["sunset"]);
            var rainTotals = AsArray(daily["precipitation_sum"]);

            for (var i = 0; i < dates.Count && snapshot.Daily.Count < 7; i++)
            {
                if (i >= minTemps.Count || i >= maxTemps.Count || i >= rainProbabilities.Count || i >= dayCodes.Count)
                    break;

                var date = TokenText(dates[i]);
                if (date.Length < 10)
                    continue;

                var minimum = TokenNumber(minTemps[i], double.NaN);
                var maximum = TokenNumber(maxTemps[i], double.NaN);
                if (double.IsNaN(minimum) || double.IsNaN(maximum))
                    continue;

                snapshot.Daily.Add(new DayForecast
                {
                    Date = date,
                    MinTemperature = minimum,
                    MaxTemperature = maximum,
                    RainProbability = (int)Math.Max(0, Math.Min(100, Math.Round(TokenNumber(rainProbabilities[i], 0)))),
                    WeatherCode = (int)TokenNumber(dayCodes[i], -1),
                    UvIndex = i < uvValues.Count ? TokenNumber(uvValues[i], 0) : 0,
                    Sunrise = i < sunrises.Count ? TokenText(sunrises[i]) : "",
                    Sunset = i < sunsets.Count ? TokenText(sunsets[i]) : "",
                    PrecipitationSumMm = i < rainTotals.Count ? Math.Max(0, TokenNumber(rainTotals[i], 0)) : 0
                });
            }

            if (snapshot.Hourly.Count == 0 || snapshot.Daily.Count == 0)
                throw new InvalidOperationException("پیش‌بینی ساعتی یا روزانه از سرویس دریافت نشد.");

            return snapshot;
        }

        private static JArray AsArray(JToken value)
        {
            return value as JArray ?? new JArray();
        }

        private static string Text(JObject value, string key)
        {
            return value == null ? "" : TokenText(value[key]);
        }

        private static string TokenText(JToken value)
        {
            if (value == null || value.Type == JTokenType.Null || value.Type == JTokenType.Undefined)
                return "";
            return Convert.ToString(((JValue)value).Value, CultureInfo.InvariantCulture) ?? "";
        }

        private static int Integer(JObject value, string key, int fallback)
        {
            var number = Number(value, key, double.NaN);
            return double.IsNaN(number) ? fallback : (int)Math.Round(number);
        }

        private static double Number(JObject value, string key, double fallback)
        {
            return value == null ? fallback : TokenNumber(value[key], fallback);
        }

        private static double TokenNumber(JToken value, double fallback)
        {
            if (value == null || value.Type == JTokenType.Null || value.Type == JTokenType.Undefined)
                return fallback;

            try
            {
                var number = value.Value<double>();
                return double.IsNaN(number) || double.IsInfinity(number) ? fallback : number;
            }
            catch
            {
                return fallback;
            }
        }
    }
}
