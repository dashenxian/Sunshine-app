using System;
using SunCalc.Core;
using Xunit;
using Xunit.Abstractions;

namespace SunCalc.Core.Tests;

/// <summary>
/// 验收校验（PRD 第 12 章 AC-01～AC-03 + 任务书第 4 条）。
/// 校验值口径：NOAA 算法，民用日出/日落（天顶距 90.833°，含折射），
/// 时区按地点当地标准时区（北京 UTC+8）。允许误差见各用例。
/// 每个用例都用 ITestOutputHelper 输出实际值，`dotnet test -v n` 可见。
/// </summary>
public sealed class SolarCalculatorTests
{
    private readonly ITestOutputHelper _out;
    public SolarCalculatorTests(ITestOutputHelper output) => _out = output;

    private const double BeijingLat = 39.9;
    private const double BeijingLon = 116.4;
    private static readonly TimeSpan Cst = TimeSpan.FromHours(8);

    [Fact]
    public void Beijing_WinterSolstice_NoonElevation_Sunrise_Sunset()
    {
        // 任务书校验值：冬至日正午高度约 26.7°、日出约 7:32、日落约 16:53（±5 分钟）。
        var date = new DateOnly(2026, 12, 21);
        var day = SolarCalculator.GetDayInfo(BeijingLat, BeijingLon, date, Cst);
        var noonPos = SolarCalculator.GetSunPosition(BeijingLat, BeijingLon, day.SolarNoon);

        _out.WriteLine($"北京冬至日 {date}: 正午高度={day.NoonElevationDegrees:F2}° " +
                       $"(逐分钟算={noonPos.ElevationDegrees:F2}°), 日出={day.Sunrise:HH:mm}, " +
                       $"日落={day.Sunset:HH:mm}, 正午={day.SolarNoon:HH:mm}, 昼长={day.DayLength}");

        Assert.InRange(day.NoonElevationDegrees, 26.2, 27.2); // 约 26.7° ±0.5°
        Assert.NotNull(day.Sunrise);
        Assert.NotNull(day.Sunset);
        var sunrise = day.Sunrise!.Value;
        var sunset = day.Sunset!.Value;
        var expectedSunrise = new DateTimeOffset(2026, 12, 21, 7, 32, 0, Cst);
        var expectedSunset = new DateTimeOffset(2026, 12, 21, 16, 53, 0, Cst);
        Assert.InRange((sunrise - expectedSunrise).TotalMinutes, -5, 5);
        Assert.InRange((sunset - expectedSunset).TotalMinutes, -5, 5);
        Assert.InRange(day.DayLength.TotalHours, 9.0, 9.8); // 冬至昼长约 9.35h
    }

    [Fact]
    public void Beijing_SummerSolstice_Sanity()
    {
        var day = SolarCalculator.GetDayInfo(BeijingLat, BeijingLon, new DateOnly(2026, 6, 21), Cst);
        _out.WriteLine($"北京夏至日: 正午高度={day.NoonElevationDegrees:F2}°, 日出={day.Sunrise:HH:mm}, 日落={day.Sunset:HH:mm}, 昼长={day.DayLength}");
        Assert.InRange(day.NoonElevationDegrees, 73.0, 74.0); // 90-39.9+23.44 ≈ 73.5°
        Assert.InRange(day.DayLength.TotalHours, 14.5, 15.5);
    }

    [Fact]
    public void NoObstruction_DirectSun_Equals_DayLength()
    {
        var date = new DateOnly(2026, 12, 21);
        var result = DaylightCalculator.CalculateDirectSun(BeijingLat, BeijingLon, date, Cst, observerHeightMeters: 9);
        _out.WriteLine($"无遮挡冬至日: 直射={result.TotalDirectSun}, 昼长={result.TheoreticalDayLength}, " +
                       $"首次={result.FirstDirectSun:HH:mm}, 最后={result.LastDirectSun:HH:mm}");
        // 口径说明：日出/日落按天顶距 90.833° 定义（太阳中心在地平线下 0.833°），
        // 日出后约 5 分钟、日落前约 5 分钟太阳中心高度角仍 < 0，不计直射；
        // 因此无遮挡直射比昼长短约 10 分钟是正确的，允差放 15 分钟。
        double diffMinutes = (result.TheoreticalDayLength - result.TotalDirectSun).TotalMinutes;
        Assert.InRange(diffMinutes, 0, 15);
    }

    [Fact]
    public void ObstructionAngle_TaskExample_59Point5Degrees()
    {
        // 任务书算例：前面 20 层（60m）、距离 30m、观测点 3 层（9m）
        // arctan((60-9)/30) = arctan(1.7) ≈ 59.5°。
        double angle = ObstructionCalculator.ObstructionAngleDegrees(60, 9, 30);
        _out.WriteLine($"遮挡角(60m/30m/观测9m)={angle:F2}°，期望约 59.5°");
        Assert.InRange(angle, 58.5, 60.5);
    }

    [Fact]
    public void ObstructionAngle_PrdExamples_53_And_23_Degrees()
    {
        // PRD 6.3：对面 60m、距 40m；3 层观测点高 6.9m → 约 53°；
        // 15 层观测点高 42.9m → 约 23°（允差 1°，AC-02）。
        double low = ObstructionCalculator.ObstructionAngleDegrees(60, 6.9, 40);
        double high = ObstructionCalculator.ObstructionAngleDegrees(60, 42.9, 40);
        _out.WriteLine($"遮挡角 3层={low:F2}°（期望~53°），15层={high:F2}°（期望~23°）");
        Assert.InRange(low, 52, 54);
        Assert.InRange(high, 22, 24);

        // 结论方向（AC-02）：低层冬至日接近无直射，高层中午可见太阳。
        var obstacle = new Obstacle
        {
            Name = "南楼", AzimuthStartDegrees = 120, AzimuthEndDegrees = 240,
            TopHeightMeters = 60, DistanceMeters = 40
        };
        var date = new DateOnly(2026, 12, 21);
        var lowFloor = DaylightCalculator.CalculateDirectSun(BeijingLat, BeijingLon, date, Cst, 6.9, new[] { obstacle });
        var highFloor = DaylightCalculator.CalculateDirectSun(BeijingLat, BeijingLon, date, Cst, 42.9, new[] { obstacle });
        _out.WriteLine($"冬至日直射：3层={lowFloor.TotalDirectSun}，15层={highFloor.TotalDirectSun}");
        Assert.True(lowFloor.TotalDirectSun.TotalMinutes < 30, "低层应接近无直射");
        Assert.True(highFloor.TotalDirectSun.TotalMinutes > 60, "高层中午前后应可见太阳");
    }

    [Fact]
    public void ObstructionAngle_NonPositive_When_ObserverHigher()
    {
        // 相对高差 ≤ 0 时不产生遮挡（PRD 6.3）。
        double angle = ObstructionCalculator.ObstructionAngleDegrees(30, 45, 30);
        Assert.True(angle <= 0);
    }

    [Fact]
    public void AzimuthInterval_WrapsAcrossNorth()
    {
        var obstacle = new Obstacle { AzimuthStartDegrees = 350, AzimuthEndDegrees = 10 };
        Assert.True(obstacle.ContainsAzimuth(0));
        Assert.True(obstacle.ContainsAzimuth(355));
        Assert.True(obstacle.ContainsAzimuth(5));
        Assert.False(obstacle.ContainsAzimuth(20));
        Assert.False(obstacle.ContainsAzimuth(340));
    }

    [Fact]
    public void Balcony_Ac03_Depth_About_3m_At_35Degrees()
    {
        // PRD AC-03：顶板高 2.6m、摆放高 0.5m、高度角 35° 时照入深度约 3.0m；
        // 摆放点在 2.5m 处有直射、3.5m 处无直射。公式：(2.6-0.5)/tan35° ≈ 3.00m。
        var near = new BalconyGeometry { TopHeightMeters = 2.6, PlacementHeightMeters = 0.5, PlacementDistanceFromOuterEdgeMeters = 2.5 };
        var far = new BalconyGeometry { TopHeightMeters = 2.6, PlacementHeightMeters = 0.5, PlacementDistanceFromOuterEdgeMeters = 3.5 };
        double depth = BalconyCalculator.SunlightDepthMeters(near, 35, 180, 180);
        _out.WriteLine($"阳台照入深度(35°)={depth:F2}m，期望约 3.0m");
        Assert.InRange(depth, 2.8, 3.2);
        Assert.True(BalconyCalculator.IsDirectSunAtPlacement(near, 35, 180, 180));
        Assert.False(BalconyCalculator.IsDirectSunAtPlacement(far, 35, 180, 180));
        // 太阳在阳台背后时照不进来。
        Assert.False(BalconyCalculator.IsDirectSunAtPlacement(near, 35, 0, 180));
    }

    [Fact]
    public void Balcony_TaskCheck_BeijingWinterNoon_DepthExceedsBalcony()
    {
        // 任务书量级校验：进深 1.5m、顶板高 2.8m，北京冬至正午（高度约 26.7°）。
        // 物理公式给出的无约束照入深度 = 2.8/tan(26.7°) ≈ 5.6m（摆放高 0 时；
        // 摆放高 0.5m 时为 (2.8-0.5)/tan ≈ 4.6m），远大于进深 1.5m，
        // 因此整个阳台地面都能晒到——任务书“约 2.8m”是量级说法，不是精确值，
        // 本用例锁定的是“深度 > 进深 ⇒ 全阳台有直射”这一结论。
        // 注意：本用例不设栏杆（任务校验未提栏杆）；栏杆阴影见下个用例单独测。
        var day = SolarCalculator.GetDayInfo(BeijingLat, BeijingLon, new DateOnly(2026, 12, 21), Cst);
        double noonElevation = day.NoonElevationDegrees;
        var balcony = new BalconyGeometry
        {
            DepthMeters = 1.5, TopHeightMeters = 2.8, RailingHeightMeters = 0,
            PlacementHeightMeters = 0, PlacementDistanceFromOuterEdgeMeters = 1.0
        };
        double depth = BalconyCalculator.SunlightDepthMeters(balcony, noonElevation, 180, 180);
        _out.WriteLine($"北京冬至正午高度={noonElevation:F2}°，无约束照入深度={depth:F2}m，进深=1.5m，" +
                       $"有效照入深度=min(1.5, {depth:F2})=1.5m（全阳台）");
        Assert.InRange(depth, 5.0, 6.2);
        Assert.True(depth > balcony.DepthMeters);
        Assert.True(BalconyCalculator.IsDirectSunAtPlacement(balcony, noonElevation, 180, 180));
    }

    [Fact]
    public void Balcony_RailingShadow_AtLowSun()
    {
        // 栏杆阴影单独校验：栏杆高 1.1m 时，冬至正午（26.66°）栏杆阴影长
        // 1.1/tan(26.66°) ≈ 2.19m；地面摆放点在 1.0m 处被栏杆挡住，
        // 在 2.5m 处（阴影外、顶板照入深度 5.58m 内）则有直射。
        var day = SolarCalculator.GetDayInfo(BeijingLat, BeijingLon, new DateOnly(2026, 12, 21), Cst);
        var nearFloor = new BalconyGeometry
        {
            DepthMeters = 1.5, TopHeightMeters = 2.8, RailingHeightMeters = 1.1,
            PlacementHeightMeters = 0, PlacementDistanceFromOuterEdgeMeters = 1.0
        };
        var beyondShadow = new BalconyGeometry
        {
            DepthMeters = 3.0, TopHeightMeters = 2.8, RailingHeightMeters = 1.1,
            PlacementHeightMeters = 0, PlacementDistanceFromOuterEdgeMeters = 2.5
        };
        Assert.False(BalconyCalculator.IsDirectSunAtPlacement(nearFloor, day.NoonElevationDegrees, 180, 180));
        Assert.True(BalconyCalculator.IsDirectSunAtPlacement(beyondShadow, day.NoonElevationDegrees, 180, 180));
    }

    [Fact]
    public void ClimateBaseline_17Cities_SeedValues()
    {
        Assert.Equal(17, ClimateBaselines.All.Count);
        Assert.Equal(2515, ClimateBaselines.FindByCity("北京")!.AnnualSunshineHours);
        Assert.Equal(1965, ClimateBaselines.FindByCity("上海")!.AnnualSunshineHours);
        Assert.Equal(1767, ClimateBaselines.FindByCity("广州")!.AnnualSunshineHours);
        Assert.Equal(990, ClimateBaselines.FindByCity("成都")!.AnnualSunshineHours);
        Assert.Equal(950, ClimateBaselines.FindByCity("重庆")!.AnnualSunshineHours);
        Assert.Equal(3028, ClimateBaselines.FindByCity("拉萨")!.AnnualSunshineHours);
        Assert.Equal("v0.1", ClimateBaselines.Version);

        // 气候修正：实际日照估算 = 直射 × 日照百分率（PRD FR-CLI-02）。
        double estimated = ClimateCalculator.EstimatedActualSunHours(8.0, 0.57);
        _out.WriteLine($"北京示例：直射 8h × 57% = 实际估算 {estimated:F2}h");
        Assert.InRange(estimated, 4.5, 4.6);
    }

    [Fact]
    public void PlantLevels_And_Matching()
    {
        Assert.Equal(LightLevel.FullSun, Plant.LevelFor(6.5));
        Assert.Equal(LightLevel.PartialSun, Plant.LevelFor(4.0));
        Assert.Equal(LightLevel.Shade, Plant.LevelFor(2.0));
        var rose = PlantLibrary.FindByName("月季")!;
        var (match, reason) = PlantLibrary.Evaluate(rose, 2.1);
        _out.WriteLine($"月季在日均 2.1h 下：{match}——{reason}");
        Assert.Equal(PlantMatch.Unsuitable, match);
        Assert.Equal(PlantMatch.Suitable, PlantLibrary.Evaluate(rose, 7.0).Match);
    }

    [Fact]
    public void CoordinateConversion_Beijing_RoundTrip()
    {
        // GCJ-02 偏移为百米量级；往返一次应回到米级精度内。
        var (gcjLat, gcjLon) = GeoCoordinateConverter.Wgs84ToGcj02(BeijingLat, BeijingLon);
        double offsetMeters = Math.Abs(gcjLat - BeijingLat) * 111000;
        _out.WriteLine($"北京 WGS-84→GCJ-02：纬度偏移约 {offsetMeters:F0}m，经度 {gcjLon - BeijingLon:F5}°");
        Assert.InRange(offsetMeters, 10, 2000);
        var (backLat, backLon) = GeoCoordinateConverter.Gcj02ToWgs84(gcjLat, gcjLon);
        Assert.InRange(Math.Abs(backLat - BeijingLat), 0, 0.0001);
        Assert.InRange(Math.Abs(backLon - BeijingLon), 0, 0.0001);
        // 中国境外不转换。
        var (lat, lon) = GeoCoordinateConverter.Wgs84ToGcj02(51.5, -0.12);
        Assert.Equal(51.5, lat);
        Assert.Equal(-0.12, lon);
    }

    [Fact]
    public void ObservationPoint_HeightAboveGround()
    {
        var point = new ObservationPoint { Floor = 3, StoreyHeightMeters = 3.0, ReferenceHeightMeters = 0.9 };
        Assert.Equal(6.9, point.HeightAboveGroundMeters, precision: 1);
        var top = new ObservationPoint { Floor = 15, StoreyHeightMeters = 3.0, ReferenceHeightMeters = 0.9 };
        Assert.Equal(42.9, top.HeightAboveGroundMeters, precision: 1);
    }
}
