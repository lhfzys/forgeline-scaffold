using System.Windows;
using ForgeLine.Desktop.ViewModels;
using ForgeLine.Desktop.Views;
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
        containerRegistry.RegisterSingleton<MainWindowViewModel>();
        containerRegistry.RegisterSingleton<MainWindow>();
    }
}
