using SkiaSharp;
using SkiaSharp.Views.Maui;
using SunshineApp.ViewModels;

namespace SunshineApp.Views;

/// <summary>结果页：太阳轨迹图用 SkiaSharp 自绘（PRD FR-RES-03）。</summary>
public partial class ResultPage : ContentPage
{
    public ResultPage(ResultViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is ResultViewModel vm)
        {
            await vm.CalculateCommand.ExecuteAsync(null);
            TrackCanvas.InvalidateSurface();
        }
    }

    private void OnPaintSurface(object? sender, SKPaintSurfaceEventArgs e)
    {
        var canvas = e.Surface.Canvas;
        canvas.Clear(SKColors.White);
        if (BindingContext is not ResultViewModel vm || vm.TrackPoints.Count == 0) return;

        var info = e.Info;
        float padding = 20;
        float width = info.Width - 2 * padding;
        float height = info.Height - 2 * padding;

        // 坐标：横轴方位角 0–360°（东→南→西），纵轴高度角 0–90°。
        // 太阳轨迹：逐点连线；遮挡轮廓：各遮挡的方位区间 × 遮挡角画成灰色块（示意，正式版按 PRD 叠加）。
        using var sunPaint = new SKPaint { Color = SKColors.Orange, StrokeWidth = 3, IsAntialias = true };
        using var dotPaint = new SKPaint { Color = SKColors.Red, IsAntialias = true };
        // SkiaSharp 4.x：SKPath.MoveTo/LineTo 已过时，改用 SKPathBuilder，画完 Detach() 出 SKPath。
        using var pathBuilder = new SKPathBuilder();
        for (int i = 0; i < vm.TrackPoints.Count; i++)
        {
            var p = vm.TrackPoints[i];
            float x = padding + (float)(p.AzimuthDegrees / 360.0 * width);
            float y = padding + height - (float)(Math.Max(0, p.ElevationDegrees) / 90.0 * height);
            if (i == 0) pathBuilder.MoveTo(x, y); else pathBuilder.LineTo(x, y);
            if (i % 6 == 0) canvas.DrawCircle(x, y, 3, dotPaint);
        }
        using var path = pathBuilder.Detach();
        canvas.DrawPath(path, sunPaint);

        using var axisPaint = new SKPaint { Color = SKColors.Gray, StrokeWidth = 1 };
        canvas.DrawLine(padding, padding + height, padding + width, padding + height, axisPaint);
        // SkiaSharp 4.x：SKPaint 已去掉 TextSize，DrawText(string, x, y, paint) 也已移除，
        // 文字大小改由 SKFont 管。DrawText(text, x, y, font, paint) 在 4.158.0 里已标记过时，
        // 直接用未过时的 DrawText(text, x, y, SKTextAlign.Left, font, paint)。
        // 之前写的是 SkiaSharp 2.x 的老写法，在 4.158.0 下编不过，2026-12-01 已按新 API 改。
        using var textFont = new SKFont { Size = 24 };
        using var textPaint = new SKPaint { Color = SKColors.Gray };
        canvas.DrawText("东 90°", padding, info.Height - 4, SKTextAlign.Left, textFont, textPaint);
        canvas.DrawText("南 180°", padding + width / 2 - 30, info.Height - 4, SKTextAlign.Left, textFont, textPaint);
        canvas.DrawText("西 270°", padding + width - 80, info.Height - 4, SKTextAlign.Left, textFont, textPaint);
    }
}
