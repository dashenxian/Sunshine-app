using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SunCalc.Core;
using SunshineApp.Services;

namespace SunshineApp.ViewModels;

/// <summary>观测点编辑（PRD 5.1/5.4）：楼层、参考点高度、朝向、阳台几何参数。</summary>
[QueryProperty(nameof(ListingId), "listingId")]
public partial class ObservationPointViewModel : ObservableObject
{
    private readonly IDataService _data;

    [ObservableProperty] private string _listingId = string.Empty;
    [ObservableProperty] private ObservationPoint _point = new() { Name = "客厅窗" };
    [ObservableProperty] private string _status = string.Empty;

    public ObservationPointViewModel(IDataService data) => _data = data;

    /// <summary>观测点离地面高度（米），计算用：(楼层-1)×层高 + 参考点高度。</summary>
    public double HeightAboveGroundMeters => Point.HeightAboveGroundMeters;

    [RelayCommand]
    private async Task SaveAsync()
    {
        var listings = await _data.GetListingsAsync();
        var listing = listings.FirstOrDefault(l => l.Id.ToString() == ListingId);
        if (listing is null) { Status = "未找到房源，请返回重建。"; return; }
        var existing = listing.ObservationPoints.FirstOrDefault(p => p.Id == Point.Id);
        if (existing is null) listing.ObservationPoints.Add(Point);
        else listing.ObservationPoints[listing.ObservationPoints.IndexOf(existing)] = Point;
        await _data.SaveListingAsync(listing);
        Status = "已保存。";
        OnPropertyChanged(nameof(HeightAboveGroundMeters));
    }

    [RelayCommand]
    private async Task OpenCompassAsync()
        => await Shell.Current.GoToAsync("compass");

    [RelayCommand]
    private async Task OpenMapAsync()
        => await Shell.Current.GoToAsync("map");

    [RelayCommand]
    private async Task ShowResultAsync()
        => await Shell.Current.GoToAsync($"result?pointId={Point.Id}");
}
