using System.Windows;
using ForgeLine.Desktop.ViewModels;
using Wpf.Ui.Controls;

namespace ForgeLine.Desktop.Views;

public partial class MainWindow : FluentWindow
{
    private readonly MainWindowViewModel _viewModel;

    public MainWindow(MainWindowViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;

        // Let Prism finish creating the ContentRegion before requesting the first page.
        Dispatcher.BeginInvoke(
            new Action(_viewModel.InitializeNavigation),
            System.Windows.Threading.DispatcherPriority.ContextIdle);
    }
}
