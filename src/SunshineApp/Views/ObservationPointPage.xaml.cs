using SunshineApp.ViewModels;

namespace SunshineApp.Views;

public partial class ObservationPointPage : ContentPage
{
    public ObservationPointPage(ObservationPointViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
