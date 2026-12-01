using System;
using System.Collections.Generic;

namespace SunCalc.Core;

/// <summary>
/// 遮挡角计算（PRD 6.3 CALC-03）与逐分钟直射判定（PRD 6.2 CALC-02）。
/// </summary>
public static class ObstructionCalculator
{
    /// <summary>
    /// 遮挡角 = arctan((遮挡物顶部高度 − 观测点高度) / 水平距离)。
    /// 相对高差 ≤ 0 时返回 ≤ 0，表示该遮挡不产生遮挡（太阳一升起即可见）。
    /// </summary>
    public static double ObstructionAngleDegrees(double obstacleTopHeightMeters, double observerHeightMeters, double distanceMeters)
    {
        if (distanceMeters <= 0) throw new ArgumentOutOfRangeException(nameof(distanceMeters), "水平距离必须大于 0。");
        double relativeHeight = obstacleTopHeightMeters - observerHeightMeters;
        return SolarCalculator.Rad2Deg(Math.Atan2(relativeHeight, distanceMeters));
    }

    public static double ObstructionAngleDegrees(Obstacle obstacle, double observerHeightMeters)
        => ObstructionAngleDegrees(obstacle.TopHeightMeters, observerHeightMeters, obstacle.DistanceMeters);

    /// <summary>
    /// 给定方位角上生效的最大遮挡角（多个遮挡取最高者，PRD FR-OBS-04）。
    /// 返回 null 表示该方位上没有任何已启用的遮挡。
    /// </summary>
    public static double? MaxObstructionAngleDegrees(
        IReadOnlyList<Obstacle> obstacles, double azimuthDegrees, double observerHeightMeters)
    {
        double? max = null;
        foreach (var obstacle in obstacles)
        {
            if (!obstacle.IsEnabled) continue;
            if (!obstacle.ContainsAzimuth(azimuthDegrees)) continue;
            double angle = ObstructionAngleDegrees(obstacle, observerHeightMeters);
            if (max is null || angle > max.Value) max = angle;
        }
        return max;
    }

    /// <summary>
    /// 该时刻是否被外部遮挡挡住：太阳高度角 ≤ 该方位最大遮挡角即被挡。
    /// 太阳在地平线以下时不算直射，也不算“被挡”（由调用方按高度角 &gt; 0 另行判定）。
    /// </summary>
    public static bool IsBlockedByObstacles(
        IReadOnlyList<Obstacle> obstacles, double azimuthDegrees, double elevationDegrees, double observerHeightMeters,
        out string? blockerName)
    {
        blockerName = null;
        double? max = null;
        foreach (var obstacle in obstacles)
        {
            if (!obstacle.IsEnabled) continue;
            if (!obstacle.ContainsAzimuth(azimuthDegrees)) continue;
            double angle = ObstructionAngleDegrees(obstacle, observerHeightMeters);
            if (max is null || angle > max.Value)
            {
                max = angle;
                blockerName = obstacle.Name;
            }
        }
        if (max is null) return false;
        return elevationDegrees <= max.Value;
    }
}

/// <summary>
/// 阳台几何计算（PRD 6.4 CALC-04）。
/// 照入深度 = (顶板下沿高度 − 摆放点高度) / tan(太阳高度角)，
/// 且太阳方位须在阳台开口方位范围内；摆放点离外沿距离小于照入深度时有直射。
/// </summary>
public static class BalconyCalculator
{
    /// <summary>
    /// 无约束的照入深度（米）。太阳在阳台开口范围外或高度角 ≤ 0 时返回 0。
    /// 开口范围默认以朝向为中心 ±90°（太阳在阳台前方半圆内才照得进来）。
    /// </summary>
    public static double SunlightDepthMeters(
        BalconyGeometry balcony, double sunElevationDegrees, double sunAzimuthDegrees, double facingAzimuthDegrees)
    {
        if (sunElevationDegrees <= 0) return 0;
        double diff = Math.Abs(SolarCalculator.NormalizeDegrees(sunAzimuthDegrees - facingAzimuthDegrees));
        if (diff > 180) diff = 360 - diff;
        if (diff > 90.0) return 0; // 太阳在阳台背后
        double effectiveHeight = balcony.TopHeightMeters - balcony.PlacementHeightMeters;
        if (effectiveHeight <= 0) return 0;
        return effectiveHeight / Math.Tan(SolarCalculator.Deg2Rad(sunElevationDegrees));
    }

    /// <summary>摆放点是否有直射（只算阳台自身几何，不含外部遮挡）。</summary>
    public static bool IsDirectSunAtPlacement(
        BalconyGeometry balcony, double sunElevationDegrees, double sunAzimuthDegrees, double facingAzimuthDegrees)
    {
        double depth = SunlightDepthMeters(balcony, sunElevationDegrees, sunAzimuthDegrees, facingAzimuthDegrees);
        if (depth <= 0) return false;
        if (balcony.PlacementDistanceFromOuterEdgeMeters > depth) return false;
        // 栏杆阴影：摆放点越靠里、太阳越低，栏杆顶的遮挡角越大。
        if (balcony.RailingHeightMeters > balcony.PlacementHeightMeters
            && balcony.PlacementDistanceFromOuterEdgeMeters > 0)
        {
            double railingAngle = SolarCalculator.Rad2Deg(Math.Atan2(
                balcony.RailingHeightMeters - balcony.PlacementHeightMeters,
                balcony.PlacementDistanceFromOuterEdgeMeters));
            if (sunElevationDegrees <= railingAngle) return false;
        }
        return true;
    }
}
