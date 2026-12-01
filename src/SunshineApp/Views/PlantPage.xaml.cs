using SunshineApp.ViewModels;

namespace SunshineApp.Views;

public partial class PlantPage : ContentPage
{
    public PlantPage(PlantViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
