using System;
using System.Collections.Generic;

namespace SunCalc.Core;

/// <summary>
/// 日期模式：买房看最差日（冬至日/大寒日），养花看全年（PRD 3、5.5）。
/// 冬至日/大寒日的具体日期按年份算（冬至约 12 月 21–22 日，大寒约 1 月 20 日），
/// 这里用天文近似：冬至取当年 12 月 21 日，大寒取次年/当年 1 月 20 日——
/// 太阳位置本身由日期逐日算，±1 天对正午高度的影响 &lt; 0.1°，不影响判定量级。
/// </summary>
public enum DateMode { Today, WinterSolstice, GreatCold, Custom }

/// <summary>
/// 逐分钟直射判定与日期计算（PRD 6.2 CALC-02）。
/// 步长默认 1 分钟；单日逐分钟计算在中端手机上目标 100ms 内（PRD 7）。
/// </summary>
public static class DaylightCalculator
{
    public static DateOnly ResolveDate(DateMode mode, DateOnly? customDate = null, int year = 0)
    {
        int y = year == 0 ? DateTime.Now.Year : year;
        return mode switch
        {
            DateMode.Today => DateOnly.FromDateTime(DateTime.Now),
            DateMode.WinterSolstice => new DateOnly(y, 12, 21),
            DateMode.GreatCold => new DateOnly(y, 1, 20),
            DateMode.Custom => customDate ?? DateOnly.FromDateTime(DateTime.Now),
            _ => DateOnly.FromDateTime(DateTime.Now)
        };
    }

    /// <summary>
    /// 计算某观测点某日的直射结果。阳台观测点传入 <paramref name="balcony"/>
    /// 与朝向后，叠加阳台几何约束；不传则只算外部遮挡。
    /// </summary>
    public static DirectSunResult CalculateDirectSun(
        double latitudeDegrees,
        double longitudeDegrees,
        DateOnly date,
        TimeSpan timeZoneOffset,
        double observerHeightMeters,
        IReadOnlyList<Obstacle>? obstacles = null,
        BalconyGeometry? balcony = null,
        double facingAzimuthDegrees = 180.0,
        int stepMinutes = 1)
    {
        obstacles ??= Array.Empty<Obstacle>();
        var day = SolarCalculator.GetDayInfo(latitudeDegrees, longitudeDegrees, date, timeZoneOffset);

        if (day.IsPolarNight || day.Sunrise is null || day.Sunset is null)
        {
            return new DirectSunResult(date, day.Sunrise, day.Sunset, null, null,
                TimeSpan.Zero, day.DayLength, TimeSpan.Zero,
                Array.Empty<(DateTimeOffset, DateTimeOffset)>(),
                Array.Empty<(DateTimeOffset, DateTimeOffset, string)>());
        }
        if (day.IsPolarDay)
        {
            // 极昼：按日出=当日 0:00、日落=次日 0:00 处理，仍逐分钟判定遮挡。
            var midnight = new DateTimeOffset(date.Year, date.Month, date.Day, 0, 0, 0, timeZoneOffset);
            day = day with { Sunrise = midnight, Sunset = midnight.AddDays(1) };
        }

        var directIntervals = new List<(DateTimeOffset Start, DateTimeOffset End)>();
        var blockedIntervals = new List<(DateTimeOffset Start, DateTimeOffset End, string Blocker)>();
        DateTimeOffset? currentDirectStart = null;
        DateTimeOffset? currentBlockedStart = null;
        string currentBlocker = string.Empty;
        DateTimeOffset? firstDirect = null;
        DateTimeOffset? lastDirect = null;
        TimeSpan longestContinuous = TimeSpan.Zero;

        void CloseDirect(DateTimeOffset end)
        {
            if (currentDirectStart is null) return;
            directIntervals.Add((currentDirectStart.Value, end));
            if (end - currentDirectStart.Value > longestContinuous)
                longestContinuous = end - currentDirectStart.Value;
            currentDirectStart = null;
        }
        void CloseBlocked(DateTimeOffset end)
        {
            if (currentBlockedStart is null) return;
            blockedIntervals.Add((currentBlockedStart.Value, end, currentBlocker));
            currentBlockedStart = null;
        }

        var cursor = day.Sunrise!.Value;
        var sunset = day.Sunset!.Value;
        while (cursor <= sunset)
        {
            var pos = SolarCalculator.GetSunPosition(latitudeDegrees, longitudeDegrees, cursor);
            bool isDirect = false;
            string? blocker = null;
            if (pos.ElevationDegrees > 0)
            {
                bool blockedByObstacle = ObstructionCalculator.IsBlockedByObstacles(
                    obstacles, pos.AzimuthDegrees, pos.ElevationDegrees, observerHeightMeters, out blocker);
                bool blockedByBalcony = balcony is not null
                    && !BalconyCalculator.IsDirectSunAtPlacement(
                        balcony, pos.ElevationDegrees, pos.AzimuthDegrees, facingAzimuthDegrees);
                isDirect = !blockedByObstacle && !blockedByBalcony;
                if (blockedByBalcony && blocker is null) blocker = "阳台顶板/栏杆";
            }

            if (isDirect)
            {
                currentDirectStart ??= cursor;
                firstDirect ??= cursor;
                lastDirect = cursor;
                CloseBlocked(cursor);
            }
            else
            {
                CloseDirect(cursor);
                if (pos.ElevationDegrees > 0)
                {
                    if (currentBlockedStart is null)
                    {
                        currentBlockedStart = cursor;
                        currentBlocker = blocker ?? "遮挡";
                    }
                    else if (currentBlocker != (blocker ?? "遮挡"))
                    {
                        CloseBlocked(cursor);
                        currentBlockedStart = cursor;
                        currentBlocker = blocker ?? "遮挡";
                    }
                }
                else
                {
                    CloseBlocked(cursor);
                }
            }
            cursor = cursor.AddMinutes(stepMinutes);
        }
        CloseDirect(sunset);
        CloseBlocked(sunset);

        TimeSpan total = TimeSpan.Zero;
        foreach (var (s, e) in directIntervals) total += e - s;

        return new DirectSunResult(date, day.Sunrise, day.Sunset, firstDirect, lastDirect,
            total, day.DayLength, longestContinuous, directIntervals, blockedIntervals);
    }

    /// <summary>某月每日直射时长的平均值（用于全年页月度曲线，PRD 5.5 FR-RES-05）。</summary>
    public static double AverageDailyDirectSunMinutesInMonth(
        double latitudeDegrees, double longitudeDegrees, int year, int month, TimeSpan timeZoneOffset,
        double observerHeightMeters, IReadOnlyList<Obstacle>? obstacles = null,
        BalconyGeometry? balcony = null, double facingAzimuthDegrees = 180.0)
    {
        int days = DateTime.DaysInMonth(year, month);
        double total = 0;
        for (int d = 1; d <= days; d++)
        {
            var r = CalculateDirectSun(latitudeDegrees, longitudeDegrees, new DateOnly(year, month, d),
                timeZoneOffset, observerHeightMeters, obstacles, balcony, facingAzimuthDegrees);
            total += r.TotalDirectSun.TotalMinutes;
        }
        return total / days;
    }
}
