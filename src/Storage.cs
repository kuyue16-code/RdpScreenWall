using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Xml;

namespace RdpScreenWall
{
    internal static class AppLog
    {
        private static readonly object Sync = new object();

        public static string FilePath
        {
            get { return Path.Combine(DataStore.DataDirectory, "app.log"); }
        }

        public static void Write(string message)
        {
            try
            {
                lock (Sync)
                {
                    Directory.CreateDirectory(DataStore.DataDirectory);
                    var info = new FileInfo(FilePath);
                    if (info.Exists && info.Length > 2 * 1024 * 1024)
                    {
                        string old = FilePath + ".old";
                        try { File.Copy(FilePath, old, true); }
                        catch { }
                        File.WriteAllText(FilePath, string.Empty, Encoding.UTF8);
                    }
                    File.AppendAllText(FilePath,
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + "  " + message + Environment.NewLine,
                        Encoding.UTF8);
                }
            }
            catch { }
        }

        public static void Error(string context, Exception ex)
        {
            Write(context + ": " + (ex == null ? "(null)" : ex.ToString()));
        }
    }

    internal static class DataStore
    {
        private static readonly object ResolveLock = new object();
        private static string _dataDirectory;
        private static string _sourceName;
        private static bool _explicitDirectory;

        public static string DataDirectory
        {
            get { EnsureResolved(); return _dataDirectory; }
        }

        public static string StorageSource
        {
            get { EnsureResolved(); return _sourceName; }
        }

        public static string DataFileName
        {
            get { return Path.Combine(DataDirectory, "data.json"); }
        }

        public static string BackupFileName
        {
            get { return DataFileName + ".bak"; }
        }

        public static void UseDataDirectory(string path)
        {
            if (!string.IsNullOrEmpty(path))
            {
                _dataDirectory = Path.GetFullPath(path);
                _sourceName = "指定目录";
                _explicitDirectory = true;
            }
        }

        private static List<KeyValuePair<string, string>> Candidates()
        {
            var list = new List<KeyValuePair<string, string>>();
            if (_explicitDirectory)
            {
                list.Add(new KeyValuePair<string, string>(_dataDirectory, _sourceName ?? "指定目录"));
                return list;
            }

            string appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RdpScreenWall");
            string exeData = Path.Combine(AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'), "RdpScreenWallData");
            string localData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RdpScreenWall");
            string tempData = Path.Combine(Path.GetTempPath(), "RdpScreenWall");
            list.Add(new KeyValuePair<string, string>(appData, "AppData"));
            list.Add(new KeyValuePair<string, string>(exeData, "程序目录"));
            list.Add(new KeyValuePair<string, string>(localData, "LocalAppData"));
            list.Add(new KeyValuePair<string, string>(tempData, "临时目录"));
            return list;
        }

        private static void EnsureResolved()
        {
            if (_dataDirectory != null) return;
            lock (ResolveLock)
            {
                if (_dataDirectory != null) return;
                var candidates = Candidates();

                // Prefer the newest existing configuration, so upgrades/fallback copies do not lose recent edits.
                string existingDirectory = null;
                string existingSource = null;
                long newestTimestamp = long.MinValue;
                foreach (var candidate in candidates)
                {
                    string main = Path.Combine(candidate.Key, "data.json");
                    string backup = main + ".bak";
                    string file = File.Exists(main) ? main : (File.Exists(backup) ? backup : null);
                    if (file == null) continue;
                    long timestamp;
                    try { timestamp = File.GetLastWriteTimeUtc(file).Ticks; }
                    catch { timestamp = 0; }
                    if (timestamp > newestTimestamp)
                    {
                        newestTimestamp = timestamp;
                        existingDirectory = candidate.Key;
                        existingSource = candidate.Value;
                    }
                }
                if (existingDirectory != null && CanWrite(existingDirectory))
                {
                    _dataDirectory = existingDirectory;
                    _sourceName = existingSource;
                    return;
                }

                string fallbackDirectory = null;
                string fallbackSource = null;
                foreach (var candidate in candidates)
                {
                    if (!CanWrite(candidate.Key)) continue;
                    fallbackDirectory = candidate.Key;
                    fallbackSource = candidate.Value;
                    break;
                }

                if (fallbackDirectory == null)
                {
                    // Last-resort path. Saving will report a clear error if even this is unavailable.
                    _dataDirectory = Path.Combine(Path.GetTempPath(), "RdpScreenWall");
                    _sourceName = "临时目录";
                    return;
                }

                _dataDirectory = fallbackDirectory;
                _sourceName = fallbackSource;
                if (existingDirectory != null)
                {
                    TryCopyData(existingDirectory, fallbackDirectory);
                    AppLog.Write("配置目录不可写，已从 " + existingDirectory + " 迁移到 " + fallbackDirectory);
                }
            }
        }

        private static bool CanWrite(string directory)
        {
            string probe = null;
            try
            {
                Directory.CreateDirectory(directory);
                probe = Path.Combine(directory, ".write-test-" + Guid.NewGuid().ToString("N") + ".tmp");
                using (var stream = new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.WriteByte(1);
                    stream.Flush();
                }
                File.Delete(probe);
                return true;
            }
            catch
            {
                try { if (probe != null && File.Exists(probe)) File.Delete(probe); } catch { }
                return false;
            }
        }

        private static void TryCopyData(string fromDirectory, string toDirectory)
        {
            try
            {
                Directory.CreateDirectory(toDirectory);
                string source = Path.Combine(fromDirectory, "data.json");
                if (File.Exists(source))
                    File.Copy(source, Path.Combine(toDirectory, "data.json"), true);
                string backup = Path.Combine(fromDirectory, "data.json.bak");
                if (File.Exists(backup))
                    File.Copy(backup, Path.Combine(toDirectory, "data.json.bak"), true);
            }
            catch (Exception ex)
            {
                AppLog.Error("迁移配置目录失败", ex);
            }
        }

        public static AppData Load()
        {
            EnsureResolved();
            Exception lastError = null;
            string[] files = { DataFileName, BackupFileName };
            foreach (string file in files)
            {
                if (!File.Exists(file)) continue;
                try
                {
                    AppData data;
                    using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
                    {
                        var serializer = new DataContractJsonSerializer(typeof(AppData));
                        data = serializer.ReadObject(stream) as AppData;
                    }
                    if (data == null) data = new AppData();
                    Normalize(data);

                    if (string.Equals(file, BackupFileName, StringComparison.OrdinalIgnoreCase))
                    {
                        try { File.Copy(BackupFileName, DataFileName, true); } catch { }
                        AppLog.Write("主配置文件不可用，已从备份恢复。");
                    }
                    return data;
                }
                catch (Exception ex)
                {
                    lastError = ex;
                    AppLog.Error("读取数据文件失败：" + file, ex);
                    try { File.Copy(file, file + ".corrupt-" + DateTime.Now.ToString("yyyyMMddHHmmss") + ".json", true); }
                    catch { }
                }
            }

            if (lastError != null)
                AppLog.Error("所有配置文件均无法读取", lastError);
            return new AppData();
        }

        private static void Normalize(AppData data)
        {
            if (data.Profiles == null) data.Profiles = new List<RdpProfile>();
            if (data.Settings == null) data.Settings = new AppSettings();
            data.Settings.Normalize();

            foreach (var profile in data.Profiles)
            {
                if (profile == null) continue;
                profile.Normalize();
                if (profile.EncryptedPassword.Length > 0)
                {
                    string plain;
                    if (PasswordProtector.TryUnprotect(profile.EncryptedPassword, out plain))
                        profile.Password = plain;
                    else
                    {
                        profile.Password = string.Empty;
                        profile.PasswordUnavailable = true;
                    }
                }
                else profile.Password = string.Empty;
            }
            data.Profiles.RemoveAll(p => p == null || string.IsNullOrWhiteSpace(p.Host));
        }

        public static void Save(AppData data)
        {
            if (data == null) return;
            EnsureResolved();
            try
            {
                Directory.CreateDirectory(DataDirectory);
                if (data.Settings == null) data.Settings = new AppSettings();
                data.Settings.Normalize();
                if (data.Profiles == null) data.Profiles = new List<RdpProfile>();
                foreach (var profile in data.Profiles)
                {
                    if (profile == null) continue;
                    profile.Normalize();
                    if (profile.PasswordUnavailable && string.IsNullOrEmpty(profile.Password))
                        continue; // Keep the existing ciphertext if DPAPI could not read it.
                    profile.EncryptedPassword = PasswordProtector.Protect(profile.Password);
                }

                string temp = DataFileName + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        var serializer = new DataContractJsonSerializer(typeof(AppData));
                        using (var writer = JsonReaderWriterFactory.CreateJsonWriter(stream, Encoding.UTF8, true, true, "  "))
                        {
                            serializer.WriteObject(writer, data);
                            writer.Flush();
                        }
                    }

                    VerifySavedFile(temp, data);

                    if (File.Exists(DataFileName))
                    {
                        try
                        {
                            File.Replace(temp, DataFileName, BackupFileName, true);
                        }
                        catch
                        {
                            File.Copy(temp, DataFileName, true);
                            File.Delete(temp);
                        }
                    }
                    else
                    {
                        File.Move(temp, DataFileName);
                    }

                    try { File.Copy(DataFileName, BackupFileName, true); } catch { }

                    if (!_explicitDirectory)
                        MirrorConfiguration(DataFileName);
                }
                finally
                {
                    try { if (File.Exists(temp)) File.Delete(temp); } catch { }
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("保存数据文件失败", ex);
                throw;
            }
        }

        private static void MirrorConfiguration(string sourceFile)
        {
            // 同步写入其他可写目录，避免不同启动环境下选用不同目录造成“配置丢失”。
            foreach (var candidate in Candidates())
            {
                if (string.Equals(candidate.Key, DataDirectory, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (candidate.Value == "临时目录") continue;
                if (!CanWrite(candidate.Key)) continue;
                try
                {
                    Directory.CreateDirectory(candidate.Key);
                    string target = Path.Combine(candidate.Key, "data.json");
                    string backup = target + ".bak";
                    File.Copy(sourceFile, target, true);
                    File.Copy(sourceFile, backup, true);
                    try
                    {
                        DateTime stamp = File.GetLastWriteTimeUtc(sourceFile);
                        File.SetLastWriteTimeUtc(target, stamp);
                        File.SetLastWriteTimeUtc(backup, stamp);
                    }
                    catch { }
                }
                catch (Exception ex)
                {
                    AppLog.Error("镜像配置到 " + candidate.Key + " 失败", ex);
                }
            }
        }

        private static void VerifySavedFile(string path, AppData expected)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                var serializer = new DataContractJsonSerializer(typeof(AppData));
                var actual = serializer.ReadObject(stream) as AppData;
                if (actual == null || actual.Profiles == null || actual.Profiles.Count != expected.Profiles.Count)
                    throw new InvalidDataException("配置写入校验失败，文件内容不完整。");
            }
        }
    }

    internal static class PasswordProtector
    {
        public static string Protect(string plainText)
        {
            if (string.IsNullOrEmpty(plainText)) return string.Empty;
            try
            {
                byte[] input = Encoding.UTF8.GetBytes(plainText);
                byte[] output = ProtectedData.Protect(input, null, DataProtectionScope.CurrentUser);
                return Convert.ToBase64String(output);
            }
            catch (Exception ex)
            {
                AppLog.Error("加密密码失败", ex);
                return string.Empty;
            }
        }

        public static string Unprotect(string cipherText)
        {
            string result;
            if (TryUnprotect(cipherText, out result)) return result;
            return string.Empty;
        }

        public static bool TryUnprotect(string cipherText, out string plainText)
        {
            plainText = null;
            if (string.IsNullOrEmpty(cipherText)) return true;
            try
            {
                byte[] input = Convert.FromBase64String(cipherText);
                byte[] output = ProtectedData.Unprotect(input, null, DataProtectionScope.CurrentUser);
                plainText = Encoding.UTF8.GetString(output);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
