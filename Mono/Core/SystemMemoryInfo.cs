using System;
using System.Runtime.InteropServices;

namespace OptiBep
{
    internal sealed class SystemMemorySnapshot
    {
        public uint LoadPercent;
        public ulong TotalPhysicalBytes;
        public ulong AvailablePhysicalBytes;
        public ulong TotalCommitBytes;
        public ulong AvailableCommitBytes;
    }

    internal static class SystemMemoryInfo
    {
        public static bool TryRead(out SystemMemorySnapshot snapshot)
        {
            snapshot = null;

            if (Environment.OSVersion.Platform != PlatformID.Win32NT)
                return false;

            try
            {
                MEMORYSTATUSEX native = new MEMORYSTATUSEX();
                native.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));

                if (!GlobalMemoryStatusEx(ref native))
                    return false;

                snapshot = new SystemMemorySnapshot();
                snapshot.LoadPercent = native.dwMemoryLoad;
                snapshot.TotalPhysicalBytes = native.ullTotalPhys;
                snapshot.AvailablePhysicalBytes = native.ullAvailPhys;
                snapshot.TotalCommitBytes = native.ullTotalPageFile;
                snapshot.AvailableCommitBytes = native.ullAvailPageFile;
                return true;
            }
            catch
            {
                return false;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [return: MarshalAs(UnmanagedType.Bool)]
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);
    }
}
