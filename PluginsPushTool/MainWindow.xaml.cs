using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;

namespace PluginsPushTool
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window, INotifyPropertyChanged
    {
        public virtual event PropertyChangedEventHandler PropertyChanged;
        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(propertyName));
        }

        public MainWindow()
        {
            InitializeComponent();
        }

        private void PushButton_Click(object sender, RoutedEventArgs e)
        {
            PushTool.Push((this.DataContext as MainWindow_vm));
        }

        private void TextBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            if (!char.IsDigit(e.Text, 0))
            {
                e.Handled = true;
            }
        }

        private void CommitRichTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            (DataContext as MainWindow_vm).CommitMessage = new TextRange(CommitRichTextBox.Document.ContentStart, CommitRichTextBox.Document.ContentEnd).Text;
        }

        private void ChooseUProjectButton_Click(object sender, RoutedEventArgs e)
        {
            var openFileDialog = new OpenFileDialog
            {
                Filter = "Unreal .uproject File (*.uproject)|*.uproject",
                Title = "选择 .uproject 文件",
                Multiselect = false
            };
            if (openFileDialog.ShowDialog() == true)
            {
                (DataContext as MainWindow_vm).UprojectPath = openFileDialog.FileName;
            }
        }

        private void MinimizeClick(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
        private void MaximizeClick(object sender, RoutedEventArgs e) => WindowState = (WindowState == WindowState.Maximized) ? WindowState.Normal : WindowState.Maximized;
        private void CloseClick(object sender, RoutedEventArgs e) => Close();

        private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left)
            {
                DragMove();
            }
        }

        private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            MarqueeTransform.BeginAnimation(TranslateTransform.XProperty, null);

            Dispatcher.BeginInvoke(new Action(() =>
            {
                double canvasWidth = MarqueeCanvas.ActualWidth;
                double textWidth = MarqueeText.ActualWidth;

                if (canvasWidth <= 0 || textWidth <= 0)
                    return;

                var animation = new DoubleAnimation
                {
                    From = canvasWidth,
                    To = -textWidth,
                    Duration = TimeSpan.FromSeconds(15),
                    RepeatBehavior = RepeatBehavior.Forever
                };

                MarqueeTransform.BeginAnimation(TranslateTransform.XProperty, animation);
            }), DispatcherPriority.Loaded);
        }
    }
}