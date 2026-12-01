using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SunCalc.Core;
using SunshineApp.Services;

namespace SunshineApp.ViewModels;

/// <summary>
/// 结果页 ViewModel（PRD 5.5/5.6）：单日时间轴、轨迹图数据、达标判定。
/// 所有时长同源于 Core 的 DirectSunResult（AC-07 口径一致）。
/// </summary>
[QueryProperty(nameof(PointId), "pointId")]
public partial class ResultViewModel : ObservableObject
{
    private readonly IDataService _data;
    private readonly IClimateService _climate;

    [ObservableProperty] private string _pointId = string.Empty;
    [ObservableProperty] private DateMode _dateMode = DateMode.WinterSolstice;
    [ObservableProperty] private DirectSunResult? _result;
    [ObservableProperty] private string _summary = string.Empty;
    [ObservableProperty] private string _climateNote = string.Empty;
    [ObservableProperty] private string _verdict = string.Empty;

    // 轨迹图用：当日每 10 分钟一个太阳位置点 + 各遮挡的方位区间/遮挡角，供 SkiaSharp 自绘。
    [ObservableProperty] private IReadOnlyList<SunPosition> _trackPoints = Array.Empty<SunPosition>();

    public ResultViewModel(IDataService data, IClimateService climate)
    {
        _data = data;
        _climate = climate;
    }

    [RelayCommand]
    private async Task SetDateModeAsync(DateMode mode)
    {
        DateMode = mode;
        await CalculateAsync();
    }

    [RelayCommand]
    private async Task CalculateAsync()
    {
        var listings = await _data.GetListingsAsync();
        var point = listings.SelectMany(l => l.ObservationPoints).FirstOrDefault(p => p.Id.ToString() == PointId);
        var listing = listings.FirstOrDefault(l => l.ObservationPoints.Any(p => p.Id.ToString() == PointId));
        if (point is null || listing is null) { Summary = "未找到观测点。"; return; }

        var date = DaylightCalculator.ResolveDate(DateMode);
        var tz = TimeZoneInfo.Local.GetUtcOffset(DateTime.Now);
        var result = DaylightCalculator.CalculateDirectSun(
            listing.Latitude, listing.Longitude, date, tz,
            point.HeightAboveGroundMeters, point.Obstacles, point.Balcony, point.OrientationAzimuthDegrees);
        Result = result;

        var points = new List<SunPosition>();
        if (result.Sunrise is not null && result.Sunset is not null)
            for (var t = result.Sunrise.Value; t <= result.Sunset.Value; t = t.AddMinutes(10))
                points.Add(SolarCalculator.GetSunPosition(listing.Latitude, listing.Longitude, t));
        TrackPoints = points;

        Summary = result.FirstDirectSun is null
            ? $"{date:yyyy-MM-dd} 全天无直射（冬至日最差情况请重点看此结论）。"
            : $"{date:yyyy-MM-dd} 首次见太阳 {result.FirstDirectSun:HH:mm}，" +
              $"最后被挡 {result.LastDirectSun:HH:mm}，直射 {result.TotalDirectSun.TotalHours:F1} 小时，" +
              $"9–15 点直射 {result.DirectSun0900To1500.TotalHours:F1} 小时。";

        // 达标判定（PRD FR-HOME-02）：阈值表待逐城市核实，未收录城市只给时长、不给判定。
        Verdict = listing.City is null
            ? "未选城市：只给时长，不做达标判定。"
            : "达标判定需对照该城市阈值表（待核实），当前版本只给时长。";

        // 气候修正：在线均值优先，失败回退基线，并列展示晴天口径（FR-CLI-02）。
        var (pct, source) = await _climate.GetSunshinePercentageAsync(
            listing.Latitude, listing.Longitude, listing.City, date.Year, date.Month);
        double estimated = ClimateCalculator.EstimatedActualSunHours(result.TotalDirectSun.TotalHours, pct);
        ClimateNote = pct <= 0
            ? "气候未修正：无在线数据且无匹配基线城市。"
            : $"实际日照估算约 {estimated:F1} 小时（直射 {result.TotalDirectSun.TotalHours:F1}h × 日照百分率 {pct:P0}，{source}）。";
    }
}
