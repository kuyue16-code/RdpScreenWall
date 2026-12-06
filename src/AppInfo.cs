using System;
using System.Reflection;

namespace RdpScreenWall
{
    internal static class AppInfo
    {
        public static readonly string Version =
            typeof(AppInfo).Assembly.GetName().Version.ToString(3);

        public static string DisplayVersion
        {
            get { return "v" + Version; }
        }
    }
}
