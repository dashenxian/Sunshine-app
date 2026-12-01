using SunshineApp.ViewModels;

namespace SunshineApp.Views;

public partial class CompassPage : ContentPage
{
    public CompassPage(CompassViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is CompassViewModel vm) vm.Start();
    }

    protected override void OnDisappearing()
    {
        if (BindingContext is CompassViewModel vm) vm.Stop();
        base.OnDisappearing();
    }
}
