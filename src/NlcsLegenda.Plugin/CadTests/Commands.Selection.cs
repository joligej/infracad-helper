using System.IO;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using NlcsLegenda.Core;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

namespace NlcsLegenda.Plugin;

public partial class Commands
{
    [CommandMethod("NLCSLEGENDAXREFSETUP", CommandFlags.Modal)]
    public void NlcsLegendaXrefSetup()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null)
            return;
        var ed = doc.Editor;
        var db = doc.Database;
        DiagnosticRun.Execute(() =>
        {
            using var tr = db.TransactionManager.StartTransaction();
            var reg = LegendStore.Load(db, tr);

            var sA = LoadGlobalDefaults();
            sA.IncludeXrefLayers = false;
            sA.XrefInclusion["xref1"] = true;
            sA.XrefInclusion["xref2"] = false;
            sA.Title = "XREF-A";

            var sB = LoadGlobalDefaults();
            sB.IncludeXrefLayers = false;
            sB.XrefInclusion["xref1"] = false;
            sB.XrefInclusion["xref2"] = true;
            sB.Title = "XREF-B";

            var sC = LoadGlobalDefaults();
            sC.IncludeXrefLayers = true;
            sC.Title = "XREF-C";

            foreach (var s in new[] { sA, sB, sC })
                reg.Add(IsoDef(reg, s));
            LegendStore.Save(db, tr, reg);
            tr.Commit();
            ed.WriteMessage("\nXREF: setup klaar. QSAVE, heropenen, dan NLCSLEGENDAXREFVERIFY.");
        }, message => ed.WriteMessage(message), "NlcsLegendaXrefSetup");
    }

    [CommandMethod("NLCSLEGENDAXREFVERIFY", CommandFlags.Modal)]
    public void NlcsLegendaXrefVerify()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null)
            return;
        var ed = doc.Editor;
        var db = doc.Database;
        DiagnosticRun.Execute(() =>
        {
            using var tr = db.TransactionManager.StartTransaction();
            var reg = LegendStore.Load(db, tr);
            LegendDefinition? Find(string title) =>
                reg.Legends.FirstOrDefault(l => string.Equals(l.Settings.Title, title, StringComparison.Ordinal));
            var a = Find("XREF-A");
            var b = Find("XREF-B");
            var c = Find("XREF-C");
            if (a is null || b is null || c is null)
            {
                ed.WriteMessage("\nXREF: legenda's niet gevonden na heropenen -> FAIL");
                tr.Commit();
                return;
            }

            bool persisted =
                a.Settings.IsXrefIncluded("xref1") && !a.Settings.IsXrefIncluded("xref2") &&
                !b.Settings.IsXrefIncluded("xref1") && b.Settings.IsXrefIncluded("xref2");
            ed.WriteMessage($"\nXREF: persisted A(1={a.Settings.IsXrefIncluded("xref1")},2={a.Settings.IsXrefIncluded("xref2")}) " +
                $"B(1={b.Settings.IsXrefIncluded("xref1")},2={b.Settings.IsXrefIncluded("xref2")}) -> {(persisted ? "OK" : "FAIL")}");

            bool nested = !a.Settings.IsXrefIncluded("xref2|nested") && b.Settings.IsXrefIncluded("xref2|nested");
            ed.WriteMessage($"\nXREF: genest A={a.Settings.IsXrefIncluded("xref2|nested")} B={b.Settings.IsXrefIncluded("xref2|nested")} -> {(nested ? "OK" : "FAIL")}");

            bool cDefault = c.Settings.IncludeXrefLayers && c.Settings.XrefInclusion.Count == 0
                && !a.Settings.IncludeXrefLayers && !b.Settings.IncludeXrefLayers;
            ed.WriteMessage($"\nXREF: C.default={c.Settings.IncludeXrefLayers} C.expliciet={c.Settings.XrefInclusion.Count} -> {(cDefault ? "OK" : "FAIL")}");

            bool fallback = !a.Settings.IsXrefIncluded("xref9") && !b.Settings.IsXrefIncluded("xref9")
                && c.Settings.IsXrefIncluded("xref9");
            ed.WriteMessage($"\nXREF: onbekend A={a.Settings.IsXrefIncluded("xref9")} B={b.Settings.IsXrefIncluded("xref9")} C={c.Settings.IsXrefIncluded("xref9")} -> {(fallback ? "OK" : "FAIL")}");

            tr.Commit();
        }, message => ed.WriteMessage(message), "NlcsLegendaXrefVerify");
    }

    [CommandMethod("NLCSLEGENDAABCSETUP", CommandFlags.Modal)]
    public void NlcsLegendaAbcSetup()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null)
            return;
        var ed = doc.Editor;
        var db = doc.Database;

        using var userSettings = new GlobalSettingsSnapshot();
        DiagnosticRun.Execute(() =>
        {
            using var tr = db.TransactionManager.StartTransaction();
            var reg = LegendStore.Load(db, tr);
            var excluded = LegendManagement.CollectManagedIds(db, tr, reg);

            var handles = CollectNlcsHandles(db, tr, 400);
            int half = handles.Count / 2;
            var handlesA = handles.Take(half).ToList();
            var handlesB = handles.Skip(half).ToList();

            var probe = DrawingAnalyzer.Analyze(db, tr, LoadGlobalDefaults(), catalog: LoadGlobalCatalog(), excludedIds: excluded);
            string firstKey = probe.Entries.Count > 0 ? LegendSettings.EntryKey(probe.Entries[0]) : string.Empty;

            var sA = LoadGlobalDefaults();
            sA.Title = "ABC-A";
            sA.Scale = 200;
            sA.Columns = 1;
            sA.RemarksText = "ABC-A opmerking";
            sA.ManualEntries.Add(new ManualEntry { Layer = "N-WE-VV-ABC-G", Type = NlcsDrawType.Geometrie, Description = "ABC-handregel A" });
            var statusA = new CustomStatus { Name = "ABC-STATUS-A" };
            if (firstKey.Length > 0) statusA.Members.Add(firstKey);
            sA.CustomStatuses.Add(statusA);
            sA.CustomLayerRules.Add(new CustomLayerRule { Layer = "ABC-eigen-laag", Element = "ABC-eigen", Type = NlcsDrawType.Geometrie, Description = "ABC eigen laag" });
            if (firstKey.Length > 0)
                sA.DescriptionOverrides.Elementen[firstKey] = new DescriptionEntry { Specifiek = "ABC-A-TEKST" };

            var sB = LoadGlobalDefaults();
            sB.Title = "ABC-B";
            sB.Scale = 500;
            sB.Columns = 2;
            sB.RemarksText = "ABC-B opmerking";
            sB.MergedDimensions.Add(GroupDimension.Soort);
            if (firstKey.Length > 0) sB.ExcludedEntries.Add(firstKey);

            var defA = IsoDef(reg, sA);
            defA.Scope = handlesA.Count > 0 ? LegendScope.Selection : LegendScope.WholeDrawing;
            defA.SourceHandles = handlesA;
            var defB = IsoDef(reg, sB);
            defB.Scope = handlesB.Count > 0 ? LegendScope.Selection : LegendScope.WholeDrawing;
            defB.SourceHandles = handlesB;
            reg.Add(defA);
            reg.Add(defB);
            BuildManagedLegend(db, tr, reg, defA, out _, out _);
            BuildManagedLegend(db, tr, reg, defB, out _, out _);

            var ng = LoadGlobalDefaults();
            ng.Scale = 1000;
            ng.DrawBorder = false;
            SaveGlobalDefaults(ng);
            var sC = LoadGlobalDefaults();
            sC.Title = "ABC-C";
            var defC = IsoDef(reg, sC);
            reg.Add(defC);
            BuildManagedLegend(db, tr, reg, defC, out _, out _);

            LegendStore.Save(db, tr, reg);
            tr.Commit();
            ed.WriteMessage($"\nABC: setup klaar (A-selectie={handlesA.Count}, B-selectie={handlesB.Count}). QSAVE, heropenen, dan NLCSLEGENDAABCVERIFY.");
        }, message => ed.WriteMessage(message), "NlcsLegendaAbcSetup");

    }

    private string ExportCsv(Database db, Transaction tr, LegendDefinition def)
    {
        var reg = LegendStore.Load(db, tr);
        var excluded = LegendManagement.CollectManagedIds(db, tr, reg);
        ObjectId[]? selection = def.Scope == LegendScope.Selection
            ? LegendManagement.ResolveHandles(db, def.SourceHandles, out _)
            : null;
        var entries = DrawingAnalyzer.Analyze(db, tr, def.Settings, selection, LoadGlobalCatalog(), excluded).Entries;
        return LegendExport.ToCsv(entries, def.Settings.QuantityDecimals,
            def.Settings.UnitArea, def.Settings.UnitLength, def.Settings.UnitCount, def.Settings.Klic.Columns);
    }

    [CommandMethod("NLCSLEGENDAABCVERIFY", CommandFlags.Modal)]
    public void NlcsLegendaAbcVerify()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null)
            return;
        var ed = doc.Editor;
        var db = doc.Database;
        DiagnosticRun.Execute(() =>
        {
            string fpBbefore = string.Empty, fpCbefore = string.Empty;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var reg = LegendStore.Load(db, tr);
                LegendDefinition? Find(string t) =>
                    reg.Legends.FirstOrDefault(l => string.Equals(l.Settings.Title, t, StringComparison.Ordinal));
                var a = Find("ABC-A");
                var b = Find("ABC-B");
                var c = Find("ABC-C");
                if (a is null || b is null || c is null)
                {
                    ed.WriteMessage("\nABC: legenda's niet gevonden na heropenen -> FAIL");
                    tr.Commit();
                    return;
                }

                bool sourcesOk = a.Scope == LegendScope.Selection && a.SourceHandles.Count > 0
                    && b.Scope == LegendScope.Selection && b.SourceHandles.Count > 0
                    && c.Scope == LegendScope.WholeDrawing;
                ed.WriteMessage($"\nABC: bronnen A={a.Scope}({a.SourceHandles.Count}) B={b.Scope}({b.SourceHandles.Count}) C={c.Scope} -> {(sourcesOk ? "OK" : "FAIL")}");

                bool configOk = a.Settings.Scale.Equals(200d) && a.Settings.Columns == 1 && a.Settings.ManualEntries.Count == 1
                    && a.Settings.CustomStatuses.Count == 1
                    && a.Settings.CustomLayerRules.Count == 1 && b.Settings.CustomLayerRules.Count == 0
                    && b.Settings.Scale.Equals(500d) && b.Settings.Columns == 2 && b.Settings.MergedDimensions.Count >= 1
                    && b.Settings.ExcludedEntries.Count >= 1;
                ed.WriteMessage($"\nABC: config A(sc={a.Settings.Scale:0},kol={a.Settings.Columns},man={a.Settings.ManualEntries.Count},st={a.Settings.CustomStatuses.Count},eigenlaag={a.Settings.CustomLayerRules.Count}) " +
                    $"B(sc={b.Settings.Scale:0},kol={b.Settings.Columns},groep={b.Settings.MergedDimensions.Count},excl={b.Settings.ExcludedEntries.Count},eigenlaag={b.Settings.CustomLayerRules.Count}) -> {(configOk ? "OK" : "FAIL")}");

                bool globalIso = a.Settings.Scale.Equals(200d) && b.Settings.Scale.Equals(500d)
                    && c.Settings.Scale.Equals(1000d) && !c.Settings.DrawBorder;
                ed.WriteMessage($"\nABC: global-isolatie C(sc={c.Settings.Scale:0},kader={c.Settings.DrawBorder}) -> {(globalIso ? "OK" : "FAIL")}");

                string fpA = ContentFingerprint(db, tr, a.GroupName);
                string fpB = ContentFingerprint(db, tr, b.GroupName);
                string fpC = ContentFingerprint(db, tr, c.GroupName);
                bool fpOk = fpA.Length > 0 && fpB.Length > 0 && fpC.Length > 0 && fpA != fpB && fpA != fpC && fpB != fpC;
                ed.WriteMessage($"\nABC: vingerafdruk A={fpA} B={fpB} C={fpC} -> {(fpOk ? "verschillend OK" : "FAIL")}");
                fpBbefore = fpB;
                fpCbefore = fpC;

                string csvA = ExportCsv(db, tr, a);
                string csvB = ExportCsv(db, tr, b);
                string csvC = ExportCsv(db, tr, c);
                bool exportOk = new[] { csvA, csvB, csvC }.All(s => s.Length > 0 && !s.StartsWith("[export-fout"))
                    && csvA != csvB && csvA != csvC && csvB != csvC;
                ed.WriteMessage($"\nABC: export A={csvA.Length}tk B={csvB.Length}tk C={csvC.Length}tk -> {(exportOk ? "verschillend OK" : "FAIL")}");


                tr.Commit();
            }
            PurgePending(db);

            string fpBafter, fpCafter;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var reg = LegendStore.Load(db, tr);
                var a = reg.Legends.First(l => l.Settings.Title == "ABC-A");
                a.Settings.Scale = 300;
                BuildManagedLegend(db, tr, reg, a, out _, out _);
                var b = reg.Legends.First(l => l.Settings.Title == "ABC-B");
                var c = reg.Legends.First(l => l.Settings.Title == "ABC-C");
                fpBafter = ContentFingerprint(db, tr, b.GroupName);
                fpCafter = ContentFingerprint(db, tr, c.GroupName);
                LegendStore.Save(db, tr, reg);
                tr.Commit();
            }
            PurgePending(db);
            bool isoOk = fpBbefore == fpBafter && fpCbefore == fpCafter;
            ed.WriteMessage($"\nABC: na A bewerken B/C-vingerafdruk {(isoOk ? "ongewijzigd" : "GEWIJZIGD")}");
        }, message => ed.WriteMessage(message), "NlcsLegendaAbcVerify");
    }

    // xref-bronnen naast de testtekening voor heropenen
    [CommandMethod("NLCSLEGENDAABCXREFSETUP", CommandFlags.Modal)]
    public void NlcsLegendaAbcXrefSetup()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null)
            return;
        var ed = doc.Editor;
        var db = doc.Database;
        DiagnosticRun.Execute(() =>
        {
            string dir = Path.GetDirectoryName(db.Filename) ?? Path.GetTempPath();
            string pathA = Path.Join(dir, "abc_xref_a.dwg");
            string pathB = Path.Join(dir, "abc_xref_b.dwg");
            CreateXrefSourceDwg(pathA, "N-WE-VH-XREFA-G");
            CreateXrefSourceDwg(pathB, "N-WE-VH-XREFB-G");

            ObjectId xrefA = db.AttachXref(pathA, "ABCXREFA");
            ObjectId xrefB = db.AttachXref(pathB, "ABCXREFB");
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var msId = SymbolUtilityServices.GetBlockModelSpaceId(db);
                var ms = (BlockTableRecord)tr.GetObject(msId, OpenMode.ForWrite);
                foreach (var id in new[] { xrefA, xrefB })
                    AddTestReference(ms, tr, id);
                tr.Commit();
            }

            using (var tr = db.TransactionManager.StartTransaction())
            {
                var reg = LegendStore.Load(db, tr);

                var sA = LoadGlobalDefaults();
                sA.Title = "ABCX-A";
                sA.IncludeXrefLayers = false;
                sA.XrefInclusion["ABCXREFA"] = true;
                sA.XrefInclusion["ABCXREFB"] = false;

                var sB = LoadGlobalDefaults();
                sB.Title = "ABCX-B";
                sB.IncludeXrefLayers = false;
                sB.XrefInclusion["ABCXREFA"] = false;
                sB.XrefInclusion["ABCXREFB"] = true;

                var sC = LoadGlobalDefaults();
                sC.Title = "ABCX-C";
                sC.IncludeXrefLayers = true;

                foreach (var s in new[] { sA, sB, sC })
                    reg.Add(IsoDef(reg, s));
                LegendStore.Save(db, tr, reg);
                tr.Commit();
            }
            ed.WriteMessage("\nABCX: setup klaar (2 xrefs gekoppeld). QSAVE, heropenen, dan NLCSLEGENDAABCXREFVERIFY.");
        }, message => ed.WriteMessage(message), "NlcsLegendaAbcXrefSetup");
    }

    [CommandMethod("NLCSLEGENDAABCXREFVERIFY", CommandFlags.Modal)]
    public void NlcsLegendaAbcXrefVerify()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null)
            return;
        var ed = doc.Editor;
        var db = doc.Database;
        DiagnosticRun.Execute(() =>
        {
            using var tr = db.TransactionManager.StartTransaction();
            var reg = LegendStore.Load(db, tr);
            var excluded = LegendManagement.CollectManagedIds(db, tr, reg);

            LegendDefinition? Find(string t) =>
                reg.Legends.FirstOrDefault(l => string.Equals(l.Settings.Title, t, StringComparison.Ordinal));
            var a = Find("ABCX-A");
            var b = Find("ABCX-B");
            var c = Find("ABCX-C");
            if (a is null || b is null || c is null)
            {
                ed.WriteMessage("\nABCX: legenda's niet gevonden -> FAIL");
                tr.Commit();
                return;
            }

            string Elements(LegendDefinition d)
            {
                var an = DrawingAnalyzer.Analyze(db, tr, d.Settings, catalog: LoadGlobalCatalog(), excludedIds: excluded);
                return string.Join(",", an.Entries.Select(e => e.Element).OrderBy(e => e, StringComparer.OrdinalIgnoreCase));
            }

            string ea = Elements(a), eb = Elements(b), ec = Elements(c);
            bool aOk = ea.Contains("XREFA") && !ea.Contains("XREFB");
            bool bOk = eb.Contains("XREFB") && !eb.Contains("XREFA");
            bool cOk = ec.Contains("XREFA") && ec.Contains("XREFB");
            ed.WriteMessage($"\nABCX: A=[{ea}] B=[{eb}] C=[{ec}]");
            ed.WriteMessage($"\nABCX: xref-isolatie A={(aOk ? "OK" : "FAIL")} B={(bOk ? "OK" : "FAIL")} C={(cOk ? "OK" : "FAIL")} -> {(aOk && bOk && cOk ? "OK" : "FAIL")}");
            tr.Commit();
        }, message => ed.WriteMessage(message), "NlcsLegendaAbcXrefVerify");
    }

    [CommandMethod("NLCSLEGENDACONSUMERTEST", CommandFlags.Modal)]
    public void NlcsLegendaConsumerTest()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null)
            return;
        var ed = doc.Editor;
        var db = doc.Database;
        DiagnosticRun.Execute(() =>
        {
            int Count(Action<LegendSettings> tweak)
            {
                using var tr = db.TransactionManager.StartTransaction();
                var reg = LegendStore.Load(db, tr);
                var s = MTextFixtureSettings();
                tweak(s);
                var def = IsoDef(reg, s);
                reg.Add(def);
                int n = 0;
                BuildManagedLegend(db, tr, reg, def, out _, out _);
                {
                    var gd = (DBDictionary)tr.GetObject(db.GroupDictionaryId, OpenMode.ForRead);
                    if (gd.Contains(def.GroupName) && tr.GetObject(gd.GetAt(def.GroupName), OpenMode.ForRead) is Group g)
                        foreach (var e in LegendManagement.Entities(g.GetAllEntityIds(), tr, OpenMode.ForRead))
                        {
                            if (e is BlockReference br
                                && tr.GetObject(br.BlockTableRecord, OpenMode.ForRead) is BlockTableRecord btr)
                            {
                                foreach (ObjectId bid in btr)
                                    if (tr.GetObject(bid, OpenMode.ForRead) is Entity be && !be.IsErased)
                                        n++;
                            }
                            else
                            {
                                n++;
                            }
                        }
                }
                tr.Abort();

                return n;
            }

            void Check(string label, Action<LegendSettings> on, Action<LegendSettings> off)
            {
                int a = Count(on);
                int b = Count(off);
                ed.WriteMessage($"\nCONSUMER: {label} aan={a} uit={b} -> {(a != b ? "OK" : "FAIL")}");
            }

            Check("kader", s => s.DrawBorder = true, s => s.DrawBorder = false);
            Check("swatchkader", s => s.DrawSwatchFrame = true, s => s.DrawSwatchFrame = false);
            Check("schaalbalk", s => s.IncludeScaleBar = true, s => s.IncludeScaleBar = false);
            Check("titel", s => s.IncludeTitle = true, s => s.IncludeTitle = false);
            Check("opmerkingen", s => s.IncludeRemarks = true, s => s.IncludeRemarks = false);
            Check("hoeveelheden", s => s.IncludeQuantities = true, s => s.IncludeQuantities = false);
            Check("symbolen", s => s.InsertSymbolBlocks = true, s => s.InsertSymbolBlocks = false);

            int exploded = Count(s => s.ExplodeOnPlace = true);
            int retained = Count(s => s.ExplodeOnPlace = false);
            ed.WriteMessage($"\nCONSUMER: exploderen={exploded} behouden={retained} -> {(exploded > 0 && retained > 0 ? "OK" : "FAIL")}");
        }, message => ed.WriteMessage(message), "NlcsLegendaConsumerTest");
    }

    [CommandMethod("NLCSLEGENDAXREFANALYSE", CommandFlags.Modal)]
    public void NlcsLegendaXrefAnalyse()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null)
            return;
        var ed = doc.Editor;
        var db = doc.Database;
        DiagnosticRun.Execute(() =>
        {
            using var tr = db.TransactionManager.StartTransaction();
            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            var xrefs = new List<string>();
            foreach (ObjectId id in bt)
                if (tr.GetObject(id, OpenMode.ForRead) is BlockTableRecord btr && btr.IsFromExternalReference)
                    xrefs.Add(btr.Name);
            xrefs.Sort(StringComparer.OrdinalIgnoreCase);
            ed.WriteMessage($"\nXREFAN: xrefs = {string.Join(", ", xrefs)}");
            if (xrefs.Count < 2)
            {
                ed.WriteMessage("\nXREFAN: minstens 2 xrefs nodig.");
                tr.Commit();
                return;
            }

            string Elements(string? onlyXref)
            {
                var s = LoadGlobalDefaults();
                s.ExcludedDisciplines.Clear();
                s.ExcludedHoofdgroepen.Clear();
                s.XrefInclusion.Clear();
                if (onlyXref is null)
                {
                    s.IncludeXrefLayers = true;
                }
                else
                {
                    s.IncludeXrefLayers = false;
                    s.XrefInclusion[onlyXref] = true;
                }
                var an = DrawingAnalyzer.Analyze(db, tr, s, catalog: LoadGlobalCatalog());
                return string.Join(",", an.Entries.Select(e => e.Element).OrderBy(e => e, StringComparer.OrdinalIgnoreCase));
            }

            var a = Elements(xrefs[0]);
            var b = Elements(xrefs[1]);
            var both = Elements(null);
            ed.WriteMessage($"\nXREFAN: alleen {xrefs[0]} -> [{a}]");
            ed.WriteMessage($"\nXREFAN: alleen {xrefs[1]} -> [{b}]");
            bool ok = a.Length > 0 && b.Length > 0 && a != b
                && both.Contains(a.Split(',')[0]) && both.Contains(b.Split(',')[0]);
            ed.WriteMessage($"\nXREFAN: isolatie (A!=B, beide in alles-aan) -> {(ok ? "OK" : "FAIL")}");
            tr.Commit();
        }, message => ed.WriteMessage(message), "NlcsLegendaXrefAnalyse");
    }
}
