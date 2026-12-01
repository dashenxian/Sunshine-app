using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SunCalc.Core;

namespace SunshineApp.ViewModels;

/// <summary>养花页（PRD 5.7）：光照分级、植物匹配、摆放建议。分级按季节分别给。</summary>
public partial class PlantViewModel : ObservableObject
{
    [ObservableProperty] private double _averageDailyDirectSunHours;
    [ObservableProperty] private ObservableCollection<Plant> _suitablePlants = new();
    [ObservableProperty] private string _levelText = string.Empty;
    [ObservableProperty] private string _advice = string.Empty;

    [RelayCommand]
    private void Evaluate()
    {
        var level = Plant.LevelFor(AverageDailyDirectSunHours);
        LevelText = level switch
        {
            LightLevel.FullSun => $"日均直射 {AverageDailyDirectSunHours:F1} 小时：全日照（≥6h）",
            LightLevel.PartialSun => $"日均直射 {AverageDailyDirectSunHours:F1} 小时：半日照（3–6h）",
            _ => $"日均直射 {AverageDailyDirectSunHours:F1} 小时：耐阴（<3h）"
        };
        SuitablePlants = new ObservableCollection<Plant>(PlantLibrary.SuitablePlants(AverageDailyDirectSunHours));
        Advice = level == LightLevel.FullSun
            ? "喜阳植物可放靠外；多肉等怕暴晒的注意夏季午后遮阴。"
            : level == LightLevel.PartialSun
                ? "适合绣球、薄荷等；全日照植物放这里会徒长、少开花。"
                : "只适合龟背竹、蕨类、绿萝等耐阴植物，以散射光为主。";
    }

    [RelayCommand]
    private void EvaluatePlant(Plant plant)
    {
        var (match, reason) = PlantLibrary.Evaluate(plant, AverageDailyDirectSunHours);
        Advice = $"{match}——{reason}";
    }
}
