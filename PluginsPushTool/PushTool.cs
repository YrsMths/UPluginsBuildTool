using System;
using System.Collections.Generic;
using System.Configuration;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using LibGit2Sharp;
using Microsoft.Win32;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using PluginsPushTool.Helper;
using Serilog;
using UEPluginEncryptor;

namespace PluginsPushTool
{
    public enum EUEVersionType
    {
        Epic = 0,
        Build = 1,
        Both = 2
    }

    public struct PluginSymbol
    {
        //public bool IsShutdownEngineWhenFailed;

        public bool IsCheckProjectName;
        public string ProjectName;

        public bool IsCheckExpireTime;
        public string ExpireTime;

        public bool IsCheckAssetMatching;
        public int AssetMatchingRate;
        public List<string> Assets;

        public void Clean()
        {
            //ShutdownEngineWhenFailed = false;
            IsCheckProjectName = false;
            ProjectName = "";
            IsCheckExpireTime = false;
            ExpireTime = null;
            IsCheckAssetMatching = false;
            AssetMatchingRate = 0;
            Assets = new List<string>();
        }
    }

    public class UnrealEngineVersion
    {
        public string VersionName { get; set; } = string.Empty;
        public string InstallPath { get; set; } = string.Empty;
        public string GUID {  get; set; } = string.Empty;
        public string CompatibleChangelist
        {
            get
            {
                if (Directory.Exists(InstallPath))
                {
                    string versionFilePath = Path.Combine(InstallPath, "Engine", "Build", "Build.version");
                    if (File.Exists(versionFilePath))
                    {
                        var json = JObject.Parse(File.ReadAllText(versionFilePath));
                        return json["CompatibleChangelist"] == null ? string.Empty : json["CompatibleChangelist"].ToString();
                    }
                }
                return string.Empty;
            }
        }
        public string LaunchPath => System.IO.Path.Combine(InstallPath, "Engine/Binaries/Win64/UnrealEditor.exe").Replace('\\','/');
    }

    static public class UEHelper
    {
        public static List<UnrealEngineVersion> GetInstalledUnrealEngineVersions(EUEVersionType type)
        {
            List<UnrealEngineVersion> versions = new List<UnrealEngineVersion>();

            using (RegistryKey LocalMachineKey = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\EpicGames\Unreal Engine"),
                CurrentUserKey = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Epic Games\Unreal Engine\Builds"))
            {
                if (type == EUEVersionType.Epic || type == EUEVersionType.Both)
                {
                    if (LocalMachineKey != null)
                    {
                        foreach (string subKeyName in LocalMachineKey.GetSubKeyNames())
                        {
                            using (RegistryKey subKey = LocalMachineKey.OpenSubKey(subKeyName))
                            {
                                if (subKey != null)
                                {
                                    object installPathObj = subKey.GetValue("InstalledDirectory");
                                    if (installPathObj != null)
                                    {
                                        string installPath = installPathObj.ToString();
                                        versions.Add(new UnrealEngineVersion
                                        {
                                            VersionName = $"[Epic]{subKeyName}",
                                            InstallPath = installPath
                                        });
                                    }
                                }
                            }
                        }
                    }
                }
                
                if (type == EUEVersionType.Build || type == EUEVersionType.Both)
                {
                    if (CurrentUserKey != null)
                    {
                        List<UnrealEngineVersion> currentUserVersions = new List<UnrealEngineVersion>();
                        foreach (string ValueName in CurrentUserKey.GetValueNames())
                        {
                            // 获取安装路径
                            object installPathObj = CurrentUserKey.GetValue(ValueName);
                            if (installPathObj != null)
                            {
                                string installPath = installPathObj.ToString();
                                currentUserVersions.Add(new UnrealEngineVersion
                                {
                                    GUID = ValueName,
                                    InstallPath = installPath
                                });
                            }
                        }
                        for (int i = currentUserVersions.Count - 1; i >= 0; i--)
                        {
                            UnrealEngineVersion ueversion = currentUserVersions[i];
                            bool IsExist = false;
                            var buildVersionPath = Path.Combine(ueversion.InstallPath, "Engine", "Build", "Build.version");
                            if (File.Exists(buildVersionPath))
                            {
                                try
                                {
                                    var json = JObject.Parse(File.ReadAllText(buildVersionPath));
                                    ueversion.VersionName = $"[Build]{json["MajorVersion"]}.{json["MinorVersion"]}.{json["PatchVersion"]}";
                                    IsExist = true;
                                }
                                catch { }
                            }
                            if (IsExist)
                            {
                                versions.Add(ueversion);
                            }
                        }
                    }
                }
            }

            return versions;
        }
    }


    internal class PushTool
    {
        public static void Push(MainWindow_vm mainWindow_vm)
        {
            if (mainWindow_vm == null || !mainWindow_vm.IsValid())
            {
                MessageBox.Show("插件推送信息不完整，请检查后重试！", "警告", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            foreach (PluginItem_vm pluginItem in mainWindow_vm._PluginItems)
            {
                if (!pluginItem.IsValid())
                {
                    MessageBox.Show("插件推送信息不完整，请检查后重试！", "警告", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
            }
            Task task = Task.Run(() =>
            {
                
                mainWindow_vm.IsProcessing = true;
                if (BuildProject(mainWindow_vm))
                {
                    bool HasError = false;
                    foreach (PluginItem_vm pluginItem in mainWindow_vm._PluginItems)
                    {
                        if (!Encrypt(mainWindow_vm, pluginItem)) { HasError = true; continue; }
                    }
                    if (!HasError)
                    {
                        if (EngineSelfCheck(mainWindow_vm))
                        {
                            foreach (PluginItem_vm pluginItem in mainWindow_vm._PluginItems)
                            {
                                if (!WriteVersion(pluginItem)) { HasError = true; continue; }
                                if (!HashFiles(pluginItem)) { HasError = true; continue; }
                                if (mainWindow_vm.WithGit && !GitCommit(pluginItem)) { HasError = true; continue; }
                                pluginItem.PushState = EPushState.完成;
                            }
                        }
                        else
                        {
                            HasError = true;
                        }
                    }
                    if (!HasError)
                    {
                        Dispatcher.CurrentDispatcher.Invoke(new Action(() =>
                        {
                            MessageBox.Show($@"已生成结束，请手动{(mainWindow_vm.WithGit ? "" : "提交和")}推送，并合并到Release分支", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                        }));
                    }
                    else
                    {
                        Dispatcher.CurrentDispatcher.Invoke(new Action(() =>
                        {
                            MessageBox.Show($@"生成过程有错误，请检查并重新尝试", "提示", MessageBoxButton.OK, MessageBoxImage.Error);
                        }));
                    }
                }
                mainWindow_vm.IsProcessing = false;
            });
            
        }

        public static bool BuildPlugin(PluginItem_vm pluginItem)
        {
            bool res = false;
            string TempPluginBuildDir = Path.Combine(System.IO.Path.GetTempPath(), "PluginsPushTool");
            if (Path.Exists(pluginItem.mainWindow_vm.UATBatPath()))
            {
                try
                {
                    string arguments = $@"BuildPlugin -Plugin=""{pluginItem.PluginPath}"" -package=""{TempPluginBuildDir}"" -PluginDir=";
                    var process = new Process
                    {
                        StartInfo = new ProcessStartInfo
                        {
                            FileName = pluginItem.mainWindow_vm.UATBatPath(),
                            Arguments = arguments,
                            RedirectStandardOutput = true,
                            UseShellExecute = false,
                            CreateNoWindow = true
                        }
                    };
                    process.Start();
                    string output = process.StandardOutput.ReadToEnd();
                    process.WaitForExit();
                    res = process.ExitCode == 0;
                    Console.WriteLine(output);
                    Console.WriteLine(process.ExitCode == 0 ? "编译成功" : "编译失败");
                }
                catch { }
            }
            return FlowRes(pluginItem, res);
        }

        public static bool BuildProject(MainWindow_vm mainWindow_vm)
        {
            if (mainWindow_vm.SkipBuild)
            {
                mainWindow_vm._PluginItems.ForEach(x => { x.PushState = EPushState.项目编译中; FlowRes(x, true); });
                return true;
            }
            bool res = false;
            mainWindow_vm._PluginItems.ForEach(x =>
            {
                foreach (string filename in Directory.GetFiles(Path.Combine(x.PluginDir, "Binaries", "Win64")))
                {
                    if (filename.Contains("UnrealEditor"))
                    {
                        File.Delete(filename);
                    }
                }
                if (Directory.Exists(Path.Combine(x.PluginDir, "Intermediate")))
                {
                    Directory.Delete(Path.Combine(x.PluginDir, "Intermediate"), true);
                }
                x.PushState = EPushState.项目编译中;
            });
            string output = string.Empty;
            if (Path.Exists(mainWindow_vm.BuildBatPath()))
            {
                try
                {
                    Log.Information($"开始编译项目{ mainWindow_vm.UprojectPath }");
                    string arguments = $@"Win64 Development -Project=""{mainWindow_vm.UprojectPath}"" -Target=""UnrealEditor"" -BuildPlugin";
                    var process = new Process
                    {
                        StartInfo = new ProcessStartInfo
                        {
                            FileName = mainWindow_vm.BuildBatPath(),
                            Arguments = arguments,
                            RedirectStandardOutput = true,
                            UseShellExecute = false,
                            CreateNoWindow = true
                        }
                    };
                    process.Start();
                    output = process.StandardOutput.ReadToEnd();
                    process.WaitForExit();
                    res = process.ExitCode == 0;

                    Console.WriteLine(output);
                    Console.WriteLine(process.ExitCode == 0 ? "编译成功" : "编译失败");
                    if (res)
                    {
                        Log.Information($"编译成功：{output}");
                    }
                    else
                    {
                        Log.Error($"编译失败：{output}");
                    }
                    mainWindow_vm._PluginItems.ForEach(x => FlowRes(x, res));
                }
                catch { }
            }
            else
            {
                output = "编译引擎Build.bat路径不存在";
            }
            if (!res)
            {
                if (output.Length > 1024)
                {
                    Dispatcher.CurrentDispatcher.Invoke(new Action(() =>
                    {
                        MessageBox.Show($@"项目编译失败,详细信息请查看编译日志", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                    }));
                }
                else
                {
                    Dispatcher.CurrentDispatcher.Invoke(new Action(() =>
                    {
                        MessageBox.Show($@"项目编译失败,详细信息：{output}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                    }));
                }
            }
            return res;
        }

        public static bool Encrypt(MainWindow_vm mainWindow_vm, PluginItem_vm pluginItem)
        {
            bool res = false;
            pluginItem.PushState = EPushState.加密dll中;
            if (Path.Exists(pluginItem.PluginDir))
            {
                List<string> dlls = new List<string>();
                string modulesPath = string.Empty;
                foreach (string fileName in Directory.GetFiles(Path.Combine(pluginItem.PluginDir, "Binaries", "Win64")))
                {
                    if (fileName.EndsWith(".vmp.dll"))
                    {
                        File.Delete(fileName);
                    }
                    else if (fileName.EndsWith(".dll"))
                    {
                        if (Path.GetFileName(fileName).Contains("UnrealEditor-"))
                        {
                            dlls.Add(fileName);
                        }
                    }
                    else if (fileName.EndsWith(".modules"))
                    {
                        pluginItem.ModulesFilePath = modulesPath = fileName;
                    }
                }
                if (!pluginItem.DacImporterEixst)
                {
                    res = true;
                }
                else if (Path.Exists(modulesPath))
                {
                    string DacPath = pluginItem.DacImporterPath;
                    PluginSymbol symbol = new PluginSymbol();
                    string jsonStr = "ServerCheck";
                    if (mainWindow_vm.IsDateLimit)
                    {
                        symbol.IsCheckExpireTime = true;
                        Int32 unixTimestamp = (Int32)(mainWindow_vm.LimitedDate.Value.Subtract(new DateTime(1970, 1, 1))).TotalSeconds;
                        symbol.ExpireTime = unixTimestamp.ToString();
                        jsonStr = JsonConvert.SerializeObject(symbol);
                    }
                    byte[] encryptedBytes = AESEncryptor.EncryptStringToBytes_Aes(jsonStr);
                    File.WriteAllBytes(DacPath, encryptedBytes);

                    bool hasError = false;
                    bool hasBeenVmped = false;
                    //并行加密
                    Parallel.ForEach(dlls, (VARIABLE, state) =>
                    {
                        if (!VMP.VMPDLL(VARIABLE, modulesPath, ref hasBeenVmped))
                        {
                            hasError = true;
                            state.Break();
                        }
                    });
                    res = hasError ? false : true;
                }
            }
            return FlowRes(pluginItem, res);
        }

        private static UnrealEngineVersion GetEnginePathFromUproject(string uprojectPath, List<UnrealEngineVersion> unrealEngineVersions)
        {
            string json = File.ReadAllText(uprojectPath);
            using JsonDocument doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("EngineAssociation", out var engineAssociation))
            {
                string versionID = engineAssociation.GetString();
                foreach (UnrealEngineVersion Version in unrealEngineVersions)
                {
                    if (Version.GUID == versionID)
                    {
                        return Version;
                    }
                }
            }
            return null;
        }

        public static bool EngineSelfCheck(MainWindow_vm mainWindow_vm)
        {
            bool res = true;
            bool warning = true;
            mainWindow_vm._PluginItems.ForEach(x => x.PushState = EPushState.引擎自检中);
            Dispatcher.CurrentDispatcher.Invoke(new Action(() =>
            {
                MessageBox.Show($"开始引擎自检，请等待项目启动，检查各功能项后请关闭引擎项目\n\n注意：\n本次自检仅覆盖项目本身及其关联的引擎中的插件（不涵盖编译引擎或目标引擎的插件）", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }));

            try
            {
                UnrealEngineVersion UProjectUEVersion = GetEnginePathFromUproject(mainWindow_vm.UprojectPath, mainWindow_vm.UEAvailableVersions);
                if (UProjectUEVersion != null)
                {
                    string UEFilePath = UProjectUEVersion.LaunchPath;
                    string targetModulesFilePath = Path.Combine(UProjectUEVersion.InstallPath, "Engine", "Plugins", "2D", "Paper2D", "Binaries", "Win64", "UnrealEditor.modules");
                    if (File.Exists(targetModulesFilePath))
                    {
                        string targetModulesJsonContent = File.ReadAllText(targetModulesFilePath);
                        JObject targetModulesJson = JObject.Parse(targetModulesJsonContent);
                        string targetBuildId = targetModulesJson["BuildId"] != null ? targetModulesJson["BuildId"].ToString() : string.Empty;
                        if (targetBuildId != string.Empty)
                        {
                            foreach (string dirName in Directory.GetDirectories(Path.Combine(mainWindow_vm.UprojectDir, "Plugins")))
                            {
                                string modulesPath = Path.Combine(dirName, "Binaries", "Win64", "UnrealEditor.modules");
                                if (File.Exists(modulesPath))
                                {
                                    string modulesJsonContent = File.ReadAllText(modulesPath);
                                    JObject modulesJson = JObject.Parse(modulesJsonContent);
                                    modulesJson["BuildId"] = targetBuildId;
                                    string modulesUpdatedJson = modulesJson.ToString();
                                    File.WriteAllText(modulesPath, modulesUpdatedJson);
                                }
                            }
                            string projectModulesPath = Path.Combine(mainWindow_vm.UprojectDir, "Binaries", "Win64", "UnrealEditor.modules");
                            if (File.Exists(projectModulesPath))
                            {
                                string modulesJsonContent = File.ReadAllText(projectModulesPath);
                                JObject modulesJson = JObject.Parse(modulesJsonContent);
                                modulesJson["BuildId"] = targetBuildId;
                                string modulesUpdatedJson = modulesJson.ToString();
                                File.WriteAllText(projectModulesPath, modulesUpdatedJson);
                            }
                            if (UEFilePath != null)
                            {
                                Log.Information($"开始引擎自检{mainWindow_vm.UprojectPath}");
                                var process = new Process
                                {
                                    StartInfo = new ProcessStartInfo
                                    {
                                        FileName = UEFilePath,
                                        Arguments = $@"""{mainWindow_vm.UprojectPath}"" -NoVerifyModules -ProjectOnly -SkipBuild -NoHotReload",
                                        UseShellExecute = false
                                    }
                                };
                                process.Start();
                                process.WaitForExit();
                                res = process.ExitCode == 0;
                                warning = false;
                            }
                        }
                    }
                }
            }
            catch { }

            if (warning)
            {
                res = true;
                Dispatcher.CurrentDispatcher.Invoke(new Action(() =>
                {
                    MessageBox.Show($@"无法完成自检，请生成完成后使用合适的项目自行测试", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                }));
            }
            mainWindow_vm._PluginItems.ForEach(x => FlowRes(x, res));
            return res;
        }

        public static bool WriteVersion(PluginItem_vm pluginItem)
        {
            bool res = false;
            pluginItem.PushState = EPushState.版本写入中;
            try
            {
                string upluginJsonContent = File.ReadAllText(pluginItem.PluginPath);
                JObject upluginJson = JObject.Parse(upluginJsonContent);
                upluginJson.Remove("Verified");
                upluginJson["VersionName"] = pluginItem.PluginVersion;
                string upluginUpdatedJson = upluginJson.ToString();
                File.WriteAllText(pluginItem.PluginPath, upluginUpdatedJson);

                string modulesJsonContent = File.ReadAllText(pluginItem.ModulesFilePath);
                JObject modulesJson = JObject.Parse(modulesJsonContent);
                modulesJson["BuildId"] = pluginItem.mainWindow_vm.PushBuildID;
                string modulesUpdatedJson = modulesJson.ToString();
                File.WriteAllText(pluginItem.ModulesFilePath, modulesUpdatedJson);
                res = true;
            }
            catch { }
            return FlowRes(pluginItem, res);
        }

        public static bool HashFiles(PluginItem_vm pluginItem)
        {
            bool res = false;
            pluginItem.PushState = EPushState.生成Hash中;
            try
            {
                Dictionary<string, string> HashMap = new Dictionary<string, string>();
                string[] ignoreExtends = ConfigurationManager.AppSettings["IgnoreExtensions"].Replace(" ", "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries);
                string[] ignoreFolders = ConfigurationManager.AppSettings["IgnoreFolders"].Replace(" ", "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (string file in Directory.GetFiles(pluginItem.PluginDir, "*.*", SearchOption.AllDirectories))
                {
                    var relativePath = file.Substring(pluginItem.PluginDir.Length).TrimStart(Path.DirectorySeparatorChar);
                    relativePath = relativePath.Replace('\\', '/');
                    if (!ignoreExtends.Any(x => file.Replace('\\', '/').EndsWith(x)) &&
                        !ignoreFolders.Any(x => file.Replace('\\', '/').Contains(x)) &&
                        !(file.Replace('\\', '/').Contains("00") && file.EndsWith("dll")) )
                    {
                        HashMap[relativePath] = CalculateFileMD5(file);
                    }
                }
                var jsonObject = new JObject
                {
                    ["PluginName"] = pluginItem.PluginName,
                    ["UEVersion"] = pluginItem.mainWindow_vm.PushVersion,
                    ["PluginVersionName"] = pluginItem.PluginVersion,
                    ["HashMap"] = JObject.FromObject(HashMap)
                };
                string hashFile = $"{pluginItem.PluginDir}/VerifyInfo.json";
                File.WriteAllText(hashFile, jsonObject.ToString(Formatting.Indented));
                res = true;
            }
            catch { }
            return FlowRes(pluginItem, res);
        }

        public static bool GitCommit(PluginItem_vm pluginItem)
        {
            pluginItem.PushState = EPushState.git推送中;
            bool res = Git.CommitChanges(pluginItem.PluginDir, pluginItem.mainWindow_vm.AddtionalCommitMessage);
            return FlowRes(pluginItem, res);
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

        private static bool FlowRes(PluginItem_vm pluginItem, bool res)
        {
            pluginItem.PushState = (EPushState)((uint)(pluginItem.PushState) + (res ? 1 : 100));
            return res;
        }
    }
}
