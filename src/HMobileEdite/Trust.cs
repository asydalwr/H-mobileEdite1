using System.Runtime.InteropServices;

namespace HMobileEdite;
internal static class Trust
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct FileInfo
    {
        public uint size;
        public string path;
        public IntPtr handle, subject;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Data
    {
        public uint size;
        public IntPtr callback, client;
        public uint ui, revocation, choice;
        public IntPtr file;
        public uint state;
        public IntPtr handle, url;
        public uint flags, context;
        public IntPtr signature;
    }
    [DllImport("wintrust.dll", ExactSpelling = true)]
    static extern int WinVerifyTrust(IntPtr hwnd, ref Guid action, ref Data data);
    internal static bool Verify(string path)
    {
        Guid action = new("00AAC56B-CD44-11D0-8CC2-00C04FC295EE");
        var f = new FileInfo { size = (uint)Marshal.SizeOf<FileInfo>(), path = path };
        var ptr = Marshal.AllocHGlobal((int)f.size);
        Marshal.StructureToPtr(f, ptr, false);
        try
        {
            var data = new Data { size = (uint)Marshal.SizeOf<Data>(), ui = 2, choice = 1, file = ptr, revocation = 1 };
            return WinVerifyTrust(new IntPtr(-1), ref action, ref data) == 0;
        }
        finally { Marshal.DestroyStructure<FileInfo>(ptr); Marshal.FreeHGlobal(ptr); }
    }
}
