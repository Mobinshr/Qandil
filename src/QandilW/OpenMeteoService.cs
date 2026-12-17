using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace QandilW
{
    public sealed class OpenMeteoService
    {
        private static readonly HttpClient Client = CreateClient();
        private readonly SettingsStore _store;
        private readonly JavaScriptSerializer _serializer;

        public OpenMeteoService(SettingsStore store)
        {
            _store = store;
            _serializer = new JavaScriptSerializer
            {
                MaxJsonLength = 4 * 1024 * 1024,
                RecursionLimit = 64
            };
        }

        private static HttpClient CreateClient()
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            var client = new HttpClient();
            client.Timeout = TimeSpan.FromSeconds(22);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Qandil-W/1.0.0");
            return client;
        }

        public async Task<WeatherSnapshot> FetchWeatherAsync(CityPlace city, AppSettings settings)
        {
            var latitude = city.Latitude.ToString("0.####", CultureInfo.InvariantCulture);
            var longitude = city.Longitude.ToString("0.####", CultureInfo.InvariantCulture);
            var temperatureUnit = settings.TemperatureUnit == "f" ? "fahrenheit" : "celsius";
            var windUnit = settings.WindUnit ?? "kmh";
            var precipitationUnit = settings.PrecipitationUnit == "inch" ? "inch" : "mm";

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
                var forecastJson = await Client.GetStringAsync(url).ConfigureAwait(false);
                int? airQuality = await FetchAirQualityAsync(latitude, longitude).ConfigureAwait(false);
                _store.SaveWeatherCache(city, forecastJson, airQuality);
                return ParseForecastJson(forecastJson, city, airQuality);
            }
            catch (Exception networkError)
            {
                var cached = _store.LoadWeatherCache(city);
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
            var root = AsDictionary(_serializer.DeserializeObject(json));
            var results = AsList(Get(root, "results"));
            var cities = new List<CityPlace>();

            foreach (var item in results)
            {
                var result = AsDictionary(item);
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

        private static async Task<int?> FetchAirQualityAsync(string latitude, string longitude)
        {
            try
            {
                var url = "https://air-quality-api.open-meteo.com/v1/air-quality" +
                          "?latitude=" + latitude +
                          "&longitude=" + longitude +
                          "&current=european_aqi&timezone=auto";
                var json = await Client.GetStringAsync(url).ConfigureAwait(false);
                var root = AsDictionary(new JavaScriptSerializer().DeserializeObject(json));
                var current = AsDictionary(Get(root, "current"));
                var value = Number(current, "european_aqi", double.NaN);
                return double.IsNaN(value) ? (int?)null : (int)Math.Round(value);
            }
            catch
            {
                // Air quality coverage is not available for every location; weather remains usable.
                return null;
            }
        }

        public static WeatherSnapshot ParseForecastJson(string json, CityPlace city, int? airQuality)
        {
            var serializer = new JavaScriptSerializer { MaxJsonLength = 4 * 1024 * 1024, RecursionLimit = 64 };
            var root = AsDictionary(serializer.DeserializeObject(json));
            if (Get(root, "error") is bool && (bool)Get(root, "error"))
                throw new InvalidOperationException(Text(root, "reason"));

            var current = AsDictionary(Get(root, "current"));
            var hourly = AsDictionary(Get(root, "hourly"));
            var daily = AsDictionary(Get(root, "daily"));
            if (current.Count == 0 || hourly.Count == 0 || daily.Count == 0)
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
                AirQuality = airQuality,
                FetchedAt = DateTime.Now
            };

            var times = AsList(Get(hourly, "time"));
            var hourlyTemperatures = AsList(Get(hourly, "temperature_2m"));
            var probabilities = AsList(Get(hourly, "precipitation_probability"));
            var precipitation = AsList(Get(hourly, "precipitation"));
            var codes = AsList(Get(hourly, "weather_code"));

            var currentHour = snapshot.CurrentTime.Length >= 13
                ? snapshot.CurrentTime.Substring(0, 13)
                : DateTime.Now.ToString("yyyy-MM-ddTHH", CultureInfo.InvariantCulture);

            var startIndex = 0;
            for (var i = 0; i < times.Count; i++)
            {
                var time = Convert.ToString(times[i], CultureInfo.InvariantCulture) ?? "";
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

                var time = Convert.ToString(times[i], CultureInfo.InvariantCulture) ?? "";
                var temp = ToDouble(hourlyTemperatures[i], double.NaN);
                if (time.Length < 13 || double.IsNaN(temp))
                    continue;

                snapshot.Hourly.Add(new HourForecast
                {
                    Time = time,
                    Temperature = temp,
                    RainProbability = (int)Math.Max(0, Math.Min(100, Math.Round(ToDouble(probabilities[i], 0)))),
                    WeatherCode = (int)ToDouble(codes[i], -1),
                    PrecipitationMm = i < precipitation.Count ? Math.Max(0, ToDouble(precipitation[i], 0)) : 0
                });
            }

            var dates = AsList(Get(daily, "time"));
            var minTemps = AsList(Get(daily, "temperature_2m_min"));
            var maxTemps = AsList(Get(daily, "temperature_2m_max"));
            var rainProbabilities = AsList(Get(daily, "precipitation_probability_max"));
            var dayCodes = AsList(Get(daily, "weather_code"));
            var uvValues = AsList(Get(daily, "uv_index_max"));
            var sunrises = AsList(Get(daily, "sunrise"));
            var sunsets = AsList(Get(daily, "sunset"));
            var rainTotals = AsList(Get(daily, "precipitation_sum"));

            for (var i = 0; i < dates.Count && snapshot.Daily.Count < 7; i++)
            {
                if (i >= minTemps.Count || i >= maxTemps.Count || i >= rainProbabilities.Count || i >= dayCodes.Count)
                    break;

                var date = Convert.ToString(dates[i], CultureInfo.InvariantCulture) ?? "";
                if (date.Length < 10)
                    continue;

                snapshot.Daily.Add(new DayForecast
                {
                    Date = date,
                    MinTemperature = ToDouble(minTemps[i], double.NaN),
                    MaxTemperature = ToDouble(maxTemps[i], double.NaN),
                    RainProbability = (int)Math.Max(0, Math.Min(100, Math.Round(ToDouble(rainProbabilities[i], 0)))),
                    WeatherCode = (int)ToDouble(dayCodes[i], -1),
                    UvIndex = i < uvValues.Count ? ToDouble(uvValues[i], 0) : 0,
                    Sunrise = i < sunrises.Count ? Convert.ToString(sunrises[i], CultureInfo.InvariantCulture) : "",
                    Sunset = i < sunsets.Count ? Convert.ToString(sunsets[i], CultureInfo.InvariantCulture) : "",
                    PrecipitationSumMm = i < rainTotals.Count ? Math.Max(0, ToDouble(rainTotals[i], 0)) : 0
                });
            }

            if (snapshot.Hourly.Count == 0 || snapshot.Daily.Count == 0)
                throw new InvalidOperationException("پیش‌بینی ساعتی یا روزانه از سرویس دریافت نشد.");

            return snapshot;
        }

        private static object Get(IDictionary<string, object> dictionary, string key)
        {
            object value;
            return dictionary != null && dictionary.TryGetValue(key, out value) ? value : null;
        }

        private static Dictionary<string, object> AsDictionary(object value)
        {
            return value as Dictionary<string, object> ?? new Dictionary<string, object>();
        }

        private static IList AsList(object value)
        {
            return value as IList ?? (IList)new object[0];
        }

        private static string Text(IDictionary<string, object> dictionary, string key)
        {
            return Convert.ToString(Get(dictionary, key), CultureInfo.InvariantCulture) ?? "";
        }

        private static int Integer(IDictionary<string, object> dictionary, string key, int fallback)
        {
            var number = Number(dictionary, key, double.NaN);
            return double.IsNaN(number) ? fallback : (int)Math.Round(number);
        }

        private static double Number(IDictionary<string, object> dictionary, string key, double fallback)
        {
            return ToDouble(Get(dictionary, key), fallback);
        }

        private static double ToDouble(object value, double fallback)
        {
            if (value == null)
                return fallback;

            try
            {
                var number = Convert.ToDouble(value, CultureInfo.InvariantCulture);
                return double.IsNaN(number) || double.IsInfinity(number) ? fallback : number;
            }
            catch
            {
                return fallback;
            }
        }
    }
}
