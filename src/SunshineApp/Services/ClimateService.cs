using System.Net.Http.Json;
using System.Text.Json.Serialization;
using SunCalc.Core;

namespace SunshineApp.Services;

/// <summary>气候服务接口（PRD FR-CLI-01）：在线均值优先，失败回退内置基线 v0.1。</summary>
public interface IClimateService
{
    /// <summary>当月日照百分率（0–1）。在线失败时返回基线值并标注来源。</summary>
    Task<(double Percentage, string Source)> GetSunshinePercentageAsync(
        double latitude, double longitude, string? city, int year, int month, CancellationToken ct = default);

    /// <summary>当地平均年日照时数（地点卡片用），附带数据口径说明。</summary>
    Task<(double AnnualHours, string Source)> GetAnnualSunshineHoursAsync(
        double latitude, double longitude, string? city, CancellationToken ct = default);
}

/// <summary>
/// Open-Meteo 历史存档实现：GET https://archive-api.open-meteo.com/v1/archive
/// ?latitude=..&amp;longitude=..&amp;start_date=..&amp;end_date=..&amp;daily=sunshine_duration&amp;timezone=auto
/// 对近 5 年同月逐日 sunshine_duration 求平均，再除以当月理论昼长总和得到百分率。
/// 注意：国内网络下 Open-Meteo 可能不可达——失败时一律回退基线，不阻塞核心计算（FR-CLI-04）。
/// </summary>
public sealed class ClimateService : IClimateService
{
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(15) };

    public async Task<(double Percentage, string Source)> GetSunshinePercentageAsync(
        double latitude, double longitude, string? city, int year, int month, CancellationToken ct = default)
    {
        var baseline = ClimateBaselines.FindByCity(city);
        try
        {
            double totalSunshineSeconds = 0;
            int days = 0;
            for (int y = year - 5; y < year; y++)
            {
                int daysInMonth = DateTime.DaysInMonth(y, month);
                string url = "https://archive-api.open-meteo.com/v1/archive"
                    + $"?latitude={latitude:F4}&longitude={longitude:F4}"
                    + $"&start_date={y:D4}-{month:D2}-01&end_date={y:D4}-{month:D2}-{daysInMonth:D2}"
                    + "&daily=sunshine_duration&timezone=auto";
                var response = await _http.GetFromJsonAsync<ArchiveResponse>(url, ct);
                var values = response?.Daily?.SunshineDuration;
                if (values is null) return Fallback(baseline);
                foreach (var v in values)
                {
                    if (v.HasValue) { totalSunshineSeconds += v.Value; days++; }
                }
            }
            if (days == 0) return Fallback(baseline);
            double monthlyMeanHours = totalSunshineSeconds / days / 3600.0 * DateTime.DaysInMonth(year, month);
            // 理论昼长总和用 Core 算（取当月每日昼长之和）。
            double theoreticalHours = 0;
            var tz = TimeZoneInfo.Local.GetUtcOffset(new DateTime(year, month, 1));
            for (int d = 1; d <= DateTime.DaysInMonth(year, month); d++)
                theoreticalHours += SolarCalculator.GetDayInfo(latitude, longitude, new DateOnly(year, month, d), tz).DayLength.TotalHours;
            if (theoreticalHours <= 0) return Fallback(baseline);
            double pct = Math.Clamp(monthlyMeanHours / theoreticalHours, 0, 1);
            return (pct, $"在线均值（Open-Meteo 历史存档 {year - 5}–{year - 1} 年 {month} 月）");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            return Fallback(baseline);
        }
    }

    public Task<(double AnnualHours, string Source)> GetAnnualSunshineHoursAsync(
        double latitude, double longitude, string? city, CancellationToken ct = default)
    {
        // MVP：年值先用基线表；在线年均值待 V1.1 用逐月在线值汇总后替换。
        var baseline = ClimateBaselines.FindByCity(city);
        if (baseline is not null)
            return Task.FromResult((baseline.AnnualSunshineHours, $"内置基线 {ClimateBaselines.Version}（{baseline.City}，{baseline.Grade}级）"));
        return Task.FromResult((0.0, "未修正：无匹配基线城市，联网后按经纬度拉取在线均值"));
    }

    private static (double Percentage, string Source) Fallback(ClimateBaseline? baseline)
        => baseline is null
            ? (0, "未修正")
            : (baseline.ApproxSunshinePercentage, $"内置基线 {ClimateBaselines.Version}（{baseline.City}）");

    private sealed class ArchiveResponse
    {
        [JsonPropertyName("daily")] public DailyData? Daily { get; set; }
        public sealed class DailyData
        {
            [JsonPropertyName("sunshine_duration")] public double?[]? SunshineDuration { get; set; }
        }
    }
}
