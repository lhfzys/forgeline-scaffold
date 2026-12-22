using System.Windows;
using ForgeLine.Desktop.Navigation;
using ForgeLine.Desktop.ViewModels;
using ForgeLine.Desktop.Views;
using ForgeLine.UI.Theming;
using Prism.DryIoc;
using Prism.Ioc;

namespace ForgeLine.Desktop;

public partial class App : PrismApplication
{
    protected override Window CreateShell()
    {
        return Container.Resolve<MainWindow>();
    }

    protected override void RegisterTypes(IContainerRegistry containerRegistry)
    {
        containerRegistry.RegisterInstance(new ThemeService(Resources));
        containerRegistry.RegisterSingleton<MainWindowViewModel>();
        containerRegistry.RegisterSingleton<MainWindow>();
        containerRegistry.RegisterForNavigation<OverviewView>(NavigationRoutes.Overview);
        containerRegistry.RegisterForNavigation<DeviceCenterView>(NavigationRoutes.DeviceCenter);
    }
}
