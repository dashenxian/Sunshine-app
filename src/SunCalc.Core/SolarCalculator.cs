using System;

namespace SunCalc.Core;

/// <summary>
/// 太阳位置记录。方位角以真北为 0°、顺时针（东 90°、南 180°、西 270°）；
/// 高度角为太阳与地平线夹角，负值表示太阳在地平线以下。
/// </summary>
public sealed record SunPosition(
    DateTimeOffset Time,
    double AzimuthDegrees,
    double ElevationDegrees,
    double DeclinationDegrees,
    double EquationOfTimeMinutes);

/// <summary>
/// NOAA 太阳位置算法（NOAA Solar Calculator 的球面天文公式实现，
/// 与 PRD 6.1 CALC-01 一致）。纯计算，不依赖网络与 UI。
///
/// 口径说明：
/// - 输入时间必须是带时区偏移的本地时间（DateTimeOffset），算法内部
///   用 UTC 算赤纬/均时差，用本地时间 + 经度算真太阳时；
/// - 北京冬至日校验：2026-12-21、39.9°N 116.4°E、UTC+8，正午高度
///   约 26.7°、日出约 7:32、日落约 16:53（见单元测试，允差 ±5 分钟）。
/// </summary>
public static class SolarCalculator
{
    private const double ZenithSunriseSunset = 90.833; // 含大气折射的民用日出/日落天顶距

    public static double Deg2Rad(double deg) => deg * Math.PI / 180.0;
    public static double Rad2Deg(double rad) => rad * 180.0 / Math.PI;

    public static double NormalizeDegrees(double deg)
    {
        var r = deg % 360.0;
        if (r < 0) r += 360.0;
        return r;
    }

    /// <summary>儒略日：以 UTC 计。2451545.0 = 2000-01-01 12:00 UTC。</summary>
    public static double ToJulianDay(DateTimeOffset utcTime)
    {
        var utc = utcTime.UtcDateTime;
        var epoch = new DateTime(2000, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        return 2451545.0 + (utc - epoch).TotalDays;
    }

    /// <summary>赤纬（度）与均时差（分钟），由儒略世纪算出。供内部与测试复用。</summary>
    public static (double DeclinationDegrees, double EquationOfTimeMinutes) DeclinationAndEquationOfTime(
        DateTimeOffset utcTime)
    {
        double julianDay = ToJulianDay(utcTime);
        double t = (julianDay - 2451545.0) / 36525.0; // 儒略世纪

        double l0 = NormalizeDegrees(280.46646 + t * (36000.76983 + t * 0.0003032));
        double m = NormalizeDegrees(357.52911 + t * (35999.05029 - 0.0001537 * t));
        double e = 0.016708634 - t * (0.000042037 + 0.0000001267 * t);

        double mRad = Deg2Rad(m);
        double c = Math.Sin(mRad) * (1.914602 - t * (0.004817 + 0.000014 * t))
                 + Math.Sin(2 * mRad) * (0.019993 - 0.000101 * t)
                 + Math.Sin(3 * mRad) * 0.000289;

        double trueLong = l0 + c;
        double omega = 125.04 - 1934.136 * t;
        double lambdaApp = trueLong - 0.00569 - 0.00478 * Math.Sin(Deg2Rad(omega));

        double epsilon0 = 23.0 + (26.0 + (21.448 - t * (46.815 + t * (0.00059 - t * 0.001813))) / 60.0) / 60.0;
        double epsilon = epsilon0 + 0.00256 * Math.Cos(Deg2Rad(omega));

        double declination = Rad2Deg(Math.Asin(Math.Sin(Deg2Rad(epsilon)) * Math.Sin(Deg2Rad(lambdaApp))));

        double varY = Math.Pow(Math.Tan(Deg2Rad(epsilon) / 2.0), 2);
        double l0Rad = Deg2Rad(l0);
        double eqTime = 4.0 * Rad2Deg(
            varY * Math.Sin(2 * l0Rad)
            - 2 * e * Math.Sin(mRad)
            + 4 * e * varY * Math.Sin(mRad) * Math.Cos(2 * l0Rad)
            - 0.5 * varY * varY * Math.Sin(4 * l0Rad)
            - 1.25 * e * e * Math.Sin(2 * mRad));

        return (declination, eqTime);
    }

    /// <summary>任意时刻的太阳方位角 / 高度角。</summary>
    public static SunPosition GetSunPosition(double latitudeDegrees, double longitudeDegrees, DateTimeOffset localTime)
    {
        if (latitudeDegrees is < -90 or > 90) throw new ArgumentOutOfRangeException(nameof(latitudeDegrees));
        if (longitudeDegrees is < -180 or > 180) throw new ArgumentOutOfRangeException(nameof(longitudeDegrees));

        var (declination, eqTime) = DeclinationAndEquationOfTime(localTime.ToUniversalTime());

        double tzHours = localTime.Offset.TotalHours;
        double localMinutes = localTime.Hour * 60.0 + localTime.Minute + localTime.Second / 60.0;
        double timeOffsetMinutes = eqTime + 4.0 * longitudeDegrees - 60.0 * tzHours;
        double trueSolarMinutes = localMinutes + timeOffsetMinutes;

        // 时角：真太阳时 720 分（12:00）时为 0°，上午为负、下午为正，归一到 [-180, 180]。
        double hourAngle = trueSolarMinutes / 4.0 + 180.0;
        hourAngle = ((hourAngle + 180.0) % 360.0 + 360.0) % 360.0 - 180.0;

        double latRad = Deg2Rad(latitudeDegrees);
        double declRad = Deg2Rad(declination);
        double haRad = Deg2Rad(hourAngle);

        double sinAltitude = Math.Sin(latRad) * Math.Sin(declRad)
                           + Math.Cos(latRad) * Math.Cos(declRad) * Math.Cos(haRad);
        sinAltitude = Math.Clamp(sinAltitude, -1.0, 1.0);
        double elevation = Rad2Deg(Math.Asin(sinAltitude));

        double azimuth;
        double cosAltitude = Math.Cos(Deg2Rad(elevation));
        if (Math.Abs(cosAltitude) < 1e-6 || Math.Abs(Math.Cos(latRad)) < 1e-9)
        {
            // 太阳在天顶附近，方位角无定义：按正午方向返回 180°（南）。
            azimuth = 180.0;
        }
        else
        {
            double cosAzimuth = (Math.Sin(declRad) - sinAltitude * Math.Sin(latRad))
                              / (cosAltitude * Math.Cos(latRad));
            cosAzimuth = Math.Clamp(cosAzimuth, -1.0, 1.0);
            azimuth = Rad2Deg(Math.Acos(cosAzimuth));
            if (hourAngle > 0) azimuth = 360.0 - azimuth;
            azimuth = NormalizeDegrees(azimuth);
        }

        return new SunPosition(localTime, azimuth, elevation, declination, eqTime);
    }

    /// <summary>
    /// 当日日出/日落/正午（本地时间）。用正午的赤纬/均时差初算，
    /// 再在日出、日落时刻各迭代一次修正，精度目标 ±2 分钟（PRD 6.5）。
    /// 极昼返回 Sunrise=null、Sunset=null 且 IsPolarDay=true；极夜反之。
    /// </summary>
    public static DayInfo GetDayInfo(double latitudeDegrees, double longitudeDegrees, DateOnly date, TimeSpan timeZoneOffset)
    {
        var noonGuess = new DateTimeOffset(date.Year, date.Month, date.Day, 12, 0, 0, timeZoneOffset);
        var (decl, eqTime) = DeclinationAndEquationOfTime(noonGuess.ToUniversalTime());

        double tzHours = timeZoneOffset.TotalHours;
        double timeOffset = eqTime + 4.0 * longitudeDegrees - 60.0 * tzHours;
        double solarNoonMinutes = 720.0 - timeOffset;

        double latRad = Deg2Rad(latitudeDegrees);
        double declRad = Deg2Rad(decl);
        double cosHa = (Math.Cos(Deg2Rad(ZenithSunriseSunset)) - Math.Sin(latRad) * Math.Sin(declRad))
                     / (Math.Cos(latRad) * Math.Cos(declRad));

        if (cosHa > 1.0)
        {
            // 太阳全天在地平线以下：极夜。
            return new DayInfo(date, null, null, noonGuess, TimeSpan.Zero, 90.0 - latitudeDegrees + decl, decl, false, true);
        }
        if (cosHa < -1.0)
        {
            // 太阳全天在地平线以上：极昼。
            return new DayInfo(date, null, null, noonGuess, TimeSpan.FromHours(24), 90.0 - latitudeDegrees + decl, decl, true, false);
        }

        double haSunrise = Rad2Deg(Math.Acos(Math.Clamp(cosHa, -1.0, 1.0)));

        // 迭代一次：在初算的日出/日落时刻重算赤纬/均时差，再算正午与时角。
        for (int i = 0; i < 2; i++)
        {
            double sunriseMinutes = solarNoonMinutes - haSunrise * 4.0;
            var sunriseGuess = new DateTimeOffset(date.Year, date.Month, date.Day, 0, 0, 0, timeZoneOffset)
                .AddMinutes(sunriseMinutes);
            var (decl2, eq2) = DeclinationAndEquationOfTime(sunriseGuess.ToUniversalTime());
            double timeOffset2 = eq2 + 4.0 * longitudeDegrees - 60.0 * tzHours;
            solarNoonMinutes = 720.0 - timeOffset2;
            double declRad2 = Deg2Rad(decl2);
            double cosHa2 = (Math.Cos(Deg2Rad(ZenithSunriseSunset)) - Math.Sin(latRad) * Math.Sin(declRad2))
                          / (Math.Cos(latRad) * Math.Cos(declRad2));
            if (cosHa2 is < -1.0 or > 1.0) break;
            haSunrise = Rad2Deg(Math.Acos(Math.Clamp(cosHa2, -1.0, 1.0)));
            decl = decl2;
        }

        var midnight = new DateTimeOffset(date.Year, date.Month, date.Day, 0, 0, 0, timeZoneOffset);
        var sunrise = midnight.AddMinutes(solarNoonMinutes - haSunrise * 4.0);
        var sunset = midnight.AddMinutes(solarNoonMinutes + haSunrise * 4.0);
        var solarNoon = midnight.AddMinutes(solarNoonMinutes);
        double noonElevation = SolarCalculator.GetSunPosition(latitudeDegrees, longitudeDegrees, solarNoon).ElevationDegrees;

        return new DayInfo(date, sunrise, sunset, solarNoon, sunset - sunrise, noonElevation, decl, false, false);
    }
}

/// <summary>一日的日出/日落/正午信息。</summary>
public sealed record DayInfo(
    DateOnly Date,
    DateTimeOffset? Sunrise,
    DateTimeOffset? Sunset,
    DateTimeOffset SolarNoon,
    TimeSpan DayLength,
    double NoonElevationDegrees,
    double DeclinationDegrees,
    bool IsPolarDay,
    bool IsPolarNight);
