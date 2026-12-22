using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using NlcsLegenda.Core;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

namespace NlcsLegenda.Plugin;

internal static partial class CommandHelp
{
    private const int Normal = 5100;
    private static bool _pending;

    [DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    [LibraryImport("accore.dll", StringMarshalling = StringMarshalling.Utf16,
        EntryPoint = "acedSetFunHelp")]
    private static partial int SetHelp(string command, string file, string topic, int flags);

    public static void Initialize()
    {
        if (_pending || HostEnvironment.IsCoreConsole) return;
        // na registratie van de commando’s
        AcApp.Idle += Register;
        _pending = true;
    }

    public static void Shutdown()
    {
        if (!_pending) return;
        AcApp.Idle -= Register;
        _pending = false;
    }

    private static void Register(object? sender, EventArgs e)
    {
        Shutdown();
        try
        {
            foreach (var command in OfflineHelp.Commands)
            {
                var address = OfflineHelp.Find(command);
                if (address is null) continue;
                // absoluut pad voor de helpviewer
                if (SetHelp(command, address.LocalPath, "", 0) != Normal)
                    throw new InvalidOperationException("F1 kon niet worden gekoppeld aan " + command + ".");
            }
        }
        catch (Exception ex) when (!ExceptionSafety.IsFatal(ex))
        {
            AcApp.DocumentManager.MdiActiveDocument?.Editor.WriteMessage(
                "\nNLCS Legenda: commandohulp kon niet worden gekoppeld. Gebruik Hulp in het lint. " + ex.Message);
        }
    }
}
