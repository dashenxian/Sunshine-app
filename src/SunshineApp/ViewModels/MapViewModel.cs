using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SunshineApp.Services;

namespace SunshineApp.ViewModels;

/// <summary>
/// 地图页 ViewModel（PRD 5.3A FR-MAP）：GPS 定位居中 + WebView 高德 JS 地图点选遮挡。
/// 距离与方位角在 JS 侧算好后经 sunshine:// 回调回传，本层只做解析与回填。
/// </summary>
public partial class MapViewModel : ObservableObject
{
    private readonly ILocationService _location;
    private readonly IMapService _map;

    [ObservableProperty] private double _latitude;
    [ObservableProperty] private double _longitude;
    [ObservableProperty] private double _obstacleDistanceMeters;
    [ObservableProperty] private double _obstacleAzimuthDegrees;
    [ObservableProperty] private string _status = "正在定位…";
    [ObservableProperty] private string _amapHtmlUri = "amap.html";

    public MapViewModel(ILocationService location, IMapService map)
    {
        _location = location;
        _map = map;
        AmapHtmlUri = _map.BuildAmapHtmlUri();
    }

    [RelayCommand]
    private async Task LocateAsync()
    {
        var loc = await _location.GetCurrentLocationAsync();
        if (loc is null)
        {
            Status = "未拿到定位权限或信号弱：可在地图上手动选点，或直接手填经纬度。";
            return;
        }
        Latitude = loc.Value.Latitude;
        Longitude = loc.Value.Longitude;
        Status = loc.Value.AccuracyMeters is > 50
            ? $"定位精度 {loc.Value.AccuracyMeters:F0}m 较差，请到窗边或手动校正。"
            : "已定位，可拖动大头针微调。";
    }

    /// <summary>WebView.Navigating 拦截到 sunshine://obstacle 回调时调用。</summary>
    public bool HandleWebViewNavigation(Uri url)
    {
        var draft = _map.TryParseObstacleCallback(url, Latitude, Longitude);
        if (draft is null) return false;
        ObstacleDistanceMeters = draft.DistanceMeters;
        ObstacleAzimuthDegrees = draft.CenterAzimuthDegrees;
        Status = $"已点选遮挡：距离 {draft.DistanceMeters:F0}m，中心方位 {draft.CenterAzimuthDegrees:F0}°。" +
                 "左右边缘角仍可用指南针锁定或罗盘拖动修正，高度请按楼层数补录。";
        return true; // 已消费，阻止 WebView 真跳走
    }
}
