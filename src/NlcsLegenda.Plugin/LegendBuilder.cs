using System.IO;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using NlcsLegenda.Core;
using Color = Autodesk.AutoCAD.Colors.Color;

namespace NlcsLegenda.Plugin;

public static class LegendBuilder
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
                if (!chosen && !ExampleColorsMatch(tr, exampleId, entry, analysis)) continue;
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
                string renderLayer;
                if (!entry.IsManual && analysis.LayerStyles.TryGetValue(layer, out var display))
                    renderLayer = EnsureStyledLayer(tr, db, imports, layer, display);
                else renderLayer = ResolveManualLayer(tr, db, imports, layer);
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

    private static bool ExampleColorsMatch(Transaction tr, ObjectId blockId, LegendEntry entry, AnalysisResult analysis)
    {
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
                        actual.Add(DrawingAnalyzer.ColorSignature(style.Color));
                        if (entity is Hatch { IsSolidFill: false } hatch)
                            AddBackground(actual, DrawingAnalyzer.ResolveColor(hatch.BackgroundColor, parent, layer));
                    }
                }
                return true;
            }
            finally { path.Remove(id); }
        }
        // bronkleuren boven een automatisch gekozen bibliotheekvoorbeeld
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
        foreach (var lyr in entry.LayersByType.Values.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (prepared?.IsExample == true) break;
            if (!entry.IsManual && analysis.LayerStyles.TryGetValue(lyr, out var style))
                renderLayers[lyr] = EnsureStyledLayer(tr, db, imports, lyr, style);
            else
            {
                renderLayers[lyr] = ResolveManualLayer(tr, db, imports, lyr);
            }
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
        // templateafstand voor korte labels; leesruimte voor lange alinea's
        if (Math.Abs(s.LineSpacingFactor - TemplateDefaults.LineSpacingFactor) < 1e-9
            && mt.ActualHeight > mt.TextHeight * (fitWindow ? 1.4 : 3))
            mt.LineSpacingFactor = 1;
        return mt;
    }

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

    private static Database OpenXrefSnapshot(Database loaded)
    {
        var snapshot = new Database(false, true);
        try
        {
            snapshot.ReadDwgFile(loaded.Filename, FileOpenMode.OpenForReadAndAllShare, true, string.Empty);
            snapshot.CloseInput(true);
            if (snapshot.FingerprintGuid != loaded.FingerprintGuid || snapshot.VersionGuid != loaded.VersionGuid)
                throw new InvalidOperationException($"Het bronbestand '{Path.GetFileName(loaded.Filename)}' is gewijzigd. Herlaad de xref en probeer opnieuw.");
            return snapshot;
        }
        catch
        {
            snapshot.Dispose();
            throw;
        }
    }

    // bronkopieën alleen hergebruiken binnen één bouwactie
    internal sealed class SymbolImportSession(Database host, Transaction tr) : IDisposable
    {
        private readonly ResourceScope _resources = new();
        public ObjectId ViewIdentity { get; set; }
        public ObjectId SourceViewportId { get; set; }
        public IReadOnlySet<ObjectId> FrozenLayers { get; set; } = new HashSet<ObjectId>();
        private readonly Dictionary<(Database, string, ObjectId), SymbolSnapshot> _sources = new();
        private readonly Dictionary<(ObjectId, string, ObjectId), ObjectId> _definitions = new();
        private readonly List<ObjectId> _importedBlocks = new();

        private readonly Dictionary<string, SymbolSnapshot> _files = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Database> _lineSources = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, ObjectId> _lineTypes = new();

        internal IReadOnlyList<string> Files { get; init; } = Array.Empty<string>();

        private Database? ManualSource(string layer)
        {
            string name = LayerNaming.SourceName(layer);
            if (name.Length == 0 || Files.Count == 0) return null;
            var path = Files.FirstOrDefault(p => Path.GetFileNameWithoutExtension(p).Equals(name, StringComparison.OrdinalIgnoreCase));
            if (path is null) throw new InvalidOperationException($"Kies de bron van de eigen laag '{layer}' opnieuw.");
            if (!_lineSources.TryGetValue(path, out var source))
                _lineSources.Add(path, source = _resources.Own(SourceFile.Open(path)));
            return source;
        }

        internal LayerDisplayStyle? ManualStyle(string name)
        {
            if (ManualSource(name) is not { } source) return null;
            using var read = source.TransactionManager.StartTransaction();
            var layers = (LayerTable)read.GetObject(source.LayerTableId, OpenMode.ForRead);
            string local = LayerNaming.LocalName(name);
            if (!layers.Has(local)) throw new InvalidOperationException($"De eigen bronlaag '{name}' ontbreekt.");
            var layer = (LayerTableRecord)read.GetObject(layers[local], OpenMode.ForRead);
            var style = SourceViewport.LayerStyle(layer, read);
            style.FileLinetype = SourceFile.From(layer.LinetypeObjectId);
            return style;
        }

        internal SymbolSample? ManualSymbol(string layer, string block)
        {
            if (ManualSource(layer) is not { } source) return null;
            using var read = source.TransactionManager.StartTransaction();
            var parents = new List<BlockReference>();
            foreach (var entity in Commands.ExampleEntities(source, read, includeXrefs: false, parents))
            {
                if (entity is not BlockReference br
                    || ((BlockTableRecord)read.GetObject(br.BlockTableRecord, OpenMode.ForRead)).IsFromExternalReference
                    || !br.Layer.Equals(LayerNaming.LocalName(layer), StringComparison.OrdinalIgnoreCase)
                    || !DrawingAnalyzer.BlockName(br, read).Equals(LayerNaming.LocalName(block), StringComparison.OrdinalIgnoreCase)) continue;
                LayerDisplayStyle? parent = null, parentLayer = null;
                foreach (var reference in parents)
                {
                    parentLayer = DrawingAnalyzer.EntityLayerStyle(reference, read, parentLayer);
                    parent = DrawingAnalyzer.EntityStyle(reference, read, parent, parentLayer);
                }
                var layerStyle = DrawingAnalyzer.EntityLayerStyle(br, read, parentLayer);
                var style = DrawingAnalyzer.EntityStyle(br, read, parent, layerStyle);
                var types = (LinetypeTable)read.GetObject(source.LinetypeTableId, OpenMode.ForRead);
                style.FileLinetype = SourceFile.From(types[style.Linetype]);
                layerStyle.FileLinetype = SourceFile.From(types[layerStyle.Linetype]);
                return new SymbolSample(block, "", SymbolTransform.Identity)
                {
                    File = SourceFile.From(br.ObjectId), InsertionLayerStyle = layerStyle, InsertionStyle = style
                };
            }
            throw new InvalidOperationException($"Symbool '{block}' ontbreekt op laag '{layer}'.");
        }

        private SymbolSnapshot FileSnapshot(SourceFile file)
        {
            if (!_files.TryGetValue(file.Path, out var snapshot))
                _files.Add(file.Path, snapshot = _resources.Own(new SymbolSnapshot(file.Open(), file.Path)));
            return snapshot;
        }

        public Entity ImportFileEntity(SourceFile file, ObjectId owner)
        {
            var database = FileSnapshot(file).Database;
            var id = database.GetObjectId(false, new Handle(file.Handle), 0);
            using var ids = new ObjectIdCollection { id };
            using var mapping = new IdMapping();
            database.WblockCloneObjects(ids, owner, mapping, DuplicateRecordCloning.Ignore, false);
            TrackBlocks(mapping);
            return (Entity)tr.GetObject(mapping[id].Value, OpenMode.ForWrite);
        }

        public ObjectId ResolveLinetype(LayerDisplayStyle style)
        {
            var table = (LinetypeTable)tr.GetObject(host.LinetypeTableId, OpenMode.ForRead);
            if (style.LinetypeIdentity == "Continuous" || style.Linetype.Equals("Continuous", StringComparison.OrdinalIgnoreCase)) return table["Continuous"];
            if (style.FileLinetype is { } file)
            {
                if (_lineTypes.TryGetValue(style.LinetypeIdentity, out var existing)) return existing;
                if (!_lineSources.TryGetValue(file.Path, out var source))
                    _lineSources.Add(file.Path, source = _resources.Own(file.Open()));
                using var read = source.TransactionManager.StartTransaction();
                var id = source.GetObjectId(false, new Handle(file.Handle), 0);
                return _lineTypes[style.LinetypeIdentity] = LegendLinetypes.Resolve(host, tr, id, read);
            }
            if (!table.Has(style.Linetype))
                throw new InvalidOperationException($"Linetype '{style.Linetype}' ontbreekt.");
            return LegendLinetypes.Resolve(host, tr, table[style.Linetype]);
        }

        public Hatch CopyHatch(HatchSample sample, ObjectId owner)
        {
            if (sample.File is { } file)
                return CopyPattern(FileSnapshot(file), new Handle(file.Handle), owner);
            var original = sample.SourceId.OriginalDatabase;
            if (original == host) return (Hatch)((Hatch)tr.GetObject(sample.SourceId, OpenMode.ForRead)).Clone();
            string prefix = string.IsNullOrEmpty(sample.SourceXref) ? string.Empty : sample.SourceXref + "|";
            var key = (original, prefix, ViewIdentity);
            if (!_sources.TryGetValue(key, out var snapshot))
                _sources.Add(key, snapshot = _resources.Own(new SymbolSnapshot(OpenXrefSnapshot(original), prefix + ViewIdentity)));
            return CopyPattern(snapshot, sample.SourceId.NonForwardedHandle, owner);
        }

        private Hatch CopyPattern(SymbolSnapshot snapshot, Handle handle, ObjectId owner)
        {
            ObjectId copyId;
            using (var sourceTr = snapshot.Database.TransactionManager.StartTransaction())
            {
                var sourceId = snapshot.Database.GetObjectId(false, handle, 0);
                using var copy = (Hatch)((Hatch)sourceTr.GetObject(sourceId, OpenMode.ForRead)).Clone();
                copy.XData = null;
                var model = (BlockTableRecord)sourceTr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(snapshot.Database), OpenMode.ForWrite);
                copyId = model.AppendEntity(copy); sourceTr.AddNewlyCreatedDBObject(copy, true);
                copy.Associative = false; copy.RemoveAssociatedObjectIds();
                sourceTr.Commit();
            }
            using var ids = new ObjectIdCollection { copyId };
            using var mapping = new IdMapping();
            snapshot.Database.WblockCloneObjects(ids, owner, mapping, DuplicateRecordCloning.Ignore, false);
            return (Hatch)tr.GetObject(mapping[copyId].Value, OpenMode.ForWrite);
        }

        public ObjectId ImportExploded(ObjectId sourceId, string sourceXref)
        {
            ObjectId Explode(Database database, Transaction transaction, ObjectId id)
            {
                var table = (BlockTable)transaction.GetObject(database.BlockTableId, OpenMode.ForWrite);
                using var block = new BlockTableRecord { Name = "NLCS_ROW_" + Guid.NewGuid().ToString("N") };
                table.Add(block); transaction.AddNewlyCreatedDBObject(block, true);
                var previous = HostApplicationServices.WorkingDatabase;
                try
                {
                    HostApplicationServices.WorkingDatabase = database;
                    using var pieces = new TransientObjects(); ((Entity)transaction.GetObject(id, OpenMode.ForRead)).Explode(pieces.Items);
                    foreach (var entity in pieces.Items.Cast<DBObject>().OfType<Entity>())
                    {
                        entity.SetDatabaseDefaults(database);
                        block.AppendEntity(entity); transaction.AddNewlyCreatedDBObject(entity, true);
                    }
                }
                finally { HostApplicationServices.WorkingDatabase = previous; }
                return block.ObjectId;
            }
            if (sourceId.OriginalDatabase == host)
            {
                var local = Explode(host, tr, sourceId); _importedBlocks.Add(local); return local;
            }
            string prefix = sourceXref.Length > 0 ? sourceXref + "|" : "";
            var key = (sourceId.OriginalDatabase, prefix, ViewIdentity);
            if (!_sources.TryGetValue(key, out var snapshot))
                _sources.Add(key, snapshot = _resources.Own(new SymbolSnapshot(OpenXrefSnapshot(sourceId.OriginalDatabase), prefix + ViewIdentity)));
            ObjectId copy;
            using (var sourceTr = snapshot.Database.TransactionManager.StartTransaction())
            {
                var original = snapshot.Database.GetObjectId(false, sourceId.NonForwardedHandle, 0);
                copy = Explode(snapshot.Database, sourceTr, original); sourceTr.Commit();
            }
            using var ids = new ObjectIdCollection { copy }; using var mapping = new IdMapping();
            snapshot.Database.WblockCloneObjects(ids, host.BlockTableId, mapping, DuplicateRecordCloning.Ignore, false);
            TrackBlocks(mapping); return mapping[copy].Value;
        }

        public Entity ImportPrimitive(ObjectId sourceId, ObjectId owner, string sourceXref)
        {
            using var ids = new ObjectIdCollection { sourceId };
            using var mapping = new IdMapping();
            if (sourceId.OriginalDatabase == host)
                host.DeepCloneObjects(ids, owner, mapping, false);
            else
            {
                string prefix = string.IsNullOrEmpty(sourceXref) ? string.Empty : sourceXref + "|";
                var key = (sourceId.OriginalDatabase, prefix, ViewIdentity);
                if (!_sources.TryGetValue(key, out var snapshot))
                    _sources.Add(key, snapshot = _resources.Own(new SymbolSnapshot(OpenXrefSnapshot(sourceId.OriginalDatabase), prefix + ViewIdentity)));
                sourceId = snapshot.Database.GetObjectId(false, sourceId.NonForwardedHandle, 0);
                ids.Clear(); ids.Add(sourceId);
                snapshot.Database.WblockCloneObjects(ids, owner, mapping, DuplicateRecordCloning.Ignore, false);
            }
            TrackBlocks(mapping);
            return (Entity)tr.GetObject(mapping[sourceId].Value, OpenMode.ForWrite);
        }

        public BlockReference ImportReference(ObjectId sourceId, ObjectId owner, string sourceXref)
        {
            using var ids = new ObjectIdCollection { sourceId };
            using var mapping = new IdMapping();
            if (sourceId.OriginalDatabase == host)
                host.DeepCloneObjects(ids, owner, mapping, false);
            else
            {
                var source = (BlockReference)tr.GetObject(sourceId, OpenMode.ForRead);
                Import(source.BlockTableRecord, sourceXref);
                string prefix = string.IsNullOrEmpty(sourceXref) ? string.Empty : sourceXref + "|";
                var snapshot = _sources[(sourceId.OriginalDatabase, prefix, ViewIdentity)];
                var localId = snapshot.Database.GetObjectId(false, sourceId.NonForwardedHandle, 0);
                ids.Clear(); ids.Add(localId);
                snapshot.Database.WblockCloneObjects(ids, owner, mapping, DuplicateRecordCloning.Ignore, false);
                sourceId = localId;
            }
            TrackBlocks(mapping);
            var copy = (BlockReference)tr.GetObject(mapping[sourceId].Value, OpenMode.ForWrite);
            return ResetTransform(copy);
        }

        public BlockReference ResetTransform(BlockReference copy)
        {
            var inverse = copy.BlockTransform.Inverse();
            foreach (ObjectId id in copy.AttributeCollection)
                TransformPlanarSymbol((AttributeReference)tr.GetObject(id, OpenMode.ForWrite), inverse);
            copy.BlockTransform = Matrix3d.Identity;
            return copy;
        }

        public ObjectId Import(ObjectId definitionId, string? sourceXref = null)
        {
            var original = definitionId.OriginalDatabase;
            if (original == host) return definitionId;
            var definition = (BlockTableRecord)tr.GetObject(definitionId, OpenMode.ForRead);
            int separator = definition.Name.LastIndexOf('|');
            string xrefPrefix = sourceXref is null ? (separator >= 0 ? definition.Name[..(separator + 1)] : string.Empty)
                : string.IsNullOrEmpty(sourceXref) ? string.Empty : sourceXref + "|";
            if (_definitions.TryGetValue((definitionId, xrefPrefix, ViewIdentity), out var cached)) return cached;
            var key = (original, xrefPrefix, ViewIdentity);
            if (!_sources.TryGetValue(key, out var snapshot))
                _sources.Add(key, snapshot = _resources.Own(new SymbolSnapshot(OpenXrefSnapshot(original), xrefPrefix + ViewIdentity)));
            // anonieme xref-blokken krijgen in de host een andere naam
            var sourceId = snapshot.Database.GetObjectId(false, definitionId.NonForwardedHandle, 0);
            using var ids = new ObjectIdCollection { sourceId };
            using var mapping = new IdMapping();
            snapshot.Database.WblockCloneObjects(ids, host.BlockTableId, mapping, DuplicateRecordCloning.Ignore, false);
            TrackBlocks(mapping);
            var hostLayers = (LayerTable)tr.GetObject(host.LayerTableId, OpenMode.ForRead);
            foreach (IdPair pair in mapping)
                if (snapshot.OriginalLayers.TryGetValue(pair.Key, out var layerName) && layerName != "0" && hostLayers.Has(xrefPrefix + layerName))
                {
                    var from = (LayerTableRecord)tr.GetObject(hostLayers[xrefPrefix + layerName], OpenMode.ForRead);
                    var to = (LayerTableRecord)tr.GetObject(pair.Value, OpenMode.ForWrite);
                    var style = SourceViewport.LayerStyle(from, tr, SourceViewportId);
                    to.Color = style.Color; to.LineWeight = style.LineWeight; to.Transparency = style.Transparency.ToAutoCadValue();
                    to.IsOff = from.IsOff; to.IsFrozen = from.IsFrozen || FrozenLayers.Contains(from.ObjectId); to.IsPlottable = from.IsPlottable;
                    to.LinetypeObjectId = ResolveLinetype(style);
                }
            var mapped = mapping[sourceId];
            if (mapped.Value.IsNull || mapped.Value.Database != host)
                throw new InvalidOperationException("Het symbool is niet naar de hostdatabase gekopieerd.");

            _definitions.Add((definitionId, xrefPrefix, ViewIdentity), mapped.Value);
            return mapped.Value;
        }

        private void TrackBlocks(IdMapping mapping)
        {
            foreach (IdPair pair in mapping)
                if (pair.IsCloned && pair.Value.ObjectClass.IsDerivedFrom(Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockTableRecord)))
                    && !_importedBlocks.Contains(pair.Value)) _importedBlocks.Add(pair.Value);
        }
        public void Dispose()
        {
            using var resources = _resources;
            {
                for (int pass = 0; pass < _importedBlocks.Count; pass++)
                {
                    bool erased = false;
                    foreach (var block in _importedBlocks.Where(id => !id.IsErased)
                        .Select(id => tr.GetObject(id, OpenMode.ForWrite)).OfType<BlockTableRecord>()
                        .Where(block => block.GetBlockReferenceIds(true, false).Count == 0))
                    { block.Erase(); erased = true; }
                    if (!erased) break;
                }
            }
        }
    }

    private sealed class SymbolSnapshot : IDisposable
    {
        public Database Database { get; }
        public Dictionary<ObjectId, string> OriginalLayers { get; }

        public SymbolSnapshot(Database loaded, string xrefPrefix)
        {
            Database = loaded;
            try
            {
                using var transaction = Database.TransactionManager.StartTransaction();
                // aparte bronruimte voor koppelingen met verschillende laaginstellingen
                string identity = Database.FingerprintGuid + Database.VersionGuid + xrefPrefix;
                string prefix = "NLCS_SRC_" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                    System.Text.Encoding.UTF8.GetBytes(identity)))[..20] + "_";
                var originalLayers = new Dictionary<ObjectId, string>();
                foreach (var tableId in new[] { Database.BlockTableId, Database.LayerTableId, Database.LinetypeTableId, Database.TextStyleTableId })
                    foreach (ObjectId id in (SymbolTable)transaction.GetObject(tableId, OpenMode.ForRead))
                    {
                        var record = (SymbolTableRecord)transaction.GetObject(id, OpenMode.ForRead);
                        if (record.IsDependent || record is BlockTableRecord { IsLayout: true } or BlockTableRecord { IsFromExternalReference: true }) continue;
                        if (record is LayerTableRecord layer)
                        {
                            layer.UpgradeOpen();
                            layer.IsLocked = false;
                            originalLayers[id] = record.Name;
                            if (record.Name == "0") continue;
                        }
                        if (record is LinetypeTableRecord && (record.Name.Equals("ByLayer", StringComparison.OrdinalIgnoreCase)
                            || record.Name.Equals("ByBlock", StringComparison.OrdinalIgnoreCase) || record.Name.Equals("Continuous", StringComparison.OrdinalIgnoreCase))) continue;
                        record.UpgradeOpen();
                        record.Name = prefix + record.Handle;
                    }
                var materials = (DBDictionary)transaction.GetObject(Database.MaterialDictionaryId, OpenMode.ForWrite);
                var materialEntries = new List<(string Key, ObjectId Value)>();
                foreach (DBDictionaryEntry item in materials) materialEntries.Add((item.Key, item.Value));
                var reserved = new HashSet<string>(new[] { "ByLayer", "ByBlock", "Global" }, StringComparer.OrdinalIgnoreCase);
                foreach (var item in materialEntries.Where(item => !reserved.Contains(item.Key)))
                {
                    string name = prefix + item.Value.Handle;
                    materials.SetName(item.Key, name);
                    ((Material)transaction.GetObject(item.Value, OpenMode.ForWrite)).Name = name;
                }

                OriginalLayers = originalLayers;
                transaction.Commit();
            }
            catch { Database.Dispose(); throw; }
        }
        public void Dispose() => Database.Dispose();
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
                foreach (var piece in ordered.OfType<Entity>().Where(piece =>
                    !(piece is AttributeDefinition { Constant: false } && hasAttributeValues)
                    && !(piece is AttributeDefinition number && sample?.OmitManholeNumber == true && SymbolDescription.IsNumberAttribute(number.Tag))
                    && !(piece is AttributeDefinition { Invisible: true } && !includeInvisible)))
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

    // eigen weergavelaag bij afwijkende stijl; bronlaag behouden
    private static string ResolveManualLayer(Transaction tr, Database db, SymbolImportSession imports, string name)
    {
        if (imports.ManualStyle(name) is { } style)
            return EnsureStyledLayer(tr, db, imports, LayerNaming.LocalName(name), style);
        if (!name.Contains('|')) { EnsureLayer(tr, db, name, 7); return name; }
        var layers = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
        if (!layers.Has(name)) throw new InvalidOperationException($"De bronlaag '{name}' ontbreekt. Laad de xref of kies de laag opnieuw.");
        var layer = (LayerTableRecord)tr.GetObject(layers[name], OpenMode.ForRead);
        var linetype = (LinetypeTableRecord)tr.GetObject(layer.LinetypeObjectId, OpenMode.ForRead);
        return EnsureStyledLayer(tr, db, imports, LayerNaming.LocalName(name), new LayerDisplayStyle
        {
            Color = layer.Color, LineWeight = layer.LineWeight,
            Linetype = linetype.Name, LinetypeIdentity = DrawingAnalyzer.LinetypeSignature(layer.LinetypeObjectId, tr),
            Transparency = TransparencyValue.From(layer.Transparency)
        });
    }

    private static string EnsureStyledLayer(Transaction tr, Database db, SymbolImportSession imports, string name, LayerDisplayStyle style)
    {
        var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
        bool nameExists = lt.Has(name);
        if (nameExists)
        {
            var existing = (LayerTableRecord)tr.GetObject(lt[name], OpenMode.ForRead);
            if (LayerMatchesStyle(tr, existing, style))
            {
                existing.UpgradeOpen(); existing.LinetypeObjectId = imports.ResolveLinetype(style);
                return name;
            }
        }

        string styledName = nameExists ? StyledLayerName(name, style) : name;
        for (int collision = 0; lt.Has(styledName); collision++)
        {
            var existing = (LayerTableRecord)tr.GetObject(lt[styledName], OpenMode.ForRead);
            if (LayerMatchesStyle(tr, existing, style))
            {
                existing.UpgradeOpen(); existing.LinetypeObjectId = imports.ResolveLinetype(style);
                return styledName;
            }
            styledName = StyledLayerName(name, style, collision + 1);
        }

        lt.UpgradeOpen();
        var ltr = new LayerTableRecord
        {
            Name = styledName,
            Color = style.Color,
            LineWeight = style.LineWeight
        };
        ltr.LinetypeObjectId = imports.ResolveLinetype(style);
        lt.Add(ltr);
        tr.AddNewlyCreatedDBObject(ltr, true);
        ltr.Transparency = style.Transparency.ToAutoCadValue();
        return styledName;
    }

    private static bool LayerMatchesStyle(Transaction tr, LayerTableRecord layer, LayerDisplayStyle style)
    {
        string linetype = DrawingAnalyzer.LinetypeSignature(layer.LinetypeObjectId, tr);
        string expected = style.LinetypeIdentity.Length > 0 ? style.LinetypeIdentity
            : DrawingAnalyzer.LinetypeSignature(((LinetypeTable)tr.GetObject(layer.Database.LinetypeTableId, OpenMode.ForRead))[style.Linetype], tr);
        return !layer.IsLocked && !layer.IsOff && !layer.IsFrozen && layer.Color.ColorMethod == style.Color.ColorMethod
            && layer.Color.ColorIndex == style.Color.ColorIndex
            && layer.Color.ColorValue.ToArgb() == style.Color.ColorValue.ToArgb()
            && StringComparer.Ordinal.Equals(linetype, expected)
            && layer.LineWeight == style.LineWeight
            && TransparencyValue.From(layer.Transparency).Signature == style.Transparency.Signature;
    }

    private static string StyledLayerName(string name, LayerDisplayStyle style, int collision = 0)
    {
        string key = string.Join("|",
            style.Color.ColorMethod,
            style.Color.ColorIndex.ToString(System.Globalization.CultureInfo.InvariantCulture),
            style.Color.ColorValue.ToArgb().ToString(System.Globalization.CultureInfo.InvariantCulture),
            style.LinetypeIdentity,
            style.LineWeight,
            style.Transparency.Signature);
        string hash = Convert.ToHexString(
            System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(key)))[..12];
        string suffix = $" #R{hash}" + (collision == 0 ? string.Empty : $"_{collision + 1}");
        int prefixLength = Math.Max(1, 255 - suffix.Length);
        string prefix = name.Length <= prefixLength ? name : name[..prefixLength];
        return prefix + suffix;
    }

    private static void EnsureLayer(Transaction tr, Database db, string name, short colorIndex,
        bool plottable = true, LineWeight weight = LineWeight.ByLineWeightDefault)
    {
        var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
        if (lt.Has(name))
        {
            if (!plottable)
            {
                var existing = (LayerTableRecord)tr.GetObject(lt[name], OpenMode.ForRead);
                if (existing.IsPlottable)
                {
                    existing.UpgradeOpen();
                    existing.IsPlottable = false;
                }
            }
            return;
        }
        lt.UpgradeOpen();
        var ltr = new LayerTableRecord
        {
            Name = name,
            Color = Color.FromColorIndex(ColorMethod.ByAci, colorIndex),
            IsPlottable = plottable,
            LineWeight = weight
        };
        lt.Add(ltr);
        tr.AddNewlyCreatedDBObject(ltr, true);
    }

    private static ObjectId ResolveTextStyle(Transaction tr, Database db, string name)
    {
        var tst = (TextStyleTable)tr.GetObject(db.TextStyleTableId, OpenMode.ForRead);
        ObjectId FindHostStyle(string candidate)
        {
            if (string.IsNullOrWhiteSpace(candidate) || !tst.Has(candidate))
                return ObjectId.Null;
            var id = tst[candidate];
            return !id.IsNull && id.Database == db ? id : ObjectId.Null;
        }

        if (!string.IsNullOrWhiteSpace(name))
        {
            var requested = FindHostStyle(name);
            if (!requested.IsNull) return requested;
            throw new InvalidOperationException($"Tekststijl '{name}' ontbreekt in deze tekening. Kies een bestaande stijl of laat de tekststijl leeg voor de templateopmaak.");
        }

        // afwijkende gedeelde stijl behouden; eigen correcte stijl gebruiken
        string styleName = "NLCS-ISO";
        for (int suffix = 0; tst.Has(styleName); suffix++)
        {
            var existing = (TextStyleTableRecord)tr.GetObject(tst[styleName], OpenMode.ForRead);
            if (Path.GetFileName(existing.FileName).Equals("NLCS-ISO.ttf", StringComparison.OrdinalIgnoreCase)
                && Math.Abs(existing.XScale - 1) < 1e-9 && Math.Abs(existing.ObliquingAngle) < 1e-9
                && !existing.IsVertical && existing.FlagBits == 0)
                return existing.ObjectId;
            styleName = "NLCS_LEGENDA_ISO" + (suffix == 0 ? string.Empty : "_" + suffix);
        }

        string font;
        try { font = HostApplicationServices.Current.FindFile("NLCS-ISO.ttf", db, FindFileHint.FontFile); }
        catch (Autodesk.AutoCAD.Runtime.Exception ex)
        {
            throw new InvalidOperationException("Lettertype NLCS-ISO.ttf ontbreekt. Installeer het NLCS-lettertype of kies een beschikbare tekststijl bij Instellingen.", ex);
        }
        tst.UpgradeOpen();
        var created = new TextStyleTableRecord { Name = styleName, FileName = font, TextSize = 0, XScale = 1 };
        var createdId = tst.Add(created);
        tr.AddNewlyCreatedDBObject(created, true);
        return createdId;
    }
}
