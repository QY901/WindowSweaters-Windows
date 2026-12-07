using System;
using System.Runtime.InteropServices;
using System.Security.Principal;

namespace WindowSweaters
{
    // Read the current token only; never elevate or change Windows permissions.
    internal static class RuntimeAccess
    {
        internal static readonly int IntegrityLevel = ReadIntegrityLevel();
        internal static bool Limited { get { return IntegrityLevel >= 0 && IntegrityLevel < 0x2000; } }
        internal static string Notice { get { return Limited ? L.T("当前处于受限权限环境，可能无法识别窗口或保存配置。请退出后解压到“文档”等普通目录再运行。") : null; } }
        private static int ReadIntegrityLevel()
        {
            try
            {
                using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
                {
                    int size;
                    GetTokenInformation(identity.Token, 25, IntPtr.Zero, 0, out size);
                    if (size <= 0 || size > 65536) return -1;
                    IntPtr buffer = Marshal.AllocHGlobal(size);
                    try
                    {
                        if (!GetTokenInformation(identity.Token, 25, buffer, size, out size)) return -1;
                        IntPtr sid = Marshal.ReadIntPtr(buffer);
                        int count = Marshal.ReadByte(GetSidSubAuthorityCount(sid));
                        return count == 0 ? -1 : Marshal.ReadInt32(GetSidSubAuthority(sid, (uint)(count - 1)));
                    }
                    finally { Marshal.FreeHGlobal(buffer); }
                }
            }
            catch { return -1; }
        }
        [DllImport("advapi32.dll")] private static extern bool GetTokenInformation(IntPtr token, int kind, IntPtr buffer, int size, out int needed);
        [DllImport("advapi32.dll")] private static extern IntPtr GetSidSubAuthorityCount(IntPtr sid);
        [DllImport("advapi32.dll")] private static extern IntPtr GetSidSubAuthority(IntPtr sid, uint index);
    }
}
