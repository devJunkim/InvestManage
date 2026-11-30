using System.Windows.Controls;
using System.Windows;
using System.IO;
using InvestManage.Wpf.ViewModels;
using Microsoft.Win32;

namespace InvestManage.Wpf.Views;

public partial class PricesView : UserControl
{
    public PricesView() => InitializeComponent();

    private void ChooseCsvClicked(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "CSV files (*.csv)|*.csv|All files (*.*)|*.*" };
        if (dialog.ShowDialog() == true && DataContext is PricesViewModel viewModel)
            viewModel.CsvText = File.ReadAllText(dialog.FileName);
    }
}
