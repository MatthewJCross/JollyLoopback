using System.Runtime.InteropServices;

namespace Tester
{
    internal static class Native
    {
        private const string Dll = "JollyLoopback.dll";
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int JollyOpen(uint ip, ushort port, int virtualMode, out nuint handle);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int JollySendTo(nuint handle, uint ip, ushort port, byte[] data, int length);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int JollyRecvFrom(nuint handle, [Out] byte[] data, int capacity, out int length, out uint ip, out ushort port);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int JollyClose(nuint handle);
    }
}
