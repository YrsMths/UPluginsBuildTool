using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.ComponentModel.Design.Serialization;
using System.Configuration;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics.X86;
using System.Security.Policy;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using AssetsPushTool.Helper;
using Newtonsoft.Json.Linq;

namespace AssetsPushTool
{
    public enum EGitState
    {
        None = 0,
        Added = 1,
        Modified = 2,
        Removed = 3,
    }

    public abstract class TreeItem : DependencyObject, INotifyPropertyChanged
    {
        public virtual event PropertyChangedEventHandler PropertyChanged;
        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(propertyName));
        }

        EGitState _GitState;
        public EGitState GitState
        {
            get
            {
                return _GitState;
            }
            set
            {
                _GitState = value;
                OnPropertyChanged(nameof(GitState));
            }
        }

        public string Path { get; set; }

        public string GitPath { get; set; }

        string _Name;
        public string Name
        {
            get => _Name;
            set
            {
                _Name = value;
                OnPropertyChanged(nameof(Name));
            }
        }

        bool? _IsChecked = false;
        public bool? IsChecked
        {
            get
            {
                return _IsChecked;
            }
            set
            {
                _IsChecked = value;
                OnPropertyChanged(nameof(IsChecked));
                if (Parent != null)
                {
                    Parent.TreeOnFolderItemIsCheckedChanged();
                }
            }
        }

        public bool IsExpanded { get; set; }

        public bool IsFolderItem { get; set; } = false;

        protected TreeItem(string path)
        {
            Path = path;
            Name = System.IO.Path.GetFileName(Path);
        }

        public FolderItem Parent { get; set; }

    }

    public class FolderItem : TreeItem
    {
        public ObservableCollection<TreeItem> Children
        {
            get;
            set;
        }

        public new bool? IsChecked
        {
            get
            {
                bool AllTrue = true;
                bool AnyTrue = false;
                foreach (var child in Children)
                {
                    bool? isChecked = (child is FolderItem) ? (child as FolderItem).IsChecked : child.IsChecked;
                    AllTrue &= Convert.ToBoolean(isChecked);
                    AnyTrue |= Convert.ToBoolean(isChecked);
                }
                if (AllTrue) return true;
                if (!AnyTrue) return false;
                return null;
            }
            set
            {
                foreach (var child in Children)
                {
                    if (child is FolderItem)
                    {
                        (child as FolderItem).IsChecked = value;
                        (child as FolderItem).OnPropertyChanged(nameof(IsChecked));
                    }
                    else
                    {
                        child.IsChecked = value;
                    }
                }
                TreeOnFolderItemIsCheckedChanged();
            }
        }

        public void TreeOnFolderItemIsCheckedChanged()
        {
            OnPropertyChanged(nameof(IsChecked));
            if (Parent != null)
            {
                Parent.OnPropertyChanged(nameof(IsChecked));
                Parent.TreeOnFolderItemIsCheckedChanged();
            }
        }

        public List<FileItem> GetAllSelectedFiles()
        {
            List<FileItem> filenames = new List<FileItem>();
            foreach (var child in Children)
            {
                if (child is FileItem && Convert.ToBoolean(child.IsChecked))
                {
                    filenames.Add(child as FileItem);
                }
                if (child is FolderItem)
                {
                    filenames = filenames.Concat((child as FolderItem).GetAllSelectedFiles()).ToList();
                }
            }
            return filenames;
        }

        public FolderItem(string path) : base(path)
        {
            IsFolderItem = true;
            if (Directory.Exists(Path))
            {
                Name = System.IO.Path.GetFileName(Path);
            }
            Children = new ObservableCollection<TreeItem>();
        }
    }

    public class FileItem : TreeItem
    {
        public FileItem(string name, EGitState eGitState = EGitState.None) : base(name)
        {
            GitState = eGitState;
        }
    }

    public class NetUser : INotifyPropertyChanged
    {
        public virtual event PropertyChangedEventHandler PropertyChanged;
        public virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(propertyName));
        }

        string _Ip = string.Empty;
        public string Ip
        {
            get => _Ip;
            set
            {
                _Ip = value;
                OnPropertyChanged(nameof(Ip));
            }
        }

        string _UserName = string.Empty;
        public string UserName
        {
            get => _UserName;
            set
            {
                _UserName = value;
                OnPropertyChanged(nameof(UserName));
            }
        }
    }

    public class MainWindow_vm : INotifyPropertyChanged
    {
        public virtual event PropertyChangedEventHandler PropertyChanged;
        public virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(propertyName));
        }

        public string PluginDir;

        string _PluginName;
        public string PluginName
        {
            get => _PluginName;
            set
            {
                _PluginName = value;
                OnPropertyChanged(nameof(PluginName));
            }
        }

        string _UpluginPath = string.Empty;
        public string UpluginPath
        {
            get => _UpluginPath;
            set
            {
                if (_UpluginPath != value)
                {
                    _UpluginPath = value;
                    RefreshTree();
                    OnPropertyChanged(nameof(UpluginPath));
                }
            }
        }

        bool _LegalUplugin;
        public bool LegalUplugin
        {
            get => _LegalUplugin;
            set
            {
                _LegalUplugin = value;
                OnPropertyChanged(nameof(LegalUplugin));
            }
        }

        public string BranchName
        {
            get
            {
                string remoteName = RemoteBranchName;
                string localName = LocalBranchName;
                if (remoteName != string.Empty || localName != string.Empty)
                {
                    return $"* Local【{localName}】 * Remote【{remoteName}】 ";
                }
                return string.Empty;
            }
        }

        public SolidColorBrush BranchCheckColor
        {
            get
            {
                if (RemoteBranchName.ToLower().Contains("release"))
                {
                    return new SolidColorBrush(Colors.OrangeRed);
                }
                return new SolidColorBrush(Colors.Orange);
            }
        }

        public string RemoteBranchName
        {
            get
            {
                return Git.CurrentRemoteBranchName(PluginDir);
            }
        }

        public string LocalBranchName
        {
            get
            {
                return Git.CurrentLocalBranchName(PluginDir);
            }
        }

        bool _HashAll = false;
        public bool HashAll
        {
            get => _HashAll;
            set
            {
                _HashAll = value;
                OnPropertyChanged(nameof(HashAll));
            }
        }

        public bool IsHashAllEnabled
        {
            get
            {
                return TreeItems.Count == 0 && UpluginPath != null && UpluginPath != String.Empty;
            }
        }

        public string HashFile
        {
            get
            {
                return $"{PluginDir}/VerifyInfo.json";
            }
        }

        public string CurrentPluginVersion = "0.0.0.0";
        string _PluginVersion = string.Empty;
        public string PluginVersion
        {
            get => _PluginVersion;
            set
            {
                _PluginVersion = value;
                OnPropertyChanged(nameof(MajorVersion));
                OnPropertyChanged(nameof(MinorVersion));
                OnPropertyChanged(nameof(PatchVersion));
                OnPropertyChanged(nameof(BuildVersion));
                OnPropertyChanged(nameof(PluginVersionCheckColor));
            }
        }

        public string MajorVersion
        {
            get
            {
                List<string> strings = PluginVersion.Split(".").ToList();
                strings.RemoveAll(x => x.Equals(string.Empty));
                while (strings.Count < 1)
                {
                    strings.Add("0");
                    PluginVersion = string.Join('.', strings);
                }
                return strings[0];
            }
            set
            {
                List<string> strings = PluginVersion.Split('.').ToList();
                strings[0] = value;
                PluginVersion = string.Join('.', strings);
            }
        }

        public string MinorVersion
        {
            get
            {
                List<string> strings = PluginVersion.Split(".").ToList();
                strings.RemoveAll(x => x.Equals(string.Empty));
                while (strings.Count < 2)
                {
                    strings.Add("0");
                    PluginVersion = string.Join('.', strings);
                }
                return strings[1];
            }
            set
            {
                List<string> strings = PluginVersion.Split('.').ToList();
                strings[1] = value;
                PluginVersion = string.Join('.', strings);
            }
        }

        public string PatchVersion
        {
            get
            {
                List<string> strings = PluginVersion.Split(".").ToList();
                strings.RemoveAll(x => x.Equals(string.Empty));
                while (strings.Count < 3)
                {
                    strings.Add("0");
                    PluginVersion = string.Join('.', strings);
                }
                return strings[2];
            }
            set
            {
                List<string> strings = PluginVersion.Split('.').ToList();
                strings[2] = value;
                PluginVersion = string.Join('.', strings);
            }
        }

        public string BuildVersion
        {
            get
            {
                List<string> strings = PluginVersion.Split(".").ToList();
                strings.RemoveAll(x => x.Equals(string.Empty));
                while (strings.Count < 4)
                {
                    strings.Add("0");
                    PluginVersion = string.Join('.', strings);
                }
                return strings[3];
            }
            set
            {
                List<string> strings = PluginVersion.Split('.').ToList();
                strings[3] = value;
                PluginVersion = string.Join('.', strings);
            }
        }

        public SolidColorBrush PluginVersionCheckColor
        {
            get
            {
                if (PluginVersion == CurrentPluginVersion)
                {
                    return new SolidColorBrush(Colors.Red);
                }
                return new SolidColorBrush(Colors.Green);
            }
        }

        public bool IsPluginVersionLegal()
        {
            return PluginVersion != CurrentPluginVersion;
        }


        ObservableCollection<TreeItem> _TreeItems = new ObservableCollection<TreeItem>();
        public ObservableCollection<TreeItem> TreeItems
        {
            get
            {
                return _TreeItems;
            }
            set
            {
                _TreeItems = value;
                OnPropertyChanged(nameof(TreeItems));
                OnPropertyChanged(nameof(IsHashAllEnabled));
            }
        }

        bool _WithPush = false;
        public bool WithPush
        {
            get => _WithPush;
            set
            {
                _WithPush = value;
                OnPropertyChanged(nameof(WithPush));
            }
        }

        bool _IsRefreshing;
        public bool IsRefreshing
        {
            get => _IsRefreshing;
            set
            {
                _IsRefreshing = value;
                OnPropertyChanged(nameof(IsRefreshing));
            }
        }

        public string CommitMessage { get; set; } = string.Empty;

        public List<string> DetectDirs
        {
            get
            {
                var pushDirs = new List<string>();
                var userCollection = (NameValueCollection)ConfigurationManager.GetSection("Dirs");
                if (userCollection != null)
                {
                    foreach (string key in userCollection.AllKeys)
                    {
                        if (Convert.ToBoolean(userCollection[key]))
                        {
                            pushDirs.Add(key);
                        }
                    }
                }
                return pushDirs;
            }
        }

        public void RefreshTree()
        {
            if (File.Exists(_UpluginPath))
            {
                PluginName = Path.GetFileNameWithoutExtension(_UpluginPath);
                PluginDir = Directory.GetParent(_UpluginPath).FullName;
                OnPropertyChanged(nameof(BranchName));
                OnPropertyChanged(nameof(BranchCheckColor));
                try
                {
                    string jsonContent = File.ReadAllText(_UpluginPath);
                    JObject projectJson = JObject.Parse(jsonContent);
                    CurrentPluginVersion = projectJson["VersionName"]?.ToString() ?? string.Empty;
                    PluginVersion = CurrentPluginVersion;
                }
                catch
                {
                    PluginVersion = string.Empty;
                }
                LegalUplugin = true;
            }
            else
            {
                UpluginPath = string.Empty;
                PluginName = String.Empty;
                PluginDir = String.Empty;
                LegalUplugin = false;
            }
            Task task = Task.Run(() =>
            {
                IsRefreshing = true;
                TreeItems = GetTreeItem();
                IsRefreshing = false;
            });
        }

        public string Message
        {
            get
            {
                return $"New Push：\n " +
                    $"[PluginName]{PluginName} \n " +
                    $"[Branch]{Git.CurrentBranchName(PluginDir)}" +
                    $"[User]{Environment.UserName} \n " +
                    $"[PushTime]{DateTime.Now} \n ";
            }
        }

        ObservableCollection<TreeItem> GetTreeItem()
        {
            List<string> Added = new List<string>(), Modified = new List<string>(), Removed = new List<string>();

            ObservableCollection<TreeItem> folderItems = new ObservableCollection<TreeItem>();
            if (Directory.Exists(PluginDir))
            {
                Git.GetChanges(PluginDir, ref Added, ref Modified, ref Removed);

                foreach (string fileName in Added)
                {
                    FolderItem currentParent = null;
                    ObservableCollection<TreeItem> currentFolderItems = folderItems;
                    List<string> strings = fileName.Split("/").ToList();

                    if (strings.Count == 0)
                    {
                        continue;
                    }
                    else if (strings.Count == 1 && !DetectDirs.Contains("."))
                    {
                        continue;
                    }
                    else if (!DetectDirs.Contains(strings[0]))
                    {
                        continue;
                    }
                    for (int i = 0; i < strings.Count(); i++)
                    {
                        if (i != strings.Count() - 1)
                        {
                            if (!currentFolderItems.ToList().Exists(x => x.Name == strings[i]))
                            {
                                string currentDir = string.Join("/", strings.Take(i + 1));
                                currentFolderItems.Add(new FolderItem(Path.Combine(PluginDir, currentDir).Replace("\\", "/")) { Parent = currentParent });
                            }
                            currentParent = currentFolderItems.Where(x => x.Name == strings[i]).Last() as FolderItem;
                            currentFolderItems = currentParent.Children;
                        }
                        else
                        {
                            currentFolderItems.Add(new FileItem(Path.Combine(PluginDir, fileName).Replace("\\", "/"), EGitState.Added) { GitPath = fileName, Parent = currentParent });
                        }
                    }
                }
                foreach (string fileName in Modified)
                {
                    FolderItem currentParent = null;
                    ObservableCollection<TreeItem> currentFolderItems = folderItems;
                    List<string> strings = fileName.Split("/").ToList();
                    if (strings.Count == 0)
                    {
                        continue;
                    }
                    else if (strings.Count == 1)
                    {
                        if (!DetectDirs.Contains("."))
                        {
                            continue;
                        }
                    }
                    else if (!DetectDirs.Contains(strings[0]))
                    {
                        continue;
                    }
                    for (int i = 0; i < strings.Count(); i++)
                    {
                        if (i != strings.Count() - 1)
                        {
                            if (!currentFolderItems.ToList().Exists(x => x.Name == strings[i]))
                            {
                                string currentDir = string.Join("/", strings.Take(i + 1));
                                currentFolderItems.Add(new FolderItem(Path.Combine(PluginDir, currentDir).Replace("\\", "/")) { Parent = currentParent });
                            }
                            currentParent = currentFolderItems.Where(x => x.Name == strings[i]).Last() as FolderItem;
                            currentFolderItems = currentParent.Children;
                        }
                        else
                        {
                            currentFolderItems.Add(new FileItem(Path.Combine(PluginDir, fileName).Replace("\\", "/"), EGitState.Modified) { GitPath = fileName, Parent = currentParent });
                        }
                    }
                }
                foreach (string fileName in Removed)
                {
                    FolderItem currentParent = null;
                    ObservableCollection<TreeItem> currentFolderItems = folderItems;
                    List<string> strings = fileName.Split("/").ToList();
                    if (strings.Count == 0)
                    {
                        continue;
                    }
                    else if (strings.Count == 1 && !DetectDirs.Contains("."))
                    {
                        continue;
                    }
                    else if (!DetectDirs.Contains(strings[0]))
                    {
                        continue;
                    }
                    for (int i = 0; i < strings.Count(); i++)
                    {
                        if (i != strings.Count() - 1)
                        {
                            if (!currentFolderItems.ToList().Exists(x => x.Name == strings[i]))
                            {
                                string currentDir = string.Join("/", strings.Take(i + 1));
                                currentFolderItems.Add(new FolderItem(Path.Combine(PluginDir, currentDir).Replace("\\", "/")) { Parent = currentParent });
                            }
                            currentParent = currentFolderItems.Where(x => x.Name == strings[i]).Last() as FolderItem;
                            currentFolderItems = currentParent.Children;
                        }
                        else
                        {
                            currentFolderItems.Add(new FileItem(Path.Combine(PluginDir, fileName).Replace("\\", "/"), EGitState.Removed) { GitPath = fileName, Parent = currentParent });
                        }
                    }
                }
            }
            return folderItems;
        }

        public List<NetUser> NetUsers 
        {
            get
            {
                var users = new List<NetUser>();
                users.Add(new NetUser() { UserName = "[None]" });
                var userCollection = (NameValueCollection)ConfigurationManager.GetSection("Users");
                if (userCollection != null)
                {
                    foreach (string key in userCollection.AllKeys)
                    {
                        users.Add(new NetUser
                        {
                            Ip = key,
                            UserName = userCollection[key]
                        });
                    }
                }
                return users;
            }
        }

        NetUser _SelectedUser;
        public NetUser SelectedUser 
        {
            get
            {
                if(_SelectedUser == null)
                {
                    _SelectedUser = NetUsers.First(x => x.UserName.Equals("[None]"));
                }
                return _SelectedUser;
            }
            set
            {
                _SelectedUser = value;
                OnPropertyChanged(nameof(SelectedUser));
                SelectedUser.OnPropertyChanged(nameof(SelectedUser.UserName));
            }
        } 
    }
}
