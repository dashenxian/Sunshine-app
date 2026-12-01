namespace SunshineApp.Services;

/// <summary>指南针服务接口（PRD FR-CMP）。读数以真北 0° 顺时针返回，已做磁偏角修正。</summary>
public interface ICompassService
{
    event EventHandler<double>? HeadingChanged; // 真北方位角（度）
    bool IsSupported { get; }
    void Start();
    void Stop();
}

/// <summary>
/// MAUI Essentials Compass 封装。
/// 磁偏角修正（FR-CMP-02）：完整做法需接入 NOAA WMM 地磁模型（按经纬度+日期算），
/// 骨架阶段先留接口——<see cref="MagneticDeclinationDegrees"/> 默认返回 0 并在结果页
/// 注明“未做磁偏角修正”，接入 WMM 后再改为真值；切勿用固定值假装已修正。
/// 真机上精度不足时由 ViewModel 提示 8 字校准（FR-CMP-03）。
/// </summary>
public sealed class CompassService : ICompassService
{
    public event EventHandler<double>? HeadingChanged;
    public bool IsSupported => Compass.Default.IsSupported;

    /// <summary>当地磁偏角（度，东偏为正）。TODO：接入 WMM 模型后按经纬度计算。</summary>
    public double MagneticDeclinationDegrees { get; set; }

    public void Start()
    {
        if (!Compass.Default.IsSupported) return;
        Compass.Default.ReadingChanged += OnReadingChanged;
        // SensorSpeed.UI：读数平滑去抖由 ViewModel 再做一次滑动平均（PRD 7）。
        Compass.Default.Start(SensorSpeed.UI);
    }

    public void Stop()
    {
        if (!Compass.Default.IsMonitoring) return;
        Compass.Default.ReadingChanged -= OnReadingChanged;
        Compass.Default.Stop();
    }

    private void OnReadingChanged(object? sender, CompassChangedEventArgs e)
    {
        // Essentials 返回的是磁北读数；+ 磁偏角换算为真北。
        double trueHeading = (e.Reading.HeadingMagneticNorth + MagneticDeclinationDegrees + 360) % 360;
        HeadingChanged?.Invoke(this, trueHeading);
    }
}
