using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;

namespace NlcsLegenda.Plugin;

internal static partial class ViewportState
{
#if NET10_0_OR_GREATER
    private const string DatabaseLibrary = "acdb26.dll";
#else
    private const string DatabaseLibrary = "acdb25.dll";
#endif

    private const int ViewportOff = 1 << 17;

    [StructLayout(LayoutKind.Sequential)]
    private struct EntityName { public long First; public long Second; }

    [DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    [LibraryImport(DatabaseLibrary,
        EntryPoint = "?acdbGetAdsName@@YA?AW4ErrorStatus@Acad@@AEAY01_JVAcDbObjectId@@@Z")]
    private static partial ErrorStatus GetName(out EntityName name, IntPtr id);

    [DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    [LibraryImport("accore.dll", EntryPoint = "acdbEntGet")]
    private static partial IntPtr GetData(EntityName name);

    public static bool IsEnabled(Viewport viewport)
    {
        if (viewport.ObjectId.IsNull) return viewport.On;
        var status = GetName(out var name, viewport.ObjectId.OldIdPtr);
        if (status != ErrorStatus.OK) throw new Autodesk.AutoCAD.Runtime.Exception(status);
        var pointer = GetData(name);
        if (pointer == IntPtr.Zero) throw new InvalidOperationException("De toestand van het kaartvenster kon niet worden gelezen.");
        using var data = ResultBuffer.Create(pointer, true);
        // op inactieve layouts geldt de opgeslagen stand in dxf 90
        foreach (TypedValue item in data)
            if (item.TypeCode == 90) return (Convert.ToInt32(item.Value) & ViewportOff) == 0;
        throw new InvalidOperationException("De opgeslagen toestand van het kaartvenster ontbreekt.");
    }
}
