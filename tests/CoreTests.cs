using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace RdpScreenWall
{
    internal static class CoreTests
    {
        private static int _failures;

        private static void Check(bool condition, string message)
        {
            if (condition)
            {
                Console.WriteLine("PASS  " + message);
            }
            else
            {
                _failures++;
                Console.WriteLine("FAIL  " + message);
            }
        }

        private static int Main()
        {
            string temp = Path.Combine(Path.GetTempPath(), "RdpScreenWallTests-" + Guid.NewGuid().ToString("N"));
            try
            {
                DataStore.UseDataDirectory(temp);
                var data = new AppData();
                data.Settings.Columns = 6;
                data.Settings.AspectRatio = "4:3";
                data.Profiles.Add(new RdpProfile
                {
                    Name = "测试主机",
                    Host = "10.1.2.3",
                    Port = 3390,
                    Username = "tester",
                    Password = "P@ss,中文!",
                    DisplayMode = "Scroll",
                    DesktopWidth = 1920,
                    DesktopHeight = 1080,
                    ColorDepth = 24,
                    ShowConnectionBar = true,
                    StartFocused = true
                });
                DataStore.Save(data);

                string raw = File.ReadAllText(DataStore.DataFileName, Encoding.UTF8);
                Check(raw.IndexOf("P@ss", StringComparison.Ordinal) < 0, "密码不以明文写入 JSON");
                Check(raw.IndexOf("测试主机", StringComparison.Ordinal) >= 0, "UTF-8 中文名称正确写入");

                var loaded = DataStore.Load();
                Check(loaded.Profiles.Count == 1, "配置重新加载成功");
                Check(loaded.Profiles[0].Password == "P@ss,中文!", "DPAPI 密码可正确解密");
                Check(loaded.Settings.Columns == 6 && loaded.Settings.AspectRatio == "4:3", "布局设置持久化");
                Check(loaded.Profiles[0].DisplayMode == "Scroll" && loaded.Profiles[0].DesktopWidth == 1920 &&
                      loaded.Profiles[0].DesktopHeight == 1080 && loaded.Profiles[0].ColorDepth == 24 &&
                      loaded.Profiles[0].ShowConnectionBar && loaded.Profiles[0].StartFocused, "显示设置持久化");

                string csv =
                    "名称,主机,端口,用户名,密码\r\n" +
                    "财务,192.168.1.10,3389,admin,secret\r\n" +
                    "研发,192.168.1.11,,administrator,\"p,ss\"\r\n" +
                    "\"测试,主机\",10.0.0.1,3390,user,pass\r\n" +
                    "坏行,,3389,,\r\n";
                var rows = CsvImport.Parse(csv, new List<RdpProfile>(), false);
                Check(rows.Count == 4, "批量解析返回 4 行");
                Check(rows.Count(r => r.IsValid) == 3, "批量解析 3 行有效");
                Check(rows.Count(r => !string.IsNullOrEmpty(r.Error)) == 1, "批量解析识别 1 行错误");
                var quoted = rows.FirstOrDefault(r => r.Profile != null && r.Profile.Name == "测试,主机");
                Check(quoted != null, "批量解析支持逗号引号字段");
                Check(rows.Any(r => r.Profile != null && r.Profile.Name == "研发" && r.Profile.Port == 3389), "空端口默认 3389");

                var shortRows = CsvImport.Parse("10.9.8.7,3391,user,pwd", new List<RdpProfile>(), false);
                Check(shortRows.Count == 1 && shortRows[0].IsValid, "四字段 host,port,user,password 可解析");
                Check(shortRows[0].Profile.Host == "10.9.8.7" && shortRows[0].Profile.Port == 3391 &&
                      shortRows[0].Profile.Username == "user" && shortRows[0].Profile.Password == "pwd", "四字段映射正确");

                var existing = new List<RdpProfile>
                {
                    new RdpProfile { Name = "已有", Host = "10.9.8.7", Port = 3391, Username = "user" }
                };
                var duplicateRows = CsvImport.Parse("10.9.8.7,3391,user,pwd", existing, true);
                Check(duplicateRows.Count == 1 && duplicateRows[0].Skipped, "重复主机可跳过");

                var noSkipRows = CsvImport.Parse("10.9.8.7,3391,user,pwd", existing, false);
                Check(noSkipRows.Count == 1 && !noSkipRows[0].IsValid, "未勾选跳过时重复记录报错");
            }
            catch (Exception ex)
            {
                _failures++;
                Console.WriteLine("FAIL  未捕获异常: " + ex);
            }
            finally
            {
                try { if (Directory.Exists(temp)) Directory.Delete(temp, true); } catch { }
            }

            Console.WriteLine();
            Console.WriteLine(_failures == 0 ? "ALL TESTS PASSED" : _failures + " TEST(S) FAILED");
            return _failures == 0 ? 0 : 1;
        }
    }
}
