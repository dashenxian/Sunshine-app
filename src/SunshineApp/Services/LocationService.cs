using SunCalc.Core;

namespace SunshineApp.Services;

/// <summary>定位服务接口（PRD FR-LOC-01）：只取当前位置，不依赖任何地图 SDK。</summary>
public interface ILocationService
{
    /// <summary>取当前 GPS 位置（WGS-84）。精度 &gt; 50m 时调用方应提示用户到窗边或手动校正。</summary>
    Task<(double Latitude, double Longitude, double? AccuracyMeters)?> GetCurrentLocationAsync();

    /// <summary>WGS-84 → GCJ-02（仅地图显示用），数据库与 Core 只存 WGS-84。</summary>
    (double Latitude, double Longitude) ToGcj02(double latitude, double longitude);

    /// <summary>GCJ-02 → WGS-84（地图取点保存时转回）。</summary>
    (double Latitude, double Longitude) ToWgs84(double latitude, double longitude);
}

public sealed class LocationService : ILocationService
{
    public async Task<(double Latitude, double Longitude, double? AccuracyMeters)?> GetCurrentLocationAsync()
    {
        try
        {
            var status = await Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>();
            if (status != PermissionStatus.Granted)
                status = await Permissions.RequestAsync<Permissions.LocationWhenInUse>();
            if (status != PermissionStatus.Granted) return null;

            var request = new GeolocationRequest(GeolocationAccuracy.Best, TimeSpan.FromSeconds(10));
            var location = await Geolocation.Default.GetLocationAsync(request);
            if (location is null) return null;
            return (location.Latitude, location.Longitude, location.Accuracy);
        }
        catch (Exception ex) when (ex is FeatureNotSupportedException or FeatureNotEnabledException or PermissionException)
        {
            // 拒绝权限/设备不支持时返回 null，调用方走地图选点流程（PRD 7 权限）。
            return null;
        }
    }

    public (double Latitude, double Longitude) ToGcj02(double latitude, double longitude)
        => GeoCoordinateConverter.Wgs84ToGcj02(latitude, longitude);

    public (double Latitude, double Longitude) ToWgs84(double latitude, double longitude)
        => GeoCoordinateConverter.Gcj02ToWgs84(latitude, longitude);
}
