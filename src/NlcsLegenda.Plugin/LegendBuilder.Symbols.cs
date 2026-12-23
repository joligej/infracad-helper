using System.IO;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using NlcsLegenda.Core;

namespace NlcsLegenda.Plugin;

public static partial class LegendBuilder
{
    internal static bool TryInsertSymbol(
        BlockTableRecord btr, Transaction tr, Database db, SymbolImportSession imports, string blockName, string layer,
        SymbolTransform sourceTransform, SymbolSample? sample,
        double centerX, double centerY, double modelPerPaperMm, bool includeInvisible,
        out IReadOnlyList<ObjectId> placed, out string failureReason)
    {
        failureReason = string.Empty;
        placed = Array.Empty<ObjectId>();
        var primitives = new List<ObjectId>();
        var created = new List<ObjectId>();
        try
        {
            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            if (sample?.File is null && sample?.IsPrimitive != true && !bt.Has(blockName))
            {
                failureReason = $"Symboolblok '{blockName}' ontbreekt in de hostdatabase.";
                return false;
            }
            imports.ViewIdentity = sample?.ViewIdentity ?? ObjectId.Null;
            imports.SourceViewportId = sample?.SourceViewportId ?? ObjectId.Null;
            imports.FrozenLayers = sample?.FrozenLayers ?? new HashSet<ObjectId>();
            bool probeOk;
            if (sample is { IsPrimitive: true })
            {
                var primitive = sample.File is { } file ? imports.ImportFileEntity(file, btr.ObjectId)
                    : imports.ImportPrimitive(sample.ReferenceId, btr.ObjectId, sample.SourceXref);
                primitive.XData = null;
                if (sample.InsertionStyle is { } style) ApplyEntityStyle(primitive, style, imports);
                primitives.Add(primitive.ObjectId); created.Add(primitive.ObjectId); probeOk = true;
            }
            else
            {
                var defId = sample?.File is null ? imports.Import(bt[blockName], sample?.SourceXref) : ObjectId.Null;
                // annotatieve vergroting voorkomen door het symbool te ontleden
                primitives = ExplodeToPrimitives(btr, tr, db, imports, layer, defId, created, includeInvisible, sample, out probeOk);
            }
            if (!probeOk || primitives.Count == 0)
            {
                foreach (var id in created.Concat(primitives).Distinct())
                    EraseTemporary(tr, id);
                failureReason = $"Symboolblok '{blockName}' bevat geen omzetbare geometrie.";
                return false;
            }

            for (int i = 0; i < primitives.Count; i++)
            {
                var entity = (Entity)tr.GetObject(primitives[i], OpenMode.ForWrite);
                Entity place = entity is DBText dbText
                    ? SymbolTextToMText(btr, tr, dbText)
                    : entity;
                if (place.ObjectId != entity.ObjectId)
                    created.Add(place.ObjectId);
                primitives[i] = place.ObjectId;
            }

            var transform = sourceTransform.ToMatrix();
            bool uniformInXy = Math.Abs(sourceTransform.XAxis.Length - sourceTransform.YAxis.Length) < 1e-9
                && Math.Abs(sourceTransform.XAxis.DotProduct(sourceTransform.YAxis)) < 1e-9;
            if (!uniformInXy)
            {
                bt.UpgradeOpen();
                var local = new BlockTableRecord { Name = "NLCS_LEGENDA_SYMBOL_" + Guid.NewGuid().ToString("N") };
                var localId = bt.Add(local); tr.AddNewlyCreatedDBObject(local, true);
                using var ids = new ObjectIdCollection(primitives.ToArray());
                local.AssumeOwnershipOf(ids);
                ((DrawOrderTable)tr.GetObject(local.DrawOrderTableId, OpenMode.ForWrite)).SetRelativeDrawOrder(ids);
                foreach (var id in primitives) ((Entity)tr.GetObject(id, OpenMode.ForWrite)).Layer = layer;
                // afzonderlijke bronstappen behouden bij scheefgetrokken symbolen
                var axes = new[] { sourceTransform.XAxis.GetNormal(), sourceTransform.YAxis.GetNormal(), sourceTransform.ZAxis.GetNormal() };
                bool orthogonal = Math.Abs(axes[0].DotProduct(axes[1])) < 1e-9
                    && Math.Abs(axes[0].DotProduct(axes[2])) < 1e-9 && Math.Abs(axes[1].DotProduct(axes[2])) < 1e-9;
                var steps = !orthogonal && sample?.PlacementTransforms is { Count: > 0 } chain ? chain : new[] { sourceTransform };
                for (int index = steps.Count - 1; index >= 0; index--)
                {
                    using var reference = new BlockReference(Point3d.Origin, localId);
                    SetLegendDefaults(reference, db);
                    reference.Layer = layer;
                    reference.BlockTransform = steps[index].ToMatrix();
                    if (index == 0)
                    {
                        var referenceId = AppendEntity(btr, reference); tr.AddNewlyCreatedDBObject(reference, true);
                        created.Add(referenceId);
                        primitives = new List<ObjectId> { referenceId };
                    }
                    else
                    {
                        using var wrapper = new BlockTableRecord { Name = "NLCS_LEGENDA_SYMBOL_" + Guid.NewGuid().ToString("N") };
                        localId = bt.Add(wrapper); tr.AddNewlyCreatedDBObject(wrapper, true);
                        wrapper.AppendEntity(reference); tr.AddNewlyCreatedDBObject(reference, true);
                    }
                }
            }
            else
                foreach (var id in primitives) TransformPlanarSymbol((Entity)tr.GetObject(id, OpenMode.ForWrite), transform);

            double minX = double.MaxValue, minY = double.MaxValue;
            double maxX = double.MinValue, maxY = double.MinValue;
            var measured = primitives.Select(id => tr.GetObject(id, OpenMode.ForRead)).OfType<Entity>()
                .Select(entity => TryEntityExtents(entity, out var lo, out var hi) ? (Extents3d?)new Extents3d(lo, hi) : null)
                .OfType<Extents3d>();
            foreach (var extents in measured)
            {
                minX = Math.Min(minX, extents.MinPoint.X); minY = Math.Min(minY, extents.MinPoint.Y);
                maxX = Math.Max(maxX, extents.MaxPoint.X); maxY = Math.Max(maxY, extents.MaxPoint.Y);
            }

            double extW = maxX - minX;
            double extH = maxY - minY;
            if (extW <= 1e-9 && extH <= 1e-9)
            {
                foreach (var id in created.Concat(primitives).Distinct())
                    EraseTemporary(tr, id);
                failureReason = $"Symboolblok '{blockName}' heeft geen bruikbare extents.";
                return false;
            }

            // modelmaat behouden, behalve bij een expliciete nlcs-schaalvariant
            double fit = sample is null ? modelPerPaperMm
                : sample.SourceScale is > 1 ? modelPerPaperMm * 1000 / sample.SourceScale.Value : 1;

            var center = new Point3d((minX + maxX) / 2.0, (minY + maxY) / 2.0, 0);
            var m = Matrix3d.Displacement(new Vector3d(centerX - center.X, centerY - center.Y, 0))
                    * Matrix3d.Scaling(fit, center);

            foreach (var entity in primitives.Select(id => tr.GetObject(id, OpenMode.ForWrite)).OfType<Entity>())
            {
                entity.TransformBy(m);
                entity.Layer = layer;
            }
            using (var order = new ObjectIdCollection(primitives.ToArray()))
                ((DrawOrderTable)tr.GetObject(btr.DrawOrderTableId, OpenMode.ForWrite)).SetRelativeDrawOrder(order);
            var texts = primitives.Where(id => tr.GetObject(id, OpenMode.ForRead) is MText).ToArray();
            if (texts.Length > 0)
            {
                using var textIds = new ObjectIdCollection(texts);
                ((DrawOrderTable)tr.GetObject(btr.DrawOrderTableId, OpenMode.ForWrite)).MoveToTop(textIds);
            }
            placed = primitives;
            return true;
        }
        catch (Exception ex) when (ex is Autodesk.AutoCAD.Runtime.Exception or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            foreach (var id in created.Concat(primitives).Distinct())
                EraseTemporary(tr, id);
            failureReason = $"Symboolblok '{blockName}' kon niet worden weergegeven: {ex.Message}";
            return false;
        }
    }

    internal static void TransformPlanarSymbol(Entity entity, Matrix3d transform)
    {
        try { entity.TransformBy(transform); }
        catch (Autodesk.AutoCAD.Runtime.Exception ex) when (ex.ErrorStatus == Autodesk.AutoCAD.Runtime.ErrorStatus.CannotScaleNonUniformly && entity.IsPlanar)
        {
            using var plane = entity.GetPlane();
            var normal = plane.Normal.GetNormal();
            var u = normal.GetPerpendicularVector().GetNormal();
            var v = normal.CrossProduct(u).GetNormal();
            var a = u.TransformBy(transform);
            var b = v.TransformBy(transform);
            double scale = a.Length;
            if (scale < 1e-12 || Math.Abs(scale - b.Length) > scale * 1e-9
                || Math.Abs(a.DotProduct(b)) > scale * scale * 1e-9) throw;
            var n = a.CrossProduct(b).GetNormal() * scale;
            entity.TransformBy(Matrix3d.AlignCoordinateSystem(plane.PointOnPlane, u, v, normal,
                plane.PointOnPlane.TransformBy(transform), a, b, n));
        }
    }

    private static bool ShowAttribute(AttributeDefinition attribute, bool hasValues, bool includeInvisible, bool omitNumber)
    {
        if (hasValues && !attribute.Constant) return false;
        if (!includeInvisible && attribute.Invisible) return false;
        return !omitNumber || !SymbolDescription.IsNumberAttribute(attribute.Tag);
    }

    private static List<ObjectId> ExplodeToPrimitives(
        BlockTableRecord btr, Transaction tr, Database db, SymbolImportSession imports, string layer, ObjectId defId,
        List<ObjectId> created, bool includeInvisible, SymbolSample? sample, out bool ok)
    {
        var result = new List<ObjectId>();
        ok = false;
        using var probe = sample?.File is { } file
            ? imports.ResetTransform((BlockReference)imports.ImportFileEntity(file, btr.ObjectId))
            : sample is not null && !sample.ReferenceId.IsNull
            ? imports.ImportReference(sample.ReferenceId, btr.ObjectId, sample.SourceXref)
            : new BlockReference(Point3d.Origin, defId);
        SetLegendDefaults(probe, db);
        probe.Layer = layer;
        if (probe.ObjectId.IsNull)
        {
            AppendEntity(btr, probe);
            tr.AddNewlyCreatedDBObject(probe, true);
        }
        created.Add(probe.ObjectId);
        var insertionLayer = sample?.InsertionLayerStyle ?? DrawingAnalyzer.EntityLayerStyle(probe, tr);
        if (sample?.InsertionStyle is { } insertionStyle) ApplyEntityStyle(probe, insertionStyle, imports);
        var queue = new Stack<(ObjectId Id, LayerDisplayStyle Layer)>();
        queue.Push((probe.ObjectId, insertionLayer));
        int guard = 0;
        while (queue.Count > 0)
        {
            if (++guard > 5000) throw new InvalidOperationException("Het symbool bevat te veel geneste objecten.");
            var (id, inheritedLayer) = queue.Pop();
            var entity = (Entity)tr.GetObject(id, OpenMode.ForWrite);
            if (entity is not BlockReference reference) { result.Add(id); continue; }
            using var transient = new TransientObjects();
            var pieces = transient.Items;
            {
                // xy-maat behouden bij afwijkende z-schaal
                var scale = reference.ScaleFactors;
                var definition = (BlockTableRecord)tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead);
                bool flat = Math.Abs(Math.Abs(scale.X) - Math.Abs(scale.Y)) < 1e-9
                    && Math.Abs(Math.Abs(scale.X) - Math.Abs(scale.Z)) > 1e-9
                    && definition.Cast<ObjectId>().All(child => tr.GetObject(child, OpenMode.ForRead) is Entity e
                        && TryEntityExtents(e, out var low, out var high) && Math.Abs(low.Z) < 1e-9 && Math.Abs(high.Z) < 1e-9);
                if (flat) reference.ScaleFactors = new Scale3d(scale.X, scale.Y, Math.CopySign(Math.Abs(scale.X), scale.Z));
                reference.Explode(pieces);
                var parentStyle = DrawingAnalyzer.EntityStyle(reference, tr, null, inheritedLayer);
                foreach (ObjectId attributeId in reference.AttributeCollection)
                {
                    var attribute = (AttributeReference)tr.GetObject(attributeId, OpenMode.ForWrite);
                    if (sample?.OmitManholeNumber == true && SymbolDescription.IsNumberAttribute(attribute.Tag)) continue;
                    if (string.IsNullOrWhiteSpace(attribute.TextString) || !includeInvisible && (attribute.Invisible || !attribute.Visible)) continue;
                    var attributeLayer = DrawingAnalyzer.EntityLayerStyle(attribute, tr, inheritedLayer, sample?.SourceViewportId ?? ObjectId.Null);
                    var attributeStyle = DrawingAnalyzer.EntityStyle(attribute, tr, parentStyle, attributeLayer);
                    if (!((LayerTableRecord)tr.GetObject(attribute.LayerId, OpenMode.ForRead)).IsPlottable || sample?.FrozenLayers.Contains(attribute.LayerId) == true) continue;
                    using var multiline = attribute.IsMTextAttribute ? attribute.MTextAttribute : null;
                    if (sample?.GenericParcelNumber == true && reference.ObjectId == probe.ObjectId
                        && SymbolDescription.ParcelExample(attribute.Tag) is { } example)
                    {
                        if (example.Length == 0) continue;
                        if (multiline is null) attribute.TextString = example;
                        else multiline.Contents = example;
                    }
                    var text = multiline ?? SymbolTextToMText(btr, tr, attribute);
                    if (multiline is not null)
                    {
                        AppendEntity(btr, text); tr.AddNewlyCreatedDBObject(text, true);
                        attribute.Erase();
                    }
                    ApplyEntityStyle(text, attributeStyle, imports);
                    created.Add(text.ObjectId);
                    result.Add(text.ObjectId);
                }
                var sourceIds = definition.Cast<ObjectId>().ToArray();
                var sourceOrder = ((DrawOrderTable)tr.GetObject(definition.DrawOrderTableId, OpenMode.ForRead)).GetFullDrawOrder(0).Cast<ObjectId>().ToArray();
                var indexes = sourceIds.Select((sourceId, index) => (sourceId, index)).ToDictionary(pair => pair.sourceId, pair => pair.index);
                var ordered = sourceIds.Length == pieces.Count && sourceOrder.Length == sourceIds.Length
                    ? sourceOrder.Select(sourceId => pieces[indexes[sourceId]]) : pieces.Cast<DBObject>();
                var children = new List<(ObjectId Id, LayerDisplayStyle Layer)>();
                bool hasAttributeValues = reference.ObjectId != probe.ObjectId || sample?.File is not null || sample is not null && !sample.ReferenceId.IsNull;
                bool IncludePiece(Entity piece) => piece is not AttributeDefinition attribute
                    || ShowAttribute(attribute, hasAttributeValues, includeInvisible, sample?.OmitManholeNumber == true);

                foreach (var piece in ordered.OfType<Entity>().Where(IncludePiece))
                {
                    if (piece.LinetypeId.Database != db || piece.LayerId.Database != db)
                        throw new InvalidOperationException("Een symboolafhankelijkheid hoort niet bij de hostdatabase.");
                    if (!includeInvisible && !piece.Visible) continue;
                    var pieceLayer = (LayerTableRecord)tr.GetObject(piece.LayerId, OpenMode.ForRead);
                    if (!pieceLayer.IsPlottable || sample?.FrozenLayers.Contains(piece.LayerId) == true) continue;
                    if (!includeInvisible && LayerNaming.LocalName(pieceLayer.Name) != "0" && (pieceLayer.IsOff || pieceLayer.IsFrozen)) continue;
                    piece.Visible = true;
                    var pieceLayerStyle = DrawingAnalyzer.EntityLayerStyle(piece, tr, inheritedLayer, sample?.SourceViewportId ?? ObjectId.Null);
                    var pieceStyle = DrawingAnalyzer.EntityStyle(piece, tr, parentStyle, pieceLayerStyle);
                    if (piece is Hatch hatch) hatch.BackgroundColor = DrawingAnalyzer.ResolveColor(hatch.BackgroundColor, parentStyle, pieceLayerStyle);
                    if (piece.Layer == "0") piece.LayerId = reference.LayerId;
                    ApplyEntityStyle(piece, pieceStyle, imports);
                    AppendEntity(btr, piece);
                    created.Add(piece.ObjectId);
                    tr.AddNewlyCreatedDBObject(piece, true);
                    if (piece is Hatch placedHatch)
                    {
                        placedHatch.Associative = false;
                        placedHatch.RemoveAssociatedObjectIds();
                        placedHatch.EvaluateHatch(true);
                    }
                    children.Add((piece.ObjectId, pieceLayerStyle));
                }
                for (int i = children.Count - 1; i >= 0; i--) queue.Push(children[i]);
            }
            reference.Erase();
        }
        ok = true;
        return result;
    }

    internal static void ApplyEntityStyle(Entity entity, LayerDisplayStyle style, SymbolImportSession imports)
    {
        entity.Color = style.Color;
        entity.LineWeight = style.LineWeight;
        entity.Transparency = style.Transparency.ToAutoCadValue();
        entity.LinetypeId = imports.ResolveLinetype(style);
        entity.LinetypeScale = style.LinetypeScale;
    }

    private static void ValidateHostLinetypeReferences(Database db, Transaction tr, ObjectId blockRecordId)
    {
        var visited = new HashSet<ObjectId>();
        var checkedSymbols = new HashSet<ObjectId>();
        void Check(ObjectId id)
        {
            if (id.IsNull) return;
            if (id.Database != db || id.OriginalDatabase != db)
                throw new InvalidOperationException("Een legenda-afhankelijkheid hoort niet bij de hostdatabase.");
            if (!checkedSymbols.Add(id)) return;
            var value = tr.GetObject(id, OpenMode.ForRead);
            if (value is SymbolTableRecord { IsDependent: true })
                throw new InvalidOperationException("Een legenda bevat nog een xref-afhankelijke definitie.");
            if (value is LayerTableRecord layer) Check(layer.LinetypeObjectId);
            if (value is LinetypeTableRecord type)
                for (int i = 0; i < type.NumDashes; i++) Check(type.ShapeStyleAt(i));
        }
        void Visit(ObjectId id)
        {
            Check(id);
            if (tr.GetObject(id, OpenMode.ForRead) is not Entity entity) return;
            Check(entity.LayerId); Check(entity.LinetypeId); Check(entity.MaterialId); Check(entity.ExtensionDictionary);
            if (entity is MText text) Check(text.TextStyleId);
            if (entity is DBText) throw new InvalidOperationException("Een legenda bevat nog DBText.");
            foreach (ObjectId reactor in entity.GetPersistentReactorIds()) Check(reactor);
            if (entity is Hatch hatch)
                for (int i = 0; i < hatch.NumberOfLoops; i++)
                    foreach (ObjectId boundary in hatch.GetAssociatedObjectIdsAt(i)) Check(boundary);
            if (entity is BlockReference reference && visited.Add(reference.BlockTableRecord))
            {
                Check(reference.BlockTableRecord);
                foreach (ObjectId child in (BlockTableRecord)tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead)) Visit(child);
            }
        }
        foreach (ObjectId id in (BlockTableRecord)tr.GetObject(blockRecordId, OpenMode.ForRead)) Visit(id);
    }
}
