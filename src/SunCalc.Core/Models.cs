using System;
using System.Collections.Generic;

namespace SunCalc.Core;

/// <summary>观测点类型（PRD 5.4 FR-BAL-01）。</summary>
public enum ObservationPointType
{
    /// <summary>室内窗（买房模式）。</summary>
    Window,
    /// <summary>有顶阳台。</summary>
    CoveredBalcony,
    /// <summary>露天阳台 / 露台。</summary>
    OpenBalcony,
    /// <summary>院子 / 露天地面。</summary>
    Yard,
    /// <summary>室内窗台。</summary>
    Windowsill
}

/// <summary>高度录入方式（PRD 5.3 FR-OBS-02，三选一，入库前统一换算为米）。</summary>
public enum HeightInputMode { DirectMeters, Floors, CategoryEstimate }

/// <summary>距离录入方式（PRD 5.3 FR-OBS-03，三选一，入库前统一换算为米）。</summary>
public enum DistanceInputMode { DirectMeters, MapMeasured, ExperienceValue }

/// <summary>地点 / 房源（PRD 9 Place）。坐标只存 WGS-84，GCJ-02 转换只在地图服务层做。</summary>
public sealed class Listing
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;          // 小区名 / 种植区名
    public string? AddressText { get; set; }
    public double Latitude { get; set; }                      // WGS-84
    public double Longitude { get; set; }                     // WGS-84
    public double? AltitudeMeters { get; set; }
    public string? City { get; set; }                         // 用于阈值与气候基线匹配
    public string? Note { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.Now;
    public List<ObservationPoint> ObservationPoints { get; set; } = new();
}

/// <summary>观测点（PRD 9 ObservationPoint）。</summary>
public sealed class ObservationPoint
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ListingId { get; set; }
    public string Name { get; set; } = string.Empty;          // 如“客厅窗”“阳台靠外”
    public ObservationPointType Type { get; set; } = ObservationPointType.Window;

    /// <summary>所在楼层（1 = 地面层）。</summary>
    public int Floor { get; set; } = 1;
    /// <summary>层高（米），默认 3，可改。</summary>
    public double StoreyHeightMeters { get; set; } = 3.0;
    /// <summary>参考点离本层地面高度（米）：窗台默认约 0.9，花架/地面可改。</summary>
    public double ReferenceHeightMeters { get; set; } = 0.9;

    /// <summary>朝向角（真北 0° 顺时针）。</summary>
    public double OrientationAzimuthDegrees { get; set; } = 180.0;

    /// <summary>观测点离地面高度 = (楼层-1)×层高 + 参考点高度（PRD 6.3）。</summary>
    public double HeightAboveGroundMeters => (Floor - 1) * StoreyHeightMeters + ReferenceHeightMeters;

    public BalconyGeometry? Balcony { get; set; }
    public List<Obstacle> Obstacles { get; set; } = new();
}

/// <summary>有顶阳台几何（PRD 5.4 FR-BAL-02）。</summary>
public sealed class BalconyGeometry
{
    /// <summary>阳台进深（米）：外沿到内墙的水平距离。</summary>
    public double DepthMeters { get; set; }
    /// <summary>顶板下沿到阳台地面的高度（米）。</summary>
    public double TopHeightMeters { get; set; }
    /// <summary>栏杆高度（米），0 表示无栏杆。</summary>
    public double RailingHeightMeters { get; set; }
    public bool HasLeftSideWall { get; set; }
    public bool HasRightSideWall { get; set; }
    /// <summary>摆放点离外沿的距离（米），0 = 靠外沿。</summary>
    public double PlacementDistanceFromOuterEdgeMeters { get; set; }
    /// <summary>摆放点高度（米）：地面 0，花架层按实际填。</summary>
    public double PlacementHeightMeters { get; set; }
}

/// <summary>
/// 遮挡（PRD 9 Obstruction）。方位区间存真北角度，高度/距离统一存米，
/// 楼层仅为录入方式，入库前换算并同时保留原始录入值以便回改。
/// </summary>
public sealed class Obstacle
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ObservationPointId { get; set; }
    public string Name { get; set; } = string.Empty;
    /// <summary>方位起始角（真北 0° 顺时针）。</summary>
    public double AzimuthStartDegrees { get; set; }
    /// <summary>方位结束角（真北 0° 顺时针）。区间可跨 0°（如 350°→10°）。</summary>
    public double AzimuthEndDegrees { get; set; }
    /// <summary>遮挡物顶部相对地面的高度（米）。</summary>
    public double TopHeightMeters { get; set; }
    public HeightInputMode HeightMode { get; set; } = HeightInputMode.DirectMeters;
    public double? RawHeightInput { get; set; }
    public int? RawFloors { get; set; }
    /// <summary>观测点到遮挡物的水平距离（米）。</summary>
    public double DistanceMeters { get; set; }
    public DistanceInputMode DistanceMode { get; set; } = DistanceInputMode.DirectMeters;
    public double? RawDistanceInput { get; set; }
    public bool IsEnabled { get; set; } = true;

    /// <summary>楼层换算：楼层数 × 层高（默认 3 米）。</summary>
    public static double FloorsToHeightMeters(int floors, double storeyHeightMeters = 3.0)
        => floors * storeyHeightMeters;

    /// <summary>方位角是否落在该遮挡的方位区间内（正确处理跨 0°）。</summary>
    public bool ContainsAzimuth(double azimuthDegrees)
    {
        double az = SolarCalculator.NormalizeDegrees(azimuthDegrees);
        double start = SolarCalculator.NormalizeDegrees(AzimuthStartDegrees);
        double end = SolarCalculator.NormalizeDegrees(AzimuthEndDegrees);
        if (start <= end) return az >= start && az <= end;
        return az >= start || az <= end; // 跨 0° 区间
    }
}

/// <summary>光照分级（PRD 5.7 FR-PLANT-01，按日均直射时长）。</summary>
public enum LightLevel
{
    /// <summary>全日照：≥ 6 小时/日。</summary>
    FullSun,
    /// <summary>半日照：3–6 小时/日。</summary>
    PartialSun,
    /// <summary>耐阴：&lt; 3 小时/日。</summary>
    Shade
}

/// <summary>植物（PRD 9 Plant，附录 A 为种子数据）。</summary>
public sealed class Plant
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public LightLevel LightLevel { get; set; }
    /// <summary>最低直射时长（小时/日）。</summary>
    public double MinDirectSunHours { get; set; }
    public bool AfraidOfScorchingSun { get; set; }
    public string? Note { get; set; }
    public bool IsUserCreated { get; set; }

    public static LightLevel LevelFor(double directSunHoursPerDay)
        => directSunHoursPerDay >= 6.0 ? LightLevel.FullSun
         : directSunHoursPerDay >= 3.0 ? LightLevel.PartialSun
         : LightLevel.Shade;
}

/// <summary>逐分钟直射判定的结果（PRD 5.5 FR-RES-01）。</summary>
public sealed record DirectSunResult(
    DateOnly Date,
    DateTimeOffset? Sunrise,
    DateTimeOffset? Sunset,
    DateTimeOffset? FirstDirectSun,
    DateTimeOffset? LastDirectSun,
    TimeSpan TotalDirectSun,
    TimeSpan TheoreticalDayLength,
    TimeSpan LongestContinuousDirectSun,
    IReadOnlyList<(DateTimeOffset Start, DateTimeOffset End)> DirectIntervals,
    IReadOnlyList<(DateTimeOffset Start, DateTimeOffset End, string Blocker)> BlockedIntervals)
{
    /// <summary>9:00–15:00 时段内的直射时长（PRD FR-HOME-03，避免早晚斜射凑时长）。</summary>
    public TimeSpan DirectSun0900To1500
    {
        get
        {
            if (Sunrise is null) return TimeSpan.Zero;
            var offset = Sunrise.Value.Offset;
            var windowStart = new DateTimeOffset(Date.Year, Date.Month, Date.Day, 9, 0, 0, offset);
            var windowEnd = new DateTimeOffset(Date.Year, Date.Month, Date.Day, 15, 0, 0, offset);
            TimeSpan total = TimeSpan.Zero;
            foreach (var (start, end) in DirectIntervals)
            {
                var s = start > windowStart ? start : windowStart;
                var e = end < windowEnd ? end : windowEnd;
                if (e > s) total += e - s;
            }
            return total;
        }
    }
}
