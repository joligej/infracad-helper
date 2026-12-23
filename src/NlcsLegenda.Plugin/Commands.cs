using System.IO;
using System.Reflection;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using NlcsLegenda.Core;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;
using Exception = System.Exception;

[assembly: CommandClass(typeof(NlcsLegenda.Plugin.Commands))]

namespace NlcsLegenda.Plugin;

public partial class Commands
{
    private const string LegendLayerPrefix = "X-XX-AL-LEGENDA";

    private static string ConfigDir => Path.Join(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NlcsLegenda");

    private static string ConfigPath => Path.Join(ConfigDir, "settings.json");

    private static string DescriptionsPath => Path.Join(ConfigDir, "omschrijvingen.json");

    private static string PresetsDir => Path.Join(ConfigDir, "presets");

    internal static string PluginVersion
    {
        get
        {
            var asm = typeof(Commands).Assembly;
            var info = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            if (!string.IsNullOrEmpty(info))
            {
                var plus = info.IndexOf('+');
                return plus > 0 ? info[..plus] : info;
            }
            return asm.GetName().Version?.ToString(3) ?? "onbekend";
        }
    }

    private static LegendSettings LoadGlobalDefaults() => GlobalLegendSettings.Load(ConfigDir);

    private static void SaveGlobalDefaults(LegendSettings settings) =>
        GlobalLegendSettings.Save(ConfigDir, settings);

    // vensters pas laden buiten de core console
    private static bool RequireInteractive(Editor ed, string command)
    {
        if (!HostEnvironment.IsCoreConsole)
            return true;
        ed.WriteMessage(
            $"\n{command} werkt alleen in AutoCAD met venster, niet in de Core Console (headless). " +
            "Geen wijziging doorgevoerd.");
        return false;
    }

    private static DescriptionCatalog LoadGlobalCatalog()
    {
        var catalog = DescriptionCatalog.Default();
        catalog.MergeFrom(LoadGlobalDefaults().DescriptionOverrides);
        return catalog;
    }

    private static DescriptionCatalog LoadGlobalDescriptionDefaults()
        => LoadGlobalDefaults().DescriptionOverrides;

    private static void SaveGlobalCatalog(DescriptionCatalog catalog) =>
        GlobalLegendSettings.SaveDescriptions(ConfigDir, catalog);

    [CommandMethod("NLCS_LEGENDA", "NLCSLEGENDA", null, CommandFlags.Modal, null, "help-NLCSLEGENDA.html", "")]
    public void NlcsLegenda()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null)
            return;
        var ed = doc.Editor;
        var db = doc.Database;
        if (!RequireInteractive(ed, "NLCSLEGENDA")) return;

        try
        {
            var settings = LoadGlobalDefaults();

            if (!PromptOptions(ed, settings, out var selection, out bool blank))
            {
                ed.WriteMessage("\nGeannuleerd.");
                return;
            }

            ObjectId btrId;

            using (var tr = db.TransactionManager.StartTransaction())
            {
                var registry = LegendStore.Load(db, tr);
                var excluded = settings.SourceFiles.Count == 0 ? LegendManagement.CollectManagedIds(db, tr, registry) : null;
                if (!blank) ed.WriteMessage("\nBronnen lezen...");
                var timer = System.Diagnostics.Stopwatch.StartNew();
                var analysis = blank ? new AnalysisResult()
                    : DrawingAnalyzer.Analyze(db, tr, settings, selection, DescriptionCatalog.Default(), excluded);
                if (analysis.Entries.Count == 0 && !blank)
                    ed.WriteMessage("\nNog geen regels gevonden. Plaats de lege legenda. Kies daarna bronnen bij Lokale instellingen of voeg eigen regels toe met Samenstellen.");
                ReportAnalysis(ed, analysis);

                long analysisMs = timer.ElapsedMilliseconds;
                ed.WriteMessage($"\nLegenda tekenen ({RowCount(analysis.Entries.Count)})...");
                var savedRows = new List<SavedLegendRow>();
                btrId = LegendBuilder.BuildBlock(db, tr, analysis, settings, out _, out var issues,
                    (entry, sample) => savedRows.Add(LegendRowSamples.Save(db, tr, entry, sample, settings.Scale)));
                ReportRenderIssues(ed, issues);
                if (AreaWarning(analysis) is { } warning) ed.WriteMessage($"\n{warning}.");

                var ms = (BlockTableRecord)tr.GetObject(
                    SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
                using var br = new BlockReference(Point3d.Origin, btrId);
                LegendBuilder.SetLegendDefaults(br, db);
                LegendBuilder.AppendEntity(ms, br);
                tr.AddNewlyCreatedDBObject(br, true);

                timer.Stop();
                var jig = new LegendJig(br);
                var result = ed.Drag(jig);
                if (result.Status != PromptStatus.OK)
                {
                    tr.Abort();
                    ed.WriteMessage("\nGeannuleerd.");
                    return;
                }

                var def = PlaceLegendAtPoint(
                    tr, db, registry, settings, selection, btrId, br, jig.Position, save: false);
                def.Rows = savedRows;
                def.SourceStamp = issues.Count == 0 ? analysis.SourceStamp : "";
                LegendTimings.Record(db, def.Id, timer.ElapsedMilliseconds - analysisMs, $"analyse {analysisMs} ms, getekend");
                if (blank) LegendComposition.Lock(def);
                LegendStore.Save(db, tr, registry);
                if (blank) ed.WriteMessage("\nBlanco legenda: eigen regels kun je direct toevoegen. Automatische regels blijven voorstellen tot je ze goedkeurt via Samenstelling vastzetten.");
                ed.WriteMessage($"\n\"{def.Name}\" geplaatst ({SourceLabel(def)}).");
                tr.Commit();
            }

            PurgeTempBlock(db, btrId);
        }
        catch (Exception ex) when (!ExceptionSafety.IsFatal(ex))
        {
            ed.WriteMessage($"\nFout bij genereren legenda: {ex.Message}");
        }
    }

    [CommandMethod("NLCS_LEGENDA", "NLCSLEGENDAUPDATE", null, CommandFlags.Modal, null, "help-NLCSLEGENDAUPDATE.html", "")]
    public void NlcsLegendaUpdate()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null)
            return;
        var ed = doc.Editor;
        var db = doc.Database;

        try
        {
            LegendDefinition? target;
            LegendRegistry reg;
            using (var trPick = db.TransactionManager.StartTransaction())
            {
                reg = LegendManagement.ActiveRegistry(db, trPick, LegendStore.Load(db, trPick));
                trPick.Commit();
            }
            if (reg.Legends.Count == 0)
            {
                ed.WriteMessage("\nGeen legenda om bij te werken. Plaats er eerst een met NLCSLEGENDA.");
                return;
            }
            target = ResolveTargetLegend(ed, db, reg, "bijwerken");
            if (target is null)
            {
                ed.WriteMessage("\nGeannuleerd.");
                return;
            }

            UpdateLegend(ed, db, target);
        }
        catch (Exception ex) when (!ExceptionSafety.IsFatal(ex))
        {
            ed.WriteMessage($"\nNLCSLEGENDAUPDATE fout: {ex.Message}");
        }
    }

    private static void UpdateLegend(Editor ed, Database db, LegendDefinition target)
    {
        if (!HostEnvironment.IsCoreConsole && !PreviewUpdate(db, target)) return;
        int rows;
        string note;
        using (var tr = db.TransactionManager.StartTransaction())
        {
            var registry = LegendStore.Load(db, tr);
            var def = registry.FindById(target.Id)
                ?? throw new InvalidOperationException("Deze legenda bestaat niet meer.");
            BuildManagedLegend(db, tr, registry, def, out rows, out note, refresh: true);
            LegendStore.Save(db, tr, registry);
            tr.Commit();
        }
        PurgePending(db);
        ed.WriteMessage($"\n{target.Name} bijgewerkt. Aantal regels: {rows}.");
        if (note.Length > 0) ed.WriteMessage("\n" + note);
    }

    private static bool AskYesNo(Editor ed, string question, bool defaultYes)
    {
        if (HostEnvironment.IsCoreConsole)
            return defaultYes;
        var pko = new PromptKeywordOptions($"\n{question}");
        pko.Keywords.Add("Ja");
        pko.Keywords.Add("Nee");
        pko.Keywords.Default = defaultYes ? "Ja" : "Nee";
        pko.AllowNone = true;
        var res = ed.GetKeywords(pko);
        if (res.Status != PromptStatus.OK)
            return false;
        return res.StringResult == "Ja";
    }
}
