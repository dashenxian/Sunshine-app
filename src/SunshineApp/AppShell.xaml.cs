namespace SunshineApp;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();
        Routing.RegisterRoute("observation", typeof(Views.ObservationPointPage));
        Routing.RegisterRoute("compass", typeof(Views.CompassPage));
        Routing.RegisterRoute("map", typeof(Views.MapPage));
        Routing.RegisterRoute("result", typeof(Views.ResultPage));
        Routing.RegisterRoute("comparison", typeof(Views.ComparisonPage));
    }
}
