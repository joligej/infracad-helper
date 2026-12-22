using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace NlcsLegenda.Plugin;

internal readonly record struct FileIdentity(uint Volume, uint IndexHigh, uint IndexLow)
{
    // ook bij stationsletters, UNC-paden en gekoppelde mappen
    internal static FileIdentity? Read(string path)
    {
        using var handle = CreateFileW(path, 0, FileShare.ReadWrite | FileShare.Delete, IntPtr.Zero,
            FileMode.Open, 0, IntPtr.Zero);
        if (handle.IsInvalid)
        {
            int error = Marshal.GetLastWin32Error();
            if (error is 2 or 3) return null;
            throw new IOException($"Kan het bestand niet controleren. {path}", new Win32Exception(error));
        }
        if (!GetFileInformationByHandle(handle, out var info))
            throw new IOException($"Kan het bestandsnummer niet lezen. {path}", new Win32Exception(Marshal.GetLastWin32Error()));
        if (info.IndexHigh == 0 && info.IndexLow == 0)
            throw new IOException($"Geen bruikbaar bestandsnummer voor {path}.");
        return new FileIdentity(info.Volume, info.IndexHigh, info.IndexLow);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FileInformation
    {
        public uint Attributes;
        public System.Runtime.InteropServices.ComTypes.FILETIME Creation, Access, Write;
        public uint Volume, SizeHigh, SizeLow, Links, IndexHigh, IndexLow;
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(string path, uint access, FileShare share,
        IntPtr security, FileMode mode, uint flags, IntPtr template);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetFileInformationByHandle(SafeFileHandle file, out FileInformation info);
}
