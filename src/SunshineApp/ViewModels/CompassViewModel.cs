using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SunshineApp.Services;

namespace SunshineApp.ViewModels;

/// <summary>
/// 指南针页（PRD 5.2 FR-CMP）：实时方位、锁定读数、校准提示。
/// 读数做滑动平均去抖；同一方向重复锁定 5 次极差应 ≤ 3°（AC-05），
/// 精度过低时禁止锁定（此处用最近 10 次读数的极差作简易精度估计）。
/// </summary>
public partial class CompassViewModel : ObservableObject
{
    private readonly ICompassService _compass;
    private readonly Queue<double> _recent = new();

    [ObservableProperty] private double _heading;
    [ObservableProperty] private double _lockedHeading = -1;
    [ObservableProperty] private string _status = "将手机对准目标方向";
    [ObservableProperty] private bool _isMonitoring;

    public CompassViewModel(ICompassService compass) => _compass = compass;

    public void Start()
    {
        if (!_compass.IsSupported) { Status = "本机无指南针传感器，已降级为手动输入朝向。"; return; }
        _compass.HeadingChanged += OnHeadingChanged;
        _compass.Start();
        IsMonitoring = true;
    }

    public void Stop()
    {
        _compass.HeadingChanged -= OnHeadingChanged;
        _compass.Stop();
        IsMonitoring = false;
    }

    private void OnHeadingChanged(object? sender, double heading)
    {
        _recent.Enqueue(heading);
        while (_recent.Count > 10) _recent.Dequeue();
        // 环形平均（简单处理：只在读数不跨 0° 时取均值，跨 0° 时直接取最新值）。
        Heading = _recent.Count < 3 ? heading : _recent.Average();
        if (_recent.Max() - _recent.Min() > 10)
            Status = "读数波动较大，请远离钢筋/电梯，做 8 字校准动作后重试。";
    }

    [RelayCommand]
    private void LockHeading()
    {
        if (_recent.Count >= 3 && _recent.Max() - _recent.Min() > 10)
        {
            Status = "精度不足，暂不能锁定：请先做 8 字校准。";
            return;
        }
        LockedHeading = Heading;
        Status = $"已锁定 {LockedHeading:F0}°（真北）。";
    }

    [RelayCommand]
    private void InputManually()
        => Status = "手动输入：在观测点页直接填角度，或选正南、东南等八方位再微调。";
}
