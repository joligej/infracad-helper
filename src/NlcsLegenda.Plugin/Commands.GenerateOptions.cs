using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using NlcsLegenda.Core;
using AcWindows = Autodesk.AutoCAD.ApplicationServices.Application;
using Exception = System.Exception;
using WinForms = System.Windows.Forms;

namespace NlcsLegenda.Plugin;

public partial class Commands
{
    private static string OptionsSummary(LegendSettings s)
    {
        var parts = new List<string>
        {
            s.SourceFiles.Count switch { 0 => "tekening", 1 => "1 bronbestand", int n => $"{n} bronbestanden" },
            $"schaal 1:{s.Scale:0}",
            $"tekst {OnOff(s.IncludeText)}",
            $"koppen {OnOff(s.IncludeGroupHeaders)}",
            $"titel {OnOff(s.IncludeTitle)}",
            $"kader {OnOff(s.DrawBorder)}",
            $"hoeveelheden {OnOff(s.IncludeQuantities)}",
            s.Columns > 0 ? $"{s.Columns} kolommen" : "kolommen auto",
            $"sortering {s.SortMode.ToString().ToLowerInvariant()}"
        };
        return string.Join(" | ", parts);
    }

    private static bool PromptOptions(Editor ed, LegendSettings s, out ObjectId[]? selection, out bool blank)
    {
        selection = null;
        blank = false;
        while (true)
        {
            ed.WriteMessage($"\nHuidig: {OptionsSummary(s)}");
            var pko = new PromptKeywordOptions("\nOpties");
            pko.Keywords.Add("Schaal");
            pko.Keywords.Add("Tekst", "TEKSt", "TEKSt");
            if (s.SourceFiles.Count > 0 || selection != null) pko.Keywords.Add("Tekening", "TEKEning", "TEKEning");
            pko.Keywords.Add("Algemeen");
            pko.Keywords.Add("Groepskoppen");
            pko.Keywords.Add("Hoofdgroepen", "HOOfdgroepen", "HOOfdgroepen");
            pko.Keywords.Add("Titel", "TItel", "TItel");
            pko.Keywords.Add("Kader", "KAder", "KAder");
            pko.Keywords.Add("Datum");
            pko.Keywords.Add("Hoeveelheden", "HOEveelheden", "HOEveelheden");
            pko.Keywords.Add("Kolommen", "KOlommen", "KOlommen");
            pko.Keywords.Add("Volgorde");
            pko.Keywords.Add("Filteren");
            pko.Keywords.Add("Elementsoorten");
            pko.Keywords.Add("Uitkiezen");
            pko.Keywords.Add("Instellingen");
            pko.Keywords.Add("Beschrijvingen", "BESChrijvingen", "BESChrijvingen");
            pko.Keywords.Add("Bestanden", "BESTanden", "BESTanden");
            pko.Keywords.Add("Blanco", "BLanco", "BLanco");
            pko.Keywords.Add("Plaatsen");
            pko.Keywords.Default = "Plaatsen";
            pko.AllowNone = true;

            var res = ed.GetKeywords(pko);
            if (res.Status == PromptStatus.Cancel)
                return false;
            if (res.Status != PromptStatus.OK || string.IsNullOrWhiteSpace(res.StringResult))
                return true;

            switch (res.StringResult)
            {
                case "Schaal":
                    var pdo = new PromptDoubleOptions("\nSchaal 1:")
                    {
                        DefaultValue = s.Scale, UseDefaultValue = true,
                        AllowNegative = false, AllowZero = false
                    };
                    var pd = ed.GetDouble(pdo);
                    if (pd.Status == PromptStatus.OK) { s.Scale = pd.Value; Changed(ed, $"schaal 1:{s.Scale:0}"); }
                    break;
                case "Tekst": s.IncludeText = !s.IncludeText; Changed(ed, $"tekst {OnOff(s.IncludeText)}"); break;
                case "Algemeen": s.IncludeGeneralDescription = !s.IncludeGeneralDescription; Changed(ed, $"algemeen deel {OnOff(s.IncludeGeneralDescription)}"); break;
                case "Groepskoppen": s.IncludeGroupHeaders = !s.IncludeGroupHeaders; Changed(ed, $"groepskoppen {OnOff(s.IncludeGroupHeaders)}"); break;
                case "Hoofdgroepen": s.IncludeHoofdgroepHeaders = !s.IncludeHoofdgroepHeaders; Changed(ed, $"hoofdgroepkoppen {OnOff(s.IncludeHoofdgroepHeaders)}"); break;
                case "Titel": s.IncludeTitle = !s.IncludeTitle; Changed(ed, $"titel {OnOff(s.IncludeTitle)}"); break;
                case "Kader": s.DrawBorder = !s.DrawBorder; Changed(ed, $"kader {OnOff(s.DrawBorder)}"); break;
                case "Datum": s.IncludeDate = !s.IncludeDate; Changed(ed, $"datum {OnOff(s.IncludeDate)}"); break;
                case "Hoeveelheden": s.IncludeQuantities = !s.IncludeQuantities; Changed(ed, $"hoeveelheden {OnOff(s.IncludeQuantities)}"); break;
                case "Kolommen": PromptColumns(ed, s); break;
                case "Volgorde": PromptSortMode(ed, s); break;
                case "Filteren": PromptStatusFilter(ed, s); break;
                case "Elementsoorten": PromptDrawTypeFilter(ed, s); break;
                case "Uitkiezen":
                    if (PromptSelection(ed) is { } chosen) { selection = chosen; s.SourceFiles.Clear(); }
                    break;
                case "Tekening":
                    s.SourceFiles.Clear();
                    s.SourceViewportHandles.Clear();
                    selection = null;
                    break;
                case "Bestanden":
                    if (ChooseFiles() is { } paths)
                    {
                        selection = null;
                        s.SourceFiles = paths;
                        Changed(ed, paths.Count == 1 ? "1 bronbestand" : $"{paths.Count} bronbestanden");
                    }
                    break;
                case "Instellingen": EditSettingsDialog(ed, s); break;
                case "Beschrijvingen": EditDescriptionsDialog(ed, s); break;
                case "Blanco":
                    blank = true;
                    selection = null;
                    s.SourceFiles.Clear();
                    s.ManualEntries.Clear();
                    s.BlankEntries.Clear();
                    return true;
                case "Plaatsen": return true;
            }
        }
    }

    private static string OnOff(bool value) => value ? "aan" : "uit";

    private static void Changed(Editor ed, string what) => ed.WriteMessage($"\n  \u2192 {what} gewijzigd.");

    private static void PromptColumns(Editor ed, LegendSettings s)
    {
        var pio = new PromptIntegerOptions("\nAantal kolommen (0 = automatisch):")
        {
            DefaultValue = s.Columns, UseDefaultValue = true, LowerLimit = 0
        };
        var res = ed.GetInteger(pio);
        if (res.Status == PromptStatus.OK)
            s.Columns = res.Value;
    }

    private static void PromptStatusFilter(Editor ed, LegendSettings s)
    {
        var all = new[]
        {
            NlcsStatus.Nieuw, NlcsStatus.Bestaand, NlcsStatus.Vervallen,
            NlcsStatus.Tijdelijk, NlcsStatus.Revisie
        };

        while (true)
        {
            var state = string.Join(" ",
                all.Select(st => $"{st.DisplayName()}:{(s.IncludedStatuses.Contains(st) ? "aan" : "uit")}"));
            var pko = new PromptKeywordOptions($"\nStatussen [{state}] (kies om te wisselen)");
            pko.Keywords.Add("Nieuw");
            pko.Keywords.Add("Bestaand");
            pko.Keywords.Add("Vervallen");
            pko.Keywords.Add("Tijdelijk");
            pko.Keywords.Add("Revisie");
            pko.Keywords.Add("Klaar");
            pko.Keywords.Default = "Klaar";
            pko.AllowNone = true;

            var res = ed.GetKeywords(pko);
            if (res.Status != PromptStatus.OK || res.StringResult == "Klaar")
                return;

            var status = res.StringResult switch
            {
                "Nieuw" => NlcsStatus.Nieuw,
                "Bestaand" => NlcsStatus.Bestaand,
                "Vervallen" => NlcsStatus.Vervallen,
                "Tijdelijk" => NlcsStatus.Tijdelijk,
                _ => NlcsStatus.Revisie
            };
            if (!s.IncludedStatuses.Add(status))
                s.IncludedStatuses.Remove(status);
        }
    }

    private static void PromptDrawTypeFilter(Editor ed, LegendSettings s)
    {
        var all = new[]
        {
            NlcsDrawType.Geometrie, NlcsDrawType.Vlak, NlcsDrawType.Arcering,
            NlcsDrawType.Vlakvulling, NlcsDrawType.Symbool
        };

        while (true)
        {
            var state = string.Join(" ",
                all.Select(t => $"{t.DisplayName()}:{(s.IsDrawTypeIncluded(t) ? "aan" : "uit")}"));
            var pko = new PromptKeywordOptions($"\nElementsoorten [{state}] (kies om te wisselen)");
            pko.Keywords.Add("Geometrie");
            pko.Keywords.Add("Vlakken", "Vlakken", "Vlakken");
            pko.Keywords.Add("Arceringen");
            pko.Keywords.Add("Vlakvullingen", "Vullingen", "Vullingen");
            pko.Keywords.Add("Symbolen");
            pko.Keywords.Add("Klaar");
            pko.Keywords.Default = "Klaar";
            pko.AllowNone = true;

            var res = ed.GetKeywords(pko);
            if (res.Status != PromptStatus.OK || res.StringResult == "Klaar")
                return;

            var type = res.StringResult switch
            {
                "Geometrie" => NlcsDrawType.Geometrie,
                "Vlakken" => NlcsDrawType.Vlak,
                "Arceringen" => NlcsDrawType.Arcering,
                "Vlakvullingen" => NlcsDrawType.Vlakvulling,
                _ => NlcsDrawType.Symbool
            };
            if (!s.IncludedDrawTypes.Add(type))
                s.IncludedDrawTypes.Remove(type);
        }
    }

    private static void PromptSortMode(Editor ed, LegendSettings s)
    {
        var pko = new PromptKeywordOptions("\nSorteren op");
        pko.Keywords.Add("Status");
        pko.Keywords.Add("Naam");
        pko.Keywords.Add("Hoeveelheid");
        pko.Keywords.Add("Eigen", "Eigen", "Eigen (handmatig)");
        pko.Keywords.Default = s.SortMode == LegendSortMode.Handmatig ? "Eigen" : s.SortMode.ToString();
        pko.AllowNone = true;
        var res = ed.GetKeywords(pko);
        if (res.Status == PromptStatus.OK)
            s.SortMode = res.StringResult switch
            {
                "Naam" => LegendSortMode.Naam,
                "Hoeveelheid" => LegendSortMode.Hoeveelheid,
                "Eigen" => LegendSortMode.Handmatig,
                _ => LegendSortMode.Status
            };
    }

    private static ObjectId[]? PromptSelection(Editor ed)
    {
        var res = ed.GetSelection();
        return res.Status == PromptStatus.OK ? res.Value.GetObjectIds() : null;
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static void EditSettingsDialog(Editor ed, LegendSettings s)
    {
        try
        {
            var working = s.Clone();
            using var dialog = new SettingsDialog(working, "Nieuwe legenda", xrefNames: CollectXrefNames(ed.Document.Database), sourcePicker: PickSourceViews);
            dialog.ApplyRequested += (_, _) =>
            {
                s.CopyFrom(dialog.Settings);
                ed.WriteMessage("\n  \u2192 instellingen bijgewerkt.");
            };
            if (AcWindows.ShowModalDialog(dialog) == WinForms.DialogResult.OK)
            {
                s.CopyFrom(dialog.Settings);
                ed.WriteMessage("\n  \u2192 instellingen bijgewerkt.");
            }
        }
        catch (Exception ex) when (!ExceptionSafety.IsFatal(ex))
        {
            ed.WriteMessage($"\nInstellingen bewerken mislukt: {ex.Message}");
        }
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static void EditDescriptionsDialog(Editor ed, LegendSettings settings)
    {
        try
        {
            var catalog = DescriptionCatalog.Default();
            catalog.MergeFrom(settings.DescriptionOverrides);
            using var dialog = new DescriptionsDialog(catalog);
            void Apply()
            {
                settings.DescriptionOverrides = dialog.ToCatalog().Diff(DescriptionCatalog.Default());
                ed.WriteMessage("\nOmschrijvingen voor deze nieuwe legenda bijgewerkt.");
            }
            dialog.SaveChanges = () => { Apply(); return null; };
            AcWindows.ShowModalDialog(dialog);
        }
        catch (Exception ex) when (!ExceptionSafety.IsFatal(ex))
        {
            ed.WriteMessage($"\nOmschrijvingen bewerken mislukt: {ex.Message}");
        }
    }
}
