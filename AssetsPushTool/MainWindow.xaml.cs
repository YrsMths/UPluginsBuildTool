using System.Collections.ObjectModel;
using System.Configuration;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using AssetsPushTool.Helper;
using Microsoft.Win32;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace AssetsPushTool
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
        }

        public MainWindow_vm data
        {
            get
            {
                return this.DataContext as MainWindow_vm;
            }
        }

        private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left)
            {
                DragMove();
            }
        }

        private void MinimizeClick(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
        private void MaximizeClick(object sender, RoutedEventArgs e) => WindowState = (WindowState == WindowState.Maximized) ? WindowState.Normal : WindowState.Maximized;
        private void CloseClick(object sender, RoutedEventArgs e) => Close();

        private void CommitRichTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            data.CommitMessage = new TextRange(CommitRichTextBox.Document.ContentStart, CommitRichTextBox.Document.ContentEnd).Text;
        }

        void Push()
        {
            if (!Git.HasUnpulledCommits(data.PluginDir))
            {
                if (WriteVersion() && HashFiles())
                {
                    FolderItem folderItem = new FolderItem("Root");
                    folderItem.Children = data.TreeItems;
                    List<FileItem> fileItems = folderItem.GetAllSelectedFiles();
                    List<string> files = fileItems.Select(x => x.GitPath).ToList();
                    files.Add("VerifyInfo.json");
                    files.Add(System.IO.Path.GetFileName(data.UpluginPath));
                    bool res = Git.CommitAndPushChanges(data.PluginDir, files, data.CommitMessage);
                    if (res) SendMessage();
                    else MessageBox.Show("推送失败", "", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    MessageBox.Show("版本写入失败", "", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
        }

        bool SendMessage()
        {
            try
            {
                if (data.SelectedUser.Ip != string.Empty)
                {
                    var psi = new ProcessStartInfo
                    {
                        FileName = "msg",
                        Arguments = $"/server:{data.SelectedUser.Ip} * \"{data.Message}\"",
                        CreateNoWindow = true,            
                        UseShellExecute = false,         
                        WindowStyle = ProcessWindowStyle.Hidden 
                    };
                    Process.Start(psi);
                    MessageBox.Show("推送完成，\n通知成功。", "", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    MessageBox.Show("推送完成。", "", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"发送消息失败: {ex.Message}");
                MessageBox.Show("推送结束，\n局域网通知失败，请自行告知。", "", MessageBoxButton.OK, MessageBoxImage.Information);
                return false;
            }
            return true;
        }

        public bool WriteVersion()
        {
            bool res = false;
            try
            {
                string upluginJsonContent = File.ReadAllText(data.UpluginPath);
                JObject upluginJson = JObject.Parse(upluginJsonContent);
                upluginJson.Remove("Verified");
                upluginJson["VersionName"] = data.PluginVersion;
                string upluginUpdatedJson = upluginJson.ToString();
                File.WriteAllText(data.UpluginPath, upluginUpdatedJson);
                res = true;
            }
            catch { }
            return res;
        }

        public bool HashFiles()
        {
            bool res = false;
            try
            {
                List<FileItem> files = new List<FileItem>();
                if (!data.HashAll)
                {
                    FolderItem folderItem = new FolderItem("Root");
                    folderItem.Children = data.TreeItems;
                    files = folderItem.GetAllSelectedFiles();
                }
                else
                {
                    string rootPath = Path.GetDirectoryName(data.UpluginPath);
                    string[] allFiles = Directory.GetFiles(rootPath, "*", SearchOption.AllDirectories);
                    foreach (string file in allFiles)
                    {
                        string gitPath = file.Replace(rootPath + "\\", "").Replace("\\", "/");
                        List<string> strings = gitPath.Split("/").ToList();
                        if (strings.Count == 0)
                        {
                            continue;
                        }
                        else if (strings.Count == 1 && !data.DetectDirs.Contains("."))
                        {
                            continue;
                        }
                        else if (!data.DetectDirs.Contains(strings[0]))
                        {
                            continue;
                        }
                        files.Add(new FileItem(file, EGitState.Modified) { GitPath = gitPath });
                    }
                }
                files.Add(new FileItem(data.UpluginPath.Replace("\\", "/"), EGitState.Modified) { GitPath = Path.GetFileName(data.UpluginPath) });
                if (File.Exists(data.HashFile))
                {
                    string hashFileJsonContent = File.ReadAllText(data.HashFile);
                    JObject upluginJson = JObject.Parse(hashFileJsonContent);
                    Dictionary<string, string> hashMap = upluginJson["HashMap"].ToObject<Dictionary<string, string>>();
                    string[] ignoreExtends = ConfigurationManager.AppSettings["IgnoreExtensions"].Replace(" ", "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries);
                    string[] ignoreFolders = ConfigurationManager.AppSettings["IgnoreFolders"].Replace(" ","").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries);
                    foreach (FileItem fileItem in files)
                    {
                        string filePath = fileItem.Path;
                        if (!ignoreExtends.Any(x => filePath.Replace('\\', '/').EndsWith(x)) &&
                        !ignoreFolders.Any(x => filePath.Replace('\\', '/').Contains(x)))
                        {
                            if (fileItem.GitState == EGitState.Added || fileItem.GitState == EGitState.Modified)
                            {
                                hashMap[fileItem.GitPath] = CalculateFileMD5(fileItem.Path);
                            }
                            else if (fileItem.GitState == EGitState.Removed)
                            {
                                hashMap.Remove(fileItem.GitPath);
                            }
                        }
                    }
                    upluginJson["HashMap"] = JObject.FromObject(hashMap);
                    upluginJson["PluginVersionName"] = data.PluginVersion;
                    File.WriteAllText(data.HashFile, upluginJson.ToString(Formatting.Indented));
                    res = true;
                }
            }
            catch { }
            return res;
        }

        private void PushButton_Click(object sender, RoutedEventArgs e)
        {
            FolderItem folderItem = new FolderItem("Root");
            folderItem.Children = data.TreeItems;
            if (folderItem.GetAllSelectedFiles().Count == 0 && !data.HashAll)
            {
                MessageBox.Show("未选中任何文件", "", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (!data.IsPluginVersionLegal())
            {
                MessageBox.Show("版本号不能与初始版本号一致", "", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            Push();
            data.RefreshTree();
        }

        private void ChooseUpluginButton_Click(object sender, RoutedEventArgs e)
        {
            var openFileDialog = new OpenFileDialog
            {
                Filter = "Unreal Plugin Files (*.uplugin)|*.uplugin",
                Title = "选择 .uplugin 文件",
                Multiselect = false
            };
            if (openFileDialog.ShowDialog() == true)
            {
                string gitDir = Path.Combine(Path.GetDirectoryName(openFileDialog.FileName), ".git");
                if (Directory.Exists(gitDir))
                {
                    data.UpluginPath = openFileDialog.FileName;
                }
                else
                {
                    MessageBox.Show("不是有效git库", "", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }

        private void TreeView_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.OriginalSource is CheckBox checkBox)
            {
                checkBox.IsChecked = !checkBox.IsChecked;
                e.Handled = true;
            }
        }

        private void Refresh_Click(object sender, RoutedEventArgs e)
        {
            data.RefreshTree();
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


        public static string CalculateFileMD5(string filePath)
        {
            if (!File.Exists(filePath))
            {
                return string.Empty;
            }

            try
            {
                using (var md5 = MD5.Create())
                using (var stream = File.OpenRead(filePath))
                {
                    byte[] hashBytes = md5.ComputeHash(stream);
                    return ByteArrayToHexString(hashBytes);
                }
            }
            catch (Exception ex)
            {
                return string.Empty;
            }
        }

        private static string ByteArrayToHexString(byte[] bytes)
        {
            StringBuilder sb = new StringBuilder(bytes.Length * 2);
            foreach (byte b in bytes)
            {
                sb.Append(b.ToString("x2"));
            }
            return sb.ToString();
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            //data.SelectedUser = data.SelectedUser;
            NetUsersComboBox.SelectedIndex = 0;
        }
    }
}