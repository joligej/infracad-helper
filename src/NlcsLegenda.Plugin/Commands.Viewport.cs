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
    [CommandMethod("NLCS_LEGENDA", "NLCSLEGENDAVIEWPORT", null, CommandFlags.Modal, null, "help-NLCSLEGENDAVIEWPORT.html", "")]
    public void NlcsLegendaViewport()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null)
            return;
        var ed = doc.Editor;
        var db = doc.Database;
        if (!RequireInteractive(ed, "NLCSLEGENDAVIEWPORT")) return;

        try
        {
            if (db.TileMode)
            {
                ed.WriteMessage("\nOpen eerst een layout (paper space-tabblad) en start het commando daar opnieuw.");
                return;
            }

            if (Convert.ToInt32(AcApp.GetSystemVariable("CVPORT")) != 1) ed.SwitchToPaperSpace();

            // doelkeuze vóór de transactie
            LegendRegistry registry;
            using (var trReg = db.TransactionManager.StartTransaction())
            {
                registry = LegendManagement.ActiveRegistry(db, trReg, LegendStore.Load(db, trReg));
                trReg.Commit();
            }

            LegendDefinition? target = null;
            if (registry.Legends.Count > 0)
            {
                target = ResolveTargetLegend(ed, db, registry, "de viewport om te maken");
                if (target is null)
                {
                    ed.WriteMessage("\nGeannuleerd.");
                    return;
                }
            }

            var settings = target?.Settings ?? LoadGlobalDefaults();
            if (!double.IsFinite(settings.Scale) || settings.Scale <= 0)
                throw new InvalidOperationException("De schaal moet groter zijn dan nul.");

            Point3d min, max;
            using (var trExt = db.TransactionManager.StartTransaction())
            {
                bool found;
                if (target is not null)
                {
                    if (LegendViewport.IsPaperSpace(db, trExt, target))
                    { ed.WriteMessage("\nDeze legenda staat al op papier en heeft geen legendavenster nodig."); return; }
                    found = LegendManagement.TryGetGroupExtents(db, trExt, target.GroupName, out var ext);
                    min = found ? ext.MinPoint : Point3d.Origin;
                    max = found ? ext.MaxPoint : Point3d.Origin;
                }
                else
                {
                    found = TryGetLegendExtents(db, trExt, out min, out max);
                }
                trExt.Commit();
                if (!found)
                {
                    ed.WriteMessage("\nGeen legenda gevonden om een viewport omheen te maken.");
                    return;
                }
            }

            if (target is not null)
            {
                using (var linked = db.TransactionManager.StartTransaction())
                {
                    var paperId = SymbolUtilityServices.GetBlockPaperSpaceId(db);
                    var found = LegendViewport.Linked(db, linked, target.Id).Where(v => v.OwnerId == paperId).ToArray();
                    if (found.Length > 0)
                    {
                        foreach (var viewport in found) { viewport.UpgradeOpen(); LegendViewport.SetLayer(viewport, db, linked, settings);
                            LegendViewport.Align(viewport, settings, new Extents3d(min, max), automatic: false); }
                        linked.Commit(); ed.WriteMessage("\nHet bestaande legendavenster op deze layout is bijgewerkt."); return;
                    }
                }
                var mode = new PromptKeywordOptions("\nLegenda-venster [Nieuw/Bestaand] <Nieuw>:") { AllowNone = true };
                mode.Keywords.Add("Nieuw"); mode.Keywords.Add("Bestaand"); mode.Keywords.Default = "Nieuw";
                var answer = ed.GetKeywords(mode);
                if (answer.Status == PromptStatus.Cancel) return;
                if (answer.StringResult == "Bestaand")
                {
                    var pick = new PromptEntityOptions("\nSelecteer het bestaande legenda-venster:");
                    pick.SetRejectMessage("\nSelecteer een viewport op deze layout.");
                    pick.AddAllowedClass(typeof(Viewport), exactMatch: true);
                    var result = ed.GetEntity(pick);
                    if (result.Status != PromptStatus.OK) return;
                    using var existing = db.TransactionManager.StartTransaction();
                    var viewport = (Viewport)existing.GetObject(result.ObjectId, OpenMode.ForWrite);
                    if (viewport.Number == 1) return;
                    LegendViewport.SetLayer(viewport, db, existing, settings);
                    LegendViewport.Link(viewport, existing, target.Id, automatic: false);
                    bool fits = LegendViewport.Align(viewport, settings, new Extents3d(min, max), automatic: false);
                    existing.Commit();
                    if (!fits) ed.WriteMessage("\nHet kader is te klein voor deze schaal; vergroot het kader of maak een automatisch venster.");
                    ed.WriteMessage($"\nLegenda-venster gekoppeld op 1:{settings.Scale:g}.");
                    return;
                }
            }

            double mw = max.X - min.X;
            double mh = max.Y - min.Y;
            double paperPerModel = 1000.0 / settings.Scale;
            double marginPaper = settings.ViewportMarginMm;

            double vpW, vpH;
            Point3d vpCenter;
            Point2d viewCenter;

            if (settings.ViewportManual)
            {
                var p1 = ed.GetPoint("\nEerste hoek van de viewport:");
                if (p1.Status != PromptStatus.OK)
                {
                    ed.WriteMessage("\nGeannuleerd.");
                    return;
                }
                var pco = new PromptCornerOptions("\nTegenoverliggende hoek:", p1.Value);
                var p2 = ed.GetCorner(pco);
                if (p2.Status != PromptStatus.OK)
                {
                    ed.WriteMessage("\nGeannuleerd.");
                    return;
                }

                var first = p1.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                var second = p2.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                double left = Math.Min(first.X, second.X);
                double right = Math.Max(first.X, second.X);
                double bottom = Math.Min(first.Y, second.Y);
                double topY = Math.Max(first.Y, second.Y);
                vpW = right - left;
                vpH = topY - bottom;
                if (vpW < 1e-6 || vpH < 1e-6)
                {
                    ed.WriteMessage("\nDe getekende rechthoek is te klein.");
                    return;
                }
                vpCenter = new Point3d((left + right) / 2.0, (bottom + topY) / 2.0, 0);
                viewCenter = new Point2d(
                    min.X + (vpW / 2.0) / paperPerModel,
                    max.Y - (vpH / 2.0) / paperPerModel);

                double needW = mw * paperPerModel;
                double needH = mh * paperPerModel;
                if (needW > vpW + 1e-6 || needH > vpH + 1e-6)
                    ed.WriteMessage(
                        $"\nLet op: de legenda ({needW:0} x {needH:0} mm op 1:{settings.Scale:0}) is groter dan " +
                        $"het getekende kader ({vpW:0} x {vpH:0} mm); een deel valt buiten de viewport.");
            }
            else
            {
                var plan = ViewportMath.Compute(mw, mh, settings.Scale, marginPaper);
                vpW = plan.PaperWidthMm;
                vpH = plan.PaperHeightMm;
                viewCenter = new Point2d((min.X + max.X) / 2.0, (min.Y + max.Y) / 2.0);

                var pp = ed.GetPoint(settings.ViewportAnchor == ViewportAnchor.Middelpunt
                    ? "\nMiddelpunt van de viewport op het tekenblad:" : "\nLinksbovenpunt van de viewport op het tekenblad:");
                if (pp.Status != PromptStatus.OK)
                {
                    ed.WriteMessage("\nGeannuleerd.");
                    return;
                }
                var point = pp.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                var offset = ViewportMath.CenterOffset(vpW, vpH, settings.ViewportAnchor);
                vpCenter = new Point3d(point.X + offset.X, point.Y + offset.Y, 0);
            }

            using (var tr = db.TransactionManager.StartTransaction())
            {
                var lm = LayoutManager.Current;
                var layout = (Layout)tr.GetObject(lm.GetLayoutId(lm.CurrentLayout), OpenMode.ForRead);
                var ps = (BlockTableRecord)tr.GetObject(layout.BlockTableRecordId, OpenMode.ForWrite);
                using var vp = new Viewport();
                ps.AppendEntity(vp);
                tr.AddNewlyCreatedDBObject(vp, true);

                LegendViewport.SetLayer(vp, db, tr, settings);
                vp.CenterPoint = vpCenter;
                vp.Width = vpW;
                vp.Height = vpH;
                vp.ViewCenter = viewCenter;
                vp.ViewHeight = vpH / paperPerModel;
                try { vp.On = true; }
                catch (Autodesk.AutoCAD.Runtime.Exception ex)
                {
                    ed.WriteMessage($"\nViewport geplaatst, maar niet geactiveerd: {ex.Message}");
                }
                vp.CustomScale = paperPerModel;
                if (target is not null)
                {
                    LegendViewport.Link(vp, tr, target.Id, !settings.ViewportManual);
                    LegendViewport.Align(vp, settings, new Extents3d(min, max), automatic: false);
                }
                vp.Locked = true;

                tr.Commit();
            }

            ed.WriteMessage($"\nViewport (1:{settings.Scale:0}) geplaatst in de huidige layout.");
        }
        catch (Exception ex) when (!ExceptionSafety.IsFatal(ex))
        {
            ed.WriteMessage($"\nNLCSLEGENDAVIEWPORT fout: {ex.Message}");
        }
    }

    private static bool TryGetLegendExtents(Database db, Transaction tr, out Point3d min, out Point3d max)
    {
        double minX = double.MaxValue, minY = double.MaxValue;
        double maxX = double.MinValue, maxY = double.MinValue;
        bool found = false;

        var ms = (BlockTableRecord)tr.GetObject(
            SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
        foreach (ObjectId id in ms)
        {
            if (tr.GetObject(id, OpenMode.ForRead) is not Entity ent)
                continue;
            if (!ent.Layer.StartsWith(LegendLayerPrefix, StringComparison.OrdinalIgnoreCase))
                continue;
            var ext = ent.Bounds;
            if (!ext.HasValue)
                continue;
            minX = Math.Min(minX, ext.Value.MinPoint.X);
            minY = Math.Min(minY, ext.Value.MinPoint.Y);
            maxX = Math.Max(maxX, ext.Value.MaxPoint.X);
            maxY = Math.Max(maxY, ext.Value.MaxPoint.Y);
            found = true;
        }

        min = new Point3d(minX, minY, 0);
        max = new Point3d(maxX, maxY, 0);
        return found;
    }
}
