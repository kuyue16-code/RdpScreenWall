using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace RdpScreenWall
{
    internal class ImportRow
    {
        public int LineNumber { get; set; }
        public RdpProfile Profile { get; set; }
        public string Error { get; set; }
        public bool IsDuplicate { get; set; }
        public bool Skipped { get; set; }
        public string Raw { get; set; }

        public bool IsValid
        {
            get { return Profile != null && string.IsNullOrEmpty(Error) && !Skipped; }
        }
    }

    internal static class CsvImport
    {
        public const string TemplateText =
            "名称,主机,端口,用户名,密码\r\n" +
            "财务-VM01,192.168.10.21,3389,Administrator,Passw0rd!\r\n" +
            "研发-VM02,192.168.10.22,3389,Administrator,Passw0rd!\r\n";

        public const string ExampleText =
            "财务-VM01,192.168.10.21,3389,Administrator,Passw0rd!\r\n" +
            "研发-VM02,192.168.10.22,3389,Administrator,Passw0rd!\r\n" +
            "测试-VM03,192.168.10.23,3389,Administrator,Passw0rd!\r\n" +
            "运维-VM04,192.168.10.24,3389,Administrator,Passw0rd!\r\n";

        public static List<ImportRow> Parse(string text, IEnumerable<RdpProfile> existing, bool skipDuplicates)
        {
            var rows = new List<ImportRow>();
            var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (existing != null)
                foreach (var p in existing)
                    if (p != null) keys.Add(p.DuplicateKey);

            if (string.IsNullOrWhiteSpace(text)) return rows;
            string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            bool firstContentLine = true;
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (string.IsNullOrWhiteSpace(line)) continue;
                string trimmed = line.Trim();
                if (trimmed.StartsWith("#", StringComparison.Ordinal)) continue;

                char delimiter = DetectDelimiter(line);
                var fields = SplitLine(line, delimiter);
                if (firstContentLine)
                {
                    firstContentLine = false;
                    if (LooksLikeHeader(fields)) continue;
                }

                var row = new ImportRow { LineNumber = i + 1, Raw = line };
                try
                {
                    RdpProfile profile;
                    string error;
                    if (TryBuildProfile(fields, delimiter, out profile, out error))
                    {
                        row.Profile = profile;
                        if (keys.Contains(profile.DuplicateKey))
                        {
                            row.IsDuplicate = true;
                            row.Skipped = skipDuplicates;
                            if (!skipDuplicates)
                                row.Error = "与已有主机或本次导入中的记录重复。";
                        }
                        else
                        {
                            keys.Add(profile.DuplicateKey);
                        }
                    }
                    else
                    {
                        row.Error = error;
                    }
                }
                catch (Exception ex)
                {
                    row.Error = "解析失败：" + ex.Message;
                }
                rows.Add(row);
            }
            return rows;
        }

        private static char DetectDelimiter(string line)
        {
            if (line.IndexOf('\t') >= 0) return '\t';
            if (line.IndexOf(',') >= 0) return ',';
            if (line.IndexOf(';') >= 0) return ';';
            if (line.IndexOf('|') >= 0) return '|';
            return ' ';
        }

        private static List<string> SplitLine(string line, char delimiter)
        {
            var result = new List<string>();
            if (delimiter == ' ')
            {
                result.AddRange(SplitWhitespace(line));
                return result;
            }

            var sb = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (quoted)
                {
                    if (c == '"')
                    {
                        if (i + 1 < line.Length && line[i + 1] == '"')
                        {
                            sb.Append('"');
                            i++;
                        }
                        else quoted = false;
                    }
                    else sb.Append(c);
                }
                else
                {
                    if (c == '"') quoted = true;
                    else if (c == delimiter)
                    {
                        result.Add(sb.ToString());
                        sb.Length = 0;
                    }
                    else sb.Append(c);
                }
            }
            result.Add(sb.ToString());
            return result;
        }

        private static List<string> SplitWhitespace(string line)
        {
            var result = new List<string>();
            var sb = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (quoted)
                {
                    if (c == '"') quoted = false;
                    else sb.Append(c);
                }
                else if (c == '"') quoted = true;
                else if (char.IsWhiteSpace(c))
                {
                    if (sb.Length > 0) { result.Add(sb.ToString()); sb.Length = 0; }
                }
                else sb.Append(c);
            }
            if (sb.Length > 0) result.Add(sb.ToString());
            return result;
        }

        private static bool LooksLikeHeader(List<string> fields)
        {
            if (fields.Count == 0) return false;
            string first = (fields[0] ?? string.Empty).Trim().TrimStart('\uFEFF').ToLowerInvariant();
            if (first == "名称" || first == "name" || first == "主机名" || first == "title") return true;
            if (fields.Count > 1)
            {
                string second = (fields[1] ?? string.Empty).Trim().ToLowerInvariant();
                if ((first == "host" || first == "主机" || first == "ip" || first == "地址") &&
                    (second == "port" || second == "端口" || second == "ip" || second == "address"))
                    return true;
            }
            return false;
        }

        private static bool TryBuildProfile(List<string> f, char delimiter, out RdpProfile profile, out string error)
        {
            profile = null;
            error = null;
            var fields = f.Select(x => (x ?? string.Empty).Trim()).ToList();
            if (fields.Count == 0 || fields.All(string.IsNullOrEmpty))
            {
                error = "空行";
                return false;
            }

            string name = string.Empty;
            string host = string.Empty;
            string portText = string.Empty;
            string user = string.Empty;
            string password = string.Empty;

            if (fields.Count >= 5)
            {
                name = fields[0];
                host = fields[1];
                portText = fields[2];
                user = fields[3];
                password = string.Join(delimiter.ToString(), fields.Skip(4).ToArray());
            }
            else if (fields.Count == 4)
            {
                if (IsPort(fields[1]))
                {
                    host = fields[0];
                    portText = fields[1];
                    user = fields[2];
                    password = fields[3];
                }
                else
                {
                    name = fields[0];
                    host = fields[1];
                    user = fields[2];
                    password = fields[3];
                }
            }
            else if (fields.Count == 3)
            {
                if (IsPort(fields[1]))
                {
                    name = fields[0];
                    host = fields[1];
                    portText = fields[2];
                }
                else if (IsPort(fields[2]))
                {
                    name = fields[0];
                    host = fields[1];
                    portText = fields[2];
                }
                else
                {
                    name = fields[0];
                    host = fields[1];
                    user = fields[2];
                }
            }
            else if (fields.Count == 2)
            {
                if (IsPort(fields[1]))
                {
                    host = fields[0];
                    portText = fields[1];
                }
                else
                {
                    name = fields[0];
                    host = fields[1];
                }
            }
            else
            {
                host = fields[0];
            }

            host = NormalizeHost(host);
            int hostPortSeparator = host.LastIndexOf(':');
            if (hostPortSeparator > 0 && host.IndexOf(':') == hostPortSeparator && host.IndexOf(']') < 0)
            {
                int embeddedPort;
                if (int.TryParse(host.Substring(hostPortSeparator + 1), out embeddedPort))
                {
                    host = host.Substring(0, hostPortSeparator);
                    if (string.IsNullOrEmpty(portText)) portText = embeddedPort.ToString();
                }
            }
            if (string.IsNullOrEmpty(host))
            {
                error = "主机地址为空。";
                return false;
            }
            if (host.IndexOf(' ') >= 0 || host.IndexOf('/') >= 0)
            {
                error = "主机地址格式不正确。";
                return false;
            }

            int port = 3389;
            if (!string.IsNullOrEmpty(portText) && !int.TryParse(portText, NumberStyles.Integer, CultureInfo.InvariantCulture, out port))
            {
                error = "端口必须是 1-65535 的数字。";
                return false;
            }
            if (port < 1 || port > 65535)
            {
                error = "端口必须在 1-65535 之间。";
                return false;
            }

            name = (name ?? string.Empty).Trim();
            user = (user ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(name)) name = host;
            if (name.Length > 60) name = name.Substring(0, 60);

            profile = new RdpProfile
            {
                Name = name,
                Host = host,
                Port = port,
                Username = user,
                Password = password ?? string.Empty
            };
            return true;
        }

        public static string NormalizeHost(string input)
        {
            string host = (input ?? string.Empty).Trim();
            if (host.StartsWith("rdp://", StringComparison.OrdinalIgnoreCase))
                host = host.Substring(6);
            if (host.EndsWith("/", StringComparison.Ordinal))
                host = host.TrimEnd('/');
            return host;
        }

        private static bool IsPort(string s)
        {
            int value;
            return !string.IsNullOrWhiteSpace(s) && int.TryParse(s.Trim(), out value);
        }

        public static string ReadTextFile(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
                return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
            if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
                return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
            if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
                return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);

            var utf8 = new UTF8Encoding(false, true);
            try
            {
                return utf8.GetString(bytes);
            }
            catch
            {
                try { return Encoding.GetEncoding(936).GetString(bytes); }
                catch { return Encoding.Default.GetString(bytes); }
            }
        }
    }
}
