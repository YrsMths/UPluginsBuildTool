using System.Configuration;
using System.Data;
using System.Diagnostics;
using System.IO;
using System.Windows;
using Serilog;
using Microsoft.Win32;

namespace PluginsPushTool
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Debug()
                .WriteTo.File("logs/app.log", rollingInterval: RollingInterval.Day)
                .CreateLogger();

            string cwd = Directory.GetCurrentDirectory();
            string fakeRobocopyPath = Path.Combine(cwd, "Resources", "Robocopy.exe");
            EnableInterceptor(fakeRobocopyPath);
            base.OnStartup(e);
        }

        protected override void OnExit(ExitEventArgs e)
        {
            Log.CloseAndFlush();
            DisableInterceptor();
            base.OnExit(e);
        }
        private const string IFEOKeyPath = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\robocopy.exe";

        public static void EnableInterceptor(string fakeExeFullPath)
        {
            using (var key = Registry.LocalMachine.CreateSubKey(IFEOKeyPath, true))
            {
                key.SetValue("Debugger", fakeExeFullPath);
            }
        }

        public static void DisableInterceptor()
        {
            Registry.LocalMachine.DeleteSubKey(IFEOKeyPath, false);
        }
    }

}
