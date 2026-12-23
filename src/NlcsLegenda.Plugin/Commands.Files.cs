using System.IO;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using NlcsLegenda.Core;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;
using AcWindows = Autodesk.AutoCAD.ApplicationServices.Application;
using Forms = System.Windows.Forms;

namespace NlcsLegenda.Plugin;

public partial class Commands
{
    private static string SourceLabel(LegendDefinition legend) =>
        legend.Settings.SourceFiles.Count switch
        {
            0 when legend.Settings.SourceViewportHandles.Count == 1 => "1 kaartvenster",
            0 when legend.Settings.SourceViewportHandles.Count > 1 => $"{legend.Settings.SourceViewportHandles.Count} kaartvensters",
            0 when legend.Scope == LegendScope.Selection && legend.SourceHandles.Count > 0 => $"selectie ({legend.SourceHandles.Count})",
            0 when legend.Scope == LegendScope.Selection && legend.CompositionLocked
                && legend.ApprovedRows.Any(r => !r.Manual && r.Sources.Any(s => s.SourceHandle.Length > 0)) => "gekoppelde regels",
            0 when legend.Scope == LegendScope.Selection => legend.Rows.Count == 0 ? "lege selectie" : "eigen regels",
            0 => legend.Scope.ToDisplay(),
            1 => "1 losse DWG",
            int count => $"{count} losse DWG’s"
        };

    private static List<string>? ChooseFiles()
    {
        using var picker = new Forms.OpenFileDialog
        {
            Title = "Kies een of meer bronbestanden", Multiselect = true, CheckFileExists = true,
            Filter = "AutoCAD-tekening (*.dwg)|*.dwg", RestoreDirectory = true
        };
        return picker.ShowDialog() == Forms.DialogResult.OK ? picker.FileNames.Select(Path.GetFullPath).ToList() : null;
    }

    [CommandMethod("NLCS_LEGENDA", "NLCSLEGENDABRONBESTANDEN", null, CommandFlags.Modal, null, "help-NLCSLEGENDABRONBESTANDEN.html", "")]
    public void SelectSourceFiles()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null || !RequireInteractive(doc.Editor, "NLCSLEGENDABRONBESTANDEN")) return;
        var ed = doc.Editor;
        try
        {
            if (!ResolveMutationTarget(ed, doc.Database, out var target, pickVerb: "bronbestanden kiezen voor")) return;
            var settings = GetTargetSettings(doc.Database, target);
            var files = settings.SourceFiles;
            if (files.Count == 0)
            {
                if (ChooseFiles() is not { } paths) return;
                settings.SourceFiles = paths;
            }
            else
            {
                for (int i = 0; i < files.Count; i++) ed.WriteMessage($"\n{i + 1}. {files[i]}");
                var options = new PromptKeywordOptions("\nBronbestanden");
                options.Keywords.Add("Toevoegen", "TOevoegen", "TOevoegen");
                options.Keywords.Add("Vervangen");
                options.Keywords.Add("Weghalen");
                options.Keywords.Add("Tekening", "TEkening", "TEkening");
                var choice = ed.GetKeywords(options);
                if (choice.Status != PromptStatus.OK) return;
                if (choice.StringResult.Equals("Tekening", StringComparison.OrdinalIgnoreCase)) files.Clear();
                else if (choice.StringResult == "Weghalen")
                {
                    var n = ed.GetInteger(new PromptIntegerOptions("\nNummer van het bestand dat je wilt loskoppelen:")
                        { LowerLimit = 1, UpperLimit = files.Count });
                    if (n.Status != PromptStatus.OK) return;
                    files.RemoveAt(n.Value - 1);
                }
                else
                {
                    if (ChooseFiles() is not { } paths) return;
                    if (choice.StringResult == "Vervangen") files.Clear();
                    settings.SourceFiles = files.Union(paths, StringComparer.OrdinalIgnoreCase).ToList();
                }
            }
            if (settings.SourceFiles.Count == 0 && !AskYesNo(ed, "Terug naar de bronnen in deze tekening?", false)) return;
            ApplyTargetSettings(ed, doc.Database, target, settings, "Bronbestanden");
        }
        catch (System.Exception ex) when (!ExceptionSafety.IsFatal(ex))
        { ed.WriteMessage($"\nBronbestanden niet gewijzigd. {ex.Message}"); }
    }

    [CommandMethod("NLCS_LEGENDA", "NLCSLEGENDAGEWIJZIGD", null, CommandFlags.Modal, null, "help-NLCSLEGENDAGEWIJZIGD.html", "")]
    public void UpdateChangedFiles()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null) return;
        try { UpdateAllLegends(doc.Editor, doc.Database, changedOnly: true); }
        catch (System.Exception ex) when (!ExceptionSafety.IsFatal(ex))
        { doc.Editor.WriteMessage($"\nBijwerken afgebroken. {ex.Message}"); }
    }

    [CommandMethod("NLCS_LEGENDA", "NLCSLEGENDAOPSLAG", null, CommandFlags.Modal, null, "help-NLCSLEGENDAOPSLAG.html", "")]
    public void ReportStorage()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null) return;
        var ed = doc.Editor;
        var db = doc.Database;
        try
        {
            var options = new PromptKeywordOptions("\nOpslag") { AllowNone = true };
            options.Keywords.Add("Overzicht", "OVerzicht", "OVerzicht");
            options.Keywords.Add("Opschonen", "OPschonen", "OPschonen");
            options.Keywords.Add("Cachelegen");
            options.Keywords.Default = "Overzicht";
            var choice = ed.GetKeywords(options);
            if (choice.Status is not (PromptStatus.OK or PromptStatus.None)) return;
            if (choice.StringResult == "Cachelegen")
            {
                DrawingAnalyzer.ClearCache();
                ed.WriteMessage("\nLokale bronanalyses gewist. De tekeningen blijven ongewijzigd.");
                return;
            }
            using var tr = db.TransactionManager.StartTransaction();
            var registry = LegendStore.Load(db, tr, out long bytes);
            if (registry.Legends.Count == 0) { ed.WriteMessage("\nGeen legendagegevens gevonden."); return; }
            if (string.Equals(choice.StringResult, "Opschonen", StringComparison.OrdinalIgnoreCase))
            {
                LegendStore.Save(db, tr, registry);
                var check = LegendStore.Load(db, tr, out long after);
                if (!LegendArchive.Pack(check).AsSpan().SequenceEqual(LegendArchive.Pack(registry)))
                    throw new InvalidDataException("Controle van de opgeslagen gegevens mislukt.");
                int removed = LegendRowSamples.Prune(db, tr, registry);
                tr.Commit();
                ed.WriteMessage($"\nLegendagegevens van {bytes:N0} naar {after:N0} bytes. {removed} ongebruikte legenda- en voorbeeldblokken verwijderd. Sla de tekening op met SAVEAS voor een volledige schrijfactie.");
                return;
            }

            var rows = StorageRows(db, registry, bytes);
            tr.Commit();
            if (HostEnvironment.IsCoreConsole)
            {
                foreach (var row in rows) ed.WriteMessage($"\n{row.Change} {row.Description}: {row.Details}");
                return;
            }
            ShowFileReport("Opslag per legenda en bron", rows, storage: true);
        }
        catch (System.Exception ex) when (!ExceptionSafety.IsFatal(ex))
        { ed.WriteMessage($"\nOpslag controleren mislukt. {ex.Message}"); }
    }

    // geen vensterbibliotheek laden in de core console
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool ShowFileReport(string title, IReadOnlyList<LegendChange> rows, bool storage = false, bool changedOnly = false)
    {
        using var dialog = new UpdatePreviewDialog(title, rows, inspectionOnly: storage, storage: storage, changedOnly: changedOnly);
        return AcWindows.ShowModalDialog(dialog) == Forms.DialogResult.OK;
    }

    private static List<LegendChange> StorageRows(Database db, LegendRegistry registry, long bytes)
    {
        var rows = new List<LegendChange>();
        var sources = new Dictionary<string, List<LegendSource>>(StringComparer.OrdinalIgnoreCase);
        rows.Add(new("Tekening", Path.GetFileName(db.Filename),
            $"{bytes:N0} bytes aan legendagegevens. De schattingen hieronder zijn per onderdeel berekend. Gedeelde gegevens tellen daarin vaker mee."));
        try { rows.Add(new("Lokaal", "Bronanalyses", $"{DrawingAnalyzer.CacheSize():N0} bytes op deze computer. Kies Opslag > Cachelegen om ze te wissen.")); }
        catch (System.Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { rows.Add(new("Lokaal", "Bronanalyses", ex.Message)); }
        foreach (var legend in registry.Legends)
        {
            // bestandsnamen zijn alleen binnen één legenda uniek
            var paths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string file in legend.Settings.SourceFiles)
            {
                paths.Add(Path.GetFileNameWithoutExtension(file), file);
                sources.TryAdd(file, new());
            }
            foreach (var source in LegendArchive.Sources(legend))
            {
                string name = LayerNaming.SourceName(source.Layer);
                string key = paths.GetValueOrDefault(name, name);
                if (!sources.TryGetValue(key, out var references)) sources[key] = references = new();
                references.Add(source);
            }
            var size = LegendArchive.Pack(new LegendRegistry { Legends = { legend } }).Length;
            rows.Add(new("Legenda", legend.Name, $"{legend.Rows.Count} regels, afzonderlijk {size:N0} bytes. {LegendTimings.Read(db, legend.Id)}"));
        }
        foreach (var (key, references) in sources.OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase))
        {
            var unique = references.Distinct().ToList();
            bool file = Path.IsPathFullyQualified(key);
            string label = file ? Path.GetFileName(key) : key.Length == 0 ? "Deze tekening" : "Xref " + key;
            string details = file ? $" {LegendTimings.Read(db, key)}\n{key}" : "";
            rows.Add(new("Bron", label,
                $"{references.Count:N0} verwijzingen, {unique.Count:N0} uniek. Afzonderlijke brontabel circa {LegendArchive.SourceBytes(unique):N0} bytes.{details}"));
        }
        return rows;
    }

    [CommandMethod("NLCS_LEGENDA", "NLCSLEGENDAPUBLICEREN", null, CommandFlags.Modal, null, "help-NLCSLEGENDAPUBLICEREN.html", "")]
    public void PublishLegends()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null || !RequireInteractive(doc.Editor, "NLCSLEGENDAPUBLICEREN")) return;
        var db = doc.Database;
        try
        {
            var space = SymbolUtilityServices.GetBlockModelSpaceId(db);
            if (!db.TileMode)
            {
                var choice = doc.Editor.GetKeywords(new PromptKeywordOptions("\nLegenda’s uit [Model/Layout]", "Model Layout"));
                if (choice.Status != PromptStatus.OK) return;
                if (choice.StringResult == "Layout") space = SymbolUtilityServices.GetBlockPaperSpaceId(db);
            }
            using var picker = new Forms.SaveFileDialog
            {
                Title = "Legenda’s publiceren als losse DWG", Filter = "AutoCAD-tekening (*.dwg)|*.dwg",
                FileName = Path.GetFileNameWithoutExtension(doc.Name) + "-publicatie.dwg",
                DefaultExt = "dwg", RestoreDirectory = true, OverwritePrompt = true
            };
            if (picker.ShowDialog() != Forms.DialogResult.OK) return;
            using var tr = db.TransactionManager.StartTransaction();
            var registry = LegendStore.Load(db, tr);
            int count = LegendPublication.Write(db, tr, registry, picker.FileName, space);
            tr.Commit();
            string amount = count == 1 ? "1 legenda" : $"{count} legenda’s";
            doc.Editor.WriteMessage($"\n{amount} gepubliceerd in {picker.FileName}.");
        }
        catch (System.Exception ex) when (!ExceptionSafety.IsFatal(ex))
        { doc.Editor.WriteMessage($"\nPubliceren mislukt. {ex.Message}"); }
    }
}
