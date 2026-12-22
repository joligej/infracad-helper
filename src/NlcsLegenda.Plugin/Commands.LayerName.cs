using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using NlcsLegenda.Core;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;
using AcWindows = Autodesk.AutoCAD.ApplicationServices.Application;
using Exception = System.Exception;
using WinForms = System.Windows.Forms;

namespace NlcsLegenda.Plugin;

public partial class Commands
{
    [CommandMethod("NLCS_LEGENDA", "NLCSLEGENDALAAGNAAM", null, CommandFlags.Modal, null, "help-NLCSLEGENDALAAGNAAM.html", "")]
    public void NlcsLegendaLaagnaam()
    {
        var ed = AcApp.DocumentManager.MdiActiveDocument?.Editor;
        if (ed is null || !RequireInteractive(ed, "NLCSLEGENDALAAGNAAM")) return;
        NlcsLegendaLaagnaamInteractive();
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private void NlcsLegendaLaagnaamInteractive()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null)
            return;
        var ed = doc.Editor;
        var db = doc.Database;

        try
        {
            var source = PromptLayerName(ed, db);
            if (source is null)
            {
                ed.WriteMessage("\nGeannuleerd.");
                return;
            }

            if (!NlcsLayerComponents.TryParse(source, out var comp, out var perr))
            {
                ed.WriteMessage($"\n\"{source}\" is geen NLCS-laagnaam ({perr}).");
                return;
            }

            LayerRename.Plan probe0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                probe0 = LayerRename.Analyze(db, tr, source, source);
                tr.Commit();
            }
            if (probe0.Blocked)
            {
                ed.WriteMessage($"\nKan niet: {probe0.Reason}.");
                return;
            }

            (bool exists, int count, string info) Probe(string name)
            {
                if (string.Equals(name, source, StringComparison.Ordinal))
                    return (false, 0, string.Empty);
                using var tr = db.TransactionManager.StartTransaction();
                var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                bool exists = lt.Has(name);
                int count = 0;
                string info = string.Empty;
                if (exists)
                {
                    count = LayerRename.CountOnLayer(db, tr, name);
                    if (tr.GetObject(lt[name], OpenMode.ForRead) is LayerTableRecord ltr)
                        info = DescribeLayer(tr, ltr);
                }
                tr.Commit();
                return (exists, count, info);
            }

            using var dialog = new LayerEditDialog(comp, source, probe0.AffectedEntities, probe0.SourceLocked, Probe);
            if (AcWindows.ShowModalDialog(dialog) != WinForms.DialogResult.OK)
            {
                ed.WriteMessage("\nGesloten.");
                return;
            }

            var target = dialog.Result.Compose();
            // bevestiging wegens verlies van oorspronkelijke laagindeling
            if (dialog.MergeIntoExisting
                && !AskYesNo(ed, $"Laag \"{target}\" bestaat al. Entiteiten samenvoegen en bronlaag verwijderen?", false))
            {
                ed.WriteMessage("\nGeannuleerd.");
                return;
            }
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var plan = LayerRename.Analyze(db, tr, source, target);
                if (!LayerRename.Apply(db, tr, plan, dialog.MergeIntoExisting, out var err))
                {
                    tr.Abort();
                    ed.WriteMessage($"\nHernoemen mislukt: {err}.");
                    return;
                }
                tr.Commit();
            }
            ed.WriteMessage($"\nLaag hernoemd naar \"{target}\". Gebruik U om terug te draaien.");
        }
        catch (Exception ex) when (!ExceptionSafety.IsFatal(ex))
        {
            ed.WriteMessage($"\nNLCSLEGENDALAAGNAAM fout: {ex.Message}");
        }
    }

    private static string DescribeLayer(Transaction tr, LayerTableRecord ltr)
    {
        string lt = "Continuous";
        try
        {
            if (tr.GetObject(ltr.LinetypeObjectId, OpenMode.ForRead) is LinetypeTableRecord l)
                lt = l.Name;
        }
        catch (Autodesk.AutoCAD.Runtime.Exception) { lt = "lijntype niet leesbaar"; }
        var flags = new List<string>();
        if (!ltr.IsPlottable) flags.Add("niet-plotbaar");
        if (ltr.IsFrozen) flags.Add("bevroren");
        if (ltr.IsOff) flags.Add("uit");
        if (ltr.IsLocked) flags.Add("vergrendeld");
        var extra = flags.Count > 0 ? ", " + string.Join("/", flags) : string.Empty;
        return $"kleur {ltr.Color}, {lt}, dikte {ltr.LineWeight}{extra}";
    }

    private static string? PromptLayerName(Editor ed, Database db)
    {
        var peo = new PromptEntityOptions("\nSelecteer een object van de laag [Typen]", "Typen");
        peo.AllowNone = false;
        var per = ed.GetEntity(peo);
        if (per.Status == PromptStatus.Keyword && per.StringResult == "Typen")
        {
            var pso = new PromptStringOptions("\nLaagnaam:") { AllowSpaces = true };
            var sr = ed.GetString(pso);
            return sr.Status == PromptStatus.OK && !string.IsNullOrWhiteSpace(sr.StringResult)
                ? sr.StringResult.Trim()
                : null;
        }
        if (per.Status != PromptStatus.OK)
            return null;
        using var tr = db.TransactionManager.StartTransaction();
        var layer = ((Entity)tr.GetObject(per.ObjectId, OpenMode.ForRead)).Layer;
        tr.Commit();
        return layer;
    }
}
