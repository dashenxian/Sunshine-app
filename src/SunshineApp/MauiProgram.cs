using CommunityToolkit.Maui;
using Microsoft.Extensions.Logging;
using SunshineApp.Services;
using SunshineApp.ViewModels;
using SunshineApp.Views;

namespace SunshineApp;

/// <summary>MAUI 启动：注册服务与 ViewModel（PRD 8.2 分层：App 层 / 平台服务层 / 数据层）。</summary>
public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .UseMauiCommunityToolkit()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

#if DEBUG
        builder.Logging.AddDebug();
#endif

        // 平台服务层：定位/指南针封装 MAUI Essentials；地图只在 WebView 层（见 Services/AmapWebViewMapService）。
        builder.Services.AddSingleton<ILocationService, LocationService>();
        builder.Services.AddSingleton<ICompassService, CompassService>();
        builder.Services.AddSingleton<IMapService, AmapWebViewMapService>();
        builder.Services.AddSingleton<IClimateService, ClimateService>();
        builder.Services.AddSingleton<IDataService, SqliteDataService>();

        // ViewModel 与页面（瞬态：每次导航新建）。
        builder.Services.AddTransient<ListingListViewModel>();
        builder.Services.AddTransient<ListingListPage>();
        builder.Services.AddTransient<ObservationPointViewModel>();
        builder.Services.AddTransient<ObservationPointPage>();
        builder.Services.AddTransient<CompassViewModel>();
        builder.Services.AddTransient<CompassPage>();
        builder.Services.AddTransient<MapViewModel>();
        builder.Services.AddTransient<MapPage>();
        builder.Services.AddTransient<ResultViewModel>();
        builder.Services.AddTransient<ResultPage>();
        builder.Services.AddTransient<PlantViewModel>();
        builder.Services.AddTransient<PlantPage>();
        builder.Services.AddTransient<ComparisonViewModel>();
        builder.Services.AddTransient<ComparisonPage>();

        return builder.Build();
    }
}
