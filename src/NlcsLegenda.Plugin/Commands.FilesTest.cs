using System.IO;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using NlcsLegenda.Core;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

namespace NlcsLegenda.Plugin;

public partial class Commands
{
    [CommandMethod("NLCSLEGENDAFILETEST", CommandFlags.Modal)]
    public void TestSourceFiles()
    {
        if (!HostEnvironment.IsCoreConsole) return;
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        DiagnosticRun.Execute(() =>
        {
            string folder = Path.Join(Path.GetTempPath(), "nlcs-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            string file = Path.Join(folder, "leidingen.dwg");
            string output = Path.Join(folder, "publicatie.dwg");
            try
            {
                using (var source = new Database(true, true))
                {
                    using var build = source.TransactionManager.StartTransaction();
                    var model = ReviewModel(source, build);
                    using var line = new Line(Point3d.Origin, new(10, 0, 0)) { LayerId = ReviewLayer(source, build, "N-WE-KL-WATER-G", 4) };
                    ReviewAppend(model, build, line);
                    using var gas = new Line(new(0, 5, 0), new(10, 5, 0)) { LayerId = ReviewLayer(source, build, "N-WE-KL-GAS-G", 2) };
                    ReviewAppend(model, build, gas);
                    var block = ReviewBlock(source, build, "PUT");
                    using var circle = new Circle(Point3d.Origin, Vector3d.ZAxis, 1);
                    ReviewAppend(block, build, circle);
                    var types = (LinetypeTable)build.GetObject(source.LinetypeTableId, OpenMode.ForWrite);
                    using var dash = new LinetypeTableRecord { Name = "PUT_STREEP", PatternLength = 2, NumDashes = 2 };
                    dash.SetDashLengthAt(0, 1.5);
                    dash.SetDashLengthAt(1, -.5);
                    types.Add(dash);
                    build.AddNewlyCreatedDBObject(dash, true);
                    var layer = ReviewLayer(source, build, "N-WE-RI-PUT-S", 5);
                    ((LayerTableRecord)build.GetObject(layer, OpenMode.ForWrite)).LinetypeObjectId = dash.ObjectId;
                    using var symbol = new BlockReference(new(0, 10, 0), block.ObjectId) { LayerId = layer };
                    ReviewAppend(model, build, symbol);
                    build.Commit();
                    source.SaveAs(file, DwgVersion.Current);
                }
                var db = doc.Database;
                using var tr = db.TransactionManager.StartTransaction();
                var reg = LegendStore.Load(db, tr);
                var def = new LegendDefinition { GroupName = LegendRegistry.NewGroupName(), Name = "Controle DWG" };
                reg.Add(def);
                def.Settings.SourceFiles.Add(file);
                void Build(Transaction current, int expected)
                {
                    if (BuildManagedLegend(db, current, reg, def, out int rows, out var note, refresh: true) != UpdateResult.Updated || rows != expected)
                        throw new InvalidOperationException($"Verwacht {expected} regels, gevonden {rows}. {note}");
                }

                Build(tr, 3);
                if (def.SourceStamp != SourceFile.Stamp(def.Settings, new()) || def.SourceStamp.Length == 0)
                    throw new InvalidOperationException("Broncontrole ontbreekt.");
                var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                if (table.Has("leidingen")) throw new InvalidOperationException("Onbedoelde xref.");
                var analysis = DrawingAnalyzer.Analyze(db, tr, def.Settings);
                var own = new LegendDefinition { GroupName = LegendRegistry.NewGroupName(), Name = "Gekoppeld" };
                own.Settings.SourceFiles.Add(file);
                reg.Add(own);
                foreach (var entry in analysis.Entries.Where(e => e.SymbolLayer is not null || e.Sources.Any(s => s.Layer.EndsWith("-WATER-G"))))
                {
                    var link = LinkedLegendExamples.FindFile(own.Settings, entry.Sources);
                    own.Settings.ManualEntries.Add(new() { Id = link.ObjectHandle, Layer = "0", Type = NlcsDrawType.Symbool,
                        Description = "Eigen " + link.Label, LinkedSources = entry.Sources.ToList(),
                        Link = link, ExampleMode = ExampleMode.FollowSource });
                }
                string CheckExamples(Transaction current)
                {
                    BuildManagedLegend(db, current, reg, own, out _, out _);
                    var examples = own.Rows.Where(r => r.Manual).ToList();
                    if (examples.Count != 2 || examples.Any(r => r.SourceDisplay.Count == 0
                        || ExampleDisplay.Difference(r.SourceDisplay, r.ExampleDisplay).Length > 0))
                        throw new InvalidOperationException("Gekoppelde voorbeelden uit een losse DWG wijken af.");
                    return examples.Single(r => r.Description.Contains("-WATER-G")).ExampleDisplay.Single().Color;
                }
                string color = CheckExamples(tr);
                own = LegendArchive.Unpack(LegendArchive.Pack(reg)).FindById(own.Id)!;
                reg.Legends[^1] = own;
                using (var source = SourceFile.Open(file))
                {
                    using var edit = source.TransactionManager.StartTransaction();
                    var layers = (LayerTable)edit.GetObject(source.LayerTableId, OpenMode.ForRead);
                    ((LayerTableRecord)edit.GetObject(layers["N-WE-KL-WATER-G"], OpenMode.ForWrite)).Color =
                        Autodesk.AutoCAD.Colors.Color.FromColorIndex(Autodesk.AutoCAD.Colors.ColorMethod.ByAci, 1);
                    edit.Commit();
                    source.SaveAs(file, DwgVersion.Current);
                }
                if (CheckExamples(tr) == color) throw new InvalidOperationException("Gekoppelde lijn volgt de bronkleur niet.");
                var ownBlock = ReviewBlock(db, tr, "NLCS_LEGENDA_EIGEN");
                var unused = ReviewBlock(db, tr, "NLCS_LEGENDA_" + Guid.NewGuid().ToString("N"));
                var unusedId = unused.ObjectId;
                LegendRowSamples.Prune(db, tr, reg);
                if (ownBlock.IsErased || !unusedId.IsErased || def.Rows.Any(r => !table.Has(r.SampleBlock)))
                    throw new InvalidOperationException("Opschonen heeft de verkeerde blokken geselecteerd.");
                var choices = BuildLayerChoices(db, def.Settings);
                var manual = choices.Single(m => m.SymbolBlock == "PUT");
                manual.Description = "Eigen controleput";
                manual.Id = "eigen-put";
                def.Settings.ManualEntries.Add(manual);
                var water = def.Rows.Single(r => r.Sources.Any(s => s.Layer.EndsWith("-WATER-G")));
                var gasRow = def.Rows.Single(r => r.Sources.Any(s => s.Layer.EndsWith("-GAS-G")));
                def.Settings.RowChoices.Add(new() { Sources = water.Sources.ToList(), Description = "Drinkwater test" });
                def.Settings.RowChoices.Add(new() { Sources = gasRow.Sources.ToList(), Excluded = true });
                Build(tr, 3);
                def.Settings.ManualEntries.Clear();
                Build(tr, 2);
                LegendComposition.Lock(def);
                var initial = def.Rows.Select(r => r.Id).ToHashSet();
                LegendStore.Save(db, tr, reg);
                tr.Commit();

                var xref = db.AttachXref(file, "leidingen");
                using var switchSource = db.TransactionManager.StartTransaction();
                using var reference = new BlockReference(Point3d.Origin, xref);
                ReviewAppend(ReviewModel(db, switchSource), switchSource, reference);
                def.Settings.IncludeXrefLayers = true;
                foreach (bool external in new[] { false, true })
                {
                    def.Settings.SourceFiles = external ? new() { file } : new();
                    SourceFile.Reconnect(db, switchSource, def);
                    own.Settings.SourceFiles = def.Settings.SourceFiles.ToList();
                    own.Settings.IncludeXrefLayers = true;
                    SourceFile.Reconnect(db, switchSource, own);
                    if (own.Settings.ManualEntries.Any(m => (m.Link!.SourceName.Length > 0) != external))
                        throw new InvalidOperationException("Gekoppelde regel is niet van bron gewisseld.");
                    CheckExamples(switchSource);
                    Build(switchSource, 2);
                    if (!initial.SetEquals(def.Rows.Select(r => r.Id)) || !def.Rows.Any(r => r.Description == "Drinkwater test")
                        || def.Rows.Any(r => r.Sources.Any(s => s.Layer.EndsWith("-GAS-G"))))
                        throw new InvalidOperationException("Keuzes bij bronwissel verloren.");
                }

                var layouts = (DBDictionary)switchSource.GetObject(db.LayoutDictionaryId, OpenMode.ForRead);
                var paper = layouts.Cast<System.Collections.DictionaryEntry>().Select(p => (Layout)switchSource.GetObject((ObjectId)p.Value!, OpenMode.ForRead))
                    .First(l => !l.ModelType).BlockTableRecordId;
                LegendStore.Save(db, switchSource, reg);
                switchSource.Commit();

                void Publish(ObjectId space)
                {
                    using var read = db.TransactionManager.StartTransaction();
                    LegendPublication.Write(db, read, LegendStore.Load(db, read), output, space);
                    read.Commit();
                }

                Publish(SymbolUtilityServices.GetBlockModelSpaceId(db));
                using (var move = db.TransactionManager.StartTransaction())
                {
                    MoveLegend(db, move, def, paper, new Point3d(20, 200, 0));
                    var copy = def.Clone();
                    copy.Id = Guid.NewGuid().ToString("N");
                    copy.GroupName = LegendRegistry.NewGroupName();
                    copy.Name = reg.NextDefaultName();
                    reg.Add(copy);
                    if (BuildManagedLegend(db, move, reg, copy, out _, out _, refresh: true) != UpdateResult.Updated
                        || !LegendManagement.TryGetGroupExtents(db, move, def.GroupName, out var original)
                        || !LegendManagement.TryGetGroupExtents(db, move, copy.GroupName, out var duplicate)
                        || Math.Abs(duplicate.MinPoint.X - original.MaxPoint.X - 20) > 1e-5
                        || Math.Abs(duplicate.MaxPoint.Y - original.MaxPoint.Y) > 1e-5)
                        throw new InvalidOperationException("Kopie staat niet naast de legenda op het blad.");
                    LegendStore.Save(db, move, reg);
                    move.Commit();
                }
                Publish(paper);
                db.DetachXref(xref);
                using (var source = SourceFile.Open(file))
                {
                    using var edit = source.TransactionManager.StartTransaction();
                    var parent = ReviewBlock(source, edit, "GROEP");
                    var model = ReviewModel(source, edit);
                    var put = model.Cast<ObjectId>().Select(id => edit.GetObject(id, OpenMode.ForRead)).OfType<BlockReference>().Single();
                    using var child = new BlockReference(Point3d.Origin, put.BlockTableRecord) { LayerId = put.LayerId, ColorIndex = 0 };
                    ReviewAppend(parent, edit, child);
                    put.UpgradeOpen();
                    put.Erase();
                    using var group = new BlockReference(Point3d.Origin, parent.ObjectId) { ColorIndex = 6 };
                    ReviewAppend(model, edit, group);
                    edit.Commit();
                    source.SaveAs(file, DwgVersion.Current);
                }
                using (var nested = db.TransactionManager.StartTransaction())
                {
                    var choice = BuildLayerChoices(db, def.Settings).Single(m => m.SymbolBlock == "PUT");
                    using var imports = new LegendBuilder.SymbolImportSession(db, nested) { Files = def.Settings.SourceFiles };
                    if (imports.ManualSymbol(choice.Layer, "PUT")?.InsertionStyle?.Color.ColorIndex != 6)
                        throw new InvalidOperationException("Genest symbool volgt de kleur van het bovenliggende blok niet.");
                    nested.Commit();
                }
                using var check = SourceFile.Open(output);
                if (check.Insunits != UnitsValue.Millimeters) throw new InvalidOperationException("Papiermaat niet in mm.");
                using var inspect = check.TransactionManager.StartTransaction();
                var circles = ((BlockTable)inspect.GetObject(check.BlockTableId, OpenMode.ForRead)).Cast<ObjectId>()
                    .SelectMany(id => ((BlockTableRecord)inspect.GetObject(id, OpenMode.ForRead)).Cast<ObjectId>())
                    .Select(id => inspect.GetObject(id, OpenMode.ForRead)).OfType<Circle>().ToList();
                if (circles.Count == 0) throw new InvalidOperationException("Put ontbreekt in de publicatie.");
                foreach (var put in circles)
                {
                    var type = (LinetypeTableRecord)inspect.GetObject(put.LinetypeId, OpenMode.ForRead);
                    if (!LegendLinetypes.IsLocal(check, inspect, type.ObjectId) || type.NumDashes != 2
                        || Math.Abs(type.DashLengthAt(0) - 1.5) > 1e-8 || Math.Abs(type.DashLengthAt(1) + .5) > 1e-8)
                        throw new InvalidOperationException("Put op laag 0 heeft het lijnpatroon van de bronlaag verloren.");
                }
                inspect.Commit();
                doc.Editor.WriteMessage("\nFILES directe DWG, eigen symbool, bronwissel, keuzes en beide publicaties -> OK");
            }
            finally
            {
                if (File.Exists(output)) File.Delete(output);
                if (File.Exists(file)) File.Delete(file);
                if (!Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder);
            }
        }, message => doc.Editor.WriteMessage(message), "Files");
    }
}
