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
    [CommandMethod("NLCS_LEGENDA", "NLCSLEGENDAUITVINKEN", null, CommandFlags.Modal, null, "help-NLCSLEGENDAUITVINKEN.html", "")]
    public void NlcsLegendaUitvinken()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null)
            return;
        var ed = doc.Editor;
        var db = doc.Database;
        if (!RequireInteractive(ed, "NLCSLEGENDAUITVINKEN")) return;

        try
        {
            if (!ResolveMutationTarget(ed, db, out var target)) return;
            PickExclusions(ed, db, target);

        }
        catch (Exception ex) when (!ExceptionSafety.IsFatal(ex))
        {
            ed.WriteMessage($"\nNLCSLEGENDAUITVINKEN fout: {ex.Message}");
        }
    }

    private void PickExclusions(Editor ed, Database db, MutationTarget target)
    {
        var settings = GetTargetSettings(db, target);
        var probe = settings.Clone();
        probe.ExcludedEntries.Clear();
        probe.MergedDimensions.Clear();
        probe.NonKlicMergedDimensions.Clear();
        probe.ManualMergeGroups.Clear();
        probe.MergeIdenticalStatuses = false;
        AnalysisResult analysis;
        using (var tr = db.TransactionManager.StartTransaction())
        {
            var registry = LegendStore.Load(db, tr);
            var definition = registry.FindById(target.LegendId)
                ?? throw new InvalidOperationException("Deze legenda bestaat niet meer.");
            var managed = LegendManagement.CollectManagedIds(db, tr, registry);
            var selection = LegendManagement.SourceSelection(db, definition, probe, managed, out _);
            analysis = DrawingAnalyzer.Analyze(db, tr, probe, selection, DescriptionCatalog.Default(), managed, trackSources: true);
        }
        var excluded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (true)
        {
            var choice = new PromptNestedEntityOptions("\nKlik op de objecten of regels die je wilt uitsluiten. Druk op Enter om toe te passen:") { AllowNone = true };
            var pick = ed.GetNestedEntity(choice);
            if (pick.Status == PromptStatus.Cancel) { ed.WriteMessage("\nGeannuleerd. Er is niets gewijzigd."); return; }
            if (pick.Status != PromptStatus.OK) break;
            var ids = new[] { pick.ObjectId }.Concat(pick.GetContainers()).ToArray();
            List<LegendEntry> candidates;
            bool legendRow;
            using (var tr = db.TransactionManager.StartTransaction())
                candidates = ResolveExclusionPick(db, tr, target.LegendId, analysis, ids, out legendRow);
            if (legendRow && candidates.Count > 0)
            {
                excluded.UnionWith(candidates.SelectMany(e => e.ExclusionKeys));
                ed.WriteMessage($"\nLegendaregel uitgesloten ({candidates.Count} bronregel(s)).");
                continue;
            }
            if (candidates.Count == 0) { ed.WriteMessage("\nDit object hoort niet bij een opgenomen legendaregel."); continue; }
            // afzonderlijke weergave per broninvoeging
            if (candidates.Count > 1)
            {
                using var choose = new MainEntryDialog(candidates, excluding: true);
                choose.Text = "Welke regel uitsluiten?";
                if (AcWindows.ShowModalDialog(choose) != WinForms.DialogResult.OK || choose.Selected is null) continue;
                candidates = new() { choose.Selected };
            }
            var entry = candidates[0];
            excluded.Add(LegendSettings.SelectionKey(entry));
            ed.WriteMessage($"\nUitgesloten: {entry.DisplayDescription} — {entry.AppearanceLabel}");
        }
        if (excluded.Count == 0) return;
        settings.ExcludedEntries.UnionWith(excluded);
        ApplyTargetSettings(ed, db, target, settings, "Samenstelling");

    }

    [CommandMethod("NLCS_LEGENDA", "NLCSLEGENDATOEVOEGEN", null, CommandFlags.Modal, null, "help-NLCSLEGENDATOEVOEGEN.html", "")]
    public void NlcsLegendaToevoegen()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null)
            return;
        var ed = doc.Editor;
        var db = doc.Database;
        if (!RequireInteractive(ed, "NLCSLEGENDATOEVOEGEN")) return;

        try
        {
            var peo = new PromptEntityOptions(
                "\nSelecteer een object van de gewenste laag [Lijst/Typen]", "Lijst Typen");
            peo.AllowNone = false;
            var per = ed.GetEntity(peo);
            string layerName;
            string? pickedBlock = null;
            if (per.Status == PromptStatus.Keyword && per.StringResult == "Lijst")
            {
                NlcsLegendaSamenstellenInteractive(addLayer: true);
                return;
            }
            if (per.Status == PromptStatus.Keyword && per.StringResult == "Typen")
            {
                var pso = new PromptStringOptions("\nLaagnaam:") { AllowSpaces = true };
                var sr = ed.GetString(pso);
                if (sr.Status != PromptStatus.OK || string.IsNullOrWhiteSpace(sr.StringResult))
                {
                    ed.WriteMessage("\nGeannuleerd.");
                    return;
                }
                layerName = sr.StringResult.Trim();
            }
            else if (per.Status == PromptStatus.OK)
            {
                using var tr = db.TransactionManager.StartTransaction();
                var picked = (Entity)tr.GetObject(per.ObjectId, OpenMode.ForRead);
                layerName = picked.Layer;
                if (picked is BlockReference block)
                    pickedBlock = ((BlockTableRecord)tr.GetObject(block.BlockTableRecord, OpenMode.ForRead)).Name;
                tr.Commit();
            }
            else
            {
                ed.WriteMessage("\nGeannuleerd.");
                return;
            }

            if (!LayerNaming.IsValid(layerName))
            {
                ed.WriteMessage($"\n\"{layerName}\" is geen geldige laagnaam.");
                return;
            }

            var type = PromptDrawType(ed);
            if (type is null)
                return;

            var pdesc = new PromptStringOptions("\nOmschrijving:") { AllowSpaces = true };
            var dres = ed.GetString(pdesc);
            if (dres.Status != PromptStatus.OK || string.IsNullOrWhiteSpace(dres.StringResult))
            {
                ed.WriteMessage("\nGeannuleerd.");
                return;
            }

            var status = PromptEntryStatus(ed);
            if (status is null) return;
            var manual = new ManualEntry
            {
                Layer = layerName,
                Type = type.Value,
                Description = dres.StringResult.Trim(),
                Status = status.Value
            };

            if (type == NlcsDrawType.Arcering)
            {
                var pp = new PromptStringOptions("\nArceerpatroon <SOLID>:")
                { AllowSpaces = false, DefaultValue = "SOLID", UseDefaultValue = true };
                var pr = ed.GetString(pp);
                if (pr.Status != PromptStatus.OK) return;
                if (!string.IsNullOrWhiteSpace(pr.StringResult))
                    manual.HatchPattern = pr.StringResult.Trim();
            }

            if (type == NlcsDrawType.Symbool)
            {
                var prompt = new PromptStringOptions("\nBloknaam:") { AllowSpaces = true };
                if (pickedBlock is not null) { prompt.DefaultValue = pickedBlock; prompt.UseDefaultValue = true; }
                var result = ed.GetString(prompt);
                if (result.Status != PromptStatus.OK || string.IsNullOrWhiteSpace(result.StringResult)) return;
                using var tr = db.TransactionManager.StartTransaction();
                var blocks = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                string name = result.StringResult.Trim();
                if (!blocks.Has(name) || ((BlockTableRecord)tr.GetObject(blocks[name], OpenMode.ForRead)).IsLayout)
                { ed.WriteMessage($"\nSymboolblok '{name}' bestaat niet in deze tekening."); return; }
                manual.SymbolBlock = name;
                tr.Commit();
            }

            if (!ResolveMutationTarget(ed, db, out var target)) { ed.WriteMessage("\nGeannuleerd."); return; }
            var settings = GetTargetSettings(db, target);
            settings.ManualEntries.Add(manual);
            ed.WriteMessage($"\nRegel \"{manual.Description}\" toegevoegd.");
            ApplyTargetSettings(ed, db, target, settings, "Samenstelling");
        }
        catch (Exception ex) when (!ExceptionSafety.IsFatal(ex))
        {
            ed.WriteMessage($"\nNLCSLEGENDATOEVOEGEN fout: {ex.Message}");
        }
    }

    private static NlcsDrawType? PromptDrawType(Editor ed)
    {
        var pko = new PromptKeywordOptions("\nType");
        pko.Keywords.Add("Lijn");
        pko.Keywords.Add("Vlak");
        pko.Keywords.Add("Arcering");
        pko.Keywords.Add("Vulling");
        pko.Keywords.Add("Symbool");
        pko.Keywords.Default = "Lijn";
        pko.AllowNone = true;
        var res = ed.GetKeywords(pko);
        if (res.Status != PromptStatus.OK)
            return null;
        return res.StringResult switch
        {
            "Vlak" => NlcsDrawType.Vlak,
            "Arcering" => NlcsDrawType.Arcering,
            "Vulling" => NlcsDrawType.Vlakvulling,
            "Symbool" => NlcsDrawType.Symbool,
            _ => NlcsDrawType.Geometrie
        };
    }

    private static NlcsStatus? PromptEntryStatus(Editor ed)
    {
        var pko = new PromptKeywordOptions("\nStatus");
        pko.Keywords.Add("Nieuw");
        pko.Keywords.Add("Bestaand");
        pko.Keywords.Add("Vervallen");
        pko.Keywords.Add("Tijdelijk");
        pko.Keywords.Add("Revisie");
        pko.Keywords.Default = "Nieuw";
        pko.AllowNone = true;
        var res = ed.GetKeywords(pko);
        if (res.Status != PromptStatus.OK)
            return null;
        return res.StringResult switch
        {
            "Bestaand" => NlcsStatus.Bestaand,
            "Vervallen" => NlcsStatus.Vervallen,
            "Tijdelijk" => NlcsStatus.Tijdelijk,
            "Revisie" => NlcsStatus.Revisie,
            _ => NlcsStatus.Nieuw
        };
    }

    [CommandMethod("NLCS_LEGENDA", "NLCSLEGENDASAMENSTELLEN", null, CommandFlags.Modal, null, "help-NLCSLEGENDASAMENSTELLEN.html", "")]
    public void NlcsLegendaSamenstellen()
    {
        var ed = AcApp.DocumentManager.MdiActiveDocument?.Editor;
        if (ed is null || !RequireInteractive(ed, "NLCSLEGENDASAMENSTELLEN")) return;
        NlcsLegendaSamenstellenInteractive();
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private void NlcsLegendaSamenstellenInteractive(bool addLayer = false)
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null)
            return;
        var ed = doc.Editor;
        var db = doc.Database;

        try
        {
            if (!ResolveMutationTarget(ed, db, out var target)) { ed.WriteMessage("\nGeannuleerd."); return; }
            var settings = GetTargetSettings(db, target);

            var items = BuildCompositionItems(db, settings, target.IsGlobal ? null : target.LegendId);

            using var dialog = new LegendManageDialog(items, settings, BuildLayerChoices(db, settings), addLayer, allowPicking: true);
            dialog.SaveChanges = () =>
            {
                dialog.ApplyTo(settings);
                return ApplyTargetSettings(ed, db, target, settings, "Samenstelling");
            };
            if (AcWindows.ShowModalDialog(dialog) != WinForms.DialogResult.OK)
            {
                ed.WriteMessage("\nGesloten.");
                return;
            }
            if (dialog.PickObjectsRequested) PickExclusions(ed, db, target);
        }
        catch (Exception ex) when (!ExceptionSafety.IsFatal(ex))
        {
            ed.WriteMessage($"\nNLCSLEGENDASAMENSTELLEN fout: {ex.Message}");
        }
    }

    private static string EntryGroupLabel(LegendEntry e)
    {
        if (e.IsKlic)
        {
            var soort = ElementProperties.From(e.Element, e.Netbeheerders.FirstOrDefault() ?? "").Soort;
            if (!string.IsNullOrWhiteSpace(soort))
                return soort;
        }
        return StandardTexts.HoofdgroepName(e.Hoofdgroep);
    }
}
