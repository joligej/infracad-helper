using System.IO;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using NlcsLegenda.Core;
using Color = Autodesk.AutoCAD.Colors.Color;

namespace NlcsLegenda.Plugin;

public static partial class LegendBuilder
{
    private static bool TryEntityExtents(Entity ent, out Point3d min, out Point3d max)
    {
        min = Point3d.Origin; max = Point3d.Origin;
        try
        {
            var ge = ent.GeometricExtents;
            min = ge.MinPoint; max = ge.MaxPoint;
            return double.IsFinite(min.X) && double.IsFinite(min.Y) && double.IsFinite(min.Z)
                && double.IsFinite(max.X) && double.IsFinite(max.Y) && double.IsFinite(max.Z)
                && min.X <= max.X && min.Y <= max.Y && min.Z <= max.Z;
        }
        catch (Autodesk.AutoCAD.Runtime.Exception)
        {
            return false;
        }
    }

    private static void EraseTemporary(Transaction tr, ObjectId id)
    {
        if (id.IsNull || id.IsErased) return;
        if (tr.GetObject(id, OpenMode.ForWrite) is Entity entity)
            entity.Erase();
    }

    internal static ObjectId AppendEntity(BlockTableRecord btr, Entity entity)
    {
        // cad vervangt bylayer-transparantie bij toevoegen
        var transparency = entity.Transparency;
        var id = btr.AppendEntity(entity);
        entity.Transparency = transparency;
        return id;
    }

    internal static void SetLegendDefaults(Entity entity, Database db)
    {
        entity.SetDatabaseDefaults(db);
        entity.Color = Color.FromColorIndex(ColorMethod.ByLayer, 256);
        entity.LineWeight = LineWeight.ByLayer;
        entity.Transparency = new Transparency(TransparencyMethod.ByLayer);
        entity.LinetypeId = db.ByLayerLinetype;
        entity.LinetypeScale = 1;
    }

    private static Polyline MakeRectangle(Database db, double x, double yBottom, double w, double h, string layer)
    {
        var pl = new Polyline();
        SetLegendDefaults(pl, db);
        pl.AddVertexAt(0, new Point2d(x, yBottom), 0, 0, 0);
        pl.AddVertexAt(1, new Point2d(x + w, yBottom), 0, 0, 0);
        pl.AddVertexAt(2, new Point2d(x + w, yBottom + h), 0, 0, 0);
        pl.AddVertexAt(3, new Point2d(x, yBottom + h), 0, 0, 0);
        pl.Closed = true;
        pl.Layer = layer;
        return pl;
    }

    internal static MText SymbolTextToMText(BlockTableRecord btr, Transaction tr, DBText dbt)
    {
        Point3d anchor;
        try
        {
            var ge = dbt.GeometricExtents;
            anchor = new Point3d((ge.MinPoint.X + ge.MaxPoint.X) / 2.0,
                (ge.MinPoint.Y + ge.MaxPoint.Y) / 2.0, (ge.MinPoint.Z + ge.MaxPoint.Z) / 2.0);
        }
        catch (Autodesk.AutoCAD.Runtime.Exception)
        {
            anchor = dbt.Position;
        }

        var mt = new MText();
        mt.SetDatabaseDefaults(btr.Database);
        mt.Normal = dbt.Normal;
        mt.Layer = dbt.Layer;
        mt.Color = dbt.Color;
        mt.LineWeight = dbt.LineWeight;
        mt.LinetypeId = dbt.LinetypeId;
        mt.LinetypeScale = dbt.LinetypeScale;
        mt.Transparency = dbt.Transparency;
        mt.MaterialId = dbt.MaterialId;
        // alleen de stijlnaam overnemen uit de brontekening
        if (!dbt.TextStyleId.IsNull)
        {
            var host = btr.Database;
            var styleName = ReadTextStyleName(dbt.TextStyleId, host, tr);
            var styleId = ResolveTextStyle(tr, host, styleName);
            if (styleId.IsNull || styleId.Database != host)
                throw new InvalidOperationException(
                    $"De symbooltekststijl '{styleName}' kon niet naar de hostdatabase worden vertaald.");
            mt.TextStyleId = styleId;
        }
        mt.TextHeight = dbt.Height > 1e-9 ? dbt.Height : mt.TextHeight;
        mt.Rotation = dbt.Rotation;
        mt.Attachment = AttachmentPoint.MiddleCenter;
        mt.Location = anchor;

        var inv = System.Globalization.CultureInfo.InvariantCulture;
        string prefix = string.Empty;
        if (Math.Abs(dbt.WidthFactor - 1.0) > 1e-6)
            prefix += $"\\W{dbt.WidthFactor.ToString("0.####", inv)};";
        double obliqueDeg = dbt.Oblique * 180.0 / Math.PI;
        if (Math.Abs(obliqueDeg) > 1e-6)
            prefix += $"\\Q{obliqueDeg.ToString("0.###", inv)};";
        mt.Contents = prefix + MTextFormat.Escape(dbt.TextString);
        AppendEntity(btr, mt);
        tr.AddNewlyCreatedDBObject(mt, true);
        dbt.Erase();
        return mt;
    }

    private static string ReadTextStyleName(ObjectId styleId, Database host, Transaction hostTransaction)
    {
        var source = styleId.Database
            ?? throw new InvalidOperationException("De symbooltekststijl heeft geen database-eigenaar.");
        if (source == host)
        {
            return hostTransaction.GetObject(styleId, OpenMode.ForRead) is TextStyleTableRecord hostStyle
                ? hostStyle.Name
                : throw new InvalidOperationException("De symbooltekststijl is geen tekststijlrecord.");
        }

        using var sourceTransaction = source.TransactionManager.StartTransaction();
        var sourceStyle = sourceTransaction.GetObject(styleId, OpenMode.ForRead) as TextStyleTableRecord
            ?? throw new InvalidOperationException("De bron-symbooltekststijl is geen tekststijlrecord.");
        var name = sourceStyle.Name;
        sourceTransaction.Commit();
        return name;
    }

    private static MText AddMText(
        BlockTableRecord btr, Transaction tr, string text, Point3d anchor,
        AttachmentPoint attach, double height, string layer, ObjectId styleId, bool underline = false)
    {
        var mt = new MText();
        SetLegendDefaults(mt, btr.Database);
        mt.Layer = layer;
        if (!styleId.IsNull)
            mt.TextStyleId = styleId;
        mt.TextHeight = height;
        mt.Attachment = attach;
        mt.Width = 0.0;
        mt.Location = anchor;
        mt.Contents = underline ? "\\L" + MTextFormat.Escape(text) + "\\l" : MTextFormat.Escape(text);
        AppendEntity(btr, mt);
        tr.AddNewlyCreatedDBObject(mt, true);
        return mt;
    }

    private static double TextBearing(Transaction tr, ObjectId styleId, double height)
        => Path.GetFileName(((TextStyleTableRecord)tr.GetObject(styleId, OpenMode.ForRead)).FileName)
            .Equals("NLCS-ISO.ttf", StringComparison.OrdinalIgnoreCase) ? height * 0.1 : 0;

    private static MText AddText(
        BlockTableRecord btr, Transaction tr, string text, Point3d pos,
        double height, string layer, ObjectId styleId, bool underline = false)
    {
        return AddMText(btr, tr, text, new Point3d(pos.X + TextBearing(tr, styleId, height), pos.Y + height, pos.Z),
            AttachmentPoint.TopLeft, height, layer, styleId, underline);
    }

    private static MText AddTextRight(
        BlockTableRecord btr, Transaction tr, string text, Point3d alignPoint,
        double height, string layer, ObjectId styleId)
    {
        return AddMText(btr, tr, text, new Point3d(alignPoint.X, alignPoint.Y + height / 2.0, alignPoint.Z),
            AttachmentPoint.MiddleRight, height, layer, styleId);
    }

    private static void AddTextCentered(
        BlockTableRecord btr, Transaction tr, string text, Point3d alignPoint,
        double height, string layer, ObjectId styleId)
    {
        AddMText(btr, tr, text, new Point3d(alignPoint.X, alignPoint.Y + height / 2.0, alignPoint.Z),
            AttachmentPoint.MiddleCenter, height, layer, styleId);
    }

    private static ObjectId AddSolidFill(
        BlockTableRecord btr, Transaction tr, ObjectId boundaryId, string layer)
    {
        var hatch = new Hatch();
        try
        {
            SetLegendDefaults(hatch, btr.Database);
            hatch.Layer = layer;
            hatch.SetHatchPattern(HatchPatternType.PreDefined, "SOLID");
            AppendEntity(btr, hatch);
            tr.AddNewlyCreatedDBObject(hatch, true);
            hatch.Associative = false;
            using (var loop = new ObjectIdCollection { boundaryId })
                hatch.AppendLoop(HatchLoopTypes.External, loop);
            hatch.EvaluateHatch(true);
            using var back = new ObjectIdCollection { hatch.ObjectId };
            ((DrawOrderTable)tr.GetObject(btr.DrawOrderTableId, OpenMode.ForWrite)).MoveToBottom(back);
            return hatch.ObjectId;
        }
        catch
        {
            if (!hatch.ObjectId.IsNull)
                EraseTemporary(tr, hatch.ObjectId);
            else
                hatch.Dispose();
            throw;
        }
    }

    private static ObjectId AddHatch(
        BlockTableRecord btr, Transaction tr, SymbolImportSession imports, double x, double yBottom, double w, double h,
        string layer, HatchSample? sample, double scaleFactor)
    {
        using var hatch = sample is { IsSolid: false, HasSource: true }
            ? imports.CopyHatch(sample, btr.ObjectId)
            : new Hatch();
        try
        {
            bool embedded = sample is { IsSolid: false, HasSource: true };
            var patternName = sample?.PatternName ?? "SOLID";
            var patternType = sample?.PatternType ?? HatchPatternType.PreDefined;
            if (embedded)
            {
                if (hatch.ObjectId.IsNull)
                {
                    AppendEntity(btr, hatch);
                    tr.AddNewlyCreatedDBObject(hatch, true);
                }
                // ingesloten patroon behouden, ook zonder hetzelfde pat-bestand
                hatch.Associative = false;
                hatch.RemoveAssociatedObjectIds();
                hatch.TransformBy(sample!.SourceTransform);
                var min = hatch.GeometricExtents.MinPoint;
                hatch.TransformBy(Matrix3d.Displacement(Point3d.Origin - min));
                hatch.TransformBy(Matrix3d.Scaling(scaleFactor, Point3d.Origin));
                hatch.TransformBy(Matrix3d.Displacement(new Vector3d(x, yBottom, 0)));
                while (hatch.NumberOfLoops > 0) hatch.RemoveLoopAt(hatch.NumberOfLoops - 1);
                hatch.Normal = Vector3d.ZAxis; hatch.Elevation = 0;
                hatch.XData = null;
            }
            SetLegendDefaults(hatch, btr.Database);
            hatch.MaterialId = ((DBDictionary)tr.GetObject(btr.Database.MaterialDictionaryId, OpenMode.ForRead)).GetAt("ByLayer");
            hatch.Layer = layer;
            if (!embedded) hatch.SetHatchPattern(patternType, patternName);
            if (sample is not null)
            {
                var patternScale = sample.IsSolid ? 1.0 : sample.PatternScale * scaleFactor;
                if (!sample.IsSolid && (!double.IsFinite(patternScale) || patternScale <= 0))
                    throw new InvalidOperationException($"Arcering '{patternName}' heeft een ongeldige render-schaal.");
                if (!double.IsFinite(sample.PatternAngle))
                    throw new InvalidOperationException($"Arcering '{patternName}' heeft een ongeldige render-hoek.");
                if (!embedded)
                {
                    hatch.PatternScale = patternScale;
                    if (sample.PatternType == HatchPatternType.UserDefined)
                    {
                        hatch.PatternSpace = sample.PatternSpace * scaleFactor;
                        hatch.PatternDouble = sample.PatternDouble;
                    }
                    hatch.PatternAngle = sample.IsSolid ? 0.0 : sample.PatternAngle;
                }
                if (sample.Color is not null) hatch.Color = sample.Color;
                if (sample.BackgroundColor is not null) hatch.BackgroundColor = sample.BackgroundColor;
                hatch.Transparency = sample.Transparency.ToAutoCadValue();
            }

            if (hatch.ObjectId.IsNull)
            {
                AppendEntity(btr, hatch);
                tr.AddNewlyCreatedDBObject(hatch, true);
            }
            hatch.Associative = false;
            var pts = new Point2dCollection
            {
                new Point2d(x, yBottom),
                new Point2d(x + w, yBottom),
                new Point2d(x + w, yBottom + h),
                new Point2d(x, yBottom + h),
                new Point2d(x, yBottom)
            };
            var bulges = new DoubleCollection { 0.0, 0.0, 0.0, 0.0, 0.0 };
            hatch.AppendLoop(HatchLoopTypes.External | HatchLoopTypes.Polyline, pts, bulges);
            if (!embedded) hatch.SetHatchPattern(patternType, patternName);
            hatch.EvaluateHatch(true);
            using var back = new ObjectIdCollection { hatch.ObjectId };
            ((DrawOrderTable)tr.GetObject(btr.DrawOrderTableId, OpenMode.ForWrite)).MoveToBottom(back);
            return hatch.ObjectId;
        }
        catch
        {
            if (!hatch.ObjectId.IsNull) EraseTemporary(tr, hatch.ObjectId);
            throw;
        }
    }
}
