using System;
using System.Collections.Generic;
using System.Linq;

namespace SunCalc.Core;

/// <summary>植物匹配结论（PRD FR-PLANT-04）。</summary>
public enum PlantMatch { Suitable, Marginal, Unsuitable }

/// <summary>
/// 植物库种子数据（PRD 附录 A）。正式上线前每条需求值需逐项复核；
/// 用户自建植物不受此表限制。
/// </summary>
public static class PlantLibrary
{
    public static readonly IReadOnlyList<Plant> DefaultPlants = new[]
    {
        new Plant { Name = "月季", LightLevel = LightLevel.FullSun, MinDirectSunHours = 6,
            Note = "不足易徒长、少开花" },
        new Plant { Name = "三角梅", LightLevel = LightLevel.FullSun, MinDirectSunHours = 6,
            Note = "喜阳，越晒花越多" },
        new Plant { Name = "多肉植物", LightLevel = LightLevel.FullSun, MinDirectSunHours = 6,
            AfraidOfScorchingSun = true, Note = "夏季午后暴晒注意遮阴" },
        new Plant { Name = "茉莉", LightLevel = LightLevel.FullSun, MinDirectSunHours = 6,
            Note = "喜阳喜暖" },
        new Plant { Name = "向日葵", LightLevel = LightLevel.FullSun, MinDirectSunHours = 6,
            Note = "需全日照与开阔空间" },
        new Plant { Name = "绣球", LightLevel = LightLevel.PartialSun, MinDirectSunHours = 3,
            AfraidOfScorchingSun = true, Note = "夏季午后强直射易晒伤，偏好上午光" },
        new Plant { Name = "薄荷", LightLevel = LightLevel.PartialSun, MinDirectSunHours = 3,
            Note = "半日照即可，耐阴性一般" },
        new Plant { Name = "吊兰", LightLevel = LightLevel.PartialSun, MinDirectSunHours = 3,
            Note = "明亮散射光为佳" },
        new Plant { Name = "龟背竹", LightLevel = LightLevel.Shade, MinDirectSunHours = 0,
            Note = "以散射光为主，强直射反而伤叶" },
        new Plant { Name = "蕨类", LightLevel = LightLevel.Shade, MinDirectSunHours = 0,
            Note = "喜阴湿，忌直射" },
        new Plant { Name = "绿萝", LightLevel = LightLevel.Shade, MinDirectSunHours = 0,
            Note = "耐阴，散射光即可" },
    };

    public static Plant? FindByName(string name)
        => DefaultPlants.FirstOrDefault(p => p.Name == name);

    /// <summary>
    /// 按某月日均直射时长匹配植物。适合：达到最低需求；勉强：达到需求的 50%–100%；
    /// 不适合：低于 50%。分级按季节分别给，不用全年平均掩盖冬季不足（PRD FR-PLANT-01）。
    /// </summary>
    public static (PlantMatch Match, string Reason) Evaluate(Plant plant, double averageDailyDirectSunHours)
    {
        if (plant.MinDirectSunHours <= 0)
        {
            return averageDailyDirectSunHours <= 3.0
                ? (PlantMatch.Suitable, $"{plant.Name}耐阴，当前日均直射 {averageDailyDirectSunHours:F1} 小时，以散射光为主即可。")
                : (PlantMatch.Marginal, $"{plant.Name}耐阴，当前日均直射 {averageDailyDirectSunHours:F1} 小时偏强，注意避开午后强光。");
        }
        if (averageDailyDirectSunHours >= plant.MinDirectSunHours)
            return (PlantMatch.Suitable,
                $"{plant.Name}需要 ≥{plant.MinDirectSunHours:F0} 小时直射，当前日均 {averageDailyDirectSunHours:F1} 小时，满足。");
        if (averageDailyDirectSunHours >= plant.MinDirectSunHours * 0.5)
            return (PlantMatch.Marginal,
                $"{plant.Name}需要 ≥{plant.MinDirectSunHours:F0} 小时直射，当前日均 {averageDailyDirectSunHours:F1} 小时，勉强——可能徒长、少开花。");
        return (PlantMatch.Unsuitable,
            $"{plant.Name}需要 ≥{plant.MinDirectSunHours:F0} 小时直射，当前日均只有 {averageDailyDirectSunHours:F1} 小时，不适合。");
    }

    /// <summary>按当前日均直射时长筛出适合的植物。</summary>
    public static IReadOnlyList<Plant> SuitablePlants(double averageDailyDirectSunHours)
        => DefaultPlants.Where(p => Evaluate(p, averageDailyDirectSunHours).Match == PlantMatch.Suitable).ToList();
}
