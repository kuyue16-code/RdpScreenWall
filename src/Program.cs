using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace RdpScreenWall
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate (object sender, System.Threading.ThreadExceptionEventArgs e)
            {
                AppLog.Error("UI 线程未处理异常", e.Exception);
                MessageBox.Show(e.Exception.Message, "RDP 屏幕墙 - 发生错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            };
            AppDomain.CurrentDomain.UnhandledException += delegate (object sender, UnhandledExceptionEventArgs e)
            {
                AppLog.Error("应用未处理异常", e.ExceptionObject as Exception);
            };

            bool demo = args.Any(a => string.Equals(a, "--demo", StringComparison.OrdinalIgnoreCase));
            string dataDir = ReadArgument(args, "--data-dir");
            if (!string.IsNullOrEmpty(dataDir)) DataStore.UseDataDirectory(dataDir);

            using (var mutex = new Mutex(true, "Local\\RdpScreenWall.SingleInstance.9A8C", out bool created))
            {
                if (!created)
                {
                    MessageBox.Show("RDP 屏幕墙已经在运行。", "RDP 屏幕墙", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                AppData data;
                if (demo)
                {
                    if (string.IsNullOrEmpty(dataDir))
                        DataStore.UseDataDirectory(Path.Combine(Path.GetTempPath(), "RdpScreenWallDemo"));
                    data = CreateDemoData();
                }
                else
                {
                    data = DataStore.Load();
                }

                Application.Run(new MainForm(data, demo));
            }
        }

        private static string ReadArgument(string[] args, string name)
        {
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                    return args[i + 1];
            return null;
        }

        private static AppData CreateDemoData()
        {
            var data = new AppData();
            data.Settings.Columns = 4;
            data.Settings.AspectRatio = "16:9";
            data.Settings.WindowWidth = 1520;
            data.Settings.WindowHeight = 920;
            string[,] profiles =
            {
                { "财务-VM01", "192.168.10.21", "Administrator" },
                { "财务-VM02", "192.168.10.22", "Administrator" },
                { "研发-VM03", "192.168.10.23", "administrator" },
                { "研发-VM04", "192.168.10.24", "administrator" },
                { "测试-VM05", "192.168.10.25", "Administrator" },
                { "测试-VM06", "192.168.10.26", "Administrator" },
                { "市场-VM07", "192.168.10.27", "Administrator" },
                { "人事-VM08", "192.168.10.28", "Administrator" },
                { "运维堡垒机", "192.168.10.30", "ops" },
                { "数据库服务器", "192.168.10.40", "dba" },
                { "备份服务器", "192.168.10.50", "backup" },
                { "监控服务器", "192.168.10.60", "monitor" }
            };
            for (int i = 0; i < profiles.GetLength(0); i++)
            {
                data.Profiles.Add(new RdpProfile
                {
                    Name = profiles[i, 0],
                    Host = profiles[i, 1],
                    Port = 3389,
                    Username = profiles[i, 2],
                    Password = string.Empty
                });
            }
            return data;
        }
    }
}
