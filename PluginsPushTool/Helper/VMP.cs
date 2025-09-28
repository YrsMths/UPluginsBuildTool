using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows;

namespace PluginsPushTool
{
    class VMP
    {
        public static bool VMPDLL(string dllPath, string ueModulePath, ref bool hasBeenVmped)
        {
            string cwd = AppContext.BaseDirectory;
            string toolDir;
            if (!cwd.Contains("unreal_encrypt_tool"))
            {
                toolDir = Path.Combine(cwd, "unreal_encrypt_tool");
                Directory.SetCurrentDirectory(toolDir);
            }
            else
            {
                toolDir = cwd;
            }

            string vmpConsole = Path.Combine(toolDir, "ConsoleUnrealEncrypt.exe");
            if (!File.Exists(vmpConsole))
            {
                MessageBox.Show("找不到DLL加壳程序，请检查软件是否拷贝完整！");
                return false;
            }

            string vmpDllPath = Path.GetFileNameWithoutExtension(dllPath) + ".vmp.dll";
            vmpDllPath = Path.Combine(Path.GetDirectoryName(dllPath), vmpDllPath);
            string finalDllFile = vmpDllPath.Replace(".vmp.dll", ".dll");

            if (!File.Exists(ueModulePath))
            {
                MessageBox.Show("未找到UEModule文件，无法完成加密，请检查文件是否存在：\n" + ueModulePath);
                return false;
            }
            if (File.Exists(dllPath))
            {
                // MessageBox.Show("将开始加密DLL，这可能需要几分钟的时间\n点击确定后开始");
                // Call vmp
                var process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = vmpConsole,
                        Arguments = "-v -f \"" + dllPath + "\"",
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        CreateNoWindow = true
                    }
                };
                process.Start();
                string output = "";
                while (!process.StandardOutput.EndOfStream)
                {
                    output += process.StandardOutput.ReadLine();
                }
                process.WaitForExit();

                Console.WriteLine("exit code: " + process.ExitCode.ToString());
                if (process.ExitCode != 0)
                {
                    string dllName = Path.GetFileName(dllPath);
                    MessageBox.Show("DLL：\n" + dllName + "\n加密执行错误，返回码：" + process.ExitCode.ToString() + "\n输出:" + output + "\n\n历史信息请查看日志");
                    return false;
                }

                // Place new dll
                if (File.Exists(vmpDllPath))
                {
                    File.Delete(dllPath);
                    if (File.Exists(finalDllFile)) File.Delete(finalDllFile);
                    File.Move(vmpDllPath, finalDllFile);
                }
                else
                {
                    MessageBox.Show("DLL加密失败！");
                    return false;
                }

                // Update UE4Editor.modules file
                string originDllName = Path.GetFileName(dllPath);
                string targetDllName = Path.GetFileName(finalDllFile);
                string moduleText = File.ReadAllText(ueModulePath);
                moduleText = moduleText.Replace(originDllName, targetDllName);
                File.WriteAllText(ueModulePath, moduleText);
            }
            else if (File.Exists(finalDllFile))
            {
                // No need to encrypt
                hasBeenVmped = true;
            }
            else
            {
                MessageBox.Show("未发现插件内的DLL，无法加密！");
                return false;
            }
            return true;
        }
    }
}
