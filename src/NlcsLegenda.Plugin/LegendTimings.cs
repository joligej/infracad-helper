using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;
using Autodesk.AutoCAD.DatabaseServices;

namespace NlcsLegenda.Plugin;

internal static class LegendTimings
{
    // AutoCAD kan voor dezelfde tekening een nieuw Database-object teruggeven
    internal static object Session(Database db) => AcApp.DocumentManager.GetDocument(db)?.UserData ?? (object)db;

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<object, Dictionary<string, string>> Times = new();

    public static void Record(Database db, string key, long ms, string stage) =>
        Times.GetOrCreateValue(Session(db))[key] = $"{stage} in {ms} ms";

    public static string Read(Database db, string key) => Times.GetOrCreateValue(Session(db)).GetValueOrDefault(key, "");
}
