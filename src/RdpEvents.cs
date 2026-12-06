using System;
using System.Runtime.InteropServices;
using DISPPARAMS = System.Runtime.InteropServices.ComTypes.DISPPARAMS;
using IConnectionPoint = System.Runtime.InteropServices.ComTypes.IConnectionPoint;
using IConnectionPointContainer = System.Runtime.InteropServices.ComTypes.IConnectionPointContainer;

namespace RdpScreenWall
{
    /// <summary>
    /// 通用 IDispatch 事件接收器：只依赖 DISPID，不依赖具体方法签名，
    /// 避免新版 RDP ActiveX 事件参数变化导致 Advise 失败。
    /// IMsTscAxEvents 的 IID: 336d5562-efa8-482e-8cb3-c5c0fc7a7db6
    /// </summary>
    [ComImport]
    [Guid("00020400-0000-0000-C000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDispatchSink
    {
        [PreserveSig]
        int GetTypeInfoCount(out int count);
        [PreserveSig]
        int GetTypeInfo(int index, int lcid, out IntPtr typeInfo);
        [PreserveSig]
        int GetIDsOfNames(ref Guid riid, IntPtr names, int count, int lcid, out int dispIds);
        [PreserveSig]
        int Invoke(int dispId, ref Guid riid, int lcid, short flags, ref DISPPARAMS dispParams,
            IntPtr result, IntPtr excepInfo, IntPtr argErr);
    }

    internal sealed class RdpEventSink : IDispatchSink, IDisposable
    {
        private IConnectionPoint _cp;
        private int _cookie;
        private const int DISPID_REMOTEDESKTOPSIZECHANGE = 12;

        public event Action<int, int> RemoteDesktopSizeChanged;

        public RdpEventSink(object ocx)
        {
            if (ocx == null) throw new ArgumentNullException("ocx");
            var cpc = ocx as IConnectionPointContainer;
            if (cpc == null) throw new InvalidOperationException("控件不支持事件连接点。");
            var guid = new Guid("336D5562-EFA8-482E-8CB3-C5C0FC7A7DB6");
            try
            {
                cpc.FindConnectionPoint(ref guid, out _cp);
                _cp.Advise(this, out _cookie);
            }
            catch (Exception ex)
            {
                AppLog.Write("订阅远程桌面事件失败：" + ex.Message);
                throw;
            }
        }

        public int Invoke(int dispId, ref Guid riid, int lcid, short flags, ref DISPPARAMS dp,
            IntPtr result, IntPtr excepInfo, IntPtr argErr)
        {
            if (dispId == DISPID_REMOTEDESKTOPSIZECHANGE)
            {
                try
                {
                    int height = dp.cArgs >= 1 ? VariantToInt(dp.rgvarg) : 0;
                    int width = dp.cArgs >= 2 ? VariantToInt(IntPtr.Add(dp.rgvarg, VariantSize)) : 0;
                    AppLog.Write("收到 OnRemoteDesktopSizeChange：" + width + "×" + height + "（参数个数 " + dp.cArgs + "）");
                    if (width > 0 && height > 0 && RemoteDesktopSizeChanged != null)
                        RemoteDesktopSizeChanged(width, height);
                }
                catch (Exception ex)
                {
                    AppLog.Write("解析 OnRemoteDesktopSizeChange 失败：" + ex.Message);
                }
            }
            return 0;
        }

        private static int VariantToInt(IntPtr variantPtr)
        {
            try
            {
                object value = Marshal.GetObjectForNativeVariant(variantPtr);
                if (value == null) return 0;
                return Convert.ToInt32(value);
            }
            catch { return 0; }
        }

        private static int VariantSize
        {
            get { return IntPtr.Size == 8 ? 24 : 16; }
        }

        public int GetTypeInfoCount(out int count) { count = 0; return 0; }
        public int GetTypeInfo(int index, int lcid, out IntPtr typeInfo) { typeInfo = IntPtr.Zero; return 0; }
        public int GetIDsOfNames(ref Guid riid, IntPtr names, int count, int lcid, out int dispIds)
        {
            dispIds = 0;
            return 0;
        }

        public void Dispose()
        {
            if (_cp != null && _cookie != 0)
            {
                try { _cp.Unadvise(_cookie); } catch { }
            }
            _cookie = 0;
            _cp = null;
        }
    }
}
