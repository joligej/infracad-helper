using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using NlcsLegenda.Core;

namespace NlcsLegenda.Plugin;

public static partial class DrawingAnalyzer
{
    private static string HatchSignature(HatchSample? hatch, bool sourceScale = false, LegendSettings? grouping = null)
    {
        if (hatch is null)
            return string.Empty;
        bool scale = grouping?.MergeHatchScales == true && !hatch.IsSolid;
        bool angle = grouping?.MergeHatchAngles == true && !hatch.IsSolid;
        double factor = sourceScale ? 1 : hatch.ScaleForLegend(hatch.TargetScale);
        if (scale) factor = 1 / (hatch.PatternType == HatchPatternType.UserDefined ? hatch.PatternSpace : hatch.PatternScale);
        return string.Join(":", "H",
            hatch.PatternType,
            hatch.PatternName.Trim().ToUpperInvariant(),
            NumberSignature(scale ? 1 : hatch.PatternScale * factor),
            NumberSignature(angle ? 0 : hatch.PatternAngle),
            NumberSignature(scale ? 1 : hatch.PatternSpace * factor), hatch.PatternDouble,
            hatch.IsSolid, hatch.DefinitionSignature(factor, angle ? -hatch.PatternAngle : null),
            hatch.Color is null ? string.Empty : ColorSignature(hatch.Color),
            hatch.BackgroundColor is null ? string.Empty : ColorSignature(hatch.BackgroundColor),
            hatch.Transparency.Signature);
    }

    private static string SampleSignature(LayerDisplayStyle style, HatchSample? hatch, SymbolSample? symbol) =>
        symbol is not null ? symbol.RenderIdentity : StyleSignature(style) + "|" + HatchSignature(hatch);

    private static string NormalizedPrimitiveIdentity(Curve curve, Transaction tr)
    {
        if (curve is not (Line or Circle or Arc or Polyline or Ellipse or Spline)) return PrimitiveSymbolIdentity(curve, tr);
        var bounds = curve.GeometricExtents;
        double size = Math.Max(bounds.MaxPoint.X - bounds.MinPoint.X, bounds.MaxPoint.Y - bounds.MinPoint.Y);
        if (size < 1e-12) return PrimitiveSymbolIdentity(curve, tr);
        using var copy = (Curve)curve.Clone();
        copy.TransformBy(Matrix3d.Scaling(1 / size, bounds.MinPoint));
        return PrimitiveSymbolIdentity(copy, tr);
    }

    private static string PrimitiveSymbolIdentity(Curve curve, Transaction tr)
    {
        var origin = curve.GeometricExtents.MinPoint;
        // vertices meten, ook bij een dubbele sluitvertex zonder segmentlengte
        var points = curve is Polyline poly
            ? Enumerable.Range(0, poly.NumberOfVertices).Select(i =>
                PointSignature(poly.GetPoint3dAt(i) - origin) + ":" + NumberSignature(poly.GetBulgeAt(i)))
            : Enumerable.Range(0, 65).Select(i => PointSignature(
                (i == 0 ? curve.StartPoint : i == 64 ? curve.EndPoint
                    : curve.GetPointAtParameter(curve.StartParam + (curve.EndParam - curve.StartParam) * i / 64)) - origin));
        string widths = curve is Polyline polyline ? string.Join(";", Enumerable.Range(0, polyline.NumberOfVertices)
            .Select(i => NumberSignature(polyline.GetStartWidthAt(i)) + ":" + NumberSignature(polyline.GetEndWidthAt(i)))) : string.Empty;
        if (curve is Polyline2d polyline2d)
            widths = string.Join(";", polyline2d.Cast<object>().Select(i => i is Vertex2d vertex ? vertex : (Vertex2d)tr.GetObject((ObjectId)i, OpenMode.ForRead))
                .Select(v => NumberSignature(v.StartWidth) + ":" + NumberSignature(v.EndWidth)));
        string shape = curve.GetType().Name + "|" + curve.Closed + "|" + widths + "|" + string.Join(";", points);
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(shape)));
    }

    private static string NormalizedBlockIdentity(ObjectId id, Database db, Transaction tr,
        LayerDisplayStyle parent, LayerDisplayStyle parentLayer, bool includeInvisible, SourceViewport? viewport = null)
    {
        var entities = ((BlockTableRecord)tr.GetObject(id, OpenMode.ForRead)).Cast<ObjectId>()
            .Select(item => tr.GetObject(item, OpenMode.ForRead)).OfType<Entity>().Where(entity =>
            {
                var layer = (LayerTableRecord)tr.GetObject(entity.LayerId, OpenMode.ForRead);
                return viewport?.Frozen(entity.LayerId) != true && layer.IsPlottable && (includeInvisible || IsBlockPartVisible(entity, layer));
            }).ToArray();
        // oorspronkelijke sleutel bij onvergelijkbare geometrie
        if (entities.Length == 0 || entities.Any(e => e is not (Line or Circle or Arc or Polyline or Ellipse or Spline or DBText or MText or Hatch { IsSolidFill: true })))
            return "";
        var bounds = new Extents3d();
        foreach (var entity in entities)
        {
            if (!TryGetExtents(entity, out var min, out var max)) return "";
            bounds.AddExtents(new Extents3d(min, max));
        }
        double size = Math.Max(bounds.MaxPoint.X - bounds.MinPoint.X, bounds.MaxPoint.Y - bounds.MinPoint.Y);
        if (size < 1e-12) return "";
        var transform = Matrix3d.Scaling(1 / size, Point3d.Origin) * Matrix3d.Displacement(Point3d.Origin - bounds.MinPoint);
        var parts = new List<string>();
        foreach (var entity in entities)
        {
            using var copy = (Entity)entity.Clone();
            LegendBuilder.TransformPlanarSymbol(copy, transform);
            if (copy is Hatch { IsSolidFill: true } solid)
            {
                solid.PatternScale = 1;
                solid.PatternAngle = 0;
                solid.PatternSpace = 1;
                solid.PatternDouble = false;
            }
            parts.Add(SymbolEntitySignature(copy, db, tr, new HashSet<ObjectId>(), 0, parent, parentLayer, includeInvisible, viewport));
        }
        parts.Sort(StringComparer.Ordinal);
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(string.Join("\n", parts))));
    }

    private static string SymbolDefinitionIdentity(ObjectId definitionId, Database host, Transaction tr, LayerDisplayStyle parent, LayerDisplayStyle parentLayer, bool includeInvisible, SourceViewport? viewport = null)
    {
        string content = BlockContentSignature(definitionId, host, tr, new HashSet<ObjectId>(), 0, parent, parentLayer, includeInvisible, viewport);
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(content)));
    }

    private static string AttributeIdentity(BlockReference reference, Transaction tr,
        LayerDisplayStyle parent, LayerDisplayStyle parentLayer, bool includeInvisible, bool omitManholeNumber = false,
        bool genericParcelNumber = false, SourceViewport? viewport = null)
    {
        var parts = new List<string>();
        var inverse = reference.BlockTransform.Inverse();
        foreach (ObjectId id in reference.AttributeCollection)
        {
            var source = (AttributeReference)tr.GetObject(id, OpenMode.ForRead);
            if (omitManholeNumber && SymbolDescription.IsNumberAttribute(source.Tag)) continue;
            if (string.IsNullOrWhiteSpace(source.TextString) || !includeInvisible && (source.Invisible || !source.Visible)) continue;
            string? example = genericParcelNumber ? SymbolDescription.ParcelExample(source.Tag) : null;
            if (example == "") continue;
            using var copy = (AttributeReference)source.Clone();
            LegendBuilder.TransformPlanarSymbol(copy, inverse);
            if (viewport?.Frozen(source.LayerId) == true || !((LayerTableRecord)tr.GetObject(source.LayerId, OpenMode.ForRead)).IsPlottable) continue;
            var layer = EntityLayerStyle(source, tr, parentLayer, viewport?.Appearance == true ? viewport.Id : ObjectId.Null);
            var style = EntityStyle(source, tr, parent, layer);
            using var multiline = source.IsMTextAttribute ? source.MTextAttribute : null;
            if (multiline is not null)
            {
                LegendBuilder.TransformPlanarSymbol(multiline, inverse);
                if (example is not null)
                {
                    multiline.Contents = example;
                    multiline.Attachment = AttachmentPoint.MiddleCenter;
                    multiline.Location = Point3d.Origin;
                }
                parts.Add(source.Tag + ":" + SymbolEntitySignature(multiline, reference.Database, tr,
                    new HashSet<ObjectId>(), 0, parent, parentLayer, includeInvisible, viewport));
            }
            else
            {
                string position = "", alignment = "";
                if (example is null)
                {
                    // uitlijnpunt in plaats van verouderde positie
                    var anchor = copy.HorizontalMode == TextHorizontalMode.TextLeft && copy.VerticalMode == TextVerticalMode.TextBase
                        ? copy.Position : copy.AlignmentPoint;
                    position = PointSignature(anchor);
                    if (copy.HorizontalMode is TextHorizontalMode.TextAlign or TextHorizontalMode.TextFit)
                        position += ":" + PointSignature(copy.Position);
                    alignment = $"{copy.HorizontalMode}:{copy.VerticalMode}:";
                }
                parts.Add($"{source.Tag}:{example ?? source.TextString}:{position}:{PointSignature(copy.Normal)}:"
                    + $"{NumberSignature(copy.Height)}:{NumberSignature(copy.Rotation)}:{NumberSignature(copy.WidthFactor)}:"
                    + $"{NumberSignature(copy.Oblique)}:{alignment}{copy.IsMirroredInX}:{copy.IsMirroredInY}:"
                    + StyleSignature(style) + ":" + TextStyleSignature(copy.TextStyleId, reference.Database, tr));
            }
        }
        if (parts.Count == 0) return string.Empty;
        parts.Sort(StringComparer.Ordinal);
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(string.Join("\n", parts))));
    }

    private static string BlockContentSignature(
        ObjectId definitionId, Database host, Transaction tr, HashSet<ObjectId> path, int depth, LayerDisplayStyle parent, LayerDisplayStyle parentLayer, bool includeInvisible, SourceViewport? viewport = null)
    {
        if (depth > MaxDepth) throw new InvalidOperationException("Symbool is te diep genest.");
        if (!path.Add(definitionId)) return string.Empty;

        try
        {
            var definition = (BlockTableRecord)tr.GetObject(definitionId, OpenMode.ForRead);
            var entities = new List<string>();
            foreach (ObjectId id in definition)
                if (tr.GetObject(id, OpenMode.ForRead) is Entity entity)
                {
                    var layer = (LayerTableRecord)tr.GetObject(entity.LayerId, OpenMode.ForRead);
                    if (viewport?.Frozen(entity.LayerId) == true || !layer.IsPlottable || !includeInvisible && !IsBlockPartVisible(entity, layer)) continue;
                    entities.Add(SymbolEntitySignature(entity, host, tr, path, depth, parent, parentLayer, includeInvisible, viewport));
                }
            entities.Sort(StringComparer.Ordinal);
            return string.Join("\n", entities);
        }
        finally
        {
            path.Remove(definitionId);
        }
    }

    private static string SymbolEntitySignature(
        Entity entity, Database host, Transaction tr, HashSet<ObjectId> path, int depth, LayerDisplayStyle parent, LayerDisplayStyle parentLayer, bool includeInvisible, SourceViewport? viewport = null)
    {
        var layerStyle = EntityLayerStyle(entity, tr, parentLayer, viewport?.Appearance == true ? viewport.Id : ObjectId.Null);
        var style = EntityStyle(entity, tr, parent, layerStyle);
        var parts = new List<string>
        {
            entity.GetType().FullName ?? entity.GetType().Name,
            StyleSignature(style)
        };

        switch (entity)
        {
            case Line line:
                parts.Add($"L:{PointSignature(line.StartPoint)}:{PointSignature(line.EndPoint)}");
                break;
            case Circle circle:
                parts.Add($"C:{PointSignature(circle.Center)}:{NumberSignature(circle.Radius)}:{circle.Normal}");
                break;
            case Arc arc:
                parts.Add($"A:{PointSignature(arc.Center)}:{NumberSignature(arc.Radius)}:"
                    + $"{NumberSignature(arc.StartAngle)}:{NumberSignature(arc.EndAngle)}:{arc.Normal}");
                break;
            case Polyline polyline:
                parts.Add($"P:{polyline.Closed}:{NumberSignature(polyline.Elevation)}:{polyline.Normal}");
                for (int i = 0; i < polyline.NumberOfVertices; i++)
                    parts.Add($"{PointSignature(polyline.GetPoint2dAt(i))}:"
                        + $"{NumberSignature(polyline.GetBulgeAt(i))}:"
                        + $"{NumberSignature(polyline.GetStartWidthAt(i))}:"
                        + $"{NumberSignature(polyline.GetEndWidthAt(i))}");
                break;
            case Polyline2d polyline:
                parts.Add($"P2:{polyline.Closed}:{polyline.PolyType}:{PointSignature(polyline.Normal)}:{NumberSignature(polyline.Thickness)}");
                foreach (ObjectId vertexId in polyline)
                {
                    var vertex = (Vertex2d)tr.GetObject(vertexId, OpenMode.ForRead);
                    parts.Add($"{PointSignature(vertex.Position)}:{NumberSignature(vertex.Bulge)}:"
                        + $"{NumberSignature(vertex.StartWidth)}:{NumberSignature(vertex.EndWidth)}:{vertex.VertexType}");
                }
                break;
            case Polyline3d polyline:
                parts.Add($"P3:{polyline.Closed}:{polyline.PolyType}");
                foreach (ObjectId vertexId in polyline)
                    parts.Add(PointSignature(((PolylineVertex3d)tr.GetObject(vertexId, OpenMode.ForRead)).Position));
                break;
            case Ellipse ellipse:
                parts.Add($"E:{PointSignature(ellipse.Center)}:{PointSignature(ellipse.Normal)}:{PointSignature(ellipse.MajorAxis)}:"
                    + $"{NumberSignature(ellipse.RadiusRatio)}:{NumberSignature(ellipse.StartAngle)}:{NumberSignature(ellipse.EndAngle)}");
                break;
            case Spline spline:
                var nurbs = spline.NurbsData;
                parts.Add($"N:{nurbs.Degree}:{nurbs.Rational}:{nurbs.Closed}:{nurbs.Periodic}");
                parts.Add(string.Join(";", nurbs.GetControlPoints().Cast<Point3d>().Select(PointSignature)));
                parts.Add(string.Join(";", nurbs.GetKnots().Cast<double>().Select(NumberSignature)));
                parts.Add(string.Join(";", nurbs.GetWeights().Cast<double>().Select(NumberSignature)));
                break;
            case DBText text:
                parts.Add($"T:{PointSignature(text.Position)}:{PointSignature(text.AlignmentPoint)}:"
                    + $"{text.TextString}:{NumberSignature(text.Height)}:{NumberSignature(text.Rotation)}:"
                    + $"{NumberSignature(text.WidthFactor)}:{NumberSignature(text.Oblique)}:{text.HorizontalMode}:{text.VerticalMode}:{text.IsMirroredInX}:{text.IsMirroredInY}:"
                    + TextStyleSignature(text.TextStyleId, host, tr));
                break;
            case MText text:
                parts.Add($"MT:{PointSignature(text.Location)}:{text.Contents}:{NumberSignature(text.TextHeight)}:"
                    + $"{NumberSignature(text.Width)}:{NumberSignature(text.Rotation)}:{text.Attachment}:{text.Normal}:"
                    + TextStyleSignature(text.TextStyleId, host, tr));
                break;
            case Hatch hatch:
                parts.Add(ColorSignature(ResolveColor(hatch.BackgroundColor, parent, layerStyle)));
                parts.Add(HatchSample.From(hatch).DefinitionSignature(1));
                parts.Add($"H:{hatch.PatternType}:{hatch.PatternName}:{NumberSignature(hatch.PatternScale)}:"
                    + $"{NumberSignature(hatch.PatternAngle)}:{NumberSignature(hatch.PatternSpace)}:{hatch.PatternDouble}:"
                    + $"{hatch.NumberOfLoops}:{PointSignature(hatch.Normal)}:{NumberSignature(hatch.Elevation)}");
                for (int i = 0; i < hatch.NumberOfLoops; i++)
                {
                    var loop = hatch.GetLoopAt(i);
                    parts.Add(loop.LoopType.ToString());
                    if (loop.IsPolyline)
                        foreach (BulgeVertex vertex in loop.Polyline)
                            parts.Add($"{PointSignature(vertex.Vertex)}:{NumberSignature(vertex.Bulge)}");
                    else
                        foreach (Curve2d edge in loop.Curves)
                            parts.Add(edge.GetType().Name + ":" + string.Join(";", edge.GetSamplePoints(65).Select(PointSignature)));
                }
                break;
            case BlockReference nested:
                var attributes = AttributeIdentity(nested, tr, style, layerStyle, includeInvisible, viewport: viewport);
                if (attributes.Length > 0) parts.Add(attributes);
                parts.Add($"B:{PointSignature(nested.Position)}:"
                    + $"{SymbolTransform.From(nested.BlockTransform).Signature}:"
                    + BlockContentSignature(nested.BlockTableRecord, host, tr, path, depth + 1, style, layerStyle, includeInvisible, viewport));
                break;
            default:
                if (entity is Curve curve)
                    parts.Add($"Q:{NumberSignature(SafeLength(curve))}:"
                        + $"{NumberSignature(curve.Closed ? SafeArea(() => curve.Area) : 0.0)}");
                if (TryGetExtents(entity, out var min, out var max))
                    parts.Add($"E:{PointSignature(min)}:{PointSignature(max)}");
                break;
        }
        return string.Join("|", parts);
    }

    private static string TextStyleSignature(ObjectId styleId, Database host, Transaction hostTransaction)
    {
        if (styleId.IsNull || styleId.Database is not { } source)
            return string.Empty;
        if (source == host)
            return hostTransaction.GetObject(styleId, OpenMode.ForRead) is TextStyleTableRecord style
                ? TextStyleContent(style)
                : string.Empty;
        using var sourceTransaction = source.TransactionManager.StartTransaction();
        var sourceStyle = sourceTransaction.GetObject(styleId, OpenMode.ForRead) as TextStyleTableRecord
            ?? throw new InvalidOperationException("Een symbooldefinitie bevat een ongeldige tekststijl.");
        string name = TextStyleContent(sourceStyle);
        sourceTransaction.Commit();
        return name;
    }

    internal static string TextStyleContent(TextStyleTableRecord style) => string.Join(":",
        style.FileName.ToUpperInvariant(), style.BigFontFileName.ToUpperInvariant(),
        NumberSignature(style.TextSize), NumberSignature(style.XScale), NumberSignature(style.ObliquingAngle),
        style.IsVertical, style.IsShapeFile, style.Font.TypeFace, style.Font.Bold, style.Font.Italic,
        style.FlagBits, style.Font.CharacterSet, style.Font.PitchAndFamily);

    private static string LocalName(string name) => LayerNaming.LocalName(name).Trim();

    private static bool TryGetExtents(Entity entity, out Point3d min, out Point3d max)
    {
        try
        {
            var extents = entity.GeometricExtents;
            min = extents.MinPoint;
            max = extents.MaxPoint;
            return true;
        }
        catch (Autodesk.AutoCAD.Runtime.Exception)
        {
            min = Point3d.Origin;
            max = Point3d.Origin;
            return false;
        }
    }

    private static string PointSignature(Vector3d vector) =>
        $"{NumberSignature(vector.X)},{NumberSignature(vector.Y)},{NumberSignature(vector.Z)}";

    private static string PointSignature(Point3d point) =>
        $"{NumberSignature(point.X)},{NumberSignature(point.Y)},{NumberSignature(point.Z)}";

    private static string PointSignature(Point2d point) =>
        $"{NumberSignature(point.X)},{NumberSignature(point.Y)}";

    private static string NumberSignature(double number) =>
        Math.Round(number, 9, MidpointRounding.AwayFromZero)
            .ToString("0.#########", System.Globalization.CultureInfo.InvariantCulture);
}
