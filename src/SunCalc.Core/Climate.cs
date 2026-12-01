using System;
using System.Collections.Generic;
using System.Linq;

namespace SunCalc.Core;

/// <summary>
/// 内置日照基线表 v0.1（PRD 附录 D）。
/// 定位：先有一个基本正确的量级，发现问题再修正；联网后被 Open-Meteo
/// 历史 sunshine_duration 近 5–10 年逐月均值覆盖（PRD FR-CLI-01）。
/// 等级：A 长期气候均值 / B 统计局年鉴样本 / C 邻近近似。
/// 来源：国家统计局主要城市日照时数年鉴表（含 2004 年单年值，
/// stats.gov.cn）；中国气象局 1991–2020 年气候平均值公开城市汇总。
/// </summary>
public sealed record ClimateBaseline(
    string City,
    double AnnualSunshineHours,
    double ApproxSunshinePercentage, // 年日照 / 当地年可照时数（约 4300–4500h），取整到个位
    string Grade,
    string Note,
    double[]? MonthlySunshineHours = null);

public static class ClimateBaselines
{
    public const string Version = "v0.1";

    // 2004 年单年月值（stats.gov.cn 1-18 主要城市日照时数 2004 年），仅北京/上海/广州三城有；
    // 其余城市 v0.1 不编造分月数据，按 D.3 全年各月共用同一个近似日照百分率。
    private static readonly double[] BeijingMonthly2004 =
        { 194.7, 213.5, 243.6, 248.2, 253.3, 202.0, 203.2, 187.4, 198.9, 225.2, 201.4, 144.0 };
    private static readonly double[] ShanghaiMonthly2004 =
        { 113.1, 144.0, 139.3, 182.8, 178.7, 152.0, 258.6, 222.8, 134.6, 188.9, 147.5, 102.7 };
    private static readonly double[] GuangzhouMonthly2004 =
        { 121.7, 104.4, 55.3, 83.4, 125.0, 176.5, 155.8, 167.1, 185.0, 246.5, 165.1, 181.6 };

    public static readonly IReadOnlyList<ClimateBaseline> All = new[]
    {
        new ClimateBaseline("拉萨", 3028, 0.68, "A", "长期均值"),
        new ClimateBaseline("呼和浩特", 2770, 0.62, "B", "年鉴样本量级"),
        new ClimateBaseline("乌鲁木齐", 2643, 0.59, "A", "长期均值"),
        new ClimateBaseline("北京", 2515, 0.57, "B", "2004 年年鉴值 2515.4；长期均值约 2491，两口径接近", BeijingMonthly2004),
        new ClimateBaseline("青岛", 2450, 0.55, "B/C", "公开气候汇总量级，待复核"),
        new ClimateBaseline("哈尔滨", 2340, 0.52, "A", "长期均值"),
        new ClimateBaseline("天津", 2270, 0.51, "B", "年鉴样本量级"),
        new ClimateBaseline("昆明", 2241, 0.52, "A", "长期均值"),
        new ClimateBaseline("南京", 1930, 0.44, "B", "年鉴样本量级"),
        new ClimateBaseline("上海", 1965, 0.45, "B", "2004 年年鉴值 1965.0；长期均值约 1754，两口径差异较大，优先复核", ShanghaiMonthly2004),
        new ClimateBaseline("深圳", 1850, 0.43, "C", "按广州与香港量级近似，优先复核"),
        new ClimateBaseline("武汉", 1800, 0.41, "B", "年鉴样本量级"),
        new ClimateBaseline("广州", 1767, 0.41, "B", "2004 年年鉴值 1767.4；长期均值约 1559，两口径差异较大，优先复核", GuangzhouMonthly2004),
        new ClimateBaseline("杭州", 1650, 0.38, "B", "年鉴样本量级"),
        new ClimateBaseline("西安", 1650, 0.37, "B/C", "年鉴样本波动大，优先复核"),
        new ClimateBaseline("成都", 990, 0.23, "A", "长期均值约 993"),
        new ClimateBaseline("重庆", 950, 0.21, "B/C", "与成都同属盆地低值区，待复核"),
    };

    public static ClimateBaseline? FindByCity(string? city)
    {
        if (string.IsNullOrWhiteSpace(city)) return null;
        return All.FirstOrDefault(b => b.City == city.Trim());
    }
}

/// <summary>
/// 气候修正（PRD 6.5 CALC-05 / FR-CLI-02）：
/// 实际日照估算 = 无遮挡直射时长 × 当月日照百分率。
/// 基线模式下全年各月共用同一个近似日照百分率（附录 D D.3）；
/// 有分月数据时用当月值 / 当月理论昼长总和。
/// </summary>
public static class ClimateCalculator
{
    /// <summary>当月日照百分率：有分月基线时用月值/理论昼长总和，否则用年近似百分率。</summary>
    public static double SunshinePercentageForMonth(
        ClimateBaseline baseline, double latitudeDegrees, double longitudeDegrees,
        int year, int month, TimeSpan timeZoneOffset)
    {
        if (baseline.MonthlySunshineHours is { Length: 12 } monthly)
        {
            double theoreticalMinutes = 0;
            int days = DateTime.DaysInMonth(year, month);
            for (int d = 1; d <= days; d++)
            {
                var day = SolarCalculator.GetDayInfo(latitudeDegrees, longitudeDegrees,
                    new DateOnly(year, month, d), timeZoneOffset);
                theoreticalMinutes += day.DayLength.TotalMinutes;
            }
            if (theoreticalMinutes <= 0) return baseline.ApproxSunshinePercentage;
            return Math.Clamp(monthly[month - 1] * 60.0 / theoreticalMinutes, 0.0, 1.0);
        }
        return baseline.ApproxSunshinePercentage;
    }

    /// <summary>实际日照估算（小时）。结果必须标注为“估算”，与晴天口径并列展示。</summary>
    public static double EstimatedActualSunHours(double directSunHours, double sunshinePercentage)
        => directSunHours * Math.Clamp(sunshinePercentage, 0.0, 1.0);
}

/// <summary>
/// WGS-84 与 GCJ-02（火星坐标）互转（PRD FR-MAP-04）。
/// GPS 与计算用 WGS-84，高德用 GCJ-02；转换只在地图服务层做，
/// 数据库与 Core 只存 WGS-84。漏转会偏几十至几百米。
/// 算法为公开的常用近似变换（非官方），仅用于地图显示/取点。
/// </summary>
public static class GeoCoordinateConverter
{
    private const double Pi = Math.PI;
    private const double A = 6378245.0;
    private const double Ee = 0.00669342162296594323;

    public static bool IsInChina(double latitude, double longitude)
        => longitude is >= 72.004 and <= 137.8347 && latitude is >= 0.8293 and <= 55.8271;

    private static double TransformLat(double x, double y)
    {
        double ret = -100.0 + 2.0 * x + 3.0 * y + 0.2 * y * y + 0.1 * x * y + 0.2 * Math.Sqrt(Math.Abs(x));
        ret += (20.0 * Math.Sin(6.0 * x * Pi) + 20.0 * Math.Sin(2.0 * x * Pi)) * 2.0 / 3.0;
        ret += (20.0 * Math.Sin(y * Pi) + 40.0 * Math.Sin(y / 3.0 * Pi)) * 2.0 / 3.0;
        ret += (160.0 * Math.Sin(y / 12.0 * Pi) + 320 * Math.Sin(y * Pi / 30.0)) * 2.0 / 3.0;
        return ret;
    }

    private static double TransformLon(double x, double y)
    {
        double ret = 300.0 + x + 2.0 * y + 0.1 * x * x + 0.1 * x * y + 0.1 * Math.Sqrt(Math.Abs(x));
        ret += (20.0 * Math.Sin(6.0 * x * Pi) + 20.0 * Math.Sin(2.0 * x * Pi)) * 2.0 / 3.0;
        ret += (20.0 * Math.Sin(x * Pi) + 40.0 * Math.Sin(x / 3.0 * Pi)) * 2.0 / 3.0;
        ret += (150.0 * Math.Sin(x / 12.0 * Pi) + 300.0 * Math.Sin(x / 30.0 * Pi)) * 2.0 / 3.0;
        return ret;
    }

    public static (double Latitude, double Longitude) Wgs84ToGcj02(double latitude, double longitude)
    {
        if (!IsInChina(latitude, longitude)) return (latitude, longitude);
        double dLat = TransformLat(longitude - 105.0, latitude - 35.0);
        double dLon = TransformLon(longitude - 105.0, latitude - 35.0);
        double radLat = latitude / 180.0 * Pi;
        double magic = Math.Sin(radLat);
        magic = 1 - Ee * magic * magic;
        double sqrtMagic = Math.Sqrt(magic);
        dLat = dLat * 180.0 / (A * (1 - Ee) / (magic * sqrtMagic) * Pi);
        dLon = dLon * 180.0 / (A / sqrtMagic * Math.Cos(radLat) * Pi);
        return (latitude + dLat, longitude + dLon);
    }

    public static (double Latitude, double Longitude) Gcj02ToWgs84(double latitude, double longitude)
    {
        if (!IsInChina(latitude, longitude)) return (latitude, longitude);
        // 一次逆变换近似，地图取点精度足够（米级）；如需更高精度可迭代两次。
        var (lat1, lon1) = Wgs84ToGcj02(latitude, longitude);
        return (latitude * 2 - lat1, longitude * 2 - lon1);
    }
}
