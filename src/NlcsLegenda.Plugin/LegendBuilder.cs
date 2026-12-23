using System.IO;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using NlcsLegenda.Core;
using Color = Autodesk.AutoCAD.Colors.Color;

namespace NlcsLegenda.Plugin;

public static partial class LegendBuilder
{
    private const double SubHeaderHeightRatio = 1.0;
    private const double SubHeaderIndentRatio = 0.15;

    private sealed record PreparedSymbol(IReadOnlyList<ObjectId> Entities, double Width, double Height, bool IsExample = false);

    public static ObjectId BuildBlock(
        Database db, Transaction tr, AnalysisResult analysis, LegendSettings s,
        out int rowCount, out IReadOnlyList<RenderIssue> issues,
        Action<LegendEntry, IReadOnlyList<ObjectId>>? capture = null, double maximumWidth = double.MaxValue)
    {
        rowCount = 0;
        var issueList = new List<RenderIssue>();
        issues = issueList;

        var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForWrite);
        var btrName = "NLCS_LEGENDA_" + Guid.NewGuid().ToString("N");
        var btr = new BlockTableRecord { Name = btrName, Origin = Point3d.Origin };
        var btrId = bt.Add(btr);
        tr.AddNewlyCreatedDBObject(btr, true);

        if (s.DrawSwatchFrame && new[] { s.FrameLayer, s.TextLayer, s.HeaderTextLayer }
            .Any(layer => string.Equals(layer, s.SwatchFrameLayer, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Kies voor de hulpkaders een aparte, niet-plotbare laag.");
        if (!double.IsFinite(s.LineSpacingFactor) || s.LineSpacingFactor < 0.25 || s.LineSpacingFactor > 4)
            throw new InvalidOperationException("De regelhoogte-factor moet tussen 0,25 en 4 liggen.");
        EnsureLayer(tr, db, s.FrameLayer, 7);
        if (s.DrawSwatchFrame)
            EnsureLayer(tr, db, s.SwatchFrameLayer, 40, plottable: false, weight: LineWeight.LineWeight018);
        EnsureLayer(tr, db, s.TextLayer, 7, weight: LineWeight.LineWeight025);
        EnsureLayer(tr, db, s.HeaderTextLayer, 130, weight: LineWeight.LineWeight050);
        var styleId = ResolveTextStyle(tr, db, s.TextStyle);

        double swatchW = s.ToModel(s.SwatchWidthMm);
        double swatchH = s.ToModel(s.SwatchHeightMm);
        double textGap = s.ToModel(s.TextGapMm);
        double textH = s.ToModel(s.TextHeightMm);
        double headerH = s.ToModel(s.HeaderTextHeightMm);
        double subHeaderH = headerH * SubHeaderHeightRatio;
        double titleH = s.ToModel(s.TitleTextHeightMm);
        double margin = s.ToModel(s.BorderMarginMm);
        double colWidth = s.ToModel(s.ColumnWidthMm);

        // werkelijke symboolhoogte reserveren vóór de indeling
        using var imports = new SymbolImportSession(db, tr) { Files = s.SourceFiles };
        var symbols = new Dictionary<LegendEntry, PreparedSymbol>();
        var savedExamples = ExampleLibrary.ReadCatalog(db, tr).ToDictionary(e => e.BlockName, StringComparer.Ordinal);
        var exampleChoices = LegendOrder.AlignChoices(s.ExampleOverrides, analysis.Entries);
        ExampleLibrary? examples = null;
        using (var exampleResources = new ResourceScope())
        {
            foreach (var entry in analysis.Entries)
            {
                if (entry.SampleBlock.Length > 0)
                {
                    if (!bt.Has(entry.SampleBlock)) throw new InvalidOperationException($"Het bewaarde voorbeeld voor '{entry.Description}' ontbreekt.");
                    if (!TryInsertSymbol(btr, tr, db, imports, entry.SampleBlock, "0", SymbolTransform.Identity, null,
                        0, 0, s.RenderScale / entry.SampleScale, true, out var savedIds, out var savedError)) throw new InvalidOperationException(savedError);
                    var box = new Extents3d();
                    foreach (var savedId in savedIds) box.AddExtents(((Entity)tr.GetObject(savedId, OpenMode.ForRead)).GeometricExtents);
                    symbols.Add(entry, new PreparedSymbol(savedIds, box.MaxPoint.X - box.MinPoint.X, box.MaxPoint.Y - box.MinPoint.Y, true));
                    continue;
                }
                string key = LegendOrder.Key(entry);
                bool chosen = exampleChoices.TryGetValue(key, out var name);
                if (!chosen && entry.ManualMergeId.Length > 0
                    && s.ManualMergeGroups.FirstOrDefault(g => g.Id == entry.ManualMergeId) is { } merge)
                    chosen = s.ExampleOverrides.TryGetValue(merge.MainKey, out name);
                if (chosen && string.IsNullOrEmpty(name)) continue;
                if (!chosen && entry.SymbolLayer is { } symbolLayer && analysis.SymbolSamples.ContainsKey(symbolLayer))
                    continue;
                LegendExample? example = null;
                ObjectId exampleId = ObjectId.Null;
                bool hasSaved = chosen && savedExamples.TryGetValue(name!, out var stored)
                    && bt.Has(ExampleLibrary.StoredBlockName(stored));
                if (!string.IsNullOrWhiteSpace(s.ExampleLibraryPath) && (File.Exists(s.ExampleLibraryPath) || !hasSaved))
                {
                    examples ??= exampleResources.Own(new ExampleLibrary(s.ExampleLibraryPath, db, tr));
                    example = chosen ? examples.Examples.FirstOrDefault(e => e.BlockName == name)
                        : LegendExample.Match(examples.Examples, entry, s.Scale);
                    if (example is not null) exampleId = examples.Import(db, tr, example);
                }
                if (example is null && chosen && name is not null && name.StartsWith("NLCS_ROW_", StringComparison.Ordinal) && bt.Has(name))
                {
                    var choice = s.RowChoices.LastOrDefault(c => c.Example == name && c.Matches(entry));
                    if (choice is not null) { example = new LegendExample(name, entry.Description, "Eigen voorbeeld", choice.ExampleScale, Array.Empty<string>()); exampleId = bt[name]; }
                }
                if (example is null && hasSaved)
                {
                    example = savedExamples[name!];
                    exampleId = bt[ExampleLibrary.StoredBlockName(example)];
                }
                if (chosen && example is null) throw new InvalidOperationException($"Het gekozen voorbeeld voor '{entry.Description}' ontbreekt.");
                if (example is null) continue;
                if (!chosen && !ExampleMatchesSource(tr, exampleId, entry, analysis)) continue;
                using var reference = new BlockReference(Point3d.Origin, exampleId)
                { ScaleFactors = new Scale3d(s.RenderScale / example.Scale), Layer = "0" };
                AppendEntity(btr, reference); tr.AddNewlyCreatedDBObject(reference, true);
                double factor = s.RenderScale / example.Scale;
                reference.TransformBy(Matrix3d.Displacement(new Vector3d(-example.AnchorX * factor, -example.AnchorY * factor, 0)));
                var bounds = reference.GeometricExtents;
                symbols.Add(entry, new PreparedSymbol(new[] { reference.ObjectId },
                    2 * Math.Max(Math.Abs(bounds.MinPoint.X), Math.Abs(bounds.MaxPoint.X)),
                    2 * Math.Max(Math.Abs(bounds.MinPoint.Y), Math.Abs(bounds.MaxPoint.Y)), true));
            }
        }
        if (s.InsertSymbolBlocks && analysis.Entries.Any(e => e.IsManual && e.SymbolLayer is not null && e.SymbolBlockName is null))
            throw new InvalidOperationException("Vul bij iedere eigen symboolregel een bloknaam in.");
        if (s.InsertSymbolBlocks)
            foreach (var entry in analysis.Entries.Where(e => !symbols.ContainsKey(e) && e.SymbolLayer is not null && e.SymbolBlockName is not null))
            {
                string layer = entry.SymbolLayer!;
                string name = entry.SymbolBlockName!;
                var renderLayer = ResolveSampleLayer(tr, db, imports, analysis, entry, layer);
                var sample = entry.IsManual ? imports.ManualSymbol(layer, name) : analysis.SymbolSamples.GetValueOrDefault(layer);
                if (!TryInsertSymbol(btr, tr, db, imports, name, renderLayer, sample?.LegendTransform ?? SymbolTransform.Identity,
                    sample, 0, 0, s.ModelUnitsPerPaperMm, s.IncludeInvisibleLayers, out var ids, out var reason))
                    throw new InvalidOperationException($"Symbool '{entry.Description}': {reason}");
                var bounds = new Extents3d();
                foreach (var id in ids)
                {
                    if (!TryEntityExtents((Entity)tr.GetObject(id, OpenMode.ForRead), out var lo, out var hi))
                        throw new InvalidOperationException($"Symbool '{entry.Description}' heeft een onderdeel zonder meetbare afmetingen.");
                    bounds.AddExtents(new Extents3d(lo, hi));
                }
                symbols.Add(entry, new PreparedSymbol(ids, bounds.MaxPoint.X - bounds.MinPoint.X, bounds.MaxPoint.Y - bounds.MinPoint.Y));
            }
        if (s.NormalizeSymbols)
            foreach (var pair in symbols.Where(p => !p.Value.IsExample).ToArray())
            {
                var symbol = pair.Value;
                double factor = Math.Min(swatchW / Math.Max(symbol.Width, 1e-12), swatchH / Math.Max(symbol.Height, 1e-12));
                foreach (var id in symbol.Entities)
                    TransformPlanarSymbol((Entity)tr.GetObject(id, OpenMode.ForWrite), Matrix3d.Scaling(factor, Point3d.Origin));
                symbols[pair.Key] = symbol with { Width = symbol.Width * factor, Height = symbol.Height * factor };
            }
        double sampleColumnWidth = Math.Max(swatchW, symbols.Values.Select(v => v.Width).DefaultIfEmpty(0).Max());
        colWidth += sampleColumnWidth - swatchW;
        var layoutSettings = s.Clone();
        layoutSettings.SwatchWidthMm = sampleColumnWidth / s.ModelUnitsPerPaperMm;
        layoutSettings.ColumnWidthMm = colWidth / s.ModelUnitsPerPaperMm;

        double MeasureTextHeight(string text, double width)
        {
            using var mt = CreateDescription(db, s, styleId, text, Math.Max(textH * 3, width - TextBearing(tr, styleId, textH)), maximumWidth < double.MaxValue);
            return mt.ActualHeight;
        }
        double MeasureHeadingHeight(string text, double height)
        {
            using var heading = new MText();
            SetLegendDefaults(heading, db);
            heading.TextStyleId = styleId;
            heading.TextHeight = height;
            heading.Contents = "\\L" + MTextFormat.Escape(text) + "\\l";
            return heading.ActualHeight;
        }
        double extraHeight = 0;
        if (s.MaxLegendHeightMm > 0)
        {
            // notities en schaalbalk meenemen in de beschikbare hoogte
            var existing = btr.Cast<ObjectId>().ToHashSet();
            var emptyLayout = new LegendLayout { Items = Array.Empty<LegendPlacement>(), Columns = 1,
                MinX = 0, MaxX = colWidth, MinY = 0, MaxY = 0 };
            extraHeight = -DrawBelowLegend(btr, tr, s, analysis, emptyLayout, textH, styleId).bottomY;
            foreach (var id in btr.Cast<ObjectId>().Where(id => !existing.Contains(id)).ToArray())
                ((Entity)tr.GetObject(id, OpenMode.ForWrite)).Erase();
            extraHeight += s.DrawBorder ? 2 * margin : 0;
            layoutSettings.MaxLegendHeightMm -= extraHeight / s.ModelUnitsPerPaperMm;
            if (layoutSettings.MaxLegendHeightMm <= 0)
                throw new InvalidOperationException("De maximale hoogte is te klein voor de opmerkingen en schaalbalk. Vergroot de hoogte of zet deze op 0.");
        }
        LegendLayout layout;
        for (int attempt = 0; ; attempt++)
        {
            layout = LegendLayoutEngine.Compute(analysis.Entries, layoutSettings, MeasureTextHeight,
                entry => symbols.TryGetValue(entry, out var symbol) ? symbol.Height : 0, MeasureHeadingHeight);
            double borderWidth = s.DrawBorder ? 2 * margin : 0;
            if (layout.Width + borderWidth <= maximumWidth + 1e-8) break;
            double available = (maximumWidth - borderWidth - (layout.Columns - 1) * s.ToModel(s.ColumnGapMm)) / layout.Columns;
            double minimum = sampleColumnWidth + textGap + textH * 3 + (s.IncludeQuantities ? s.ToModel(s.QuantityColumnWidthMm) : 0);
            if (attempt >= 6 || available < minimum || available >= colWidth - 1e-8)
                throw new InvalidOperationException($"De regels passen niet leesbaar binnen het bestaande legendavenster ({layout.Columns} kolommen, voorbeeldbreedte {sampleColumnWidth / s.ModelUnitsPerPaperMm:0.#} mm, beschikbaar {maximumWidth / s.ModelUnitsPerPaperMm:0.#} mm). Vergroot het venster of pas de indeling aan; de vorige legenda blijft staan.");
            colWidth = available;
            layoutSettings.ColumnWidthMm = colWidth / s.ModelUnitsPerPaperMm;
        }
        if (s.MaxLegendHeightMm > 0 && layout.Height + extraHeight > s.ToModel(s.MaxLegendHeightMm) + 1e-8)
            throw new InvalidOperationException("Een regel past niet binnen de maximale legendahoogte. Vergroot de hoogte of zet deze op 0.");
        foreach (var item in layout.Items)
        {
            switch (item.Kind)
            {
                case LegendItemKind.Title:
                    AddText(btr, tr, item.Text, new Point3d(item.X, item.YTop - titleH, 0),
                        titleH, s.HeaderTextLayer, styleId, underline: true);
                    break;

                case LegendItemKind.Header:
                    AddText(btr, tr, item.Text, new Point3d(item.X, item.YTop - headerH, 0),
                        headerH, s.TextLayer, styleId, underline: true);
                    break;

                case LegendItemKind.SubHeader:
                    AddText(btr, tr, item.Text, new Point3d(item.X + swatchW * SubHeaderIndentRatio, item.YTop - subHeaderH, 0),
                        subHeaderH, s.TextLayer, styleId, underline: true);
                    break;

                case LegendItemKind.Entry:
                    try
                    {
                        DrawEntry(btr, tr, db, imports, item, analysis, s,
                            swatchW, swatchH, textGap, textH, colWidth, styleId, sampleColumnWidth,
                            symbols.GetValueOrDefault(item.Entry!), capture, maximumWidth < double.MaxValue);
                        rowCount++;
                    }
                    catch (Exception ex) when (!ExceptionSafety.IsFatal(ex))
                    {
                        throw new InvalidOperationException(
                            $"Legenda niet gewijzigd: '{item.Entry!.Description}' ({item.Entry.PrimaryLayer}) kon niet worden getekend.", ex);
                    }
                    break;
            }
        }

        var (bottomY, rightX) = DrawBelowLegend(btr, tr, s, analysis, layout, textH, styleId);

        if (s.DrawBorder)
        {
            double borderRight = Math.Max(layout.MaxX, rightX);
            var border = MakeRectangle(btr.Database,
                layout.MinX - margin, bottomY - margin,
                (borderRight - layout.MinX) + 2 * margin, (layout.MaxY - bottomY) + 2 * margin, s.FrameLayer);
            AppendEntity(btr, border);
            tr.AddNewlyCreatedDBObject(border, true);
        }

        if (!btr.Cast<ObjectId>().Any())
        {
            const string emptyLayer = "X-XX-AL-LEGENDA-LEEG-G";
            EnsureLayer(tr, db, emptyLayer, 8, plottable: false);
            AddText(btr, tr, "Lege legenda", new Point3d(0, -textH, 0), textH, emptyLayer, styleId);
        }
        ValidateHostLinetypeReferences(db, tr, btrId);
        return btrId;
    }

    private static List<string> BuildFooterLines(LegendSettings s, AnalysisResult analysis)
    {
        var lines = new List<string>();
        if (s.IncludeFooter)
        {
            var footer = s.FormatScale();
            if (s.IncludeDate)
                footer += "   " + s.FormatDate(DateTime.Now);
            lines.Add(footer);
        }
        if (s.IncludeTotalsRow)
        {
            var nl = System.Globalization.CultureInfo.GetCultureInfo("nl-NL");
            string fmt = "N" + Math.Max(0, s.QuantityDecimals);
            int count = analysis.Entries.Sum(e => e.Metric.Count);
            double length = analysis.Entries.Sum(e => e.Metric.Length);
            double area = analysis.Entries.Sum(e => e.Metric.Area);
            string areaText = analysis.Entries.Any(e => e.Metric.HasUnknownArea) ? "?" : area.ToString(fmt, nl);
            lines.Add($"{s.TotalsPrefix} {count} {s.UnitCount}, " +
                      $"{length.ToString(fmt, nl)} {s.UnitLength}, " +
                      $"{areaText} {s.UnitArea}");
        }
        return lines;
    }

    private static (double bottomY, double rightX) DrawBelowLegend(
        BlockTableRecord btr, Transaction tr, LegendSettings s, AnalysisResult analysis,
        LegendLayout layout, double textH, ObjectId styleId)
    {
        double left = layout.MinX;
        double right = layout.MaxX;
        double pad = textH * 1.1;
        double y = layout.MinY;
        double rightX = right;

        if (s.IncludeRemarks && !string.IsNullOrWhiteSpace(s.RemarksText))
        {
            y -= s.ToModel(s.HeaderSpacingMm);
            double widthModel = Math.Min(s.ToModel(s.RemarksWidthMm), right - left);
            y = DrawRemarks(btr, tr, s, left, y, textH, widthModel, styleId);
        }

        if (s.IncludeScaleBar)
        {
            y -= pad;
            (y, var barRight) = DrawScaleBar(btr, tr, s, left, y, textH, styleId);
            rightX = Math.Max(rightX, barRight);
        }

        foreach (var line in BuildFooterLines(s, analysis))
        {
            double height = s.ToModel(1.8);
            y -= s.ToModel(0.5) + height;
            var footer = AddText(btr, tr, line, new Point3d(left, y, 0), height, s.TextLayer, styleId);
            y = Math.Min(y, footer.Location.Y - footer.ActualHeight);
        }

        return (y, rightX);
    }

    private static (double bottomY, double rightX) DrawScaleBar(
        BlockTableRecord btr, Transaction tr, LegendSettings s, double left, double top,
        double textH, ObjectId styleId)
    {
        int segments = Math.Max(1, s.ScaleBarSegments);
        double segMeters = s.ScaleBarSegmentMeters > 0
            ? s.ScaleBarSegmentMeters
            : 10.0 * s.Scale / 1000.0;
        if (segMeters <= 0)
            segMeters = 1.0;

        double barH = s.ToModel(s.ScaleBarHeightMm);
        double labelH = s.ToModel(1.8);
        double barBottom = top - barH - s.ToModel(1.0) - labelH;
        double segmentWidth = segMeters * s.RenderScale / s.Scale;
        double barWidth = segmentWidth * segments;

        var frame = MakeRectangle(btr.Database, left, barBottom, barWidth, barH, s.FrameLayer);
        AppendEntity(btr, frame);
        tr.AddNewlyCreatedDBObject(frame, true);

        for (int i = 0; i < segments; i++)
        {
            double x0 = left + i * segmentWidth;
            var seg = MakeRectangle(btr.Database, x0, barBottom + (i % 2 == 0 ? barH / 2 : 0), segmentWidth, barH / 2, s.FrameLayer);
            var segId = AppendEntity(btr, seg);
            tr.AddNewlyCreatedDBObject(seg, true);
            AddSolidFill(btr, tr, segId, s.FrameLayer);
        }

        double labelY = barBottom + barH + s.ToModel(1.0);
        var nl = System.Globalization.CultureInfo.GetCultureInfo("nl-NL");
        for (int i = 0; i <= segments; i++)
        {
            double meters = i * segMeters;
            string label = i == segments
                ? $"{meters.ToString("0.##", nl)}{s.UnitLength}"
                : meters.ToString("0.##", nl);
            AddTextCentered(btr, tr, label, new Point3d(left + i * segmentWidth, labelY, 0), labelH, s.TextLayer, styleId);
        }

        return (barBottom, left + barWidth);
    }

    private static bool ExampleMatchesSource(Transaction tr, ObjectId blockId, LegendEntry entry, AnalysisResult analysis)
    {
        var line = LegendComposition.IsSourceLine(entry) ? analysis.LayerStyles.GetValueOrDefault(entry.PrimaryLayer) : null;
        var expected = entry.LayersByType.Values.Where(analysis.LayerStyles.ContainsKey)
            .Select(k => DrawingAnalyzer.ColorSignature(analysis.LayerStyles[k].Color)).ToHashSet();
        void AddBackground(HashSet<string> colors, Color? color)
        {
            if (color is not null && (color.ColorMethod == ColorMethod.ByColor
                || color.ColorMethod == ColorMethod.ByAci && color.ColorIndex is >= 1 and <= 255))
                colors.Add(DrawingAnalyzer.ColorSignature(color));
        }
        foreach (var sample in entry.LayersByType.Values.Where(analysis.HatchSamples.ContainsKey).Select(k => analysis.HatchSamples[k]).Where(sample => !sample.IsSolid))
            AddBackground(expected, sample.BackgroundColor);
        if (expected.Count == 0) return true;
        var actual = new HashSet<string>();
        var path = new HashSet<ObjectId>();
        bool Read(ObjectId id, LayerDisplayStyle? parent, LayerDisplayStyle? parentLayer)
        {
            if (path.Count >= 16 || !path.Add(id)) return false;
            try
            {
                foreach (ObjectId child in (BlockTableRecord)tr.GetObject(id, OpenMode.ForRead))
                {
                    if (tr.GetObject(child, OpenMode.ForRead) is not Entity entity || !entity.Visible || entity is DBText or MText or AttributeDefinition) continue;
                    var layer = DrawingAnalyzer.EntityLayerStyle(entity, tr, parentLayer);
                    var style = DrawingAnalyzer.EntityStyle(entity, tr, parent, layer);
                    if (entity is BlockReference reference)
                    {
                        if (!Read(reference.BlockTableRecord, style, layer)) return false;
                    }
                    else
                    {
                        if (line is not null && (ManagedLegendExamples.Display(style) != ManagedLegendExamples.Display(line)
                            || Math.Abs(style.PolylineWidth - line.PolylineWidth) > 1e-9
                            || line.LinetypeIdentity != "Continuous" && Math.Abs(style.LinetypeScale - line.LinetypeScale) > 1e-9))
                            return false;
                        actual.Add(DrawingAnalyzer.ColorSignature(style.Color));
                        if (entity is Hatch { IsSolidFill: false } hatch)
                            AddBackground(actual, DrawingAnalyzer.ResolveColor(hatch.BackgroundColor, parent, layer));
                    }
                }
                return true;
            }
            finally { path.Remove(id); }
        }
        return Read(blockId, null, null) && actual.SetEquals(expected);
    }

    private static double DrawRemarks(
        BlockTableRecord btr, Transaction tr, LegendSettings s, double left, double top,
        double textH, double widthModel, ObjectId styleId)
    {
        double y = top;
        if (!string.IsNullOrWhiteSpace(s.RemarksTitle))
        {
            double titleH = s.ToModel(s.TitleTextHeightMm);
            y -= titleH;
            var heading = AddText(btr, tr, s.RemarksTitle, new Point3d(left, y, 0), titleH, s.HeaderTextLayer, styleId, underline: true);
            y = Math.Min(y - (s.ToModel(s.HeaderSpacingMm) - textH),
                heading.GeometricExtents.MinPoint.Y - textH * 0.3);
        }

        using var mt = new MText();
        SetLegendDefaults(mt, btr.Database);
        mt.Layer = s.TextLayer;
        if (!styleId.IsNull)
            mt.TextStyleId = styleId;
        mt.TextHeight = textH;
        mt.Width = Math.Max(widthModel, textH * 4);
        mt.Attachment = AttachmentPoint.TopLeft;
        mt.Location = new Point3d(left + TextBearing(tr, styleId, textH), y, 0);
        // alinea-inspringing ten opzichte van de teksthoogte
        mt.Contents = (s.RemarksText.StartsWith("-\t", StringComparison.Ordinal) ? "\\pxi-2,l2;" : string.Empty)
            + MTextFormat.Escape(s.RemarksText);
        AppendEntity(btr, mt);
        tr.AddNewlyCreatedDBObject(mt, true);

        return y - mt.ActualHeight;
    }

    private static void DrawEntry(
        BlockTableRecord btr, Transaction tr, Database db, SymbolImportSession imports, LegendPlacement item, AnalysisResult analysis,
        LegendSettings s, double swatchW, double swatchH, double textGap, double textH,
        double colWidth, ObjectId styleId, double sampleColumnWidth, PreparedSymbol? prepared,
        Action<LegendEntry, IReadOnlyList<ObjectId>>? capture, bool fitWindow)
    {
        var entry = item.Entry!;
        double x = item.X;
        double top = item.YTop;
        double midY = top - item.RowHeight / 2.0;
        double bottom = midY - swatchH / 2.0;
        double sampleX = x + (sampleColumnWidth - swatchW) / 2;

        var rowEntities = new List<ObjectId>();
        var renderLayers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (prepared?.IsExample != true)
        {
            foreach (var layer in entry.LayersByType.Values.Distinct(StringComparer.OrdinalIgnoreCase))
                renderLayers[layer] = ResolveSampleLayer(tr, db, imports, analysis, entry, layer);
        }

        // tekenvolgorde: vlak, vulling, arcering, lijn, symbool
        if (prepared?.IsExample != true && entry.VlakLayer is { } vlakLayer)
        {
            var area = MakeRectangle(btr.Database, sampleX, bottom, swatchW, swatchH, renderLayers[vlakLayer]);
            rowEntities.Add(AppendEntity(btr, area));
            tr.AddNewlyCreatedDBObject(area, true);
        }

        if (prepared?.IsExample != true && entry.FillLayer is { } fillLayer)
        {
            var fillBoundary = MakeRectangle(btr.Database, sampleX, bottom, swatchW, swatchH, renderLayers[fillLayer]);
            var fillId = AppendEntity(btr, fillBoundary);
            tr.AddNewlyCreatedDBObject(fillBoundary, true);
            rowEntities.Add(fillId);
            rowEntities.Add(AddSolidFill(btr, tr, fillId, renderLayers[fillLayer]));
        }

        if (prepared?.IsExample != true && entry.HatchLayer is { } hatchLayer)
        {
            var pattern = entry.ManualHatchPattern ?? "SOLID";
            var sample = entry.IsManual ? new HatchSample {
                PatternName = pattern, PatternType = HatchPatternType.PreDefined,
                Transparency = new TransparencyValue(TransparencyMethod.ByLayer, 255),
                IsSolid = pattern.Equals("SOLID", StringComparison.OrdinalIgnoreCase)
            } : analysis.HatchSamples.GetValueOrDefault(hatchLayer);
            rowEntities.Add(AddHatch(btr, tr, imports, sampleX, bottom, swatchW, swatchH, renderLayers[hatchLayer], sample,
                s.HatchScaleFactor * (sample?.ScaleForLegend(s.RenderScale) ?? 1)));
        }

        if (prepared?.IsExample != true && entry.GeometryLayer is { } geoLayer)
        {
            var band = SeparationBandProfile.For(entry);
            void AddLine(double offsetMm, bool edge)
            {
                using var line = new Polyline();
                SetLegendDefaults(line, db);
                double y = midY + s.ToModel(offsetMm);
                bool bandDirection = band is not null;
                line.AddVertexAt(0, new Point2d(sampleX + (bandDirection ? swatchW : 0), y), 0, 0, 0);
                line.AddVertexAt(1, new Point2d(sampleX + (bandDirection ? 0 : swatchW), y), 0, 0, 0);
                line.Layer = renderLayers[geoLayer];
                if (band is null && analysis.LayerStyles.TryGetValue(geoLayer, out var sourceStyle))
                    line.ConstantWidth = sourceStyle.PolylineWidth;
                if (edge)
                {
                    var style = new LayerDisplayStyle
                    {
                        Color = Color.FromColorIndex(ColorMethod.ByAci, 210),
                        LineWeight = LineWeight.LineWeight035,
                        Linetype = "Continuous", LinetypeIdentity = "Continuous"
                    };
                    line.Layer = EnsureStyledLayer(tr, db, imports, "NLCS_LEGENDA_KANTVERHARDING", style);
                    line.Color = style.Color;
                    line.LineWeight = style.LineWeight;
                    line.LinetypeId = imports.ResolveLinetype(style);
                }
                rowEntities.Add(AppendEntity(btr, line));
                tr.AddNewlyCreatedDBObject(line, true);
            }
            if (band is not null)
            {
                AddLine(-band.OuterOffsetMm, true);
                AddLine(-band.InnerOffsetMm, false);
                AddLine(band.InnerOffsetMm, false);
                AddLine(band.OuterOffsetMm, true);
            }
            else AddLine(0, false);
        }

        if (prepared is not null)
        {
            var move = Matrix3d.Displacement(new Vector3d(x + sampleColumnWidth / 2, midY, 0));
            foreach (var id in prepared.Entities)
            {
                ((Entity)tr.GetObject(id, OpenMode.ForWrite)).TransformBy(move);
                rowEntities.Add(id);
            }
        }

        if (!entry.IsManual)
            foreach (var entity in rowEntities.Select(id => tr.GetObject(id, OpenMode.ForWrite)).OfType<Entity>())
                foreach (var style in renderLayers.Where(layer => layer.Key != entry.SymbolLayer && entity.Layer == layer.Value)
                    .Select(layer => analysis.LayerStyles.GetValueOrDefault(layer.Key)).OfType<LayerDisplayStyle>())
                    ApplyEntityStyle(entity, style, imports);

        capture?.Invoke(entry, rowEntities);

        bool lightSample = s.OutlineLightSamples && entry.LayersByType.Values
            .Where(analysis.LayerStyles.ContainsKey).Select(k => analysis.LayerStyles[k].Color)
            .Any(color => (color.ColorMethod != ColorMethod.ByAci || color.ColorIndex != 7) && color.Red > 225 && color.Green > 225 && color.Blue > 225);
        if (s.DrawSwatchFrame || lightSample)
        {
            string frameLayer = s.SwatchFrameLayer;
            if (lightSample)
            {
                frameLayer = "NLCS_LEGENDA_LICHT_KADER";
                EnsureLayer(tr, db, frameLayer, 7, weight: LineWeight.LineWeight013);
            }
            double frameHeight = Math.Max(swatchH, prepared?.Height ?? 0);
            double frameWidth = Math.Max(swatchW, prepared?.Width ?? 0);
            var frame = MakeRectangle(btr.Database, x + (sampleColumnWidth - frameWidth) / 2,
                midY - frameHeight / 2, frameWidth, frameHeight, frameLayer);
            rowEntities.Add(AppendEntity(btr, frame));
            tr.AddNewlyCreatedDBObject(frame, true);
        }

        if (s.IncludeText && !string.IsNullOrWhiteSpace(entry.Description))
        {
            double textColWidth = colWidth - sampleColumnWidth - textGap - TextBearing(tr, styleId, textH)
                - (s.IncludeQuantities ? s.ToModel(s.QuantityColumnWidthMm) : 0.0);
            if (textColWidth < textH * 3)
                textColWidth = textH * 3;

            var mt = CreateDescription(db, s, styleId, entry.DisplayDescription, textColWidth, fitWindow);
            // gelijke basislijn met en zonder onderlengte
            mt.Attachment = AttachmentPoint.TopLeft;
            mt.Location = new Point3d(x + sampleColumnWidth + textGap + TextBearing(tr, styleId, textH),
                midY + Math.Max(textH * (1 - TemplateDefaults.TextBaselineOffsetRatio), mt.ActualHeight / 2), 0);
            rowEntities.Add(AppendEntity(btr, mt));
            tr.AddNewlyCreatedDBObject(mt, true);
        }

        if (s.IncludeQuantities)
        {
            var quantity = entry.QuantityText(s.QuantityDecimals, s.UnitArea, s.UnitLength, s.UnitCount);
            if (!string.IsNullOrEmpty(quantity))
            {
                var quantityText = AddTextRight(btr, tr, quantity,
                    new Point3d(x + colWidth, midY - textH * 0.5, 0), textH, s.TextLayer, styleId);
                rowEntities.Add(quantityText.ObjectId);
            }
        }
        LegendManagement.TagRow(db, tr, rowEntities, entry);
    }

    private static MText CreateDescription(Database db, LegendSettings s, ObjectId styleId,
        string text, double width, bool fitWindow = false)
    {
        var mt = new MText();
        SetLegendDefaults(mt, db);
        mt.Layer = s.TextLayer;
        mt.TextStyleId = styleId;
        mt.TextHeight = s.ToModel(s.TextHeightMm);
        mt.Width = width;
        mt.LineSpacingStyle = LineSpacingStyle.AtLeast;
        mt.LineSpacingFactor = s.LineSpacingFactor;
        mt.Contents = MTextFormat.Escape(text);
        if (mt.ActualWidth > width + 1e-8)
        {
            // te lange woorden binnen de tekstkolom afbreken
            string wrapped = TextWrap.BreakLongWords(text, word =>
            {
                mt.Contents = MTextFormat.Escape(word);
                return mt.ActualWidth <= width + 1e-8;
            });
            mt.Contents = MTextFormat.Escape(wrapped);
        }
        // extra ruimte bij lange alinea’s
        if (Math.Abs(s.LineSpacingFactor - TemplateDefaults.LineSpacingFactor) < 1e-9
            && mt.ActualHeight > mt.TextHeight * (fitWindow ? 1.4 : 3))
            mt.LineSpacingFactor = 1;
        return mt;
    }
}
