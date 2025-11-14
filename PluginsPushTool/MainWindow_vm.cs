using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using Microsoft.VisualBasic;
using Microsoft.Win32;
using Newtonsoft.Json.Linq;

namespace PluginsPushTool
{
    public enum EPushState
    {
        未开始 = 1,
        已跳过 = 101,

        项目编译中 = 2,
        项目编译失败 = 102,
        项目编译完成 = 3,

        加密dll中 = 4,
        加密dll失败 = 104,
        加密dll完成 = 5,

        引擎自检中 = 6,
        引擎崩溃 = 106,
        引擎自检结束 = 7,

        版本写入中 = 8,
        版本写入失败 = 108,
        版本写入完成= 9,

        生成Hash中 = 10,
        生成Hash失败 = 110,
        生成Hash完成 = 11,

        git推送中 = 12,
        git推送失败 = 112,
        完成 = 13
    }

    public class PluginItem_vm : INotifyPropertyChanged
    {
        public virtual event PropertyChangedEventHandler PropertyChanged;
        public virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(propertyName));
        }

        public PluginItem_vm(MainWindow_vm InMainWindow_vm) { mainWindow_vm = InMainWindow_vm; }
        
        public MainWindow_vm mainWindow_vm { get; set; }

        public string ModulesFilePath { get; set; }

        string _PluginPath = string.Empty;
        public string PluginPath
        {
            get => _PluginPath;
            set
            {
                if (!mainWindow_vm._PluginItems.Exists(x => x._PluginPath == value))
                {
                    _PluginPath = value;
                    PluginDir = new DirectoryInfo(value).Parent?.FullName;
                    try
                    {
                        string jsonContent = File.ReadAllText(value);
                        JObject projectJson = JObject.Parse(jsonContent);
                        CurrentPluginVersion = projectJson["VersionName"]?.ToString() ?? string.Empty;
                        PluginVersion = CurrentPluginVersion;
                    }
                    catch
                    {
                        PluginVersion = string.Empty;
                    }
                    PluginName = System.IO.Path.GetFileNameWithoutExtension(value);
                    OnPropertyChanged(nameof(PluginPath));
                    OnPropertyChanged(nameof(UpluginCheckColor));
                    OnPropertyChanged(nameof(EncryptTip));
                    OnPropertyChanged(nameof(GitTip));
                    OnPropertyChanged(nameof(GitEixst));
                    OnPropertyChanged(nameof(DacImporterEixst));
                }
            }
        }
        public string PluginDir = string.Empty;

        public string DacImporterPath
        {
            get
            {
                return Path.Combine(PluginDir, "DacImporter.exe").Replace('\\','/');
            }
        }

        string _PluginName = "未选择";
        public string PluginName 
        {
            get => _PluginName;
            set
            {
                _PluginName = value;
                OnPropertyChanged(nameof(PluginName));
            }
        }

        public bool DacImporterEixst
        {
            get
            {
                return Path.Exists(DacImporterPath);
            }
        }

        public string EncryptTip
        {
            get
            {
                if (DacImporterEixst)
                {
                    return "*检测到加密标志文件，将加密引擎插件dll";
                }
                return "*未检测到加密标志文件，将跳过加密";
            }
        }

        public bool GitEixst
        {
            get
            {
                return Directory.Exists(Path.Combine(PluginDir, ".git").Replace('\\', '/'));
            }
        }

        public string GitTip
        {
            get
            {
                if (GitEixst)
                {
                    return "*检测到本地Git仓库";
                }
                return "*未检测到本地Git仓库将，将跳过Git本地提交";
            }
        }

        string _PluginEnvVersion = string.Empty;
        public string PluginEnvVersion 
        {
            get => _PluginEnvVersion;
            set
            {
                _PluginEnvVersion = value;
                OnPropertyChanged(nameof(PluginEnvVersion));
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

        EPushState _PushState = EPushState.未开始;
        public EPushState PushState
        {
            get => _PushState;
            set
            {
                if (Application.Current.Dispatcher.CheckAccess())
                {
                    _PushState = value;
                    OnPropertyChanged(nameof(PushStateStr));
                }
                else
                {
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        PushState = value;
                    });
                }
            }
        }

        public string PushStateStr
        {
            get
            {
                return _PushState.ToString();
            }
        }

        public SolidColorBrush UpluginCheckColor
        {
            get
            {
                if (!Path.Exists(PluginPath))
                {
                    return new SolidColorBrush(Colors.Red);
                }
                return new SolidColorBrush(Colors.Green);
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

        public bool IsValid()
        {
            return Path.Exists(PluginPath) &&
                PluginVersion != CurrentPluginVersion;
        }
    }

    public class MainWindow_vm :  INotifyPropertyChanged
    {
        public virtual event PropertyChangedEventHandler PropertyChanged;
        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(propertyName));
        }

        bool _WithGit = false;
        public bool WithGit
        {
            get => _WithGit;
            set
            {
                _WithGit = value;
                OnPropertyChanged(nameof(WithGit));
            }
        }

        bool _SkipBuild = false;
        public bool SkipBuild
        {
            get => _SkipBuild;
            set
            {
                _SkipBuild = value;
                OnPropertyChanged(nameof(SkipBuild));
            }
        }

        string _UprojectPath = string.Empty;
        public string UprojectPath
        {
            get => _UprojectPath;
            set
            {
                if (_UprojectPath != value)
                {
                    _UprojectPath = value;
                    _PluginItems.Clear();
                    OnPropertyChanged(nameof(PluginItems));
                    OnPropertyChanged(nameof(UprojectPath));
                    OnPropertyChanged(nameof(UprojectCheckColor));
                }
            }
        }

        public string UprojectDir
        {
            get
            {
                if (!File.Exists(UprojectPath))
                {
                    return string.Empty;
                }
                return new DirectoryInfo(UprojectPath).Parent?.FullName;
            }
        }

        public List<PluginItem_vm> _PluginItems = new List<PluginItem_vm>();
        public ObservableCollection<PluginItem_vm> PluginItems
        {
            get
            {
                if (_PluginItems.Count < 1)
                {
                    _PluginItems.Add(new PluginItem_vm(this));
                }
                return new ObservableCollection<PluginItem_vm>(_PluginItems);
            }
            set
            {
                _PluginItems = new List<PluginItem_vm>();
            }
        }

        bool _IsProcessing = false;
        public bool IsProcessing
        {
            get => _IsProcessing;
            set
            {
                if (Application.Current.Dispatcher.CheckAccess())
                {
                    _IsProcessing = value;
                    OnPropertyChanged(nameof(IsProcessing));
                }
                else
                {
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        IsProcessing = value;
                    });
                }
            }
        }

        public void AddPluginItem()
        {
            _PluginItems.Add(new PluginItem_vm(this));
            OnPropertyChanged("PluginItems");
        }

        public void RemovePluginItem(PluginItem_vm pluginItem)
        {
            _PluginItems.Remove(pluginItem);
            OnPropertyChanged("PluginItems");
        }

        bool _IsCustomBuildId;
        public bool IsCustomBuildId
        {
            get => _IsCustomBuildId;
            set
            {
                _IsCustomBuildId = value;
                OnPropertyChanged(nameof(IsCustomBuildId));
                OnPropertyChanged(nameof(PushBuildID));
                OnPropertyChanged(nameof(PushBuildIDCheckColor));
            }
        }

        bool _IsDateLimit;
        public bool IsDateLimit
        {
            get => _IsDateLimit;
            set
            {
                _IsDateLimit = value;
                WithGit = false;
                OnPropertyChanged(nameof(LimitedDateCheckColor));
                OnPropertyChanged(nameof(IsDateLimit));
            }
        }

        DateTime? _LimitedDate;
        public DateTime? LimitedDate
        {
            get => _LimitedDate;
            set
            {
                _LimitedDate = value;
                OnPropertyChanged(nameof(LimitedDateCheckColor));
                OnPropertyChanged(nameof(LimitedDate));
            }
        }

        string _PushBuildID = string.Empty;
        public string PushBuildID
        {
            get
            {
                if (IsCustomBuildId)
                {
                    return _PushBuildID;
                }
                return CurrentTargetUEVersion == null ? "" : CurrentTargetUEVersion.CompatibleChangelist;
            }
            set
            {
                _PushBuildID = value;
                OnPropertyChanged(nameof(PushBuildID));
                OnPropertyChanged(nameof(PushBuildIDCheckColor));
            }
        }

        public string PushVersion
        {
            get
            {
                if (CurrentTargetUEVersion != null)
                {
                    return CurrentTargetUEVersion.VersionName;
                }
                return string.Empty;
            }
        }

        UnrealEngineVersion _CurrentUEBuildVersion = new UnrealEngineVersion();
        public UnrealEngineVersion CurrentUEBuildVersion
        {
            get => _CurrentUEBuildVersion;
            set
            {
                _CurrentUEBuildVersion = value;
                OnPropertyChanged(nameof(CurrentUEBuildVersion));
                OnPropertyChanged(nameof(CurrentUEBuildVersionCheckColor));
            }
        }

        UnrealEngineVersion _CurrentTargetUEVersion = new UnrealEngineVersion();
        public UnrealEngineVersion CurrentTargetUEVersion
        {
            get => _CurrentTargetUEVersion;
            set
            {
                _CurrentTargetUEVersion = value;
                OnPropertyChanged(nameof(PushBuildID));
                OnPropertyChanged(nameof(PushBuildIDCheckColor));
                OnPropertyChanged(nameof(CurrentTargetUEVersion));
            }
        }

        List<UnrealEngineVersion> _UEAvailableVersions = new List<UnrealEngineVersion>();
        public List<UnrealEngineVersion> UEAvailableVersions
        {
            get
            {
                if (_UEAvailableVersions.Count == 0)
                {
                    _UEAvailableVersions = UEHelper.GetInstalledUnrealEngineVersions(EUEVersionType.Build);
                }
                return _UEAvailableVersions;
            }
        }

        List<UnrealEngineVersion> _EpicUEAvailableVersions = new List<UnrealEngineVersion>();
        public List<UnrealEngineVersion> EpicUEAvailableVersions
        {
            get
            {
                if (_EpicUEAvailableVersions.Count == 0)
                {
                    _EpicUEAvailableVersions = UEHelper.GetInstalledUnrealEngineVersions(EUEVersionType.Epic);
                }
                return _EpicUEAvailableVersions;
            }
        }

        public SolidColorBrush UprojectCheckColor
        {
            get
            {
                if (!File.Exists(UprojectPath))
                {
                    return new SolidColorBrush(Colors.Red);
                }
                return new SolidColorBrush(Colors.Green);
            }
        }


        public SolidColorBrush CurrentUEBuildVersionCheckColor
        {
            get
            {
                if (CurrentUEBuildVersion == null ||
                !Path.Exists(CurrentUEBuildVersion.LaunchPath))
                {
                    return new SolidColorBrush(Colors.Red);
                }
                return new SolidColorBrush(Colors.Green);
            }
        }

        public SolidColorBrush PushBuildIDCheckColor
        {
            get
            {
                if (PushBuildID == string.Empty)
                {
                    return new SolidColorBrush(Colors.Red);
                }
                return new SolidColorBrush(Colors.Green);
            }
        }

        public SolidColorBrush LimitedDateCheckColor
        {
            get
            {
                if (IsDateLimit)
                {
                    if (!LimitedDate.HasValue || LimitedDate <= DateTime.Now.AddDays(1))
                    {
                        return new SolidColorBrush(Colors.Red);
                    }
                    return new SolidColorBrush(Colors.Green);
                }
                return new SolidColorBrush(Colors.Gray);
            }
        }

        public bool IsValid()
        {
            return IsEnvValid() && IsDateLimitedValid() &&
                PushBuildID != string.Empty;
        }

        public bool IsEnvValid()
        {
            return Path.Exists(UprojectPath) &&
                CurrentUEBuildVersion != null &&
                Path.Exists(CurrentUEBuildVersion.LaunchPath);
        }

        public bool IsDateLimitedValid()
        {
            return !IsDateLimit || (IsDateLimit && LimitedDate.HasValue && LimitedDate > DateTime.Now.AddDays(1));
        }

        public string AddtionalCommitMessage
        {
            get
            {
                string message = $"[Auto] PushTool自动生成信息块 \n";
                foreach(var pluginItem in PluginItems)
                {
                    message += $"├─插件：{pluginItem.PluginName} {pluginItem.PluginVersion}\n";
                }
                message += $"├─编译引擎：{CurrentUEBuildVersion.VersionName}\n" +
                   $"└─BuildID：{PushBuildID}\n\n" +
                   $"用户提交信息：\n" + CommitMessage;
                return message;
            }
        }

        public string CommitMessage { get; set; } = string.Empty;

        public string UATBatPath()
        {
            return Path.Combine(CurrentUEBuildVersion.InstallPath, "Engine\\Build\\Batchfiles\\RunUAT.bat").Replace('\\', '/');
        }

        public string BuildBatPath()
        {
            return Path.Combine(CurrentUEBuildVersion.InstallPath, "Engine\\Build\\BatchFiles\\Build.bat").Replace('\\', '/');
        }
    }
}
