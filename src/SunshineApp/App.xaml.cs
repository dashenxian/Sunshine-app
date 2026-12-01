namespace SunshineApp;

public partial class App : Application
{
    public App()
    {
        InitializeComponent();
    }

    // .NET 10 MAUI：Application.MainPage 已过时，改重写 CreateWindow。
    // 之前在构造函数里写 MainPage = new AppShell()，编 Android 会报 CS0618 警告。
    protected override Window CreateWindow(IActivationState? activationState)
    {
        return new Window(new AppShell());
    }
}
