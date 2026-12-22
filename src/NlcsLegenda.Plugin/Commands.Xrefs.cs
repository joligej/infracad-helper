using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using NlcsLegenda.Core;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;
using AcWindows = Autodesk.AutoCAD.ApplicationServices.Application;
using Exception = System.Exception;
using WinForms = System.Windows.Forms;

namespace NlcsLegenda.Plugin;

public partial class Commands
{
    private static IReadOnlyList<string> CollectXrefNames(Database db)
    {
        using var tr = db.TransactionManager.StartTransaction();
        var blocks = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
        var names = blocks.Cast<ObjectId>()
            .Select(id => (BlockTableRecord)tr.GetObject(id, OpenMode.ForRead))
            .Where(block => block.IsFromExternalReference && !block.IsDependent)
            .Select(block => block.Name)
            .Order(StringComparer.CurrentCultureIgnoreCase)
            .ToArray();
        tr.Commit();
        return names;
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool EditXrefSelection(IReadOnlyList<string> xrefs, LegendSettings settings)
    {
        using var dialog = new XrefInclusionDialog(xrefs, settings);
        if (AcWindows.ShowModalDialog(dialog) != WinForms.DialogResult.OK) return false;
        settings.XrefInclusion = dialog.Result;
        return true;
    }

    [CommandMethod("NLCS_LEGENDA", "NLCSLEGENDAXREFS", null, CommandFlags.Modal, null, "help-NLCSLEGENDAXREFS.html", "")]
    public void NlcsLegendaXrefs()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null)
            return;
        var ed = doc.Editor;
        var db = doc.Database;
        if (!RequireInteractive(ed, "NLCSLEGENDAXREFS")) return;

        try
        {
            var xrefs = CollectXrefNames(db);
            if (xrefs.Count == 0)
            {
                ed.WriteMessage("\nGeen gekoppelde xrefs in deze tekening.");
                return;
            }

            if (!ResolveMutationTarget(ed, db, out var target)) { ed.WriteMessage("\nGeannuleerd."); return; }
            var settings = GetTargetSettings(db, target);

            if (settings.SourceFiles.Count > 0)
            {
                ed.WriteMessage("\nDeze legenda leest losse DWG’s. Kies Bronbestanden > Tekening om xrefs te gebruiken.");
                return;
            }

            if (!EditXrefSelection(xrefs, settings)) return;
            ApplyTargetSettings(ed, db, target, settings, "Xref-keuze");
        }
        catch (Exception ex) when (!ExceptionSafety.IsFatal(ex))
        {
            ed.WriteMessage($"\nNLCSLEGENDAXREFS fout: {ex.Message}");
        }
    }
}
