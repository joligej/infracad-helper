using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using NlcsLegenda.Core;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;
using Exception = System.Exception;

namespace NlcsLegenda.Plugin;

public partial class Commands
{
    private static void BuildManagedLegend(
        Database db, Transaction tr, LegendRegistry registry, LegendDefinition def,
        out int rows, out string note, bool preserveRows = true, bool refresh = false, bool batch = false)
    {
        rows = 0;
        note = string.Empty;

        var timer = System.Diagnostics.Stopwatch.StartNew();
        if (!batch) LegendManagement.PruneEmpty(db, tr, registry, def.Id);
        var excluded = def.Settings.SourceFiles.Count == 0
            ? LegendManagement.CollectManagedIds(db, tr, registry) : new HashSet<ObjectId>();
        var originalSettings = refresh && def.CompositionLocked ? def.Settings.Clone() : null;
        LinkedLegendExamples.Refresh(db, tr, def);
        var analysis = DrawingAnalyzer.AnalyzeLegend(db, tr, def, def.Settings, excluded,
            trackSuppressedContents: def.Settings.RetainMissingRows && (def.Rows.Count > 0 || def.ApprovedRows.Count > 0),
            originalSettings: originalSettings);
        note = string.Join(" ", analysis.SelectionNotes.Select(n => $"{n.Description}: {n.Details}")).TrimEnd('.');
        if (def.Settings.SourceFiles.Count > 0 && analysis.SourceStamp.Length == 0)
        {
            if (def.Rows.Count > 0 && (def.SourceStamp.Length > 0 || def.CompositionLocked))
                throw new InvalidOperationException("KLIC-gegevens zijn niet volledig leesbaar. De bestaande legenda is behouden. Controleer de bron in Overzicht.");
            note = AppendNote(note, "KLIC-gegevens zijn onvolledig. De bronnen worden bij de volgende controle opnieuw gelezen");
        }
        if (preserveRows) LegendRowSamples.Seed(db, tr, def, analysis);
        else { def.Rows.Clear(); def.ApprovedRows.Clear(); def.CompositionLocked = false; }
        analysis = ManagedLegendExamples.Prepare(db, tr, def, analysis);
        analysis = LegendRowSamples.Retain(analysis, def, refresh);
        var composition = LegendComposition.Apply(def, analysis.Entries, refresh);
        analysis = analysis.WithEntries(composition.Entries);
        int proposals = composition.Proposals.Count;
        if (proposals > 0)
        {
            string pending = proposals == 1 ? "Eén voorstel staat nog open" : $"{proposals} voorstellen staan nog open";
            note = AppendNote(note, $"{pending}. Kijk bij Samenstelling vastzetten");
        }
        int kept = analysis.Entries.Count(e => e.Retained && e.MissingSource);
        if (kept > 0)
            note = AppendNote(note, $"Vorig voorbeeld behouden voor {RowCount(kept)} zonder actuele bron. Zie Overzicht");
        if (analysis.Entries.Count == 0)
            note = AppendNote(note, "De legenda is leeg. De samenstelling is bewaard");
        if (AreaWarning(analysis) is { } warning)
            note = AppendNote(note, warning);

        if (refresh && LegendRowSamples.MissingApprovedRows(def, analysis))
            throw new InvalidOperationException("Er ontbreken vastgezette regels. Controleer de bronkeuze in Overzicht. De legenda is behouden.");
        // handmatige opmaak ongemoeid laten bij gelijkblijvende voorbeelden
        if (refresh && LegendComposition.CanKeepDrawing(def, analysis.Entries)
            && LegendManagement.TryGetGroupExtents(db, tr, def.GroupName, out _))
        {
            if (originalSettings is not null) LegendComposition.RefreshSources(def, analysis.Entries, originalSettings);
            rows = def.Rows.Count;
            def.SourceStamp = analysis.SourceStamp;
            LegendTimings.Record(db, def.Id, timer.ElapsedMilliseconds, "opmaak behouden, gecontroleerd");
            return;
        }
        long analysisMs = timer.ElapsedMilliseconds;
        bool hadGeometry = LegendManagement.TryEraseGroup(db, tr, def.GroupName, out var topLeft, keepGroup: true);

        var savedRows = new List<SavedLegendRow>();
        var drawingSettings = LegendViewport.FitSettings(db, tr, def, out var maximumWidth);
        var btrId = LegendBuilder.BuildBlock(db, tr, analysis, drawingSettings, out rows, out var issues,
            (entry, sample) =>
            {
                var previous = refresh && def.CompositionLocked ? def.Rows.FirstOrDefault(r => r.Id == entry.ApprovedRowId) : null;
                if (entry.Retained) savedRows.Add(LegendRowSamples.SaveRetained(def, entry));
                else if (previous is not null && LegendComposition.KeepSavedRow(previous, entry))
                    savedRows.Add(previous.Clone());
                else savedRows.Add(LegendRowSamples.Save(db, tr, entry, sample, drawingSettings.RenderScale));
            }, maximumWidth);
        if (def.CompositionLocked && savedRows.DistinctBy(r => r.Id).Count() != savedRows.Count)
            throw new InvalidOperationException("Twee regels verwijzen naar hetzelfde voorbeeld. Controleer de bronkeuze in Overzicht.");
        def.Rows = savedRows;
        def.SourceStamp = analysis.SourceStamp;
        LegendComposition.Remember(def, savedRows, refresh);
        if (issues.Count > 0)
            throw new InvalidOperationException($"Legenda niet gewijzigd: {issues[0].Reason}");
        var ownerId = SymbolUtilityServices.GetBlockModelSpaceId(db);
        if (def.SpaceHandle.Length > 0)
        {
            var owners = LegendManagement.ResolveHandles(db, new[] { def.SpaceHandle }, out _);
            if (owners.Length != 1 || tr.GetObject(owners[0], OpenMode.ForRead) is not BlockTableRecord { IsLayout: true })
                throw new InvalidOperationException("De oorspronkelijke ruimte ontbreekt. Kies opnieuw waar de legenda hoort.");
            ownerId = owners[0];
        }
        var ms = (BlockTableRecord)tr.GetObject(ownerId, OpenMode.ForWrite);
        bool paper = ownerId != SymbolUtilityServices.GetBlockModelSpaceId(db);
        if (!hadGeometry)
            topLeft = paper ? PaperInsertPoint(db, tr, registry, def, ms) : ComputeInsertPoint(db, def.Settings);
        using var br = new BlockReference(topLeft, btrId);
        LegendBuilder.SetLegendDefaults(br, db);
        LegendBuilder.AppendEntity(ms, br);
        tr.AddNewlyCreatedDBObject(br, true);

        if (LegendManagement.TryGetEntityExtents(tr, br, out var bounds))
        {
            var width = bounds.MaxPoint.X - bounds.MinPoint.X;
            if (width > maximumWidth + 2 * drawingSettings.ToModel(def.Settings.ViewportMarginMm) + 1e-8)
            {
                var units = drawingSettings.ModelUnitsPerPaperMm;
                throw new InvalidOperationException(
                    $"De legenda is {width / units:0.###} mm breed. Er is {maximumWidth / units:0.###} mm beschikbaar. " +
                    "Vergroot het venster of pas de indeling aan. De vorige legenda is behouden.");
            }

            if (hadGeometry || paper)
            {
                var shift = new Vector3d(topLeft.X - bounds.MinPoint.X, topLeft.Y - bounds.MaxPoint.Y, 0);
                if (!shift.IsZeroLength())
                    br.Position += shift;
            }
        }

        FinalizePlacement(tr, db, br, def.Settings, def.GroupName);
        if (!LegendViewport.Sync(db, tr, def))
        {
            if (def.Settings.FitExistingWindow)
                throw new InvalidOperationException("De legenda past niet in het venster. Vergroot het venster of pas de indeling aan. De vorige legenda is behouden.");
            note = AppendNote(note, "Een gekoppeld legendavenster is te klein. Vergroot het kader of maak een automatisch venster");
        }
        LegendTimings.Record(db, def.Id, timer.ElapsedMilliseconds - analysisMs, $"analyse {analysisMs} ms, getekend");
    }

    private static Point3d PaperInsertPoint(Database db, Transaction tr, LegendRegistry registry,
        LegendDefinition def, BlockTableRecord space)
    {
        var rightmost = registry.Legends
            .Where(l => l.Id != def.Id && l.SpaceHandle == def.SpaceHandle)
            .Select(l => LegendManagement.TryGetGroupExtents(db, tr, l.GroupName, out var bounds)
                ? (Point3d?)bounds.MaxPoint : null)
            .MaxBy(point => point?.X);
        return rightmost is { } corner
            ? new Point3d(corner.X + 20, corner.Y, 0)
            : new Point3d(20, ((Layout)tr.GetObject(space.LayoutId, OpenMode.ForRead)).PlotPaperSize.Y - 20, 0);
    }

    [CommandMethod("NLCS_LEGENDA", "NLCSLEGENDARESET", null, CommandFlags.Modal, null, "help-NLCSLEGENDARESET.html", "")]
    public void NlcsLegendaReset()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null || !RequireInteractive(doc.Editor, "NLCSLEGENDARESET")) return;
        try
        {
            if (!ResolveMutationTarget(doc.Editor, doc.Database, out var target, pickVerb: "resetten")) return;
            ConfirmReset(doc.Editor, doc.Database, target);
        }
        catch (Exception ex) when (!ExceptionSafety.IsFatal(ex))
        {
            doc.Editor.WriteMessage($"\nResetten mislukt: {ex.Message}");
        }
    }

    private void ConfirmReset(Editor ed, Database db, MutationTarget target)
    {
        var choice = new PromptKeywordOptions("\nEigen instellingen en samenstelling vervangen door de globale standaard? [Resetten/Annuleren]", "Resetten Annuleren") { AllowNone = true };
        choice.Keywords.Default = "Annuleren";
        var answer = ed.GetKeywords(choice);
        if (answer.Status == PromptStatus.OK && answer.StringResult == "Resetten")
            ResetLegend(ed, db, target);
    }

    private static void KeepSourceSelection(LegendSettings settings, LegendSettings current)
    {
        settings.SourceFiles = new(current.SourceFiles);
        settings.SourceViewportHandles = new(current.SourceViewportHandles);
    }

    private string? ResetLegend(Editor editor, Database database, MutationTarget target)
    {
        var settings = LoadGlobalDefaults();
        KeepSourceSelection(settings, GetTargetSettings(database, target));
        settings.KnownEntryKeys.Clear();
        return ApplySettingsAndRebuild(editor, database, target.LegendId, settings, resetRows: true);
    }

    private static string RowCount(int count) => count == 1 ? "1 regel" : $"{count} regels";

    private static string? AreaWarning(AnalysisResult analysis)
    {
        int count = analysis.Entries.Count(e => e.Metric.HasUnknownArea);
        return count == 0 ? null : $"Oppervlakte onbekend voor {RowCount(count)} (? m²). Zie de bronmeldingen in Overzicht";
    }

    private static string AppendNote(string note, string extra) =>
        string.IsNullOrEmpty(note) ? extra : $"{note}. {extra}";

    private static void PurgePending(Database db)
    {
        try { LegendRowSamples.Prune(db); }
        catch (Autodesk.AutoCAD.Runtime.Exception ex)
        {
            AcApp.DocumentManager.MdiActiveDocument?.Editor
                .WriteMessage($"\nOngebruikte legendablokken konden niet worden verwijderd. {ex.Message}");
        }
    }

    [CommandMethod("NLCS_LEGENDA", "NLCSLEGENDABEHEER", null, CommandFlags.Modal, null, "help-NLCSLEGENDABEHEER.html", "")]
    public void NlcsLegendaBeheer()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null)
            return;
        var ed = doc.Editor;
        var db = doc.Database;
        if (!RequireInteractive(ed, "NLCSLEGENDABEHEER")) return;

        try
        {
            while (true)
            {
                LegendRegistry registry;
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var stored = LegendStore.Load(db, tr);
                    var removed = LegendManagement.PruneEmpty(db, tr, stored);
                    if (removed.Count > 0)
                    {
                        LegendStore.Save(db, tr, stored);
                        ed.WriteMessage("\nLege registraties verwijderd: " + string.Join(", ", removed));
                    }
                    registry = LegendManagement.ActiveRegistry(db, tr, stored);
                    tr.Commit();
                }

                if (registry.Legends.Count == 0)
                {
                    ed.WriteMessage("\nGeen beheerde legenda's in deze tekening. Plaats er een met NLCSLEGENDA.");
                    return;
                }

                bool script = ScriptActive();
                string? command;
                LegendDefinition? selected = null;
                if (script)
                {
                    command = ManagerCommand(ed, registry);
                    if (command is null) return;
                    if (command is not ("Opschonen" or "Alles" or "Bijwerken" or "Resetten"))
                    {
                        selected = PickFromList(ed, registry.Legends, command);
                        if (selected is null) continue;
                    }
                }
                else
                {
                    using var dialog = new LegendListDialog(registry.Legends, SourceLabel);
                    if (Autodesk.AutoCAD.ApplicationServices.Application.ShowModalDialog(dialog) != System.Windows.Forms.DialogResult.OK) return;
                    command = dialog.Command;
                    selected = dialog.Selected;
                }

                switch (command)
                {
                    case "Opschonen":
                        using (var tr = db.TransactionManager.StartTransaction())
                        {
                            var stored = LegendStore.Load(db, tr);
                            var removed = LegendManagement.PruneEmpty(db, tr, stored);
                            LegendStore.Save(db, tr, stored); tr.Commit();
                            ed.WriteMessage("\nLege registraties verwijderd: " + (removed.Count > 0 ? string.Join(", ", removed) : "geen"));
                        }
                        break;
                    case "Bijwerken" when script: NlcsLegendaUpdate(); break;
                    case "Resetten" when script: NlcsLegendaReset(); break;
                    case "Alles": UpdateAllLegends(ed, db); break;
                    case "Bijwerken" when selected is not null: UpdateLegend(ed, db, selected); break;
                    case "Resetten" when selected is not null: ConfirmReset(ed, db, MutationTarget.ForLegend(selected)); break;
                    case "Instellingen" when selected is not null: ManagerEditSettings(ed, db, selected); break;
                    case "Overnemen" when selected is not null: ManagerCopySettings(ed, db, registry, selected); break;
                    case "Standaardmaken" when selected is not null: ManagerMakeGlobalDefault(ed, db, selected); break;
                    case "Dupliceren" when selected is not null: ManagerDuplicate(ed, db, selected); break;
                    case "Herkomst" when selected is not null: ManagerEditSource(ed, db, selected); break;
                    case "Zoom" when selected is not null: ManagerZoom(ed, db, selected); break;
                    case "Naam" when selected is not null: ManagerRename(ed, db, selected); break;
                    case "Verwijderen" when selected is not null: ManagerDelete(ed, db, selected); break;
                }
                if (!script) return;
            }
        }
        catch (Exception ex) when (!ExceptionSafety.IsFatal(ex))
        {
            ed.WriteMessage($"\nNLCSLEGENDABEHEER fout: {ex.Message}");
        }
    }

    private static bool ScriptActive() => (Convert.ToInt32(AcApp.GetSystemVariable("CMDACTIVE")) & 4) != 0;

    private static string? ManagerCommand(Editor ed, LegendRegistry registry)
    {
        ed.WriteMessage($"\n{registry.Legends.Count} legenda('s):");
        for (int i = 0; i < registry.Legends.Count; i++)
        {
            var l = registry.Legends[i];
            var src = SourceLabel(l);
            ed.WriteMessage($"\n  {i + 1}. {l.Name} — {src}");
        }

        var pko = new PromptKeywordOptions("\nActie");
        pko.Keywords.Add("Opschonen");
        pko.Keywords.Add("Bijwerken");
        pko.Keywords.Add("Alles");
        pko.Keywords.Add("Resetten");
        pko.Keywords.Add("Instellingen");
        pko.Keywords.Add("Overnemen");
        pko.Keywords.Add("Standaardmaken");
        pko.Keywords.Add("Dupliceren");
        pko.Keywords.Add("Herkomst");
        pko.Keywords.Add("Zoom");
        pko.Keywords.Add("Naam");
        pko.Keywords.Add("Verwijderen");
        pko.Keywords.Add("Klaar");
        pko.Keywords.Default = "Klaar";
        pko.AllowNone = true;
        var res = ed.GetKeywords(pko);
        if (res.Status != PromptStatus.OK || res.StringResult == "Klaar")
            return null;
        return res.StringResult;
    }

    private void UpdateAllLegends(Editor ed, Database db, bool changedOnly = false)
    {
        int ok = 0, skipped = 0, failed = 0;
        var hashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var changes = new List<LegendChange>();
        var pending = new List<LegendDefinition>();
        using (var batch = db.TransactionManager.StartTransaction())
        {
            var registry = LegendStore.Load(db, batch);
            var active = LegendManagement.ActiveRegistry(db, batch, registry);
            foreach (var def in active.Legends.Where(d => !changedOnly || d.Settings.SourceFiles.Count > 0))
            {
                try
                {
                    if (changedOnly && def.SourceStamp == SourceFile.Stamp(def.Settings, hashes))
                    {
                        skipped++;
                        continue;
                    }
                    if (!HostEnvironment.IsCoreConsole)
                        changes.AddRange(PreviewChanges(db, def, registry).Select(c => c with { Description = def.Name + " · " + c.Description }));
                    pending.Add(def);
                }
                catch (Exception ex) when (!ExceptionSafety.IsFatal(ex))
                {
                    failed++;
                    ed.WriteMessage($"\n{def.Name} behouden. {ex.Message}");
                    changes.Add(new("Overgeslagen", def.Name, ex.Message));
                }
            }
            if (!HostEnvironment.IsCoreConsole && pending.Count > 0
                && !ShowFileReport(pending.Count == 1 ? pending[0].Name : $"{pending.Count} legenda’s",
                    changes, changedOnly: changedOnly)) return;

            // één schrijfactie, per legenda terug te draaien
            foreach (var current in pending)
            {
                try
                {
                    var def = current.Clone();
                    using var tr = db.TransactionManager.StartTransaction();
                    BuildManagedLegend(db, tr, registry, def, out _, out var note, refresh: true, batch: true);
                    if (changedOnly && def.SourceStamp != SourceFile.Stamp(def.Settings, hashes))
                        throw new InvalidOperationException("Bron gewijzigd tijdens het bijwerken. Probeer opnieuw.");
                    int index = registry.Legends.FindIndex(l => l.Id == def.Id);
                    tr.Commit();
                    registry.Legends[index] = def;
                    ok++;
                    if (note.Length > 0) ed.WriteMessage($"\n{def.Name}: {note}");
                }
                catch (Exception ex) when (!ExceptionSafety.IsFatal(ex))
                {
                    failed++;
                    ed.WriteMessage($"\n{current.Name} behouden. {ex.Message}");
                }
            }
            if (ok > 0) LegendStore.Save(db, batch, registry);
            batch.Commit();
        }
        if (ok > 0) PurgePending(db);
        ed.WriteMessage($"\n{ok} bijgewerkt, {skipped} overgeslagen, {failed} mislukt.");
        if (changedOnly && ok + skipped + failed == 0)
            ed.WriteMessage("\nGeen legenda met losse bronbestanden. Kies Bronbestanden of ga naar Legenda’s > Meer > Alle legenda’s bijwerken.");
    }

    private static void ManagerZoom(Editor ed, Database db, LegendDefinition def)
    {
        string layout;
        Extents3d bounds;
        using (var tr = db.TransactionManager.StartTransaction())
        {
            if (!LegendManagement.TryGetGroupExtents(db, tr, def.GroupName, out bounds))
            {
                ed.WriteMessage($"\n\"{def.Name}\" heeft geen zichtbare geometrie.");
                return;
            }
            var groups = (DBDictionary)tr.GetObject(db.GroupDictionaryId, OpenMode.ForRead);
            var group = (Group)tr.GetObject(groups.GetAt(def.GroupName), OpenMode.ForRead);
            var id = group.GetAllEntityIds().First(i => !i.IsNull && i.IsValid && !i.IsErased);
            var entity = (Entity)tr.GetObject(id, OpenMode.ForRead);
            var space = (BlockTableRecord)tr.GetObject(entity.OwnerId, OpenMode.ForRead);
            layout = ((Layout)tr.GetObject(space.LayoutId, OpenMode.ForRead)).LayoutName;
            tr.Commit();
        }
        // nooit de schaal van het actieve kaartvenster wijzigen
        if (LayoutManager.Current.CurrentLayout != layout) LayoutManager.Current.CurrentLayout = layout;
        if (!db.TileMode && Convert.ToInt32(AcApp.GetSystemVariable("CVPORT")) != 1) ed.SwitchToPaperSpace();
        using var view = ed.GetCurrentView();
        var transform = Matrix3d.Rotation(view.ViewTwist, Vector3d.ZAxis, Point3d.Origin)
            * Matrix3d.WorldToPlane(view.ViewDirection) * Matrix3d.Displacement(view.Target.GetAsVector().Negate());
        bounds.TransformBy(transform);
        view.CenterPoint = new Point2d((bounds.MinPoint.X + bounds.MaxPoint.X) / 2, (bounds.MinPoint.Y + bounds.MaxPoint.Y) / 2);
        double ratio = view.Width / view.Height;
        view.Height = 1.2 * Math.Max(.1, Math.Max(bounds.MaxPoint.Y - bounds.MinPoint.Y, (bounds.MaxPoint.X - bounds.MinPoint.X) / ratio));
        view.Width = view.Height * ratio;
        ed.SetCurrentView(view);
    }

    private void ManagerRename(Editor ed, Database db, LegendDefinition def)
    {
        var pso = new PromptStringOptions($"\nNieuwe naam voor \"{def.Name}\":") { AllowSpaces = true };
        var sr = ed.GetString(pso);
        if (sr.Status != PromptStatus.OK || string.IsNullOrWhiteSpace(sr.StringResult))
            return;
        var name = sr.StringResult.Trim();
        using var tr = db.TransactionManager.StartTransaction();
        var reg = LegendStore.Load(db, tr);
        var target = reg.FindById(def.Id);
        if (target is not null)
        {
            target.Name = name;
            LegendStore.Save(db, tr, reg);
            ed.WriteMessage($"\nHernoemd naar \"{name}\".");
        }
        tr.Commit();
    }

    private void ManagerDelete(Editor ed, Database db, LegendDefinition def)
    {
        if (!AskYesNo(ed, $"\"{def.Name}\" verwijderen?", false))
            return;
        using var tr = db.TransactionManager.StartTransaction();
        var reg = LegendStore.Load(db, tr);
        var target = reg.FindById(def.Id);
        if (target is not null)
        {
            LegendManagement.TryEraseGroup(db, tr, target.GroupName, out _);
            reg.Remove(target.Id);
            LegendStore.Save(db, tr, reg);
            ed.WriteMessage($"\n\"{target.Name}\" verwijderd.");
        }
        tr.Commit();
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private void ManagerEditSettings(Editor ed, Database db, LegendDefinition def)
    {
        EditTargetSettings(ed, db, MutationTarget.ForLegend(def), def.Settings.Clone());
    }

    private void ManagerCopySettings(Editor ed, Database db, LegendRegistry registry, LegendDefinition target)
    {
        if (registry.Legends.Count < 2)
        {
            ed.WriteMessage("\nJe hebt een tweede legenda nodig om instellingen over te nemen.");
            return;
        }
        var sources = registry.Legends.Where(l => l.Id != target.Id).ToList();
        var source = PickFromList(ed, sources, "instellingen overnemen van");
        if (source is null) return;
        if (!AskYesNo(ed, $"Instellingen van \"{source.Name}\" overnemen in \"{target.Name}\"?", true))
            return;
        var settings = source.Settings.Clone();
        KeepSourceSelection(settings, target.Settings);
        ApplySettingsAndRebuild(ed, db, target.Id, settings);
    }

    private void ManagerMakeGlobalDefault(Editor ed, Database db, LegendDefinition def)
    {
        if (!AskYesNo(ed, $"Instellingen van \"{def.Name}\" als globale standaard voor nieuwe legenda's gebruiken?", true))
            return;
        SaveGlobalDefaults(def.Settings);
        ed.WriteMessage($"\nGlobale standaard bijgewerkt op basis van \"{def.Name}\". Bestaande legenda's blijven ongewijzigd.");
    }

    private void ManagerDuplicate(Editor ed, Database db, LegendDefinition def)
    {

        string note;
        string newName;
        using (var tr = db.TransactionManager.StartTransaction())
        {
            var reg = LegendStore.Load(db, tr);
            var src = reg.FindById(def.Id);
            if (src is null) { tr.Commit(); ed.WriteMessage("\nLegenda niet meer gevonden."); return; }

            var copy = src.Clone();
            copy.Id = Guid.NewGuid().ToString("N");
            copy.Name = reg.NextDefaultName();
            copy.GroupName = LegendRegistry.NewGroupName();
            copy.CreatedWithVersion = PluginVersion;
            reg.Add(copy);
            newName = copy.Name;
            BuildManagedLegend(db, tr, reg, copy, out _, out note, refresh: true);
            LegendStore.Save(db, tr, reg);
            tr.Commit();
        }
        PurgePending(db);
        ed.WriteMessage($"\nKopie gemaakt als {newName}.");
        if (note.Length > 0) ed.WriteMessage("\n" + note);
    }

    private void ManagerEditSource(Editor ed, Database db, LegendDefinition def)
    {
        if (def.Settings.SourceFiles.Count > 0)
        {
            ed.WriteMessage("\nDeze legenda gebruikt losse DWG’s. Kies eerst Bronbestanden > Tekening om een selectie uit deze tekening te gebruiken.");
            return;
        }
        bool hasSelection = def.Scope == LegendScope.Selection && def.SourceHandles.Count > 0
            && def.Settings.SourceViewportHandles.Count == 0;
        var pko = new PromptKeywordOptions($"\nBron ({SourceLabel(def)})")
        {
            AllowNone = true
        };
        pko.Keywords.Add("Vervangen");
        if (hasSelection)
        {
            pko.Keywords.Add("Toevoegen");
            pko.Keywords.Add("Weghalen");
        }
        pko.Keywords.Add("Annuleren");
        pko.Keywords.Default = "Vervangen";
        var mode = ed.GetKeywords(pko);
        if (mode.Status != PromptStatus.OK || mode.StringResult == "Annuleren")
            return;

        var sel = ed.GetSelection();
        if (sel.Status != PromptStatus.OK)
        {
            ed.WriteMessage("\nGeen objecten geselecteerd. De bron blijft hetzelfde.");
            return;
        }

        try
        {
            string note;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var reg = LegendStore.Load(db, tr);
                var target = reg.FindById(def.Id);
                if (target is null) { tr.Commit(); ed.WriteMessage("\nLegenda niet meer gevonden."); return; }

                var excluded = LegendManagement.CollectManagedIds(db, tr, reg);
                var picked = sel.Value.GetObjectIds().Where(id => !excluded.Contains(id)).ToArray();
                var pickedHandles = LegendManagement.ToHandles(picked);

                var newHandles = mode.StringResult switch
                {
                    "Toevoegen" => target.SourceHandles.Concat(pickedHandles),
                    "Weghalen" => target.SourceHandles.Except(pickedHandles, StringComparer.OrdinalIgnoreCase),
                    _ => pickedHandles
                };
                var deduped = newHandles.Distinct(StringComparer.OrdinalIgnoreCase).ToList();

                if (deduped.Count == 0)
                {
                    tr.Commit();
                    ed.WriteMessage("\nDe selectie zou leeg zijn. De bestaande bron blijft in gebruik.");
                    return;
                }

                target.Scope = LegendScope.Selection;
                target.Settings.SourceViewportHandles.Clear();
                target.SourceHandles = deduped;
                BuildManagedLegend(db, tr, reg, target, out _, out note, refresh: true);
                LegendStore.Save(db, tr, reg);
                tr.Commit();
            }
            PurgePending(db);
            ed.WriteMessage("\nBron aangepast en legenda bijgewerkt.");
            if (note.Length > 0) ed.WriteMessage("\n" + note);
        }
        catch (Exception ex) when (!ExceptionSafety.IsFatal(ex))
        {
            ed.WriteMessage($"\nBron aanpassen mislukt: {ex.Message}");
        }
    }

    private string? ApplySettingsAndRebuild(Editor ed, Database db, string id, LegendSettings newSettings, bool resetRows = false)
    {
        try
        {
            string note;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var reg = LegendStore.Load(db, tr);
                var def = reg.FindById(id);
                if (def is null) { ed.WriteMessage("\nLegenda niet meer gevonden."); return "Legenda niet meer gevonden."; }
                LegendRowSamples.ForgetRemoved(def, newSettings);
                bool switched = !def.Settings.SourceFiles.SequenceEqual(newSettings.SourceFiles, StringComparer.OrdinalIgnoreCase);
                def.Settings.CopyFrom(newSettings);
                if (switched && !resetRows) SourceFile.Reconnect(db, tr, def);
                BuildManagedLegend(db, tr, reg, def, out _, out note, preserveRows: !resetRows, refresh: switched && !resetRows);
                LegendStore.Save(db, tr, reg);
                tr.Commit();
            }
            PurgePending(db);
            ed.Regen();
            AcApp.UpdateScreen();
            ed.WriteMessage(note.Length > 0
                ? $"\nInstellingen toegepast en legenda bijgewerkt. Let op: {note}."
                : "\nInstellingen toegepast en legenda bijgewerkt.");
            return null;
        }
        catch (Exception ex) when (!ExceptionSafety.IsFatal(ex))
        {
            ed.WriteMessage($"\nToepassen mislukt: {ex.Message}");
            return "Toepassen mislukt: " + ex.Message;
        }
    }

    [CommandMethod("NLCS_LEGENDA", "NLCSLEGENDAELEMENT", null, CommandFlags.Modal, null, "help-NLCSLEGENDAELEMENT.html", "")]
    [CommandMethod("NLCS_LEGENDA", "NLCSLEGENDAWAAROM", null, CommandFlags.Modal, null, "help-NLCSLEGENDAWAAROM.html", "")]
    public void NlcsLegendaElement()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null)
            return;
        var ed = doc.Editor;
        var db = doc.Database;
        if (!RequireInteractive(ed, "NLCSLEGENDAELEMENT")) return;

        try
        {
            var peo = new PromptEntityOptions("\nSelecteer een object om te controleren");
            peo.SetRejectMessage("\nKies een enkel object.");
            var per = ed.GetEntity(peo);
            if (per.Status != PromptStatus.OK)
            {
                ed.WriteMessage("\nGeannuleerd.");
                return;
            }

            LegendRegistry registry;
            using (var tr0 = db.TransactionManager.StartTransaction())
            {
                registry = LegendManagement.ActiveRegistry(db, tr0, LegendStore.Load(db, tr0));
                tr0.Commit();
            }

            LegendDefinition? target = registry.Legends.Count switch
            {
                0 => null,
                1 => registry.Legends[0],
                _ => PickFromList(ed, registry.Legends, "controleren voor")
            };
            if (registry.Legends.Count > 1 && target is null)
            {
                ed.WriteMessage("\nGeannuleerd.");
                return;
            }
            var settings = target?.Settings ?? LoadGlobalDefaults();
            var name = target?.Name ?? "globale standaard";

            using var tr = db.TransactionManager.StartTransaction();
            bool managed = LegendManagement.CollectManagedIds(db, tr, registry).Contains(per.ObjectId);
            string layer = tr.GetObject(per.ObjectId, OpenMode.ForRead) is Entity ent ? ent.Layer : "?";
            string localName = string.Empty;
            string? reason = managed
                ? "hoort bij een beheerde legenda, telt niet mee als bron"
                : DiagnoseObject(db, tr, layer, settings, target, per.ObjectId, out localName);
            tr.Commit();

            ed.WriteMessage($"\nElement: {layer}"
                + (string.IsNullOrEmpty(localName) ? "" : $" ({localName})"));
            ed.WriteMessage($"\nLegenda: {name}");
            ed.WriteMessage($"\nResultaat: {(reason is null ? "opgenomen" : "niet opgenomen")}");
            if (reason is not null)
                ed.WriteMessage($"\nReden: {reason}");
        }
        catch (Exception ex) when (!ExceptionSafety.IsFatal(ex))
        {
            ed.WriteMessage($"\nNLCSLEGENDAELEMENT fout: {ex.Message}");
        }
    }

    private static string? DiagnoseObject(
        Database db, Transaction tr, string layerName, LegendSettings settings,
        LegendDefinition? target, ObjectId entId, out string localName)
    {
        localName = string.Empty;
        if (settings.SourceFiles.Count > 0) return "deze legenda gebruikt losse DWG’s";
        var ent = tr.GetObject(entId, OpenMode.ForRead) as Entity;

        var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
        if (lt.Has(layerName) && tr.GetObject(lt[layerName], OpenMode.ForRead) is LayerTableRecord ltr
            && !settings.IncludeInvisibleLayers && (ltr.IsOff || ltr.IsFrozen))
            return "de laag staat uit of is bevroren (zet 'Onzichtbare lagen meenemen' aan om hem toch mee te nemen)";

        var rule = settings.CustomLayerRules.FirstOrDefault(r =>
            ent is not null && r.Matches(layerName, string.Empty)
            && DrawingAnalyzer.EntityMatchesType(ent, r.Type)
            && r.MatchtBlok(ent is BlockReference br ? DrawingAnalyzer.BlockName(br, tr) : string.Empty));
        if (rule is not null)
        {
            localName = rule.Element;
            if (!settings.IsDrawTypeIncluded(rule.Type))
                return $"elementsoort '{rule.Type.DisplayName()}' staat voor deze legenda uit";
            if (target is { Scope: LegendScope.Selection })
            {
                var h = entId.Handle.Value.ToString("X");
                if (!target.SourceHandles.Contains(h, StringComparer.OrdinalIgnoreCase))
                    return "dit object hoort niet bij de bronselectie van deze legenda";
            }
            return null;
        }

        if (!NlcsLayerParser.TryParse(layerName, out var parsed))
            return "deze laag is niet NLCS en heeft geen eigen koppeling";
        localName = parsed.LocalName;

        if (target is { Scope: LegendScope.Selection })
        {
            var handle = entId.Handle.Value.ToString("X");
            if (!target.SourceHandles.Contains(handle, StringComparer.OrdinalIgnoreCase))
                return "dit object hoort niet bij de bronselectie van deze legenda";
        }

        if (!settings.IsDrawTypeIncluded(parsed.DrawType))
            return $"elementsoort '{parsed.DrawType.DisplayName()}' staat voor deze legenda uit";

        return settings.ExplainExclusion(parsed);
    }

    internal const string TargetEnvVar = "NLCSLEGENDA_TARGET";

    private static LegendDefinition? ResolveTargetLegend(
        Editor ed, Database db, LegendRegistry registry, string actie)
    {
        using (var tr = db.TransactionManager.StartTransaction())
        {
            registry = LegendManagement.ActiveRegistry(db, tr, registry);
            tr.Commit();
        }
        var token = HostEnvironment.IsCoreConsole ? Environment.GetEnvironmentVariable(TargetEnvVar) : null;
        if (!string.IsNullOrWhiteSpace(token))
        {
            if (LegendTargeting.TryResolveByToken(registry, token, out var byToken, out var err))
                return byToken;
            ed.WriteMessage($"\n{TargetEnvVar}=\"{token}\": {err}. Geen wijziging doorgevoerd.");
            return null;
        }

        switch (LegendTargeting.ResolveAuto(registry, out var target))
        {
            case TargetResolution.None:
                return null;
            case TargetResolution.Single:
                return target;
        }

        if (HostEnvironment.IsCoreConsole)
        {
            ed.WriteMessage(
                $"\nMeerdere legenda’s gevonden. Geef de legenda-id of een unieke naam op in {TargetEnvVar}. Er is niets gewijzigd.");
            return null;
        }

        var peo = new PromptEntityOptions($"\nKlik een onderdeel van de legenda om te {actie} (of Enter voor een lijst)")
        {
            AllowNone = true
        };
        var per = ed.GetEntity(peo);
        if (per.Status != PromptStatus.OK && per.Status != PromptStatus.None)
            return null;
        if (per.Status == PromptStatus.OK)
        {
            using var tr = db.TransactionManager.StartTransaction();
            var def = LegendManagement.FindLegendForEntity(db, tr, registry, per.ObjectId);
            tr.Commit();
            if (def is not null)
                return def;
            ed.WriteMessage("\nDat object hoort niet bij een beheerde legenda.");
        }

        return PickFromList(ed, registry.Legends, actie);
    }

    private static LegendDefinition? PickFromList(
        Editor ed, IReadOnlyList<LegendDefinition> legends, string actie)
    {
        if (legends.Count == 0)
            return null;
        if (legends.Count == 1)
            return legends[0];

        if (!HostEnvironment.IsCoreConsole && !ScriptActive())
        {
            using var dialog = new LegendListDialog(legends, SourceLabel, actie);
            return Autodesk.AutoCAD.ApplicationServices.Application.ShowModalDialog(dialog) == System.Windows.Forms.DialogResult.OK
                ? dialog.Selected : null;
        }

        ed.WriteMessage($"\nWelke legenda {actie}:");
        for (int i = 0; i < legends.Count; i++)
        {
            var l = legends[i];
            ed.WriteMessage($"\n  {i + 1}. {l.Name} ({SourceLabel(l)})");
        }
        var pio = new PromptIntegerOptions($"\nNummer (1-{legends.Count}, 0 = annuleren)")
        {
            LowerLimit = 0,
            UpperLimit = legends.Count,
            DefaultValue = 0,
            AllowNone = true
        };
        var r = ed.GetInteger(pio);
        if (r.Status != PromptStatus.OK || r.Value < 1)
            return null;
        return legends[r.Value - 1];
    }
}
