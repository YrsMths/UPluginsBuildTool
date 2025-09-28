using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using Microsoft.Win32;

namespace PluginsPushTool
{
    /// <summary>
    /// PluginItemControl.xaml 的交互逻辑
    /// </summary>
    public partial class PluginItemControl : UserControl
    {
        public PluginItemControl()
        {
            InitializeComponent();
        }

        public PluginItem_vm data
        {
            get
            {
                return this.DataContext as PluginItem_vm;
            }
        }

        private void MajorVersion_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            if (!char.IsDigit(e.Text, 0) && e.Text != ".")
            {
                e.Handled = true;
            }
        }

        private void MajorVersion_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            var textBox = (TextBox)sender;
            if (e.Key == Key.OemPeriod || e.Key == Key.Decimal)
            {
                e.Handled = true;
                MoveToNextTextBox(textBox);
            }
        }

        private void MoveToNextTextBox(TextBox current)
        {
            if (current == MajorVersion && MajorVersion.Text != "")
            {
                data.MinorVersion = "";
                data.OnPropertyChanged(nameof(data.MinorVersion));
                MinorVersion.Focus();
            }
            else if (current == MinorVersion && MinorVersion.Text != "")
            {
                data.PatchVersion = "";
                data.OnPropertyChanged(nameof(data.PatchVersion));
                PatchVersion.Focus();
            }
            else if (current == PatchVersion && PatchVersion.Text != "")
            {
                data.BuildVersion = "";
                data.OnPropertyChanged(nameof(data.BuildVersion));
                BuildVersion.Focus();
            }
        }

        private void ChooseUPluginButton_Click(object sender, RoutedEventArgs e)
        {
            if (data.mainWindow_vm.IsEnvValid())
            {
                var openFileDialog = new OpenFileDialog
                {
                    Filter = "Unreal Plugin Files (*.uplugin)|*.uplugin",
                    Title = "选择 .uplugin 文件",
                    InitialDirectory = $"{data.mainWindow_vm.UprojectDir}",
                    Multiselect = false
                };
                if (openFileDialog.ShowDialog() == true)
                {
                    if (openFileDialog.FileName.StartsWith(data.mainWindow_vm.UprojectDir) ||
                        openFileDialog.FileName.StartsWith(data.mainWindow_vm.CurrentUEBuildVersion.InstallPath.Replace('/', '\\')))
                    {
                        data.PluginPath = openFileDialog.FileName;
                    }
                    else
                    {
                        data.PluginPath = string.Empty;
                    }
                }
            }
            else
            {
                MessageBox.Show("请先选择项目与编译引擎！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void RemoveButton_Click(object sender, RoutedEventArgs e)
        {
            data.mainWindow_vm.RemovePluginItem(data);
        }

        private void AddButton_Click(object sender, RoutedEventArgs e)
        {
            data.mainWindow_vm.AddPluginItem();
        }

        private void MajorVersion_GotFocus(object sender, RoutedEventArgs e)
        {
            if (sender is TextBox textBox)
            {
                textBox.SelectAll();
            }
        }

        private void MajorVersion_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            var textBox = sender as TextBox;
            if (textBox != null && !textBox.IsKeyboardFocusWithin)
            {
                textBox.Focus();
                e.Handled = true;
            }
        }
    }
}
