using System.IO;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using NlcsLegenda.Core;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;
using AcWindows = Autodesk.AutoCAD.ApplicationServices.Application;
using Exception = System.Exception;

namespace NlcsLegenda.Plugin;

public partial class Commands
{
    [CommandMethod("NLCS_LEGENDA", "NLCSLEGENDACONFIG", null, CommandFlags.Modal, null, "help-NLCSLEGENDACONFIG.html", "")]
    public void NlcsLegendaConfig()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        var ed = doc?.Editor;
        if (ed is null)
            return;

        try
        {
            var settings = LoadGlobalDefaults();
            var created = new List<string>();
            if (!File.Exists(ConfigPath)) created.Add("instellingen");
            if (!File.Exists(DescriptionsPath)) created.Add("omschrijvingen");
            if (created.Count > 0) GlobalLegendSettings.Save(ConfigDir, settings);

            var maakStatus = created.Count > 0 ? $" ({string.Join(" + ", created)} aangemaakt)" : "";

            ed.WriteMessage(
                $"\nGlobale bestanden{maakStatus} (voor nieuwe legenda's):" +
                $"\n  {ConfigPath}" +
                $"\n  {DescriptionsPath}");
        }
        catch (Exception ex) when (!ExceptionSafety.IsFatal(ex))
        {
            ed.WriteMessage($"\nNLCSLEGENDACONFIG fout: {ex.Message}");
        }
    }

    [CommandMethod("NLCS_LEGENDA", "NLCSLEGENDAOPTIES", null, CommandFlags.Modal, null, "help-NLCSLEGENDAOPTIES.html", "")]
    public void NlcsLegendaOpties()
    {
        var ed = AcApp.DocumentManager.MdiActiveDocument?.Editor;
        if (ed is null || !RequireInteractive(ed, "NLCSLEGENDAOPTIES")) return;
        NlcsLegendaOptiesInteractive();
    }

    [CommandMethod("NLCS_LEGENDA", "NLCSLEGENDASTANDAARD", null, CommandFlags.Modal, null, "help-NLCSLEGENDASTANDAARD.html", "")]
    public void NlcsLegendaStandaard()
    {
        var ed = AcApp.DocumentManager.MdiActiveDocument?.Editor;
        if (ed is null || !RequireInteractive(ed, "NLCSLEGENDASTANDAARD")) return;
        NlcsLegendaOptiesInteractive(globalDefaults: true);
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private void NlcsLegendaOptiesInteractive(bool globalDefaults = false)
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null)
            return;
        var ed = doc.Editor;
        var db = doc.Database;

        try
        {
            var target = MutationTarget.Global;
            if (!globalDefaults && !ResolveMutationTarget(ed, db, out target)) { ed.WriteMessage("\nGeannuleerd."); return; }
            EditTargetSettings(ed, db, target, GetTargetSettings(db, target));
        }
        catch (Exception ex) when (!ExceptionSafety.IsFatal(ex))
        {
            ed.WriteMessage($"\nNLCSLEGENDAOPTIES fout: {ex.Message}");
        }
    }

    private void EditTargetSettings(Editor ed, Database db, MutationTarget target, LegendSettings settings)
    {
        using var dialog = new SettingsDialog(settings, target.ContextLabel,
            sourcePicker: target.IsGlobal ? null : PickSourceViews,
            xrefNames: CollectXrefNames(db),
            compositionSource: current => BuildCompositionItems(db, current, target.IsGlobal ? null : target.LegendId),
            layerChoices: BuildLayerChoices(db, settings));
        dialog.SaveChanges = () => ApplyTargetSettings(ed, db, target, dialog.Settings, "Instellingen");
        AcWindows.ShowModalDialog(dialog);
    }
}
