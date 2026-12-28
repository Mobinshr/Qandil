using System;
using System.Collections.Generic;
using System.Globalization;

namespace QandilW
{
    public static class Localization
    {
        private static readonly Dictionary<string, Dictionary<string, string>> Texts =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase)
            {
                ["fa"] = new Dictionary<string, string>
                {
                    ["WindowTitle"]="قندیل",
                    ["Brand"]="قندیل",
                    ["Search"]="جست‌وجوی شهر",
                    ["SearchButton"]="جست‌وجو",
                    ["Refresh"]="به‌روزرسانی",
                    ["Settings"]="تنظیمات",
                    ["ManageCities"]="مدیریت شهرها",
                    ["About"]="درباره قندیل",
                    ["CurrentWeather"]="وضعیت فعلی",
                    ["FeelsLike"]="دمای احساسی",
                    ["Humidity"]="رطوبت",
                    ["Wind"]="سرعت باد",
                    ["Pressure"]="فشار هوا",
                    ["AirQuality"]="کیفیت هوا",
                    ["AirQualityGood"]="خوب",
                    ["AirQualityFair"]="قابل قبول",
                    ["AirQualityModerate"]="متوسط",
                    ["AirQualityPoor"]="ناسالم",
                    ["AirQualityVeryPoor"]="بسیار ناسالم",
                    ["AirQualityExtremelyPoor"]="بسیار خطرناک",
                    ["SunPositionDay"]="خورشید در آسمان است",
                    ["SunPositionBeforeRise"]="پیش از طلوع خورشید",
                    ["SunPositionAfterSet"]="پس از غروب خورشید",
                    ["SunPositionNight"]="شب",
                    ["SolarPathHint"]="موقعیت خورشید در طول روز",
                    ["PrecipitationTrend"]="احتمال بارش در ۲۴ ساعت آینده",
                    ["PrecipitationTrendSubtitle"]="درصد احتمال بارش در هر ساعت",
                    ["ChartPeakSummary"]="کمینه و بیشینه دمای پیش‌بینی‌شده",
                    ["AppearanceSection"]="ظاهر و چیدمان",
                    ["WeatherUnitsSection"]="واحدها و مقادیر آب‌وهوا",
                    ["ThemeMode"]="پوسته برنامه",
                    ["ThemeSystem"]="هماهنگ با ویندوز",
                    ["ThemeLight"]="روشن",
                    ["ThemeDark"]="تاریک",
                    ["DashboardDensity"]="تراکم داشبورد",
                    ["DensityComfortable"]="راحت",
                    ["DensityCompact"]="فشرده",
                    ["ForecastSection"]="نمایش پیش‌بینی",
                    ["ChartRange"]="بازه نمودار",
                    ["Hours12"]="۱۲ ساعت",
                    ["Hours24"]="۲۴ ساعت",
                    ["ShowPrecipitationChart"]="نمایش نمودار احتمال بارش",
                    ["DataSection"]="داده و به‌روزرسانی",
                    ["Hourly"]="پیش‌بینی ساعت‌های آینده",
                    ["TemperatureTrend"]="روند دما در ۲۴ ساعت آینده",
                    ["SunDetails"]="جزئیات خورشید",
                    ["Next24Hours"]="۲۴ ساعت آینده",
                    ["ChartSubtitle"]="بر پایهٔ پیش‌بینی ساعتی",
                    ["ChartSummary"]="کمینه و بیشینهٔ بازهٔ انتخاب‌شده",
                    ["Weekly"]="پیش‌بینی هفت‌روزه",
                    ["Sunrise"]="طلوع خورشید",
                    ["Sunset"]="غروب خورشید",
                    ["UV"]="شاخص فرابنفش",
                    ["Rain"]="احتمال بارش",
                    ["Loading"]="در حال دریافت اطلاعات هوا...",
                    ["Ready"]="اطلاعات آب‌وهوا به‌روز شد",
                    ["Day"]="روز",
                    ["Night"]="شب",
                    ["Offline"]="اتصال برقرار نیست؛ آخرین اطلاعات ذخیره‌شده نمایش داده می‌شود",
                    ["NoData"]="اطلاعاتی برای نمایش وجود ندارد",
                    ["SearchHint"]="نام شهر را به فارسی یا انگلیسی وارد کن",
                    ["NoResults"]="شهری پیدا نشد",
                    ["SavedCities"]="شهرهای ذخیره‌شده",
                    ["RemoveCity"]="حذف شهر انتخاب‌شده",
                    ["Language"]="زبان برنامه",
                    ["TemperatureUnit"]="واحد دما",
                    ["WindUnit"]="واحد باد",
                    ["PrecipitationUnit"]="واحد بارش",
                    ["PressureUnit"]="واحد فشار",
                    ["RefreshInterval"]="فاصلهٔ به‌روزرسانی",
                    ["Save"]="ذخیره تنظیمات",
                    ["Close"]="بستن",
                    ["AboutText"]="قندیل برای ویندوز\nنسخهٔ دسکتاپ قندیل\nساخته شده توسط mobin\nهواشناسی: Open-Meteo\nکیفیت هوا: CAMS ENSEMBLE",
                    ["Version"]="نسخه",
                    ["Source"]="Open-Meteo · CAMS ENSEMBLE",
                    ["SourceLinkFailed"]="باز کردن پیوند منبع ممکن نشد.",
                    ["ShowWidget"]="نمایش ویجت دسکتاپ",["HideWidget"]="بستن ویجت دسکتاپ",["WidgetTitle"]="آب‌وهوای دسکتاپ",["OpenMain"]="باز کردن قندیل",["CheckUpdates"]="بررسی به‌روزرسانی",["UpdateDialogTitle"]="به‌روزرسانی قندیل",["CurrentVersion"]="نسخهٔ فعلی",["LatestVersion"]="نسخهٔ جدید",["ReleaseNotes"]="تغییرات نسخه",["DownloadUpdate"]="دریافت به‌روزرسانی",["InstallUpdate"]="نصب و راه‌اندازی مجدد",["InstallingUpdate"]="در حال نصب به‌روزرسانی...",["CheckingUpdates"]="در حال بررسی نسخهٔ جدید...",["UpdateAvailable"]="نسخهٔ جدیدی از قندیل در دسترس است.",["UpdateAvailableHint"]="برای دریافت نسخهٔ جدید، دکمهٔ این نوار را بزن.",["NoUpdates"]="برنامه به‌روز است.",["NoOfficialRelease"]="هنوز نسخهٔ رسمی جدیدی منتشر نشده است.",["UpdateCheckFailed"]="بررسی نسخهٔ جدید ناموفق بود." ,["UpdateCheckRetryHint"]="برای تلاش دوباره، دکمهٔ «بررسی به‌روزرسانی» را بزن.",["DownloadingUpdate"]="در حال دریافت نصاب...",["UpdateDownloaded"]="دانلود کامل شد؛ برای نصب ادامه بده.",["UpdateDownloadFailed"]="دریافت به‌روزرسانی ناموفق بود.",["UpdateInstallFailed"]="اجرای نصب‌کننده ممکن نشد.",["UpdateInstallRetryHint"]="برای تلاش دوباره، دکمهٔ بررسی به‌روزرسانی را بزن.",["NoReleaseNotes"]="یادداشت تغییری برای این نسخه ثبت نشده است.",["WidgetUnavailable"]="هنوز اطلاعاتی دریافت نشده است.",["UpdatedAt"]="به‌روزرسانی",
                    ["Author"]="ساخته شده توسط mobin",
                    ["LastUpdated"]="آخرین به‌روزرسانی",
                    ["CityLimit"]="حداکثر 12 شهر قابل ذخیره است",
                    ["CityRemoved"]="شهر از فهرست حذف شد",
                    ["CannotRemoveLastCity"]="حداقل باید یک شهر در فهرست باقی بماند.",
                    ["SearchFailed"]="جست‌وجوی شهر انجام نشد؛ اتصال اینترنت را بررسی کن",
                    ["WeatherFailed"]="دریافت اطلاعات هوا انجام نشد",
                    ["Cached"]="نمایش آخرین دادهٔ ذخیره‌شده",
                    ["Now"]="اکنون",
                    ["Today"]="امروز",
                    ["Tomorrow"]="فردا",
                    ["Celsius"]="سلسیوس",
                    ["Fahrenheit"]="فارنهایت",
                    ["Kmh"]="کیلومتر بر ساعت",
                    ["Ms"]="متر بر ثانیه",
                    ["Mph"]="مایل بر ساعت",
                    ["Millimeter"]="میلی‌متر",
                    ["Inch"]="اینچ",
                    ["Hpa"]="هکتوپاسکال",
                    ["Inhg"]="اینچ جیوه",
                    ["Minute5"]="5 دقیقه",
                    ["Minute10"]="10 دقیقه",
                    ["Minute15"]="15 دقیقه",
                    ["Minute30"]="30 دقیقه",
                    ["Minute60"]="۶۰ دقیقه"
                },
                ["en"] = new Dictionary<string, string>
                {
                    ["WindowTitle"]="Qandil",
                    ["Brand"]="Qandil",
                    ["Search"]="Search city",
                    ["SearchButton"]="Search",
                    ["Refresh"]="Refresh",
                    ["Settings"]="Settings",
                    ["ManageCities"]="Manage cities",
                    ["About"]="About Qandil",
                    ["CurrentWeather"]="Current weather",
                    ["FeelsLike"]="Feels like",
                    ["Humidity"]="Humidity",
                    ["Wind"]="Wind speed",
                    ["Pressure"]="Pressure",
                    ["AirQuality"]="Air quality",
                    ["AirQualityGood"]="Good",
                    ["AirQualityFair"]="Fair",
                    ["AirQualityModerate"]="Moderate",
                    ["AirQualityPoor"]="Poor",
                    ["AirQualityVeryPoor"]="Very poor",
                    ["AirQualityExtremelyPoor"]="Extremely poor",
                    ["SunPositionDay"]="The sun is above the horizon",
                    ["SunPositionBeforeRise"]="Before sunrise",
                    ["SunPositionAfterSet"]="After sunset",
                    ["SunPositionNight"]="Night",
                    ["SolarPathHint"]="Sun position throughout the day",
                    ["PrecipitationTrend"]="Rain probability · next 24 hours",
                    ["PrecipitationTrendSubtitle"]="Hourly chance of precipitation",
                    ["ChartPeakSummary"]="Forecast minimum and maximum",
                    ["AppearanceSection"]="Appearance and layout",
                    ["WeatherUnitsSection"]="Weather units",
                    ["ThemeMode"]="App theme",
                    ["ThemeSystem"]="Follow Windows",
                    ["ThemeLight"]="Light",
                    ["ThemeDark"]="Dark",
                    ["DashboardDensity"]="Dashboard density",
                    ["DensityComfortable"]="Comfortable",
                    ["DensityCompact"]="Compact",
                    ["ForecastSection"]="Forecast display",
                    ["ChartRange"]="Chart range",
                    ["Hours12"]="12 hours",
                    ["Hours24"]="24 hours",
                    ["ShowPrecipitationChart"]="Show precipitation chart",
                    ["DataSection"]="Data and updates",
                    ["Hourly"]="Hourly forecast",
                    ["TemperatureTrend"]="Temperature trend · next 24 hours",
                    ["SunDetails"]="Sun details",
                    ["Next24Hours"]="Next 24 hours",
                    ["ChartSubtitle"]="Based on hourly forecast",
                    ["ChartSummary"]="Minimum and maximum for selected range",
                    ["Weekly"]="7-day forecast",
                    ["Sunrise"]="Sunrise",
                    ["Sunset"]="Sunset",
                    ["UV"]="UV index",
                    ["Rain"]="Rain chance",
                    ["Loading"]="Loading weather data...",
                    ["Ready"]="Weather data updated",
                    ["Day"]="Day",
                    ["Night"]="Night",
                    ["Offline"]="Offline; showing the latest saved data",
                    ["NoData"]="No data to display",
                    ["SearchHint"]="Enter a city name",
                    ["NoResults"]="No cities found",
                    ["SavedCities"]="Saved cities",
                    ["RemoveCity"]="Remove selected city",
                    ["Language"]="App language",
                    ["TemperatureUnit"]="Temperature unit",
                    ["WindUnit"]="Wind unit",
                    ["PrecipitationUnit"]="Precipitation unit",
                    ["PressureUnit"]="Pressure unit",
                    ["RefreshInterval"]="Refresh interval",
                    ["Save"]="Save settings",
                    ["Close"]="Close",
                    ["AboutText"]="Qandil for Windows\nDesktop edition of Qandil\nMade by mobin\nWeather: Open-Meteo\nAir quality: CAMS ENSEMBLE",
                    ["Version"]="Version",
                    ["Source"]="Open-Meteo · CAMS ENSEMBLE",
                    ["SourceLinkFailed"]="Could not open the source link.",
                    ["ShowWidget"]="Show desktop widget",["HideWidget"]="Close desktop widget",["WidgetTitle"]="Desktop weather",["OpenMain"]="Open Qandil",["CheckUpdates"]="Check for updates",["UpdateDialogTitle"]="Qandil update",["CurrentVersion"]="Current version",["LatestVersion"]="New version",["ReleaseNotes"]="Release notes",["DownloadUpdate"]="Download update",["InstallUpdate"]="Install and restart",["InstallingUpdate"]="Installing update...",["CheckingUpdates"]="Checking for updates...",["UpdateAvailable"]="A new Qandil update is available.",["UpdateAvailableHint"]="A new version is available. Use this banner to download it.",["NoUpdates"]="Qandil is up to date.",["NoOfficialRelease"]="No official release has been published yet.",["UpdateCheckFailed"]="The update check failed." ,[ "UpdateCheckRetryHint" ]="Select Check for updates to try again.",["DownloadingUpdate"]="Downloading installer...",["UpdateDownloaded"]="Download complete. Continue to install.",["UpdateDownloadFailed"]="The update could not be downloaded.",["UpdateInstallFailed"]="The installer could not be started.",["UpdateInstallRetryHint"]="Select Check for updates to try the installation again.",["NoReleaseNotes"]="No release notes were provided.",["WidgetUnavailable"]="Weather data is not available yet.",["UpdatedAt"]="Updated",
                    ["Author"]="Made by mobin",
                    ["LastUpdated"]="Last updated",
                    ["CityLimit"]="You can save up to 12 cities",
                    ["CityRemoved"]="City removed",
                    ["CannotRemoveLastCity"]="At least one city must remain in the list.",
                    ["SearchFailed"]="City search failed. Check your internet connection.",
                    ["WeatherFailed"]="Weather data could not be loaded",
                    ["Cached"]="Showing the latest cached data",
                    ["Now"]="Now",
                    ["Today"]="Today",
                    ["Tomorrow"]="Tomorrow",
                    ["Celsius"]="Celsius",
                    ["Fahrenheit"]="Fahrenheit",
                    ["Kmh"]="km/h",
                    ["Ms"]="m/s",
                    ["Mph"]="mph",
                    ["Millimeter"]="Millimetres",
                    ["Inch"]="Inches",
                    ["Hpa"]="hPa",
                    ["Inhg"]="inHg",
                    ["Minute5"]="5 minutes",
                    ["Minute10"]="10 minutes",
                    ["Minute15"]="15 minutes",
                    ["Minute30"]="30 minutes",
                    ["Minute60"]="60 minutes"
                },
                ["ar"] = new Dictionary<string, string>
                {
                    ["WindowTitle"]="قنديل",
                    ["Brand"]="قنديل",
                    ["Search"]="ابحث عن مدينة",
                    ["SearchButton"]="بحث",
                    ["Refresh"]="تحديث",
                    ["Settings"]="الإعدادات",
                    ["ManageCities"]="إدارة المدن",
                    ["About"]="حول قنديل",
                    ["CurrentWeather"]="الطقس الحالي",
                    ["FeelsLike"]="المحسوسة",
                    ["Humidity"]="الرطوبة",
                    ["Wind"]="سرعة الرياح",
                    ["Pressure"]="الضغط",
                    ["AirQuality"]="جودة الهواء",
                    ["AirQualityGood"]="جيدة",
                    ["AirQualityFair"]="مقبولة",
                    ["AirQualityModerate"]="متوسطة",
                    ["AirQualityPoor"]="سيئة",
                    ["AirQualityVeryPoor"]="سيئة جدًا",
                    ["AirQualityExtremelyPoor"]="سيئة للغاية",
                    ["SunPositionDay"]="الشمس فوق الأفق",
                    ["SunPositionBeforeRise"]="قبل شروق الشمس",
                    ["SunPositionAfterSet"]="بعد غروب الشمس",
                    ["SunPositionNight"]="ليل",
                    ["SolarPathHint"]="موضع الشمس خلال اليوم",
                    ["PrecipitationTrend"]="احتمال الهطول خلال 24 ساعة",
                    ["PrecipitationTrendSubtitle"]="احتمال الهطول لكل ساعة",
                    ["ChartPeakSummary"]="أدنى وأعلى درجة متوقعة",
                    ["AppearanceSection"]="المظهر والتخطيط",
                    ["WeatherUnitsSection"]="وحدات الطقس",
                    ["ThemeMode"]="مظهر التطبيق",
                    ["ThemeSystem"]="مطابقة Windows",
                    ["ThemeLight"]="فاتح",
                    ["ThemeDark"]="داكن",
                    ["DashboardDensity"]="كثافة لوحة المعلومات",
                    ["DensityComfortable"]="مريح",
                    ["DensityCompact"]="مضغوط",
                    ["ForecastSection"]="عرض التوقعات",
                    ["ChartRange"]="نطاق الرسم البياني",
                    ["Hours12"]="12 ساعة",
                    ["Hours24"]="24 ساعة",
                    ["ShowPrecipitationChart"]="عرض مخطط احتمال الهطول",
                    ["DataSection"]="البيانات والتحديثات",
                    ["Hourly"]="التوقعات بالساعة",
                    ["TemperatureTrend"]="اتجاه درجات الحرارة خلال 24 ساعة",
                    ["SunDetails"]="تفاصيل الشمس",
                    ["Next24Hours"]="الساعات الـ24 القادمة",
                    ["ChartSubtitle"]="استنادًا إلى التوقعات بالساعة",
                    ["ChartSummary"]="الحد الأدنى والأعلى للنطاق المحدد",
                    ["Weekly"]="توقعات 7 أيام",
                    ["Sunrise"]="الشروق",
                    ["Sunset"]="الغروب",
                    ["UV"]="مؤشر الأشعة فوق البنفسجية",
                    ["Rain"]="احتمال المطر",
                    ["Loading"]="جارٍ تحميل بيانات الطقس...",
                    ["Ready"]="تم تحديث بيانات الطقس",
                    ["Day"]="نهار",
                    ["Night"]="ليل",
                    ["Offline"]="غير متصل؛ يتم عرض آخر بيانات محفوظة",
                    ["NoData"]="لا توجد بيانات للعرض",
                    ["SearchHint"]="أدخل اسم المدينة",
                    ["NoResults"]="لم يتم العثور على مدن",
                    ["SavedCities"]="المدن المحفوظة",
                    ["RemoveCity"]="إزالة المدينة المحددة",
                    ["Language"]="لغة التطبيق",
                    ["TemperatureUnit"]="وحدة الحرارة",
                    ["WindUnit"]="وحدة الرياح",
                    ["PrecipitationUnit"]="وحدة الهطول",
                    ["PressureUnit"]="وحدة الضغط",
                    ["RefreshInterval"]="فاصل التحديث",
                    ["Save"]="حفظ الإعدادات",
                    ["Close"]="إغلاق",
                    ["AboutText"]="قنديل لنظام Windows\nنسخة سطح المكتب من قنديل\nصنع بواسطة mobin\nالطقس: Open-Meteo\nجودة الهواء: CAMS ENSEMBLE",
                    ["Version"]="الإصدار",
                    ["Source"]="Open-Meteo · CAMS ENSEMBLE",
                    ["SourceLinkFailed"]="تعذر فتح رابط المصدر.",
                    ["ShowWidget"]="إظهار أداة الطقس على سطح المكتب",["HideWidget"]="إغلاق أداة سطح المكتب",["WidgetTitle"]="طقس سطح المكتب",["OpenMain"]="فتح قنديل",["CheckUpdates"]="التحقق من التحديثات",["UpdateDialogTitle"]="تحديث قنديل",["CurrentVersion"]="الإصدار الحالي",["LatestVersion"]="الإصدار الجديد",["ReleaseNotes"]="ملاحظات الإصدار",["DownloadUpdate"]="تنزيل التحديث",["InstallUpdate"]="التثبيت وإعادة التشغيل",["InstallingUpdate"]="جارٍ تثبيت التحديث...",["CheckingUpdates"]="جارٍ البحث عن تحديث...",["UpdateAvailable"]="يتوفر تحديث جديد لقنديل.",["UpdateAvailableHint"]="يتوفر إصدار جديد. استخدم هذا الشريط لتنزيله.",["NoUpdates"]="قنديل محدّث بالفعل.",["NoOfficialRelease"]="لم يتم نشر إصدار رسمي جديد بعد.",["UpdateCheckFailed"]="فشل التحقق من وجود تحديث." ,[ "UpdateCheckRetryHint" ]="اضغط على زر التحقق من التحديثات للمحاولة مرة أخرى.",["DownloadingUpdate"]="جارٍ تنزيل ملف التثبيت...",["UpdateDownloaded"]="اكتمل التنزيل. تابع التثبيت.",["UpdateDownloadFailed"]="تعذر تنزيل التحديث.",["UpdateInstallFailed"]="تعذر تشغيل برنامج التثبيت.",["UpdateInstallRetryHint"]="اضغط على التحقق من التحديثات للمحاولة مرة أخرى.",["NoReleaseNotes"]="لا توجد ملاحظات لهذا الإصدار.",["WidgetUnavailable"]="بيانات الطقس غير متاحة بعد.",["UpdatedAt"]="آخر تحديث",
                    ["Author"]="صنع بواسطة mobin",
                    ["LastUpdated"]="آخر تحديث",
                    ["CityLimit"]="يمكن حفظ 12 مدينة كحد أقصى",
                    ["CityRemoved"]="تمت إزالة المدينة",
                    ["CannotRemoveLastCity"]="يجب الاحتفاظ بمدينة واحدة على الأقل في القائمة.",
                    ["SearchFailed"]="تعذر البحث عن المدينة. تحقق من اتصال الإنترنت.",
                    ["WeatherFailed"]="تعذر تحميل بيانات الطقس",
                    ["Cached"]="يتم عرض آخر بيانات محفوظة",
                    ["Now"]="الآن",
                    ["Today"]="اليوم",
                    ["Tomorrow"]="غدًا",
                    ["Celsius"]="مئوية",
                    ["Fahrenheit"]="فهرنهايت",
                    ["Kmh"]="كم/س",
                    ["Ms"]="م/ث",
                    ["Mph"]="ميل/س",
                    ["Millimeter"]="ملليمتر",
                    ["Inch"]="بوصة",
                    ["Hpa"]="هكتوباسكال",
                    ["Inhg"]="بوصة زئبق",
                    ["Minute5"]="5 دقائق",
                    ["Minute10"]="10 دقائق",
                    ["Minute15"]="15 دقيقة",
                    ["Minute30"]="30 دقيقة",
                    ["Minute60"]="60 دقيقة"
                },
                ["ckb"] = new Dictionary<string, string>
                {
                    ["WindowTitle"]="قەندیل",
                    ["Brand"]="قەندیل",
                    ["Search"]="گەڕان بۆ شار",
                    ["SearchButton"]="گەڕان",
                    ["Refresh"]="نوێکردنەوە",
                    ["Settings"]="ڕێکخستنەکان",
                    ["ManageCities"]="بەڕێوەبردنی شارەکان",
                    ["About"]="دەربارەی قەندیل",
                    ["CurrentWeather"]="کەشوهەوای ئێستا",
                    ["FeelsLike"]="هەستی پێدەکرێت",
                    ["Humidity"]="شێ",
                    ["Wind"]="خێرایی با",
                    ["Pressure"]="فشاری هەوا",
                    ["AirQuality"]="کوالێتی هەوا",
                    ["AirQualityGood"]="باش",
                    ["AirQualityFair"]="گونجاو",
                    ["AirQualityModerate"]="مامناوەند",
                    ["AirQualityPoor"]="خراپ",
                    ["AirQualityVeryPoor"]="زۆر خراپ",
                    ["AirQualityExtremelyPoor"]="زۆر مەترسیدار",
                    ["SunPositionDay"]="خۆر لە ئاسماندایە",
                    ["SunPositionBeforeRise"]="پێش هەڵاتنی خۆر",
                    ["SunPositionAfterSet"]="دوای ئاوابوونی خۆر",
                    ["SunPositionNight"]="شەو",
                    ["SolarPathHint"]="شوێنی خۆر لە درێژایی ڕۆژدا",
                    ["PrecipitationTrend"]="ئەگەری باران لە ٢٤ کاتژمێری داهاتوودا",
                    ["PrecipitationTrendSubtitle"]="ئەگەری بارین بۆ هەر کاتژمێرێک",
                    ["ChartPeakSummary"]="کەمترین و زۆرترین پلەی گەرمی",
                    ["AppearanceSection"]="ڕووکار و ڕێکخستن",
                    ["WeatherUnitsSection"]="یەکەکانی کەشوهەوا",
                    ["ThemeMode"]="ڕووکاری بەرنامە",
                    ["ThemeSystem"]="هاوتای ویندۆز",
                    ["ThemeLight"]="ڕووناک",
                    ["ThemeDark"]="تاریک",
                    ["DashboardDensity"]="چڕی داشبۆرد",
                    ["DensityComfortable"]="ئاسوودە",
                    ["DensityCompact"]="کورتکراوە",
                    ["ForecastSection"]="پیشاندانی پێشبینی",
                    ["ChartRange"]="ماوەی هێڵکاری",
                    ["Hours12"]="١٢ کاتژمێر",
                    ["Hours24"]="٢٤ کاتژمێر",
                    ["ShowPrecipitationChart"]="پیشاندانی هێڵکاری ئەگەری باران",
                    ["DataSection"]="داتا و نوێکردنەوە",
                    ["Hourly"]="پێشبینی کاتژمێری",
                    ["TemperatureTrend"]="گۆڕانی پلەی گەرمی لە ٢٤ کاتژمێری داهاتوودا",
                    ["SunDetails"]="وردەکارییەکانی خۆر",
                    ["Next24Hours"]="٢٤ کاتژمێری داهاتوو",
                    ["ChartSubtitle"]="لەسەر بنەمای پێشبینی کاتژمێری",
                    ["ChartSummary"]="کەمترین و زۆرترین بۆ ماوەی دیاریکراو",
                    ["Weekly"]="پێشبینی 7 ڕۆژ",
                    ["Sunrise"]="هەڵاتنی خۆر",
                    ["Sunset"]="ئاوابوونی خۆر",
                    ["UV"]="پێوەری UV",
                    ["Rain"]="ئەگەری باران",
                    ["Loading"]="زانیاریی کەشوهەوا وەردەگیرێت...",
                    ["Ready"]="زانیاریی کەشوهەوا نوێکرایەوە",
                    ["Day"]="ڕۆژ",
                    ["Night"]="شەو",
                    ["Offline"]="پەیوەندی نییە؛ دوا زانیاریی پاشەکەوتکراو پیشان دەدرێت",
                    ["NoData"]="هیچ زانیارییەک بۆ پیشاندان نییە",
                    ["SearchHint"]="ناوی شار بنووسە",
                    ["NoResults"]="هیچ شارێک نەدۆزرایەوە",
                    ["SavedCities"]="شارە پاشەکەوتکراوەکان",
                    ["RemoveCity"]="سڕینەوەی شاری دیاریکراو",
                    ["Language"]="زمانی بەرنامە",
                    ["TemperatureUnit"]="یەکەی پلەی گەرمی",
                    ["WindUnit"]="یەکەی با",
                    ["PrecipitationUnit"]="یەکەی بارانبارین",
                    ["PressureUnit"]="یەکەی فشار",
                    ["RefreshInterval"]="ماوەی نوێکردنەوە",
                    ["Save"]="پاشەکەوتکردنی ڕێکخستنەکان",
                    ["Close"]="داخستن",
                    ["AboutText"]="قەندیل بۆ Windows\nوەشانی دێسکتۆپی قەندیل\nدروستکراوە لەلایەن mobin\nکەشوهەوا: Open-Meteo\nکوالێتی هەوا: CAMS ENSEMBLE",
                    ["Version"]="وەشان",
                    ["Source"]="Open-Meteo · CAMS ENSEMBLE",
                    ["SourceLinkFailed"]="نەتوانرا بەستەری سەرچاوە بکرێتەوە.",
                    ["ShowWidget"]="پیشاندانی ویجتی سەر مێز",["HideWidget"]="داخستنی ویجتی سەر مێز",["WidgetTitle"]="کەشوهەوای سەر مێز",["OpenMain"]="کردنەوەی قەندیل",["CheckUpdates"]="پشکنینی نوێکردنەوە",["UpdateDialogTitle"]="نوێکردنەوەی قەندیل",["CurrentVersion"]="وەشانی ئێستا",["LatestVersion"]="وەشانی نوێ",["ReleaseNotes"]="گۆڕانکارییەکانی وەشان",["DownloadUpdate"]="داگرتنی نوێکردنەوە",["InstallUpdate"]="دامەزراندن و دەستپێکردنەوە",["InstallingUpdate"]="نوێکردنەوە دادەمەزرێت...",["CheckingUpdates"]="بەدوای وەشانی نوێدا دەگەڕێت...",["UpdateAvailable"]="وەشانێکی نوێی قەندیل بەردەستە.",["UpdateAvailableHint"]="وەشانێکی نوێ بەردەستە؛ بۆ داگرتنی دوگمەی ئەم نوارە بەکاربهێنە.",["NoUpdates"]="قەندیل نوێترین وەشانە.",["NoOfficialRelease"]="هێشتا هیچ وەشانی فەرمییەکی نوێ بڵاونەکراوەتەوە.",["UpdateCheckFailed"]="پشکنینی وەشانی نوێ سەرکەوتوو نەبوو." ,[ "UpdateCheckRetryHint" ]="بۆ هەوڵدانەوە، دوگمەی پشکنینی نوێکردنەوە هەڵبژێرە.",["DownloadingUpdate"]="دامەزرێنەر دادەبەزێت...",["UpdateDownloaded"]="داگرتن تەواو بوو؛ بۆ دامەزراندن بەردەوام بە.",["UpdateDownloadFailed"]="داگرتنی نوێکردنەوە سەرکەوتوو نەبوو.",["UpdateInstallFailed"]="نەتوانرا دامەزرێنەر دەستپێبکرێت.",["UpdateInstallRetryHint"]="بۆ هەوڵدانەوە دووبارە، پشکنینی نوێکردنەوە هەڵبژێرە.",["NoReleaseNotes"]="هیچ تێبینییەک بۆ ئەم وەشانە نەنووسراوە.",["WidgetUnavailable"]="هێشتا زانیاریی کەشوهەوا بەردەست نییە.",["UpdatedAt"]="نوێکراوەتەوە",
                    ["Author"]="دروستکراوە لەلایەن mobin",
                    ["LastUpdated"]="دوایین نوێکردنەوە",
                    ["CityLimit"]="تا 12 شار دەتوانرێت پاشەکەوت بکرێت",
                    ["CityRemoved"]="شارەکە سڕایەوە",
                    ["CannotRemoveLastCity"]="دەبێت لانیکەم یەک شار لە لیستەکەدا بمێنێتەوە.",
                    ["SearchFailed"]="گەڕانی شار سەرکەوتوو نەبوو؛ پەیوەندی ئینتەرنێت بپشکنە",
                    ["WeatherFailed"]="زانیاریی کەشوهەوا وەرنەگیرا",
                    ["Cached"]="دوا زانیاریی پاشەکەوتکراو پیشان دەدرێت",
                    ["Now"]="ئێستا",
                    ["Today"]="ئەمڕۆ",
                    ["Tomorrow"]="سبەی",
                    ["Celsius"]="سیلیزی",
                    ["Fahrenheit"]="فاهەنهایت",
                    ["Kmh"]="کم/کاتژمێر",
                    ["Ms"]="م/چرکە",
                    ["Mph"]="مایل/کاتژمێر",
                    ["Millimeter"]="مللیمەتر",
                    ["Inch"]="ئینچ",
                    ["Hpa"]="hPa",
                    ["Inhg"]="inHg",
                    ["Minute5"]="5 خولەک",
                    ["Minute10"]="10 خولەک",
                    ["Minute15"]="15 خولەک",
                    ["Minute30"]="30 خولەک",
                    ["Minute60"]="٦٠ خولەک"
                }
            };

        public static string Get(string language, string key)
        {
            Dictionary<string, string> table;
            if (!Texts.TryGetValue(language ?? "fa", out table))
                table = Texts["fa"];

            string value;
            if (table.TryGetValue(key, out value))
                return value;

            return Texts["fa"].TryGetValue(key, out value) ? value : key;
        }

        public static bool IsRightToLeft(string language)
        {
            return language != "en";
        }

        public static CultureInfo Culture(string language)
        {
            switch (language)
            {
                case "en": return CultureInfo.GetCultureInfo("en-US");
                case "ar": return CultureInfo.GetCultureInfo("ar-SA");
                case "ckb": return CultureInfo.GetCultureInfo("ku-Arab-IQ");
                default: return CultureInfo.GetCultureInfo("fa-IR");
            }
        }

        public static string DayName(DateTime date, string language)
        {
            var day = (int)date.DayOfWeek;
            var fa = new[] { "یکشنبه", "دوشنبه", "سه‌شنبه", "چهارشنبه", "پنجشنبه", "جمعه", "شنبه" };
            var en = new[] { "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday" };
            var ar = new[] { "الأحد", "الاثنين", "الثلاثاء", "الأربعاء", "الخميس", "الجمعة", "السبت" };
            var ckb = new[] { "یەکشەممە", "دووشەممە", "سێشەممە", "چوارشەممە", "پێنجشەممە", "هەینی", "شەممە" };
            switch (language)
            {
                case "en": return en[day];
                case "ar": return ar[day];
                case "ckb": return ckb[day];
                default: return fa[day];
            }
        }

        public static WeatherCondition Condition(int code, bool isDay)
        {
            switch (code)
            {
                case 0:
                    return C(isDay ? "☀️" : "🌙", "آسمان صاف", "Clear sky", "سماء صافية", "ئاسمان ڕوون");
                case 1:
                    return C(isDay ? "🌤️" : "🌙", "عمدتاً صاف", "Mainly clear", "صحو غالبًا", "زۆربەی ئاسمان ڕوونە");
                case 2:
                    return C("⛅", "نیمه‌ابری", "Partly cloudy", "غائم جزئيًا", "نیوە هەوری");
                case 3:
                    return C("☁️", "ابری", "Overcast", "غائم", "هەوراو");
                case 45:
                case 48:
                    return C("🌫️", "مه‌آلود", "Fog", "ضباب", "تەمی هەیە");
                case 51:
                case 53:
                case 55:
                    return C("🌦️", "نم‌نم باران", "Drizzle", "رذاذ", "بارانی سووک");
                case 56:
                case 57:
                    return C("🌧️", "نم‌نم باران یخ‌زن", "Freezing drizzle", "رذاذ متجمد", "بارانی سەرمازا");
                case 61:
                case 63:
                    return C("🌧️", "باران", "Rain", "مطر", "باران");
                case 65:
                    return C("🌧️", "باران شدید", "Heavy rain", "مطر غزير", "بارانی توند");
                case 66:
                case 67:
                    return C("🌧️", "باران یخ‌زن", "Freezing rain", "مطر متجمد", "بارانی سەرمازا");
                case 71:
                case 73:
                    return C("🌨️", "بارش برف", "Snow fall", "تساقط الثلوج", "بارینی بەفر");
                case 75:
                    return C("❄️", "برف شدید", "Heavy snow", "ثلوج كثيفة", "بەفری توند");
                case 77:
                    return C("❄️", "دانه‌های برف", "Snow grains", "حبيبات ثلجية", "دەنکە بەفر");
                case 80:
                case 81:
                    return C("🌦️", "رگبار باران", "Rain showers", "زخات مطر", "بارانی لەناکاو");
                case 82:
                    return C("⛈️", "رگبار شدید", "Violent rain showers", "زخات مطر شديدة", "بارانی زۆر توند");
                case 85:
                case 86:
                    return C("🌨️", "رگبار برف", "Snow showers", "زخات ثلجية", "بەفری لەناکاو");
                case 95:
                    return C("⛈️", "رعدوبرق", "Thunderstorm", "عاصفة رعدية", "هەورە و برووسکە");
                case 96:
                case 99:
                    return C("⛈️", "رعدوبرق و تگرگ", "Thunderstorm with hail", "عاصفة رعدية مع برد", "هەورە و برووسکە و تەرگ");
                default:
                    return C("🌡️", "وضعیت نامشخص", "Unknown conditions", "حالة غير معروفة", "دۆخی نەناسراو");
            }
        }

        private static WeatherCondition C(string icon, string fa, string en, string ar, string ckb)
        {
            return new WeatherCondition { Icon = icon, Persian = fa, English = en, Arabic = ar, Sorani = ckb };
        }
    }
}
