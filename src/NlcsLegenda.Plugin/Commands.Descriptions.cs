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
    [CommandMethod("NLCS_LEGENDA", "NLCSLEGENDAOMSCHRIJVINGEN", null, CommandFlags.Modal, null, "help-NLCSLEGENDAOMSCHRIJVINGEN.html", "")]
    public void NlcsLegendaOmschrijvingen()
    {
        var ed = AcApp.DocumentManager.MdiActiveDocument?.Editor;
        if (ed is null || !RequireInteractive(ed, "NLCSLEGENDAOMSCHRIJVINGEN")) return;
        NlcsLegendaOmschrijvingenInteractive();
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private void NlcsLegendaOmschrijvingenInteractive()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null)
            return;
        var ed = doc.Editor;
        var db = doc.Database;

        try
        {
            if (!ResolveMutationTarget(ed, db, out var target)) { ed.WriteMessage("\nGeannuleerd."); return; }

            DescriptionCatalog initial;
            if (target.IsGlobal)
            {
                initial = LoadGlobalCatalog();
            }
            else
            {
                initial = DescriptionCatalog.Default();
                initial.MergeFrom(GetTargetSettings(db, target).DescriptionOverrides);
            }

            using var dialog = new DescriptionsDialog(initial);
            string? Apply()
            {
                if (target.IsGlobal)
                {
                    SaveGlobalCatalog(dialog.ToCatalog().Diff(DescriptionCatalog.Default()));
                    ed.WriteMessage("\nOmschrijvingen opgeslagen voor nieuwe legenda’s.");
                }
                else
                {
                    var s = GetTargetSettings(db, target);
                    s.DescriptionOverrides = dialog.ToCatalog().Diff(DescriptionCatalog.Default());
                    return ApplyTargetSettings(ed, db, target, s, "Omschrijvingen");
                }
                return null;
            }
            dialog.SaveChanges = Apply;
            if (AcWindows.ShowModalDialog(dialog) != WinForms.DialogResult.OK)
            {
                ed.WriteMessage("\nGesloten.");
                return;
            }
        }
        catch (Exception ex) when (!ExceptionSafety.IsFatal(ex))
        {
            ed.WriteMessage($"\nNLCSLEGENDAOMSCHRIJVINGEN fout: {ex.Message}");
        }
    }

    [CommandMethod("NLCS_LEGENDA", "NLCSLEGENDATEKST", null, CommandFlags.Modal, null, "help-NLCSLEGENDATEKST.html", "")]
    public void NlcsLegendaTekst()
    {
        var ed = AcApp.DocumentManager.MdiActiveDocument?.Editor;
        if (ed is null || !RequireInteractive(ed, "NLCSLEGENDATEKST")) return;
        NlcsLegendaTekstInteractive();
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private void NlcsLegendaTekstInteractive()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null)
            return;
        var ed = doc.Editor;
        var db = doc.Database;

        try
        {
            var peo = new PromptNestedEntityOptions(
                "\nSelecteer een NLCS-object of legenda-onderdeel om de tekst aan te passen");
            var per = ed.GetNestedEntity(peo);
            if (per.Status != PromptStatus.OK)
            {
                ed.WriteMessage("\nGeannuleerd.");
                return;
            }

            string layerName;
            (string Hoofdgroep, string Element)? row;
            using (var sourceTransaction = per.ObjectId.Database.TransactionManager.StartTransaction())
            {
                var entity = (Entity)sourceTransaction.GetObject(per.ObjectId, OpenMode.ForRead);
                layerName = entity.Layer;
                row = LegendManagement.ReadRow(entity);
            }
            LegendDefinition? selectedLegend;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var registry = LegendManagement.ActiveRegistry(db, tr, LegendStore.Load(db, tr));
                if (row is null)
                    foreach (var id in per.GetContainers().Where(id => id.Database == db))
                    {
                        row = LegendManagement.ReadRow((Entity)tr.GetObject(id, OpenMode.ForRead));
                        if (row is not null) break;
                    }
                selectedLegend = per.GetContainers().Append(per.ObjectId).Where(id => id.Database == db)
                    .Select(id => LegendManagement.FindLegendForEntity(db, tr, registry, id)).FirstOrDefault(d => d is not null);
            }
            if (selectedLegend is not null && row is null)
            {
                ed.WriteMessage("\nKies een bronregel of werk de legenda eerst bij. Eigen regels bewerk je via Samenstellen.");
                return;
            }
            if (row is null)
            {
                if (!NlcsLayerParser.TryParse(layerName, out var parsed))
                {
                    ed.WriteMessage($"\n\"{layerName}\" is geen NLCS-laag.");
                    return;
                }
                row = (parsed.Hoofdgroep, parsed.Element);
            }
            string hoofdgroep = row.Value.Hoofdgroep;
            string element = row.Value.Element;
            var key = $"{hoofdgroep}|{element.ToUpperInvariant()}";
            MutationTarget target;
            if (selectedLegend is not null) target = MutationTarget.ForLegend(selectedLegend);
            else if (!ResolveMutationTarget(ed, db, out target)) { ed.WriteMessage("\nGeannuleerd."); return; }

            var def = DescriptionCatalog.Default();
            def.Elementen.TryGetValue(key, out var defaultEntry);
            var fallback = new DescriptionEntry
            {
                Algemeen = defaultEntry?.Algemeen ?? StandardTexts.HoofdgroepName(hoofdgroep),
                Specifiek = defaultEntry?.Specifiek ?? StandardTexts.Humanize(element)
            };

            var catalog = target.IsGlobal ? LoadGlobalCatalog() : GetTargetSettings(db, target).DescriptionOverrides;
            var value = catalog.Elementen.GetValueOrDefault(key) ?? fallback;
            var current = new DescriptionEntry { Algemeen = value.Algemeen, Specifiek = value.Specifiek };

            using var dialog = new TextEditDialog(key, current, fallback);
            string? Apply()
            {
                if (target.IsGlobal)
                {
                    var applied = new DescriptionEntry
                    {
                        Algemeen = string.IsNullOrWhiteSpace(dialog.Algemeen) ? null : dialog.Algemeen,
                        Specifiek = dialog.Specifiek
                    };
                    ed.WriteMessage(
                        $"\nTekst voor {key} opgeslagen ({SaveSingleDescription(key, applied)}); bestaande legenda's blijven ongewijzigd.");
                }
                else
                {
                    var s = GetTargetSettings(db, target);
                    if (string.IsNullOrWhiteSpace(dialog.Specifiek))
                        s.DescriptionOverrides.Elementen.Remove(key);
                    else
                        s.DescriptionOverrides.Elementen[key] = new DescriptionEntry
                        {
                            Algemeen = string.IsNullOrWhiteSpace(dialog.Algemeen) ? null : dialog.Algemeen,
                            Specifiek = dialog.Specifiek
                        };
                    return ApplyTargetSettings(ed, db, target, s, $"Tekst voor {key}");
                }
                return null;
            }
            dialog.SaveChanges = Apply;
            if (AcWindows.ShowModalDialog(dialog) != WinForms.DialogResult.OK)
            {
                ed.WriteMessage("\nGesloten.");
                return;
            }
        }
        catch (Exception ex) when (!ExceptionSafety.IsFatal(ex))
        {
            ed.WriteMessage($"\nNLCSLEGENDATEKST fout: {ex.Message}");
        }
    }

    private static string SaveSingleDescription(string key, DescriptionEntry entry)
    {
        var global = LoadGlobalDescriptionDefaults();
        global.Elementen[key] = entry;
        SaveGlobalCatalog(global);
        return "voor alle tekeningen";
    }
}
