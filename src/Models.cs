using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace RdpScreenWall
{
    [DataContract]
    internal class RdpProfile
    {
        [DataMember(Order = 1)]
        public string Id { get; set; }

        [DataMember(Order = 2)]
        public string Name { get; set; }

        [DataMember(Order = 3)]
        public string Host { get; set; }

        [DataMember(Order = 4)]
        public int Port { get; set; }

        [DataMember(Order = 5)]
        public string Username { get; set; }

        [DataMember(Order = 6)]
        public string EncryptedPassword { get; set; }

        [DataMember(Order = 7)]
        public string DisplayMode { get; set; }

        [DataMember(Order = 8)]
        public int DesktopWidth { get; set; }

        [DataMember(Order = 9)]
        public int DesktopHeight { get; set; }

        [DataMember(Order = 10)]
        public int ColorDepth { get; set; }

        [DataMember(Order = 11)]
        public bool ShowConnectionBar { get; set; }

        [DataMember(Order = 12)]
        public bool StartFocused { get; set; }

        [IgnoreDataMember]
        public string Password { get; set; }

        [IgnoreDataMember]
        public bool PasswordUnavailable { get; set; }

        public RdpProfile()
        {
            Id = Guid.NewGuid().ToString("N");
            Port = 3389;
            Name = string.Empty;
            Host = string.Empty;
            Username = string.Empty;
            EncryptedPassword = string.Empty;
            Password = string.Empty;
            DisplayMode = "Dynamic";
            DesktopWidth = 1920;
            DesktopHeight = 1080;
            ColorDepth = 32;
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context)
        {
            Port = 3389;
            DisplayMode = "Dynamic";
            DesktopWidth = 1920;
            DesktopHeight = 1080;
            ColorDepth = 32;
        }

        public void Normalize()
        {
            if (Id == null) Id = Guid.NewGuid().ToString("N");
            if (Name == null) Name = string.Empty;
            if (Host == null) Host = string.Empty;
            if (Username == null) Username = string.Empty;
            if (EncryptedPassword == null) EncryptedPassword = string.Empty;
            if (Port < 1 || Port > 65535) Port = 3389;
            if (DisplayMode != "Dynamic" && DisplayMode != "Fit" && DisplayMode != "Scroll")
                DisplayMode = "Fit";
            if (DesktopWidth < 640 || DesktopWidth > 7680) DesktopWidth = 1920;
            if (DesktopHeight < 480 || DesktopHeight > 4320) DesktopHeight = 1080;
            if (ColorDepth != 16 && ColorDepth != 24 && ColorDepth != 32) ColorDepth = 32;
        }

        [IgnoreDataMember]
        public string DisplaySummary
        {
            get
            {
                string mode = DisplayMode == "Scroll" ? "滚动条" :
                    (DisplayMode == "Dynamic" ? "动态分辨率" : "拉伸");
                return mode + " · " + DesktopWidth + "×" + DesktopHeight + " · " + ColorDepth + " 位";
            }
        }

        [IgnoreDataMember]
        public string Endpoint
        {
            get { return Port == 3389 ? Host : Host + ":" + Port; }
        }

        [IgnoreDataMember]
        public string DisplayName
        {
            get { return string.IsNullOrEmpty(Name) ? Host : Name; }
        }

        public RdpProfile Clone()
        {
            return new RdpProfile
            {
                Id = Id,
                Name = Name,
                Host = Host,
                Port = Port,
                Username = Username,
                EncryptedPassword = EncryptedPassword,
                DisplayMode = DisplayMode,
                DesktopWidth = DesktopWidth,
                DesktopHeight = DesktopHeight,
                ColorDepth = ColorDepth,
                ShowConnectionBar = ShowConnectionBar,
                StartFocused = StartFocused,
                Password = Password,
                PasswordUnavailable = PasswordUnavailable
            };
        }

        public string DuplicateKey
        {
            get
            {
                return (Host ?? string.Empty).Trim().ToLowerInvariant() + "|" + Port + "|" +
                       (Username ?? string.Empty).Trim().ToLowerInvariant();
            }
        }
    }

    internal class DisplayOptions
    {
        public string Mode { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public int ColorDepth { get; set; }
        public bool ShowConnectionBar { get; set; }
        public bool StartFocused { get; set; }

        public DisplayOptions()
        {
            Mode = "Dynamic";
            Width = 1920;
            Height = 1080;
            ColorDepth = 32;
        }

        public static DisplayOptions FromProfile(RdpProfile profile)
        {
            if (profile == null) return new DisplayOptions();
            return new DisplayOptions
            {
                Mode = profile.DisplayMode == "Scroll" ? "Scroll" :
                    (profile.DisplayMode == "Dynamic" ? "Dynamic" : "Fit"),
                Width = profile.DesktopWidth,
                Height = profile.DesktopHeight,
                ColorDepth = profile.ColorDepth,
                ShowConnectionBar = profile.ShowConnectionBar,
                StartFocused = profile.StartFocused
            };
        }

        public void ApplyTo(RdpProfile profile)
        {
            if (profile == null) return;
            profile.DisplayMode = Mode == "Scroll" ? "Scroll" :
                (Mode == "Dynamic" ? "Dynamic" : "Fit");
            profile.DesktopWidth = Width;
            profile.DesktopHeight = Height;
            profile.ColorDepth = ColorDepth;
            profile.ShowConnectionBar = ShowConnectionBar;
            profile.StartFocused = StartFocused;
        }

        public string Summary
        {
            get
            {
                string mode = Mode == "Scroll" ? "滚动条" :
                    (Mode == "Dynamic" ? "动态分辨率" : "拉伸");
                return mode + " · " + Width + "×" + Height + " · " + ColorDepth + " 位";
            }
        }
    }

    /// <summary>RDP 连接性能选项（可在“高级设置”中调整，连接时应用）。</summary>
    internal static class RdpConnectionOptions
    {
        public static bool LowBandwidthMode = true;
        public static bool AutoReconnect = false;
        public static bool BitmapCache = true;
    }

    [DataContract]
    internal class AppSettings
    {
        [DataMember(Order = 1)]
        public int Columns { get; set; }

        [DataMember(Order = 2)]
        public string AspectRatio { get; set; }

        [DataMember(Order = 3)]
        public int WindowWidth { get; set; }

        [DataMember(Order = 4)]
        public int WindowHeight { get; set; }

        [DataMember(Order = 5)]
        public bool WindowMaximized { get; set; }

        [DataMember(Order = 6)]
        public bool AutoConnectOnStartup { get; set; }

        [DataMember(Order = 7)]
        public bool AcceptCertificateWarnings { get; set; }

        [DataMember(Order = 8)]
        public int SidebarWidth { get; set; }

        [DataMember(Order = 9)]
        public bool SidebarHidden { get; set; }

        [DataMember(Order = 10)]
        public bool LowBandwidthMode { get; set; }

        [DataMember(Order = 11)]
        public bool AutoReconnect { get; set; }

        [DataMember(Order = 12)]
        public bool BitmapCache { get; set; }

        public AppSettings()
        {
            Columns = 4;
            AspectRatio = "16:9";
            WindowWidth = 1520;
            WindowHeight = 920;
            WindowMaximized = false;
            AutoConnectOnStartup = false;
            AcceptCertificateWarnings = true;
            SidebarWidth = 292;
            SidebarHidden = false;
            LowBandwidthMode = true;
            AutoReconnect = false;
            BitmapCache = true;
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context)
        {
            AcceptCertificateWarnings = true;
            SidebarWidth = 292;
            LowBandwidthMode = true;
            AutoReconnect = false;
            BitmapCache = true;
        }

        public void Normalize()
        {
            if (Columns < 1) Columns = 1;
            if (Columns > 20) Columns = 20;
            if (AspectRatio != "16:9" && AspectRatio != "4:3") AspectRatio = "16:9";
            if (WindowWidth < 1000) WindowWidth = 1520;
            if (WindowHeight < 650) WindowHeight = 920;
            if (SidebarWidth < 200 || SidebarWidth > 600) SidebarWidth = 292;
        }
    }

    [DataContract]
    internal class AppData
    {
        [DataMember(Order = 1)]
        public List<RdpProfile> Profiles { get; set; }

        [DataMember(Order = 2)]
        public AppSettings Settings { get; set; }

        public AppData()
        {
            Profiles = new List<RdpProfile>();
            Settings = new AppSettings();
        }
    }

    internal enum TileState
    {
        Disconnected,
        Connecting,
        Connected,
        Disconnecting,
        Error
    }
}
