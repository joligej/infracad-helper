using System.Text;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using NlcsLegenda.Core;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;
using Exception = System.Exception;

namespace NlcsLegenda.Plugin;

public partial class Commands
{
    [CommandMethod("NLCS_LEGENDA", "NLCSLEGENDAINFO", null, CommandFlags.Modal, null, "help-NLCSLEGENDAINFO.html", "")]
    public void NlcsLegendaInfo()
    {
        if (!HostEnvironment.IsCoreConsole)
        {
            ShowLegendOverview();
            return;
        }
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null)
            return;
        var ed = doc.Editor;
        var db = doc.Database;

        try
        {
            using var tr = db.TransactionManager.StartTransaction();
            var registry = LegendManagement.ActiveRegistry(db, tr, LegendStore.Load(db, tr));

            if (registry.Legends.Count > 0)
            {
                var sb = new StringBuilder();
                sb.Append($"\nNLCS Legenda {PluginVersion} — {registry.Legends.Count} legenda('s) in deze tekening:");
                var managed = LegendManagement.CollectManagedIds(db, tr, registry);
                foreach (var legend in registry.Legends)
                {
                    var selection = LegendManagement.SourceSelection(db, legend, legend.Settings, managed, out _);
                    sb.Append($"\n\n{legend.Name} — {SourceLabel(legend)}");
                    var result = DrawingAnalyzer.Analyze(db, tr, legend.Settings, selection,
                        DescriptionCatalog.Default(), managed);
                    sb.Append(BuildInfoReport(result, legend.Settings, legend.Name));
                }
                sb.Append("\nGebruik NLCSLEGENDABEHEER om ze te bekijken en bij te werken.");
                ed.WriteMessage(sb.ToString());
                tr.Commit();
                return;
            }

            var settings = LoadGlobalDefaults();
            var excluded = LegendManagement.CollectManagedIds(db, tr, registry);
            var analysis = DrawingAnalyzer.Analyze(db, tr, settings, catalog: LoadGlobalCatalog(), excludedIds: excluded);
            ed.WriteMessage(BuildInfoReport(analysis, settings, "alle tekeningen (globaal)"));
            tr.Commit();
        }
        catch (Exception ex) when (!ExceptionSafety.IsFatal(ex))
        {
            ed.WriteMessage($"\nNLCSLEGENDAINFO fout: {ex.Message}");
        }
    }

    private static void ReportRenderIssues(Editor ed, IReadOnlyList<RenderIssue> issues)
    {
        if (issues.Count == 0)
            return;
        ed.WriteMessage($"\nLet op: {issues.Count} regel(s) konden niet volledig worden getekend:");
        foreach (var i in issues.Take(5))
            ed.WriteMessage($"\n  - {i.Entry} ({i.SourceLayer}): {i.Reason}");
        if (issues.Count > 5)
            ed.WriteMessage($"\n  ... en nog {issues.Count - 5}.");
    }

    private static void ReportAnalysis(Editor ed, AnalysisResult analysis)
    {
        ed.WriteMessage(
            $"\n{analysis.Entries.Count} legenda-regel(s) uit {analysis.UsedNlcsLayerCount} " +
            $"gebruikte NLCS-laag/-lagen ({analysis.DescribedLayerCount} met laagbeschrijving).");
        if (analysis.UsedCustomLayerCount > 0)
            ed.WriteMessage(
                $"\n{analysis.UsedCustomLayerCount} eigen bronlaag/-lagen meegeteld via koppelregels.");
        int blanks = analysis.Entries.Count(e => e.IsBlank);
        if (blanks > 0)
            ed.WriteMessage($"\n{blanks} blanco regel(s) (geen bron, geen hoeveelheid).");
        if (analysis.ExcludedNlcsLayerCount > 0)
            ed.WriteMessage(
                $"\n{analysis.ExcludedNlcsLayerCount} NLCS-laag/-lagen vielen buiten de legenda door de " +
                "filters (status, discipline, hoofdgroep, xref of uitgevinkt). Tekst- en overige lagen " +
                "krijgen geen eigen regel.");
    }

    private static string BuildInfoReport(AnalysisResult analysis, LegendSettings settings, string configSource)
    {
        var sb = new StringBuilder();
        sb.Append($"\nNLCS Legenda {PluginVersion} — instellingen uit: {configSource}.");
        sb.Append($"\nOverzicht: {analysis.Entries.Count} regel(s) uit " +
                  $"{analysis.UsedNlcsLayerCount} gebruikte NLCS-laag/-lagen" +
                  (analysis.UsedCustomLayerCount > 0
                      ? $" + {analysis.UsedCustomLayerCount} eigen bronlaag/-lagen."
                      : "."));
        int blancos = analysis.Entries.Count(e => e.IsBlank);
        if (blancos > 0)
            sb.Append($"\nWaarvan {blancos} blanco regel(s) (statisch, geen bron of hoeveelheid).");
        if (analysis.ExcludedNlcsLayerCount > 0)
            sb.Append($"\n({analysis.ExcludedNlcsLayerCount} NLCS-laag/-lagen buiten de legenda door filters; " +
                      "tekst-/overige lagen krijgen geen eigen regel.)");

        var disabledTypes = settings.DisabledDrawTypes();
        if (disabledTypes.Count > 0)
            sb.Append($"\nElementsoorten uitgeschakeld: {string.Join(", ", disabledTypes.Select(t => t.DisplayName()))}.");

        var disabledStatuses = new[]
        {
            NlcsStatus.Nieuw, NlcsStatus.Bestaand, NlcsStatus.Vervallen,
            NlcsStatus.Tijdelijk, NlcsStatus.Revisie
        }.Where(s => !settings.IncludedStatuses.Contains(s)).ToList();
        if (disabledStatuses.Count > 0)
            sb.Append($"\nStatussen uitgeschakeld: {string.Join(", ", disabledStatuses.Select(s => s.DisplayName()))}.");

        foreach (var statusGroup in analysis.Entries
                     .GroupBy(e => e.Status)
                     .OrderBy(g => g.Key.SortOrder()))
        {
            sb.Append($"\n  {statusGroup.Key.DisplayName()}: {statusGroup.Count()} regel(s)");
            foreach (var hg in statusGroup
                         .GroupBy(e => e.Hoofdgroep)
                         .OrderBy(g => g.Key))
            {
                sb.Append($"\n    - {StandardTexts.HoofdgroepName(hg.Key)} ({hg.Key}): {hg.Count()}");
            }
        }

        double totalLength = analysis.Entries.Sum(e => e.Metric.Length);
        double totalArea = analysis.Entries.Sum(e => e.Metric.Area);
        int totalCount = analysis.Entries.Sum(e => e.Metric.Count);
        sb.Append($"\n  Totalen: {totalCount} object(en), {totalLength:0} m lengte, {totalArea:0} m\u00B2 oppervlak.");

        sb.Append("\n  Hoeveelheden per hoofdgroep:");
        foreach (var g in LegendTotals.ByHoofdgroep(analysis.Entries))
        {
            var parts = new List<string>();
            if (g.Count > 0) parts.Add($"{g.Count} st");
            if (g.Length > 0) parts.Add($"{g.Length:0} m");
            if (g.HasUnknownArea) parts.Add("? m\u00B2");
            else if (g.Area > 0) parts.Add($"{g.Area:0} m\u00B2");
            var q = parts.Count > 0 ? " = " + string.Join(", ", parts) : string.Empty;
            sb.Append($"\n    - {StandardTexts.HoofdgroepName(g.Hoofdgroep)} ({g.Hoofdgroep}): {g.EntryCount} regel(s){q}");
        }

        var zonder = analysis.Entries
            .Where(e => e.DescriptionSource == DescriptionSource.Laagnaam)
            .Select(e => e.Element)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        if (zonder.Count > 0)
        {
            sb.Append($"\n  {zonder.Count} regel(s) zonder eigen omschrijving (laagnaam als tekst):");
            foreach (var el in zonder.Take(15))
                sb.Append($"\n    - {el}");
            if (zonder.Count > 15)
                sb.Append($"\n    - (+{zonder.Count - 15} meer)");
            sb.Append("\n  Vul deze aan via NLCSLEGENDAOMSCHRIJVINGEN of NLCSLEGENDATEKST.");
        }
        return sb.ToString();
    }
}
