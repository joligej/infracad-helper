using System.IO;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using NlcsLegenda.Core;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;
using Exception = System.Exception;

namespace NlcsLegenda.Plugin;

public partial class Commands
{
    [CommandMethod("NLCS_LEGENDA", "NLCSLEGENDAPRESET", null, CommandFlags.Modal, null, "help-NLCSLEGENDAPRESET.html", "")]
    public void NlcsLegendaPreset()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null)
            return;
        var ed = doc.Editor;
        var db = doc.Database;
        if (!RequireInteractive(ed, "NLCSLEGENDAPRESET")) return;

        try
        {
            var pko = new PromptKeywordOptions("\nProfielen");
            pko.Keywords.Add("Laden");
            pko.Keywords.Add("Opslaan");
            pko.Keywords.Add("Tonen");
            pko.Keywords.Add("Verwijderen");
            pko.Keywords.Add("Importeren");
            pko.Keywords.Add("Exporteren");
            pko.Keywords.Default = "Laden";
            pko.AllowNone = true;

            var res = ed.GetKeywords(pko);
            if (res.Status != PromptStatus.OK)
            {
                ed.WriteMessage("\nGeannuleerd.");
                return;
            }

            switch (res.StringResult)
            {
                case "Opslaan": PresetSave(ed, db); break;
                case "Laden": PresetLoad(ed, db); break;
                case "Tonen": PresetList(ed); break;
                case "Verwijderen": PresetDelete(ed); break;
                case "Importeren": PresetImport(ed); break;
                case "Exporteren": PresetExport(ed); break;
            }
        }
        catch (Exception ex) when (!ExceptionSafety.IsFatal(ex))
        {
            ed.WriteMessage($"\nNLCSLEGENDAPRESET fout: {ex.Message}");
        }
    }

    private void PresetSave(Editor ed, Database db)
    {
        if (!ResolvePresetTarget(ed, db, out var target, "Profiel opslaan vanuit", "opslaan vanuit"))
        { ed.WriteMessage("\nGeannuleerd."); return; }
        var name = AskPresetName(ed);
        if (name is null)
            return;
        if (LegendPresets.Exists(PresetsDir, name)
            && !AskYesNo(ed, $"Profiel \"{name}\" bestaat al. Overschrijven?", true))
        {
            ed.WriteMessage("\nGeannuleerd.");
            return;
        }
        var settings = GetTargetSettings(db, target);
        LegendPresets.Save(PresetsDir, name, settings);
        ed.WriteMessage($"\nProfiel \"{name}\" opgeslagen vanuit {target.ContextLabel}.");
    }

    private void PresetLoad(Editor ed, Database db)
    {
        var names = LegendPresets.List(PresetsDir);
        if (names.Count == 0)
        {
            ed.WriteMessage("\nNog geen profielen opgeslagen. Gebruik eerst de optie Opslaan.");
            return;
        }
        int idx = AskPresetIndex(ed, names, "Welk profiel laden");
        if (idx < 0)
            return;
        var settings = LegendPresets.Load(PresetsDir, names[idx]);
        if (settings is null)
        {
            ed.WriteMessage("\nProfiel niet gevonden.");
            return;
        }
        if (!ResolvePresetTarget(ed, db, out var target, "Profiel laden naar", "laden naar"))
        { ed.WriteMessage("\nGeannuleerd."); return; }
        settings.SourceFiles = GetTargetSettings(db, target).SourceFiles.ToList();
        if (ApplyTargetSettings(ed, db, target, settings, "Profiel") is null)
            ed.WriteMessage($"\nProfiel \"{names[idx]}\" geladen naar {target.ContextLabel}.");
    }

    private static void PresetList(Editor ed)
    {
        var names = LegendPresets.List(PresetsDir);
        if (names.Count == 0)
        {
            ed.WriteMessage("\nNog geen profielen opgeslagen.");
            return;
        }
        ed.WriteMessage($"\n{names.Count} profiel(en):");
        foreach (var n in names)
            ed.WriteMessage($"\n  - {n}");
    }

    private static void PresetDelete(Editor ed)
    {
        var names = LegendPresets.List(PresetsDir);
        if (names.Count == 0)
        {
            ed.WriteMessage("\nNog geen profielen opgeslagen.");
            return;
        }
        int idx = AskPresetIndex(ed, names, "Welk profiel verwijderen");
        if (idx < 0)
            return;
        if (!AskYesNo(ed, $"Profiel \"{names[idx]}\" verwijderen?", false))
        {
            ed.WriteMessage("\nGeannuleerd.");
            return;
        }
        LegendPresets.Delete(PresetsDir, names[idx]);
        ed.WriteMessage($"\nProfiel \"{names[idx]}\" verwijderd.");
    }

    private void PresetImport(Editor ed)
    {
        var opts = new PromptOpenFileOptions("\nProfiel importeren")
        {
            Filter = "NLCS-profiel (*.json)|*.json|Alle bestanden (*.*)|*.*"
        };
        var fr = ed.GetFileNameForOpen(opts);
        if (fr.Status != PromptStatus.OK)
        {
            ed.WriteMessage("\nGeannuleerd.");
            return;
        }

        var suggested = Path.GetFileNameWithoutExtension(fr.StringResult);
        var name = AskPresetName(ed, suggested);
        if (name is null)
            return;
        if (LegendPresets.Exists(PresetsDir, name)
            && !AskYesNo(ed, $"Profiel \"{name}\" bestaat al. Overschrijven?", true))
        {
            ed.WriteMessage("\nGeannuleerd.");
            return;
        }

        if (LegendPresets.TryImport(PresetsDir, fr.StringResult, name, out var error))
            ed.WriteMessage($"\nProfiel \"{name}\" geïmporteerd.");
        else
            ed.WriteMessage($"\nImporteren mislukt: {error} De bestaande profielen zijn ongewijzigd.");
    }

    private void PresetExport(Editor ed)
    {
        var names = LegendPresets.List(PresetsDir);
        if (names.Count == 0)
        {
            ed.WriteMessage("\nNog geen profielen om te exporteren. Gebruik eerst de optie Opslaan.");
            return;
        }
        int idx = AskPresetIndex(ed, names, "Welk profiel exporteren");
        if (idx < 0)
            return;

        var opts = new PromptSaveFileOptions("\nProfiel opslaan als")
        {
            Filter = "NLCS-profiel (*.json)|*.json",
            InitialFileName = LegendPresets.SafeFileName(names[idx])
        };
        var fr = ed.GetFileNameForSave(opts);
        if (fr.Status != PromptStatus.OK)
        {
            ed.WriteMessage("\nGeannuleerd.");
            return;
        }

        var path = LegendPresets.Export(PresetsDir, names[idx], fr.StringResult);
        ed.WriteMessage($"\nProfiel \"{names[idx]}\" geëxporteerd naar:\n  {path}");
    }

    private static string? AskPresetName(Editor ed, string? initial = null)
    {
        var pso = new PromptStringOptions("\nNaam voor het profiel:") { AllowSpaces = true };
        if (!string.IsNullOrWhiteSpace(initial))
        {
            pso.DefaultValue = initial;
            pso.UseDefaultValue = true;
        }
        var sr = ed.GetString(pso);
        if (sr.Status != PromptStatus.OK || string.IsNullOrWhiteSpace(sr.StringResult))
        {
            ed.WriteMessage("\nGeannuleerd.");
            return null;
        }
        return sr.StringResult.Trim();
    }

    private static int AskPresetIndex(Editor ed, IReadOnlyList<string> names, string prompt)
    {
        ed.WriteMessage($"\n{prompt}:");
        for (int i = 0; i < names.Count; i++)
            ed.WriteMessage($"\n  {i + 1}. {names[i]}");

        var pio = new PromptIntegerOptions($"\n{prompt} (1-{names.Count}, 0 = annuleren)")
        {
            LowerLimit = 0,
            UpperLimit = names.Count,
            DefaultValue = 0,
            AllowNone = true
        };
        var r = ed.GetInteger(pio);
        if (r.Status != PromptStatus.OK || r.Value < 1)
        {
            ed.WriteMessage("\nGeannuleerd.");
            return -1;
        }
        return r.Value - 1;
    }
}
