using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace NlcsLegenda.Update;

[SupportedOSPlatform("windows")]
internal static partial class WindowsInstaller
{
    internal const uint InvalidHashIsFatal = 1;
    internal const uint CurrentUserUnmanaged = 2;
    internal const uint MoreData = 234;
    internal const uint NoMoreItems = 259;
    internal const uint UnknownProduct = 1605;
    internal const uint UnknownProperty = 1608;

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("msi.dll", EntryPoint = "MsiGetFileSignatureInformationW", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial int GetSignature(string path, uint flags, out IntPtr certificate, IntPtr hash, IntPtr hashSize);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("crypt32.dll", EntryPoint = "CertFreeCertificateContext")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool FreeCertificate(IntPtr certificate);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("msi.dll", EntryPoint = "MsiOpenDatabaseW", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial uint OpenDatabase(string path, IntPtr mode, out uint database);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("msi.dll", EntryPoint = "MsiDatabaseOpenViewW", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial uint OpenView(uint database, string query, out uint view);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("msi.dll", EntryPoint = "MsiViewExecute")]
    internal static partial uint Execute(uint view, uint record);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("msi.dll", EntryPoint = "MsiViewFetch")]
    internal static partial uint Fetch(uint view, out uint record);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("msi.dll", EntryPoint = "MsiRecordGetStringW", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial uint ReadField(uint record, uint field, Span<char> value, ref uint size);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("msi.dll", EntryPoint = "MsiCloseHandle")]
    internal static partial uint Close(uint handle);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("msi.dll", EntryPoint = "MsiEnumRelatedProductsW", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial uint RelatedProduct(string upgradeCode, uint reserved, uint index, Span<char> product);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("msi.dll", EntryPoint = "MsiGetProductInfoExW", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial uint ProductInfo(string product, string? sid, uint context, string property, Span<char> value, ref uint size);
}
