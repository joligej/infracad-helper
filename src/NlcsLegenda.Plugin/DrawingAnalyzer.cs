using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using NlcsLegenda.Core;

namespace NlcsLegenda.Plugin;

public sealed class AnalysisResult
{
    internal IReadOnlyList<LegendEntry> Omitted { get; init; } = Array.Empty<LegendEntry>();
    internal string SourceStamp { get; init; } = "";
    internal IReadOnlyList<LegendChange> SelectionNotes { get; set; } = Array.Empty<LegendChange>();
    public IReadOnlySet<string> SuppressedSourceIds { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyList<LegendChange> Coverage { get; init; } = Array.Empty<LegendChange>();
    public AnalysisResult WithEntries(IReadOnlyList<LegendEntry> entries) => new() {
        SelectionNotes = SelectionNotes,
        Omitted = Omitted, SourceStamp = SourceStamp, SuppressedSourceIds = SuppressedSourceIds, Coverage = Coverage, Entries = entries, EntryObjects = EntryObjects, HatchSamples = HatchSamples, SymbolSamples = SymbolSamples,
        LayerStyles = LayerStyles, UsedNlcsLayerCount = UsedNlcsLayerCount, UsedCustomLayerCount = UsedCustomLayerCount,
        DescribedLayerCount = DescribedLayerCount, AttrDescribedLayerCount = AttrDescribedLayerCount, ExcludedNlcsLayerCount = ExcludedNlcsLayerCount };

    public IReadOnlyDictionary<string, IReadOnlySet<ObjectId>> EntryObjects { get; init; } =
        new Dictionary<string, IReadOnlySet<ObjectId>>();

    public IReadOnlyList<LegendEntry> Entries { get; init; } = Array.Empty<LegendEntry>();

    public IReadOnlyDictionary<string, HatchSample> HatchSamples { get; init; } =
        new Dictionary<string, HatchSample>();

    public IReadOnlyDictionary<string, SymbolSample> SymbolSamples { get; init; } =
        new Dictionary<string, SymbolSample>();

    public IReadOnlyDictionary<string, LayerDisplayStyle> LayerStyles { get; init; } =
        new Dictionary<string, LayerDisplayStyle>();

    public int UsedNlcsLayerCount { get; init; }

    public int UsedCustomLayerCount { get; init; }

    public int DescribedLayerCount { get; init; }

    public int AttrDescribedLayerCount { get; init; }

    public int ExcludedNlcsLayerCount { get; init; }
}

public sealed class LayerDisplayStyle
{
    [System.Text.Json.Serialization.JsonInclude]
    internal SourceFile? FileLinetype { get; set; }

    internal void RememberLinetype(Database source, Transaction tr)
    {
        if (FileLinetype is not null || LinetypeIdentity == "Continuous") return;
        var types = (LinetypeTable)tr.GetObject(source.LinetypeTableId, OpenMode.ForRead);
        FileLinetype = SourceFile.From(types[Linetype]);
    }

    public required Autodesk.AutoCAD.Colors.Color Color { get; init; }

    public string Linetype { get; init; } = "Continuous";

    public string LinetypeIdentity { get; init; } = string.Empty;

    public double LinetypeScale { get; init; } = 1.0;

    public double PolylineWidth { get; init; }

    public LineWeight LineWeight { get; init; } = LineWeight.ByLineWeightDefault;

    public TransparencyValue Transparency { get; init; } =
        new(Autodesk.AutoCAD.Colors.TransparencyMethod.ByAlpha, 255);
}

public static partial class DrawingAnalyzer
{
    private sealed class Collector
    {
        public IReadOnlyDictionary<ObjectId, LegendSource>? Saved;
        public readonly Dictionary<string, string> DrawingIds = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<(string Layer, string Kind, string Reason), int> Skipped = new();
        public bool TrackSuppressedContents;
        public readonly HashSet<string> Suppressed = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<(ObjectId, string)> _suppressedBlocks = new();
        public void Skip(Entity entity, Transaction tr, string xref, string reason, bool includeContents = true)
        {
            Suppressed.Add(xref.ToUpperInvariant() + ":" + entity.ObjectId.NonForwardedHandle);
            void Contents(Entity current, string source, HashSet<ObjectId> path)
            {
                Suppressed.Add(source.ToUpperInvariant() + ":" + current.ObjectId.NonForwardedHandle);
                if (current is not BlockReference reference || !path.Add(reference.BlockTableRecord)) return;
                try
                {
                    var block = (BlockTableRecord)tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead);
                    if (block.IsUnloaded) return;
                    string nested = block.IsFromExternalReference ? (source.Length > 0 ? source + "|" + LayerNaming.LocalName(block.Name) : block.Name) : source;
                    if (!_suppressedBlocks.Add((block.ObjectId, nested))) return;
                    foreach (ObjectId id in block)
                        if (!id.IsErased && tr.GetObject(id, OpenMode.ForRead) is Entity child) Contents(child, nested, path);
                }
                finally { path.Remove(reference.BlockTableRecord); }
            }
            if (includeContents && TrackSuppressedContents) Contents(entity, xref, new());
            var key = (xref.Length > 0 ? xref + "|" + LayerNaming.LocalName(entity.Layer) : entity.Layer, entity.GetType().Name, reason);
            Skipped[key] = Skipped.GetValueOrDefault(key) + 1;
        }
        public readonly Dictionary<string, List<LegendSource>> Sources = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<(string Layer, NlcsDrawType Type), int> Unmapped = new();
        public readonly Dictionary<string, string> Choices = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<(string Id, NlcsStatus Status, NlcsDrawType Type)> Exclusions = new();
        public bool TrackSources;
        public bool Direct;
        public readonly List<LayerSample> FileSamples = new();
        public readonly Dictionary<string, string> FileDescriptions = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<(ObjectId, ObjectId), bool> VisibleSymbols = new();
        public required string[] KlicGroupFields;
        public SourceViewport? Viewport;
        public readonly Dictionary<string, ObjectId> SeenViews = new();
        public readonly Dictionary<(ObjectId, ObjectId), (bool Inherits, LayerDisplayStyle Style)> SourceStyles = new();
        public readonly Dictionary<string, NlcsLayerName?> SourceLayers = new(StringComparer.Ordinal);

        public NlcsLayerName? ParseLayer(string name)
        {
            if (!SourceLayers.TryGetValue(name, out var parsed))
            {
                NlcsLayerParser.TryParse(name, out parsed);
                SourceLayers.Add(name, parsed);
            }
            return parsed;
        }

        public LayerDisplayStyle LayerStyle(Entity entity, Transaction tr, LayerDisplayStyle? parent)
        {
            var key = (entity.LayerId, Viewport?.Id ?? ObjectId.Null);
            if (!SourceStyles.TryGetValue(key, out var source))
            {
                source = (LayerNaming.LocalName(entity.Layer) == "0", EntityLayerStyle(entity, tr, viewport: Viewport?.Appearance == true ? Viewport.Id : ObjectId.Null));
                if (Direct) source.Style.RememberLinetype(entity.Database, tr);
                SourceStyles.Add(key, source);
            }
            return source.Inherits && parent is not null ? parent : source.Style;
        }
        public readonly Dictionary<string, HashSet<ObjectId>> Objects = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, LayerDisplayStyle> Styles = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, NlcsLayerName> Parsed = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, HatchSample> Hatches = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, LayerMetric> Metrics = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, SymbolSample> SymbolSamples = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<(ObjectId, string), string> SymbolDefinitionIdentities = new();
        public readonly Dictionary<string, Dictionary<string, int>> AttrOms =
            new(StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<string> ExcludedNlcs = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, bool> Visible = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, string> CustomDesc = new(StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<string> NlcsRawKeys = new(StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<string> NlcsSourceLayers = new(StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<string> CustomSourceLayers = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<ObjectId> Excluded = new();
        public LayerTable? Layers;
        public required KlicSourceMetadata Klic;
        public required RowChoiceIndex ChoiceIndex;
        public readonly Dictionary<string, LegendSource> CurrentSources = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, List<KlicObjectData>> KlicObjects = new(StringComparer.OrdinalIgnoreCase);
    }

    private const int MaxDepth = 16;
    private static readonly HashSet<ObjectId> EmptyObjectIds = new();

    public static AnalysisResult Analyze(
        Database db, Transaction tr, LegendSettings settings,
        IReadOnlyCollection<ObjectId>? selection = null,
        DescriptionCatalog? catalog = null,
        IReadOnlyCollection<ObjectId>? excludedIds = null,
        Action<double, double>? reportTimings = null, bool trackSources = false, bool trackSuppressedContents = false,
        IReadOnlyDictionary<ObjectId, LegendSource>? saved = null)
    {
        var timer = reportTimings is null ? null : System.Diagnostics.Stopwatch.StartNew();
        using var klic = new KlicSourceMetadata(settings.Klic, db, tr);
        var c = new Collector { Klic = klic, ChoiceIndex = new(settings.RowChoices), TrackSources = trackSources, TrackSuppressedContents = trackSuppressedContents, KlicGroupFields = settings.KlicGroupFields().ToArray() };
        c.Saved = saved;
        c.Exclusions = settings.SourceRows.Where(r => settings.IsEntryExcluded(r.SelectionKey)).SelectMany(r => r.Sources)
            .SelectMany(s => s.IdentityKeys.Select(id => (id, s.Status, s.Type))).ToHashSet();
        c.Layers = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
        if (excludedIds is { Count: > 0 })
            c.Excluded = new HashSet<ObjectId>(excludedIds);
        // cycli stoppen, herhaalde invoegingen afzonderlijk tellen
        var path = new HashSet<ObjectId>();

        string stamp = "";
        if (settings.SourceFiles.Count > 0) stamp = CollectFiles(db, c, settings);
        else
        {
            var views = SourceViewport.Read(db, tr, settings);
            foreach (var view in views.Length == 0 ? new SourceViewport?[] { null } : views)
            {
                c.Viewport = view;
                if (selection is not null)
                {
                    foreach (var entity in selection.Select(id => tr.GetObject(id, OpenMode.ForRead)).OfType<Entity>())
                        Process(entity, tr, c, settings, path, 0, Matrix3d.Identity, sourceXref: string.Empty);
                }
                else
                {
                    var msId = SymbolUtilityServices.GetBlockModelSpaceId(db);
                    CollectFromBlock(msId, tr, c, settings, path, 0, Matrix3d.Identity, sourceXref: string.Empty);
                }
            }
        }
        foreach (var choice in settings.RowChoices)
            for (int i = 0; i < choice.Sources.Count; i++)
                if (choice.Sources[i].DrawingId.Length == 0 && c.CurrentSources.TryGetValue(choice.Sources[i].Id, out var source))
                    choice.Sources[i] = source;
        CoalesceNlcsSources(c);

        var parsedLayers = c.Parsed.Values
            .OrderBy(layer => layer.GroupKey, StringComparer.Ordinal)
            .ThenBy(layer => layer.RenderIdentity, StringComparer.Ordinal)
            .ThenBy(layer => layer.Raw, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var descriptions = ReadLayerDescriptions(db, tr, parsedLayers, settings.SourceFiles.Count > 0 ? c.FileDescriptions : null);
        var attrDesc = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var kv in c.AttrOms)
            attrDesc[kv.Key] = kv.Value.OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).First().Key;

        var renderIds = c.Styles.ToDictionary(kv => kv.Key, kv => StyleSignature(kv.Value), StringComparer.OrdinalIgnoreCase);

        string ChoiceSuffix(string name) => c.Choices.GetValueOrDefault(name) is { Length: > 0 } choice ? "|CHOICE:" + choice : "";

        string RenderId(string name, bool grouping = true)
        {
            if (c.SymbolSamples.ContainsKey(name)) return string.Empty;
            renderIds.TryGetValue(name, out var baseId);
            if (grouping && settings.MergeLineScales && c.Parsed[name].DrawType is NlcsDrawType.Geometrie or NlcsDrawType.Vlak)
                baseId = StyleSignature(c.Styles[name], ignoreScale: true);
            var hatch = c.Hatches.TryGetValue(name, out var h) ? HatchSignature(h, grouping: grouping ? settings : null) : string.Empty;
            return (baseId ?? string.Empty) + "|" + hatch + ChoiceSuffix(name);
        }

        IReadOnlyList<AppearanceValue> AppearanceValues(string name)
        {
            var values = new List<AppearanceValue>();
            if (settings.MergeLineScales && c.Parsed[name].DrawType is NlcsDrawType.Geometrie or NlcsDrawType.Vlak
                && c.Styles.TryGetValue(name, out var style) && style.LinetypeIdentity != "Continuous")
                values.Add(new("lijnschaal", style.LinetypeScale));
            if (c.Hatches.TryGetValue(name, out var hatch) && !hatch.IsSolid)
            {
                if (settings.MergeHatchScales)
                {
                    bool user = hatch.PatternType == HatchPatternType.UserDefined;
                    values.Add(new(user ? "lijnafstand" : "arceerschaal",
                        (user ? hatch.PatternSpace : hatch.PatternScale) * hatch.ScaleForLegend(hatch.TargetScale)));
                }
                if (settings.MergeHatchAngles) values.Add(new("hoek", hatch.PatternAngle * 180 / Math.PI, "°"));
            }
            return values;
        }

        double analysisMilliseconds = timer?.Elapsed.TotalMilliseconds ?? 0;
        timer?.Restart();
        ProjectDescriptions? project = null;
        if (settings.ProjectDescriptionsPath.Length > 0)
        {
            project = ProjectDescriptions.Load(settings.ProjectDescriptionsPath);
            catalog = (catalog ?? DescriptionCatalog.Default()).Clone();
            catalog.MergeFrom(project.Descriptions);
        }
        var omitted = new List<LegendEntry>();
        var entries = LegendGrouping.Build(
            parsedLayers, settings,
            name => c.CustomDesc.TryGetValue(name, out var cd) ? cd
                  : attrDesc.TryGetValue(name, out var a) ? a
                  : descriptions.TryGetValue(name, out var d) ? d : null,
            c.Metrics,
            name => c.SymbolSamples.TryGetValue(name, out var sample) ? sample.BlockName : null,
            catalog,
            name => RenderId(name),
            name => c.CustomDesc.ContainsKey(name) ? DescriptionSource.EigenKoppeling : (DescriptionSource?)null,
            name => c.SymbolSamples.TryGetValue(name, out var sample) ? sample.GroupIdentity(settings) + ChoiceSuffix(name) : null,
            name => c.KlicObjects.TryGetValue(name, out var objects) ? objects : Array.Empty<KlicObjectData>(),
            name => c.Styles.TryGetValue(name, out var style) ? $"{style.Color} / {LayerNaming.LocalName(style.Linetype)}" : null,
            name => c.SymbolSamples.ContainsKey(name) ? "" : renderIds.GetValueOrDefault(name)
                + "|" + HatchSignature(c.Hatches.GetValueOrDefault(name), sourceScale: true) + ChoiceSuffix(name),
            name => c.SymbolSamples.TryGetValue(name, out var sample) ? sample.SelectionIdentity + ChoiceSuffix(name) : null,
            settings.MergeIdenticalStatuses
                ? name => c.SymbolSamples.TryGetValue(name, out var sample) ? sample.RenderIdentity : RenderId(name, grouping: false) : null,
            settings.MergeLineScales || settings.MergeHatchScales || settings.MergeHatchAngles ? AppearanceValues : null,
            name => c.Sources.GetValueOrDefault(name) ?? new(), omitted.Add, project?.Descriptions);

        foreach (var entry in entries)
        {
            if (settings.ReadableProviderNames)
                entry.ProviderLabels = entry.Netbeheerders.Concat(entry.KlicObjects.SelectMany(o => o.Values("Netbeheerder")))
                    .Distinct(StringComparer.OrdinalIgnoreCase).ToDictionary(p => p, p => ProjectDescriptions.ProviderName(p, project?.Providers), StringComparer.OrdinalIgnoreCase);
            var details = new List<string>();
            foreach (var name in entry.SourceRenderLayers)
            {
                if (c.SymbolSamples.TryGetValue(name, out var symbol))
                {
                    details.Add($"{LayerNaming.LocalName(symbol.BlockName)}; grootte {symbol.Transform.XAxis.Length:0.###}; hoek {Math.Atan2(symbol.Transform.XAxis.Y, symbol.Transform.XAxis.X) * 180 / Math.PI:0.#}°");
                    if (symbol.GenericParcelNumber) details.Add("Perceelnummers en secties delen één voorbeeld.");
                    else if (symbol.AttributeIdentity.Length > 0) details.Add("Attribuuttekst verschilt: optie Attribuutteksten samenvoegen");
                }
                if (c.Styles.TryGetValue(name, out var display)) details.Add($"{display.Color}; {LayerNaming.LocalName(display.Linetype)}; lijnschaal {display.LinetypeScale:0.###}; {display.LineWeight}; transparantie {(display.Transparency.Method == Autodesk.AutoCAD.Colors.TransparencyMethod.ByAlpha ? (100 - display.Transparency.Alpha * 100 / 255) + "%" : display.Transparency.Method == Autodesk.AutoCAD.Colors.TransparencyMethod.ByBlock ? "volgens blok" : "volgens laag")}");
            }
            entry.VariantDetails = string.Join(Environment.NewLine, details.Distinct());
            entry.SourceVariants = entry.SourceRenderLayers.Where(c.Styles.ContainsKey).Select(name =>
                SampleSignature(c.Styles[name], c.Hatches.GetValueOrDefault(name), c.SymbolSamples.GetValueOrDefault(name)))
                .Distinct().OrderBy(value => value, StringComparer.Ordinal).ToArray();
            entry.SampleIdentity = string.Join(";", entry.SourceVariants);
            entry.SourceAppearance = entry.SampleIdentity;
            entry.SourceDisplay = entry.SourceRenderLayers.Where(c.Styles.ContainsKey).SelectMany(name => c.SymbolSamples.TryGetValue(name, out var sourceSymbol) && (sourceSymbol.FileDisplay is not null || !sourceSymbol.ReferenceId.IsNull)
                ? sourceSymbol.FileDisplay ?? ManagedLegendExamples.Read(db, tr, new[] { sourceSymbol.ReferenceId }, sourceSymbol.InsertionStyle, sourceSymbol.InsertionLayerStyle, sourceSymbol.SourceViewportId)
                : new[] { ManagedLegendExamples.Display(c.Styles[name]) }).Distinct().ToArray();
            if (settings.ExampleOverrides.TryGetValue(LegendOrder.Key(entry), out var selectedExample) && selectedExample.Length > 0)
            {
                entry.SampleIdentity = "voorbeeld:" + selectedExample;
                entry.ExampleMode = ExampleMode.Fixed;
            }
            var overrides = entry.Sources.Select(s => s.Layer).Distinct(StringComparer.OrdinalIgnoreCase)
                .Where(name => settings.SourceFiles.Count == 0 && c.Layers.Has(name) && ((LayerTableRecord)tr.GetObject(c.Layers[name], OpenMode.ForRead)).HasOverrides).ToArray();
            if (overrides.Length > 0) entry.SourceNotice += " Viewportafwijkingen op: " + string.Join(", ", overrides) + (settings.SourceViewportHandles.Count > 0 && settings.UseViewportAppearance ? ". Legenda volgt de gekozen kaartvensters." : ". Legenda gebruikt de globale laagweergave.");
            if (entry.Description.Equals("Info", StringComparison.OrdinalIgnoreCase) || entry.Description.Equals("Overig", StringComparison.OrdinalIgnoreCase))
            {
                var functions = entry.SourceLayers.Select(s => NlcsLayerParser.TryParse(s.SourceLayerName, out var source) ? source?.Element : null)
                    .Where(element => element is not null).Select(element => ElementProperties.From(element!).Uitvoering)
                    .Where(value => value.Length > 0).Distinct().Select(StandardTexts.Humanize).ToArray();
                entry.SourceNotice += functions.Length > 0 ? " Bronfuncties: " + string.Join(", ", functions) + ". Uitvoering apart houden via Samenvoegen."
                    : " Functie niet nader beschreven door de bron. Bekijk bronlaag, objectsoort en voorbeeld; een eigen omschrijving kan per variant of bronlaag.";
            }
            var variants = entry.Sources.Select(s => SymbolDescription.Variant(s.Symbol)).Where(s => s.Length > 0).Distinct().ToArray();
            if (variants.Length > 0) entry.SourceNotice += " Grootteklasse uit bronblok: " + string.Join(", ", variants) + ".";
        }
        if (timer is not null)
        {
            timer.Stop();
            reportTimings!(analysisMilliseconds, timer.Elapsed.TotalMilliseconds);
        }
        return new AnalysisResult
        {
            Omitted = omitted, SourceStamp = stamp, SuppressedSourceIds = c.Suppressed,
            Coverage = c.Unmapped.Select(p => new LegendChange("Niet gekoppeld", p.Key.Layer, $"{p.Value} zichtbare objecten ({p.Key.Type}); koppel via Eigen lagen of neem een eigen regel over."))
                .Concat(c.Skipped.Select(p => new LegendChange("Niet opgenomen", p.Key.Layer, $"{p.Value} objecten ({p.Key.Kind}): {p.Key.Reason}.")))
                .Concat(omitted.Select(e => new LegendChange("Uitgesloten", e.Description, LegendUpdatePlan.Describe(e) + "; opgeslagen keuze in Samenstellen of Overzicht."))).ToArray(),
            Entries = entries,
            EntryObjects = !trackSources ? new Dictionary<string, IReadOnlySet<ObjectId>>() : entries.GroupBy(LegendSettings.SelectionKey).ToDictionary(g => g.Key,
                g => (IReadOnlySet<ObjectId>)g.SelectMany(e => e.SourceRenderLayers.Count > 0 ? (IEnumerable<string>)e.SourceRenderLayers : e.LayersByType.Values)
                    .SelectMany(k => c.Objects.GetValueOrDefault(k) ?? new()).ToHashSet()),
            HatchSamples = c.Hatches,
            SymbolSamples = c.SymbolSamples,
            LayerStyles = c.Styles,
            UsedNlcsLayerCount = c.NlcsSourceLayers.Count,
            UsedCustomLayerCount = c.CustomSourceLayers.Count,
            DescribedLayerCount = c.NlcsSourceLayers.Count(name => c.FileDescriptions.ContainsKey(name) || settings.SourceFiles.Count == 0 && c.Layers.Has(name)
                && !string.IsNullOrWhiteSpace(((LayerTableRecord)tr.GetObject(c.Layers[name], OpenMode.ForRead)).Description)),
            AttrDescribedLayerCount = attrDesc.Count,
            ExcludedNlcsLayerCount = c.ExcludedNlcs.Count
        };
    }

    private static void CollectFromBlock(
        ObjectId btrId, Transaction tr, Collector c, LegendSettings settings,
        HashSet<ObjectId> path, int depth, Matrix3d transform, string sourceXref, LayerDisplayStyle? inheritedStyle = null, LayerDisplayStyle? inheritedLayerStyle = null, SymbolOrientation? orientation = null)
    {
        if (depth > MaxDepth) throw new InvalidOperationException("Te diep geneste blokken; analyse afgebroken om onvolledige hoeveelheden te voorkomen.");
        if (!path.Add(btrId)) return;

        var btr = (BlockTableRecord)tr.GetObject(btrId, OpenMode.ForRead);
        foreach (ObjectId id in btr)
            if ((c.Saved is null || c.Saved.ContainsKey(id)) && tr.GetObject(id, OpenMode.ForRead) is Entity ent)
                Process(ent, tr, c, settings, path, depth, transform, sourceXref, inheritedStyle, inheritedLayerStyle, orientation);

        path.Remove(btrId);
    }

    private static void Process(
        Entity ent, Transaction tr, Collector c, LegendSettings settings,
        HashSet<ObjectId> path, int depth, Matrix3d transform, string sourceXref, LayerDisplayStyle? inheritedStyle = null, LayerDisplayStyle? inheritedLayerStyle = null, SymbolOrientation? orientation = null)
    {
        if (c.Excluded.Contains(ent.ObjectId))
            return;

        if (c.Viewport is { } viewport)
        {
            if (viewport.Frozen(ent.LayerId)) { c.Skip(ent, tr, sourceXref, "laag is bevroren in kaartvenster " + viewport.Id.Handle); return; }
            if (!viewport.Intersects(ent, tr, transform)) { c.Skip(ent, tr, sourceXref, "buiten kaartvenster " + viewport.Id.Handle); return; }
        }
        if (!settings.IncludeInvisibleLayers)
        {
            if (!ent.Visible) { c.Skip(ent, tr, sourceXref, "object is verborgen"); return; }
            bool inheritsVisibleLayer = inheritedLayerStyle is not null && LayerNaming.LocalName(ent.Layer) == "0";
            if (!inheritsVisibleLayer && !IsVisible(ent.Layer, tr, c)) { c.Skip(ent, tr, sourceXref, "laag staat uit of is bevroren"); return; }
        }
        if (!((LayerTableRecord)tr.GetObject(ent.LayerId, OpenMode.ForRead)).IsPlottable)
        { c.Skip(ent, tr, sourceXref, "laag staat op niet plotten"); return; }
        var layerStyle = c.LayerStyle(ent, tr, inheritedLayerStyle);
        var effectiveStyle = EntityStyle(ent, tr, inheritedStyle, layerStyle, transform);
        if (c.Direct) effectiveStyle.RememberLinetype(ent.Database, tr);
        var block = ent as BlockReference;
        var definition = block is not null && !block.BlockTableRecord.IsNull
            ? tr.GetObject(block.BlockTableRecord, OpenMode.ForRead) as BlockTableRecord : null;
        // xref-insert als broncontainer, ook op een symboollaag
        if (definition is not { IsFromExternalReference: true })
        {
            Record(ent, tr, c, settings, transform, sourceXref, effectiveStyle, layerStyle, inheritedStyle, orientation ?? SymbolOrientation.Root);
            // symbolen zonder dubbeltelling van interne lijnen
            if (block is not null && c.ParseLayer(ent.Layer) is { } blockLayer
                && blockLayer.DrawType is NlcsDrawType.Symbool or NlcsDrawType.Geometrie)
                return;
        }

        if (ent is BlockReference br && !br.BlockTableRecord.IsNull)
        {
            var def = tr.GetObject(br.BlockTableRecord, OpenMode.ForRead) as BlockTableRecord;
            if (def is { IsLayout: false })
            {
                var nested = transform * br.BlockTransform;
                var nestedOrientation = (orientation ?? SymbolOrientation.Root).Nested(br, tr);
                if (def.IsFromExternalReference)
                {
                    if (c.Direct) return;
                    string childSource = string.IsNullOrEmpty(sourceXref) ? def.Name : sourceXref + "|" + LayerNaming.LocalName(def.Name);
                    var sourceDb = def.GetXrefDatabase(false);
                    if (sourceDb is not null) c.DrawingIds[childSource] = (sourceXref.Length > 0 ? c.DrawingIds.GetValueOrDefault(sourceXref) + ">" : "")
                        + sourceDb.FingerprintGuid + ":" + br.ObjectId.NonForwardedHandle;
                    if (settings.IsXrefIncluded(childSource))
                        CollectFromBlock(br.BlockTableRecord, tr, c, settings, path, depth + 1, nested,
                            sourceXref: childSource, inheritedStyle: effectiveStyle, inheritedLayerStyle: layerStyle, orientation: nestedOrientation);
                    else c.Skip(ent, tr, sourceXref, "xref is uitgesloten in Bronnen en inhoud", includeContents: false);
                }
                else
                {
                    CollectFromBlock(br.BlockTableRecord, tr, c, settings, path, depth + 1, nested, sourceXref, effectiveStyle, layerStyle, nestedOrientation);
                }
            }
        }
    }

    private static void Record(Entity ent, Transaction tr, Collector c, LegendSettings settings,
        Matrix3d transform, string sourceXref, LayerDisplayStyle style, LayerDisplayStyle layerStyle, LayerDisplayStyle? parentStyle, SymbolOrientation orientation)
    {
        var layerName = c.Direct ? sourceXref + "|" + ent.Layer : ent.Layer;
        KlicObjectData? metadata = null;
        CustomLayerRule? rule = null;
        NlcsLayerName? parsed;
        if (TryMatchCustomRule(ent, tr, settings, layerName, sourceXref, out rule, out parsed))
        {
            metadata = c.Klic.Read(ent, sourceXref);
            parsed = CopyLayer(parsed!, sourceXref, metadata.Provider,
                metadata.GroupKey(c.KlicGroupFields));

        }
        else
        {
            parsed = c.ParseLayer(layerName);
            if (parsed is null)
            {
                NlcsDrawType? unknownType = ent switch { Hatch => NlcsDrawType.Arcering, BlockReference => NlcsDrawType.Symbool, Curve => NlcsDrawType.Geometrie, _ => null };
                if (unknownType is { } type && settings.IsDrawTypeIncluded(type) && LayerNaming.LocalName(layerName) != "0")
                {
                    var unmappedKey = (sourceXref.Length > 0 ? sourceXref + "|" + LayerNaming.LocalName(layerName) : layerName, type);
                    c.Unmapped[unmappedKey] = c.Unmapped.GetValueOrDefault(unmappedKey) + 1;
                }
                return;
            }
            metadata = c.Klic.Read(ent, sourceXref);
            parsed = CopyLayer(parsed, sourceXref, metadata.Provider,
                metadata.GroupKey(c.KlicGroupFields));

        }
        var actualType = parsed!.DrawType;
        if (rule is null)
        {
            if (ent is BlockReference or Circle or Ellipse && actualType == NlcsDrawType.Geometrie) actualType = NlcsDrawType.Symbool;
            else if (ent is Hatch && actualType == NlcsDrawType.Geometrie) actualType = NlcsDrawType.Arcering;
            parsed = CopyLayer(parsed, sourceXref, parsed.Netbeheerder, parsed.KlicGroupKey, actualType);
        }
        if (!settings.IsDrawTypeIncluded(actualType))
        { c.Skip(ent, tr, sourceXref, "objectsoort staat uit in Bronnen en inhoud"); return; }
        var sourceInfo = SourceInfo(ent, tr, sourceXref, actualType, parsed.Status, c.DrawingIds.GetValueOrDefault(sourceXref) ?? (sourceXref.Length == 0 ? ent.Database.FingerprintGuid.ToString() : ""));
        if (c.Saved is not null && (!c.Saved.TryGetValue(ent.ObjectId, out var saved) || !saved.SameObject(sourceInfo))) return;
        var choices = c.ChoiceIndex.Find(new[] { sourceInfo });
        if (settings.ExplainExclusion(parsed, choices.LastOrDefault(choice => choice.Excluded.HasValue)?.Excluded == false) is { } exclusion)
        { c.ExcludedNlcs.Add(parsed.LocalName); c.Skip(ent, tr, sourceXref, exclusion); return; }
        if (!EntityMatchesType(ent, actualType)) return;

        HatchSample? hatch = ent is Hatch h ? HatchSample.From(h, transform) : null;
        if (hatch is not null)
        {
            hatch.SourceXref = sourceXref;
            hatch.SourceScale = parsed.Scale;
            hatch.TargetScale = settings.Scale;
            hatch.Color = style.Color;
            hatch.BackgroundColor = ResolveColor(hatch.BackgroundColor!, parentStyle, layerStyle);
            hatch.Transparency = style.Transparency;
        }
        var chosenExample = choices.LastOrDefault(choice => choice.Example is not null || choice.AutomaticExample);
        SymbolSample? symbol = null;
        if (ent is BlockReference br && parsed.DrawType == NlcsDrawType.Symbool)
        {
            var visibleKey = (br.BlockTableRecord, c.Viewport?.Id ?? ObjectId.Null);
            if (!c.VisibleSymbols.TryGetValue(visibleKey, out bool visible))
                c.VisibleSymbols[visibleKey] = visible = HasSymbolGeometry(br.BlockTableRecord, tr, settings.IncludeInvisibleLayers, new(), c.Viewport);
            if (!visible) return;
            string blockName = ((BlockTableRecord)tr.GetObject(br.BlockTableRecord, OpenMode.ForRead)).Name;
            if (string.IsNullOrWhiteSpace(blockName)) return;
            var id = br.BlockTableRecord;
            var cacheKey = (id, StyleSignature(style) + "|" + StyleSignature(layerStyle) + "|" + c.Viewport?.Id);
            if (!c.SymbolDefinitionIdentities.TryGetValue(cacheKey, out var identity))
            {
                identity = SymbolDefinitionIdentity(id, ent.Database, tr, style, layerStyle, settings.IncludeInvisibleLayers, c.Viewport);
                c.SymbolDefinitionIdentities[cacheKey] = identity;
            }
            string normalized = "";
            if (settings.MergeSymbolSizes)
            {
                var normalizedKey = (id, cacheKey.Item2 + "|normalized");
                if (!c.SymbolDefinitionIdentities.TryGetValue(normalizedKey, out normalized!))
                {
                    normalized = NormalizedBlockIdentity(id, ent.Database, tr, style, layerStyle, settings.IncludeInvisibleLayers, c.Viewport);
                    c.SymbolDefinitionIdentities[normalizedKey] = normalized;
                }
            }
            var symbolOrientation = orientation.Nested(br, tr);
            bool omitNumber = settings.GenericManholes && SymbolDescription.IsManhole(blockName, parsed.Element);
            bool parcel = SymbolDescription.IsParcelNumber(blockName) && chosenExample?.Example != "";
            symbol = new SymbolSample(blockName, identity, SymbolTransform.From(transform * br.BlockTransform))
            {
                OriginalOrientation = symbolOrientation.KeepSource ? null : symbolOrientation.Transform,
                PlacementTransforms = symbolOrientation.PlacementTransforms, ReferenceId = br.ObjectId,
                ViewIdentity = c.Viewport?.Id ?? ObjectId.Null, SourceViewportId = c.Viewport?.Appearance == true ? c.Viewport.Id : ObjectId.Null,
                FrozenLayers = c.Viewport?.FrozenLayers ?? EmptyObjectIds, SourceXref = sourceXref, NormalizedDefinitionIdentity = normalized,
                AttributeIdentity = AttributeIdentity(br, tr, style, layerStyle, settings.IncludeInvisibleLayers, omitNumber, parcel, c.Viewport),
                OmitManholeNumber = omitNumber, GenericParcelNumber = parcel,
                Variant = SymbolDescription.Variant(blockName) is { Length: > 0 } treeClass ? treeClass
                    : settings.GenericManholes ? SymbolDescription.ManholeKind(blockName, parsed.Element) : "",
                InsertionStyle = style, InsertionLayerStyle = layerStyle, SourceScale = parsed.Scale, TargetScale = settings.Scale };
        }
        if (ent is Curve curve && parsed.DrawType == NlcsDrawType.Symbool)
        {
            string identity = PrimitiveSymbolIdentity(curve, tr) + ":" + StyleSignature(style);
            symbol = new SymbolSample("@" + curve.GetType().Name, identity, SymbolTransform.From(transform))
            {
                ReferenceId = curve.ObjectId, IsPrimitive = true, SourceXref = sourceXref,
                NormalizedDefinitionIdentity = settings.MergeSymbolSizes ? NormalizedPrimitiveIdentity(curve, tr) + ":" + StyleSignature(style) : "",
                InsertionStyle = style, InsertionLayerStyle = layerStyle,
                SourceScale = parsed.Scale, TargetScale = settings.Scale
            };
        }
        string sourceId = sourceInfo.Id;
        c.CurrentSources[sourceInfo.Id] = sourceInfo;
        bool excluded = choices.LastOrDefault(choice => choice.Excluded.HasValue)?.Excluded ?? sourceInfo.IdentityKeys.Any(id => c.Exclusions.Contains((id, parsed.Status, actualType)));
        string descriptionChoice = choices.LastOrDefault(choice => choice.Description is { Length: > 0 })?.Description ?? "";
        string exampleChoice = chosenExample?.AutomaticExample == true ? ""
            : chosenExample?.Example == "" ? "uit tekening" : chosenExample?.Example ?? "";
        string choiceId = excluded || descriptionChoice.Length > 0 || exampleChoice.Length > 0
            ? Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(
                System.Text.Json.JsonSerializer.Serialize(new object[] { excluded, descriptionChoice, exampleChoice })))) : "";
        metadata ??= c.Klic.Read(ent, sourceXref);
        string appearance = SampleSignature(style, hatch, symbol);
        if (c.Viewport is { } view)
        {
            string duplicate = sourceId + "|" + appearance + "|" + transform;
            if (c.SeenViews.TryGetValue(duplicate, out var seen) && seen != view.Id) return;
            c.SeenViews.TryAdd(duplicate, view.Id);
        }
        string key = parsed.GroupKey + "\u0001" + parsed.Netbeheerder.ToUpperInvariant() + "\u0001" + parsed.KlicGroupKey + "\u0001" + sourceXref + "\u0001" + layerName + "\u0001" + appearance + "\u0001" + choiceId;
        (rule is null ? c.NlcsSourceLayers : c.CustomSourceLayers).Add(layerName);
        c.Parsed[key] = parsed;
        if (!c.Sources.TryGetValue(key, out var sources)) c.Sources[key] = sources = new();
        sources.Add(sourceInfo);
        c.Choices[key] = choiceId;
        if (c.TrackSources)
        {
            if (!c.Objects.TryGetValue(key, out var sourceObjects)) c.Objects[key] = sourceObjects = new();
            sourceObjects.Add(ent.ObjectId);
        }
        if (metadata.HasData || metadata.ReadIssues.Count > 0 || ElementProperties.IsKlic(parsed.Discipline, parsed.Hoofdgroep)
            || ElementProperties.IsKlicSource(System.IO.Path.GetFileNameWithoutExtension(metadata.Drawing)))
        {
            if (!c.KlicObjects.TryGetValue(key, out var objects)) c.KlicObjects.Add(key, objects = new());
            objects.Add(metadata);
        }
        c.NlcsRawKeys.Add(key);
        c.Styles[key] = style;
        if (rule is not null)
        {
            c.CustomDesc[key] = rule.Description;
            AddMetricMasked(ent, key, c, transform, rule.QuantityMode);
        }
        else AddMetric(ent, key, c, transform);
        if (hatch is not null) c.Hatches[key] = hatch;
        if (symbol is not null) c.SymbolSamples[key] = symbol;
        if (ent is BlockReference attributed && parsed.DrawType == NlcsDrawType.Symbool)
        {
            var description = ReadAttribute(attributed, tr, "OMSCHRIJVING");
            if (!string.IsNullOrWhiteSpace(description))
            {
                if (!c.AttrOms.TryGetValue(key, out var counts)) c.AttrOms[key] = counts = new(StringComparer.Ordinal);
                counts.TryGetValue(description, out int count);
                counts[description] = count + 1;
            }
        }
    }

    private static LegendSource SourceInfo(Entity entity, Transaction tr, string xref, NlcsDrawType type, NlcsStatus status, string drawingId)
    {
        string block = entity is BlockReference br
            ? ((BlockTableRecord)tr.GetObject(br.IsDynamicBlock ? br.DynamicBlockTableRecord : br.BlockTableRecord, OpenMode.ForRead)).Name : "";
        return new LegendSource(xref.ToUpperInvariant() + ":" + entity.ObjectId.NonForwardedHandle,
            xref.Length > 0 ? xref + "|" + LayerNaming.LocalName(entity.Layer) : entity.Layer, type, LayerNaming.LocalName(block), status) { DrawingId = drawingId, SourceHandle = entity.ObjectId.NonForwardedHandle.ToString() };
    }

    private static bool IsBlockPartVisible(Entity entity, LayerTableRecord layer)
    {
        if (!entity.Visible) return false;
        if (LayerNaming.LocalName(layer.Name) == "0") return true;
        return !layer.IsOff && !layer.IsFrozen;
    }

    private static bool HasSymbolGeometry(ObjectId id, Transaction tr, bool includeInvisible, HashSet<ObjectId> path, SourceViewport? viewport = null)
    {
        if (!path.Add(id)) return false;
        try
        {
            foreach (ObjectId child in (BlockTableRecord)tr.GetObject(id, OpenMode.ForRead))
                if (tr.GetObject(child, OpenMode.ForRead) is Entity entity)
                {
                    var layer = (LayerTableRecord)tr.GetObject(entity.LayerId, OpenMode.ForRead);
                    if (viewport?.Frozen(entity.LayerId) == true || !layer.IsPlottable || !includeInvisible && !IsBlockPartVisible(entity, layer)) continue;
                    if (entity is not BlockReference nested || HasSymbolGeometry(nested.BlockTableRecord, tr, includeInvisible, path, viewport)) return true;
                }
            return false;
        }
        finally { path.Remove(id); }
    }

    private static NlcsLayerName CopyLayer(NlcsLayerName p, string source, string provider, string klicGroup = "", NlcsDrawType? drawType = null) => new()
    {
        Raw = p.Raw, LocalName = p.LocalName, IsXref = source.Length > 0,
        XrefName = source, Netbeheerder = provider, KlicGroupKey = klicGroup, StatusCode = p.StatusCode, Status = p.Status,
        Discipline = p.Discipline, Hoofdgroep = p.Hoofdgroep, Element = p.Element,
        TypeSuffix = p.TypeSuffix, DrawType = drawType ?? p.DrawType, Scale = p.Scale
    };

    internal static LayerDisplayStyle EntityLayerStyle(Entity entity, Transaction tr, LayerDisplayStyle? parentLayer = null, ObjectId viewport = default)
    {
        var layer = (LayerTableRecord)tr.GetObject(entity.LayerId, OpenMode.ForRead);
        if (LayerNaming.LocalName(layer.Name) == "0" && parentLayer is not null) return parentLayer;
        return SourceViewport.LayerStyle(layer, tr, viewport);
    }

    internal static LayerDisplayStyle EntityStyle(Entity entity, Transaction tr,
        LayerDisplayStyle? parent, LayerDisplayStyle layer, Matrix3d? transform = null)
    {
        var color = ResolveColor(entity.Color, parent, layer);
        string linetype = LayerNaming.LocalName(entity.Linetype);
        var inheritedLine = linetype.Equals("ByLayer", StringComparison.OrdinalIgnoreCase) ? layer
            : linetype.Equals("ByBlock", StringComparison.OrdinalIgnoreCase) ? parent ?? layer : null;
        return new LayerDisplayStyle
        {
            Color = color,
            FileLinetype = inheritedLine?.FileLinetype,
            Linetype = inheritedLine?.Linetype ?? entity.Linetype,
            LinetypeIdentity = inheritedLine?.LinetypeIdentity ?? LinetypeSignature(entity.LinetypeId, tr),
            LinetypeScale = entity.LinetypeScale,
            PolylineWidth = ConstantWidth(entity, tr) * (transform?.CoordinateSystem3d.Xaxis.Length ?? 1),
            LineWeight = entity.LineWeight == LineWeight.ByLayer ? layer.LineWeight
                : entity.LineWeight == LineWeight.ByBlock ? parent?.LineWeight ?? layer.LineWeight : entity.LineWeight,
            Transparency = entity.Transparency.IsByLayer ? layer.Transparency
                : entity.Transparency.IsByBlock ? parent?.Transparency ?? layer.Transparency
                : TransparencyValue.From(entity.Transparency)
        };
    }

    internal static Autodesk.AutoCAD.Colors.Color ResolveColor(Autodesk.AutoCAD.Colors.Color color, LayerDisplayStyle? parent, LayerDisplayStyle layer)
    {
        var resolved = color.IsByLayer ? layer.Color : color.IsByBlock ? parent?.Color ?? color : color;
        return resolved.IsByLayer || resolved.IsByBlock
            ? Autodesk.AutoCAD.Colors.Color.FromColorIndex(Autodesk.AutoCAD.Colors.ColorMethod.ByAci, 7) : resolved;
    }

    private static double ConstantWidth(Entity entity, Transaction tr)
    {
        double? width = null;
        bool Matches(double start, double end)
        {
            width ??= start;
            return Math.Abs(start - width.Value) < 1e-9 && Math.Abs(end - width.Value) < 1e-9;
        }
        if (entity is Polyline polyline)
        {
            for (int i = 0; i < polyline.NumberOfVertices; i++)
                if (!Matches(polyline.GetStartWidthAt(i), polyline.GetEndWidthAt(i))) return 0;
        }
        else if (entity is Polyline2d oldPolyline)
        {
            foreach (var item in oldPolyline)
            {
                var vertex = item as Vertex2d ?? (Vertex2d)tr.GetObject((ObjectId)item, OpenMode.ForRead);
                if (!Matches(vertex.StartWidth, vertex.EndWidth)) return 0;
            }
        }
        return width ?? 0;
    }

    internal static string LinetypeSignature(ObjectId id, Transaction tr)
    {
        var record = (LinetypeTableRecord)tr.GetObject(id, OpenMode.ForRead);
        if (record.NumDashes == 0) return "Continuous";
        var parts = new List<string> { NumberSignature(record.PatternLength), record.IsScaledToFit.ToString() };
        for (int i = 0; i < record.NumDashes; i++)
        {
            var shapeStyle = record.ShapeStyleAt(i);
            if (shapeStyle.IsNull)
            {
                parts.Add(NumberSignature(record.DashLengthAt(i)));
                continue;
            }
            bool isShape = ((TextStyleTableRecord)tr.GetObject(shapeStyle, OpenMode.ForRead)).IsShapeFile;
            var offset = record.ShapeOffsetAt(i);
            parts.Add(string.Join(":", NumberSignature(record.DashLengthAt(i)), isShape ? "" : record.TextAt(i),
                record.ShapeNumberAt(i), NumberSignature(record.ShapeScaleAt(i)), NumberSignature(record.ShapeRotationAt(i)),
                NumberSignature(offset.X), NumberSignature(offset.Y), record.ShapeIsUcsOrientedAt(i), record.ShapeIsUprightAt(i),
                TextStyleSignature(shapeStyle, record.Database, tr)));
        }
        return string.Join(";", parts);
    }

    internal static string ColorSignature(Autodesk.AutoCAD.Colors.Color color) =>
        color.ColorMethod == Autodesk.AutoCAD.Colors.ColorMethod.ByAci && color.ColorIndex == 7
            ? "foreground" : color.ColorMethod == Autodesk.AutoCAD.Colors.ColorMethod.None
                ? "none" : color.ColorValue.ToArgb().ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static string StyleSignature(LayerDisplayStyle style, bool ignoreScale = false) => string.Join("|",
        ColorSignature(style.Color), style.LinetypeIdentity, NumberSignature(ignoreScale || style.LinetypeIdentity == "Continuous" ? 1 : style.LinetypeScale),
        style.LineWeight, style.Transparency.Signature, NumberSignature(style.PolylineWidth));

    private static string ReadAttribute(BlockReference br, Transaction tr, string tag)
    {
        try
        {
            foreach (ObjectId attId in br.AttributeCollection)
            {
                if (tr.GetObject(attId, OpenMode.ForRead) is AttributeReference att
                    && string.Equals(att.Tag, tag, StringComparison.OrdinalIgnoreCase))
                    return att.TextString?.Trim() ?? string.Empty;
            }
        }
        catch (Autodesk.AutoCAD.Runtime.Exception) { return string.Empty; }
        return string.Empty;
    }

    private static bool TryMatchCustomRule(
        Entity ent, Transaction tr, LegendSettings settings, string layerName, string sourceXref,
        out CustomLayerRule? rule, out NlcsLayerName? canonical)
    {
        foreach (var r in settings.CustomLayerRules.Where(r => r.Matches(layerName, sourceXref) && EntityMatchesType(ent, r.Type)))
        {
            if (r.BlockName is { Length: > 0 })
            {
                var entBlock = ent is BlockReference br ? BlockName(br, tr) : string.Empty;
                if (!r.MatchtBlok(entBlock)) continue;
            }
            rule = r;
            canonical = r.ToCanonical(sourceXref, layerName);
            return true;
        }
        rule = null;
        canonical = null;
        return false;
    }

    // alleen objecten van de gekozen elementsoort meetellen
    internal static bool EntityMatchesType(Entity ent, NlcsDrawType type) => type switch
    {
        NlcsDrawType.Symbool => ent is BlockReference or Curve,
        NlcsDrawType.Arcering => ent is Hatch,
        NlcsDrawType.Vlakvulling => ent is Hatch or Curve,
        NlcsDrawType.Vlak => ent is Curve or Hatch,
        NlcsDrawType.Geometrie => ent is Curve,
        _ => true
    };

    private sealed record LayerSample(NlcsLayerName Parsed, string Signature, LayerMetric Metric,
        HatchSample? Hatch, SymbolSample? Symbol, LayerDisplayStyle Style, string? Description,
        Dictionary<string, int>? Attributes, IReadOnlyList<KlicObjectData> KlicObjects, IReadOnlySet<ObjectId> Objects, IReadOnlyList<LegendSource> Sources, string Choice);

    private static List<LayerSample> Samples(Collector c) => c.NlcsRawKeys.Select(key => new LayerSample(c.Parsed[key],
            SampleSignature(c.Styles[key], c.Hatches.GetValueOrDefault(key), c.SymbolSamples.GetValueOrDefault(key)) + c.Choices.GetValueOrDefault(key),
            c.Metrics.GetValueOrDefault(key), c.Hatches.GetValueOrDefault(key), c.SymbolSamples.GetValueOrDefault(key),
            c.Styles[key], c.CustomDesc.GetValueOrDefault(key), c.AttrOms.GetValueOrDefault(key),
            c.KlicObjects.TryGetValue(key, out var objects) ? objects : Array.Empty<KlicObjectData>(),
            c.Objects.GetValueOrDefault(key) ?? EmptyObjectIds, c.Sources.GetValueOrDefault(key) ?? new(), c.Choices.GetValueOrDefault(key) ?? "")).ToList();

    private static void CoalesceNlcsSources(Collector c)
    {
        var samples = Samples(c);
        samples.AddRange(c.FileSamples);
        c.Parsed.Clear(); c.Metrics.Clear(); c.Hatches.Clear(); c.SymbolSamples.Clear();
        c.Objects.Clear(); c.Sources.Clear(); c.Choices.Clear();
        c.Styles.Clear(); c.CustomDesc.Clear(); c.AttrOms.Clear(); c.NlcsRawKeys.Clear(); c.KlicObjects.Clear();

        foreach (var logical in samples.GroupBy(x => x.Parsed.GroupKey + "\u0001" + x.Parsed.Netbeheerder.ToUpperInvariant() + "\u0001" + x.Parsed.KlicGroupKey).OrderBy(x => x.Key, StringComparer.Ordinal))
        {
            var bundles = new List<(List<LayerSample> Layers, string Signature)>();
            foreach (var type in logical.GroupBy(x => x.Parsed.DrawType))
                foreach (var variant in type.GroupBy(x => x.Signature, StringComparer.Ordinal))
                    bundles.Add((variant.ToList(), $"{(int)type.Key}:{variant.Key}"));
            int partition = 0;
            foreach (var renderClass in bundles.GroupBy(x => x.Signature, StringComparer.Ordinal)
                .OrderByDescending(g => g.Any(x => x.Layers.Any(l => !l.Parsed.IsXref)))
                .ThenByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal))
            {
                foreach (var type in renderClass.SelectMany(x => x.Layers).GroupBy(x => x.Parsed.DrawType))
                {
                    var members = type.OrderBy(x => x.Parsed.Scale ?? 0).ThenBy(x => x.Parsed.Raw, StringComparer.OrdinalIgnoreCase).ToList();
                    var rep = members[0];
                    string clean = LayerNaming.LocalName(rep.Parsed.LocalName);
                    string key = partition == 0 ? clean : $"{clean} #{partition + 1}";
                    if (c.Parsed.ContainsKey(key))
                    {
                        string identity = logical.Key + "|" + type.Key + "|" + renderClass.Key;
                        string suffix = " #" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                            System.Text.Encoding.UTF8.GetBytes(identity)))[..16];
                        key = clean[..Math.Min(clean.Length, 255 - suffix.Length)] + suffix;
                    }
                    c.Parsed.Add(key, new NlcsLayerName
                    {
                        Raw = rep.Parsed.Raw, LocalName = clean, IsXref = rep.Parsed.IsXref, XrefName = rep.Parsed.XrefName,
                        SourceLayers = members.Select(x => x.Parsed.Source).Distinct().ToArray(),
                        Netbeheerder = rep.Parsed.Netbeheerder, KlicGroupKey = rep.Parsed.KlicGroupKey,
                        StatusCode = rep.Parsed.StatusCode, Status = rep.Parsed.Status, Discipline = rep.Parsed.Discipline,
                        Hoofdgroep = rep.Parsed.Hoofdgroep, Element = rep.Parsed.Element, TypeSuffix = rep.Parsed.TypeSuffix,
                        DrawType = rep.Parsed.DrawType, Scale = rep.Parsed.Scale, RenderLayerName = key, RenderIdentity = renderClass.Key
                    });
                    c.KlicObjects[key] = KlicSummary.Combine(members.SelectMany(x => x.KlicObjects)).ToList();
                    c.Metrics[key] = members.Aggregate(LayerMetric.Empty, (total, x) => total + x.Metric);
                    c.Styles[key] = rep.Style;
                    c.Choices[key] = rep.Choice;
                    c.Sources[key] = members.SelectMany(m => m.Sources).Distinct().ToList();
                    if (c.TrackSources) c.Objects[key] = members.SelectMany(m => m.Objects).ToHashSet();
                    if (rep.Hatch is not null) c.Hatches[key] = rep.Hatch;
                    if (rep.Symbol is not null) c.SymbolSamples[key] = rep.Symbol;
                    if (rep.Description is not null) c.CustomDesc[key] = rep.Description;
                    var attributes = new Dictionary<string, int>(StringComparer.Ordinal);
                    foreach (var item in members.Select(m => m.Attributes).OfType<Dictionary<string, int>>().SelectMany(a => a))
                        attributes[item.Key] = attributes.GetValueOrDefault(item.Key) + item.Value;
                    if (attributes.Count > 0) c.AttrOms[key] = attributes;
                }
                partition++;
            }
        }
    }

    internal static string BlockName(BlockReference br, Transaction tr)
    {
        try
        {
            var id = br.IsDynamicBlock ? br.DynamicBlockTableRecord : br.BlockTableRecord;
            return tr.GetObject(id, OpenMode.ForRead) is BlockTableRecord btr ? btr.Name : string.Empty;
        }
        catch (Autodesk.AutoCAD.Runtime.Exception)
        {
            return string.Empty;
        }
    }

    private static bool IsVisible(string layerName, Transaction tr, Collector c)
    {
        if (c.Visible.TryGetValue(layerName, out var cached))
            return cached;

        var visible = true;
        if (c.Layers is not null && c.Layers.Has(layerName)
            && tr.GetObject(c.Layers[layerName], OpenMode.ForRead) is LayerTableRecord ltr)
        {
            visible = !ltr.IsOff && !ltr.IsFrozen;
        }
        c.Visible[layerName] = visible;
        return visible;
    }

    private static Dictionary<string, string> ReadLayerDescriptions(
        Database db, Transaction tr, IEnumerable<NlcsLayerName> layers, Dictionary<string, string>? external)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
        foreach (var layer in layers.Where(layer => !result.ContainsKey(layer.EffectiveRenderLayerName)))
        {
            var sources = new[] { layer.Raw }.Concat(layer.SourceLayers.Select(x => x.SourceLayerName)
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase);
            foreach (var source in sources)
            {
                string? text = external is not null ? external.GetValueOrDefault(source)
                    : lt.Has(source) ? ((LayerTableRecord)tr.GetObject(lt[source], OpenMode.ForRead)).Description : null;
                if (string.IsNullOrWhiteSpace(text)) continue;
                var description = LayerDescription.Clean(text, layer);
                if (description is null) continue;
                result[layer.EffectiveRenderLayerName] = description;
                break;
            }
        }
        return result;
    }
}
