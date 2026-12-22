using System.Windows;
using ForgeLine.Desktop.ViewModels;
using Wpf.Ui.Controls;

namespace ForgeLine.Desktop.Views;

public partial class MainWindow : FluentWindow
{
    public MainWindow(MainWindowViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
