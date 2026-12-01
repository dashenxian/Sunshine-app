using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SunCalc.Core;
using SunshineApp.Services;

namespace SunshineApp.ViewModels;

/// <summary>多房对比（PRD FR-HOME-04）：同时选 3–5 套房并排对比冬至日/大寒日/客厅/主卧。</summary>
public partial class ComparisonViewModel : ObservableObject
{
    private readonly IDataService _data;

    public sealed record Row(string ListingName, string PointName, string WinterSolstice, string GreatCold);

    [ObservableProperty] private ObservableCollection<Row> _rows = new();
    [ObservableProperty] private string _status = string.Empty;

    public ComparisonViewModel(IDataService data) => _data = data;

    [RelayCommand]
    private async Task LoadAsync()
    {
        var listings = await _data.GetListingsAsync();
        var tz = TimeZoneInfo.Local.GetUtcOffset(DateTime.Now);
        var rows = new List<Row>();
        foreach (var listing in listings.Take(5))
        {
            foreach (var point in listing.ObservationPoints)
            {
                var winter = DaylightCalculator.CalculateDirectSun(listing.Latitude, listing.Longitude,
                    DaylightCalculator.ResolveDate(DateMode.WinterSolstice), tz,
                    point.HeightAboveGroundMeters, point.Obstacles, point.Balcony, point.OrientationAzimuthDegrees);
                var cold = DaylightCalculator.CalculateDirectSun(listing.Latitude, listing.Longitude,
                    DaylightCalculator.ResolveDate(DateMode.GreatCold), tz,
                    point.HeightAboveGroundMeters, point.Obstacles, point.Balcony, point.OrientationAzimuthDegrees);
                rows.Add(new Row(listing.Name, point.Name,
                    $"{winter.TotalDirectSun.TotalHours:F1}h", $"{cold.TotalDirectSun.TotalHours:F1}h"));
            }
        }
        Rows = new ObservableCollection<Row>(rows);
        Status = rows.Count == 0 ? "还没有房源，先去新建一套再回来对比。" : $"共 {rows.Count} 个观测点，冬至日/大寒日直射时长并排对比。";
    }
}
