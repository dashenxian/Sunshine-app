using System.Globalization;
using System.Web;

namespace SunshineApp.Services;

/// <summary>地图点选结果：遮挡物位置（GCJ-02，由 JS 算出）与回填值。</summary>
public sealed record MapObstacleDraft(
    double LatitudeGcj02, double LongitudeGcj02,
    double DistanceMeters, double CenterAzimuthDegrees);

/// <summary>
/// 地图服务接口（PRD 8.3 / FR-MAP-02）：地图只做两件事——显示当前位置、
/// 点选遮挡位置并回填距离与方位角。地图不推断楼高。
/// </summary>
public interface IMapService
{
    /// <summary>从 WebView 的 sunshine:// 回调里解析遮挡草稿；非该 scheme 返回 null。</summary>
    MapObstacleDraft? TryParseObstacleCallback(Uri url, double originLatitude, double originLongitude);
    string BuildAmapHtmlUri();
}

/// <summary>
/// 最简方案实现：单个 WebView 承载 Resources/Raw/amap.html（高德 JS API 2.0），
/// 一份 HTML/JS 双端共用，只需一份高德 Web 端 Key + 安全密钥。
/// JS → C# 桥接用自定义 scheme：JS 里 location.href = 'sunshine://obstacle?...'，
/// 由 MapPage 的 WebView.Navigating 事件拦截解析（WebView 本身无内置 JS→C# 桥）。
/// C# → JS 用 WebView.EvaluateJavaScriptAsync 调用 amap.html 暴露的 window.SunshineMap 方法。
/// </summary>
public sealed class AmapWebViewMapService : IMapService
{
    public string BuildAmapHtmlUri() => "amap.html"; // MauiAsset，WebView Source 设为该本地文件

    public MapObstacleDraft? TryParseObstacleCallback(Uri url, double originLatitude, double originLongitude)
    {
        if (!string.Equals(url.Scheme, "sunshine", StringComparison.OrdinalIgnoreCase)) return null;
        if (!string.Equals(url.Host, "obstacle", StringComparison.OrdinalIgnoreCase)) return null;
        var query = HttpUtility.ParseQueryString(url.Query);
        if (!double.TryParse(query["lat"], NumberStyles.Float, CultureInfo.InvariantCulture, out var lat)
            || !double.TryParse(query["lng"], NumberStyles.Float, CultureInfo.InvariantCulture, out var lng)
            || !double.TryParse(query["distance"], NumberStyles.Float, CultureInfo.InvariantCulture, out var distance)
            || !double.TryParse(query["azimuth"], NumberStyles.Float, CultureInfo.InvariantCulture, out var azimuth))
            return null;
        _ = originLatitude; _ = originLongitude; // 距离/方位角已在 JS 侧用 GCJ-02 坐标算好
        return new MapObstacleDraft(lat, lng, distance, azimuth);
    }
}
