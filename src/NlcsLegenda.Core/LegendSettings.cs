using System.ComponentModel;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NlcsLegenda.Core;

// papiermillimeters naar modelmeters via de plotschaal
public sealed class LegendSettings
{
    public string ProjectDescriptionsPath { get; set; } = "";
    public bool ReadableProviderNames { get; set; } = true;
    public bool ShowProviderNames { get; set; } = true;
    public bool OutlineLightSamples { get; set; } = true;
    [Browsable(false)]
    public List<string> SourceFiles { get; set; } = new();
    public List<string> SourceViewportHandles { get; set; } = new();
    public bool UseViewportAppearance { get; set; } = true;

    public const int CurrentSchemaVersion = 1;

    [Browsable(false)]
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;


    [Category("Algemeen"), DisplayName("Schaal (1:)"), Description("Plotschaal, bijvoorbeeld 200 voor 1:200.")]
    public double Scale { get; set; } = 200.0;


    [Category("Teksten"), DisplayName("Titel tonen")]
    public bool IncludeTitle { get; set; } = true;

    [Category("Teksten"), DisplayName("Titeltekst")]
    public string Title { get; set; } = "LEGENDA";

    [Category("Teksten"), DisplayName("Omschrijvingen tonen")]
    public bool IncludeText { get; set; } = true;

    [Category("Teksten"), DisplayName("Algemeen deel tonen"), Description("Toont bijv. 'Verharding - Betonstraatsteen' in plaats van alleen 'Betonstraatsteen'.")]
    public bool IncludeGeneralDescription { get; set; } = false;

    [Category("Teksten"), DisplayName("Scheidingsteken algemeen/specifiek")]
    public string GeneralSeparator { get; set; } = " - ";

    [Category("Teksten"), DisplayName("Label Nieuw")]
    public string LabelNieuw { get; set; } = "Nieuwe situatie:";

    [Category("Teksten"), DisplayName("Label Bestaand")]
    public string LabelBestaand { get; set; } = "Bestaande situatie:";

    [Category("Teksten"), DisplayName("Label Vervallen")]
    public string LabelVervallen { get; set; } = "Vervallen situatie:";

    [Category("Teksten"), DisplayName("Label Tijdelijk")]
    public string LabelTijdelijk { get; set; } = "Tijdelijke situatie:";

    [Category("Teksten"), DisplayName("Label Revisie")]
    public string LabelRevisie { get; set; } = "Revisie";

    [Category("Teksten"), DisplayName("Voetregel tonen")]
    public bool IncludeFooter { get; set; } = true;

    [Category("Teksten"), DisplayName("Schaal-formaat"), Description("{0} = schaal, bijv. 'Schaal 1:{0:0}'.")]
    public string ScaleFormat { get; set; } = "Schaal 1:{0:0}";

    [Category("Teksten"), DisplayName("Datum tonen")]
    public bool IncludeDate { get; set; } = false;

    [Category("Teksten"), DisplayName("Datum-formaat"), Description(".NET datumformaat, bijv. d-M-yyyy.")]
    public string DateFormat { get; set; } = "d-M-yyyy";

    [Category("Teksten"), DisplayName("Totaalregel tonen")]
    public bool IncludeTotalsRow { get; set; } = false;

    [Category("Teksten"), DisplayName("Totaal-voorvoegsel")]
    public string TotalsPrefix { get; set; } = "Totaal:";

    [Category("Teksten"), DisplayName("Eenheid aantal")]
    public string UnitCount { get; set; } = "st";

    [Category("Teksten"), DisplayName("Eenheid lengte")]
    public string UnitLength { get; set; } = "m";

    [Category("Teksten"), DisplayName("Eenheid oppervlak")]
    public string UnitArea { get; set; } = "m\u00B2";

    [Category("Teksten"), DisplayName("Decimalen hoeveelheden")]
    public int QuantityDecimals { get; set; } = 0;

    [Category("Teksten"), DisplayName("Tekststijl"), Description("Naam van de AutoCAD-tekststijl (leeg = NLCS-ISO).")]
    public string TextStyle { get; set; } = string.Empty;


    [Category("Koppen"), DisplayName("Statuskoppen tonen")]
    public bool IncludeGroupHeaders { get; set; } = true;

    [Category("Koppen"), DisplayName("Hoofdgroep-subkoppen tonen")]
    public bool IncludeHoofdgroepHeaders { get; set; } = false;


    [Category("Opmerkingen"), DisplayName("Opmerkingen tonen")]
    public bool IncludeRemarks { get; set; } = true;

    [Category("Opmerkingen"), DisplayName("Kop")]
    public string RemarksTitle { get; set; } = "OPMERKINGEN";

    [Category("Opmerkingen"), DisplayName("Tekst")]
    public string RemarksText { get; set; } = StandardTexts.DrawingRemarks;


    [Category("Weergave"), DisplayName("Kader rond legenda")]
    public bool DrawBorder { get; set; } = false;

    [Category("Weergave"), DisplayName("Kader per swatch")]
    public bool DrawSwatchFrame { get; set; } = true;

    [Category("Weergave"), DisplayName("Hoeveelheden tonen")]
    public bool IncludeQuantities { get; set; } = false;

    [Category("Weergave"), DisplayName("Symboolblokken invoegen")]
    public bool InsertSymbolBlocks { get; set; } = true;

    [Category("Weergave"), DisplayName("Symbolen passend maken")]
    public bool NormalizeSymbols { get; set; }

    [Category("Groepering"), DisplayName("Symboolgroottes samenvoegen")]
    public bool MergeSymbolSizes { get; set; }

    [Category("Groepering"), DisplayName("Symboolrotaties samenvoegen")]
    public bool MergeSymbolRotations { get; set; }

    [Category("Groepering"), DisplayName("Attribuutteksten samenvoegen")]
    public bool MergeSymbolAttributes { get; set; }

    [Category("Groepering"), DisplayName("Lijnschalen samenvoegen")]
    public bool MergeLineScales { get; set; }

    [Category("Groepering"), DisplayName("Arceerschalen samenvoegen")]
    public bool MergeHatchScales { get; set; }

    [Category("Groepering"), DisplayName("Arceerhoeken samenvoegen")]
    public bool MergeHatchAngles { get; set; }

    [Category("Weergave"), DisplayName("Arceerschaal-factor")]
    public double HatchScaleFactor { get; set; } = 1.0;

    [Category("Weergave"), DisplayName("Sortering")]
    public LegendSortMode SortMode { get; set; } = LegendSortMode.Status;

    [Browsable(false)]
    public List<string> ManualEntryOrder { get; set; } = new();

    [Browsable(false)]
    public string ExampleLibraryPath { get; set; } = string.Empty;

    [Browsable(false)]
    public Dictionary<string, string> ExampleOverrides { get; set; } = new(StringComparer.Ordinal);


    [Category("Weergave"), DisplayName("Exploderen bij plaatsen"), Description("Losse entiteiten; anders blijft het één blok.")]
    public bool ExplodeOnPlace { get; set; } = false;

    [Category("Weergave"), DisplayName("Onzichtbare lagen meenemen")]
    public bool IncludeInvisibleLayers { get; set; } = false;

    [Category("Weergave"), DisplayName("Xref-lagen meenemen")]
    public bool IncludeXrefLayers { get; set; } = false;


    [Browsable(false)]
    public HashSet<GroupDimension> MergedDimensions { get; set; } = DefaultKlicMergeDimensions();

    [Category("Groepering"), DisplayName("Samengevoegde waarden tonen")]
    public bool ShowMergedValues { get; set; } = true;

    [Browsable(false)]
    public HashSet<string> KnownEntryKeys { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<string> KlicGroupFields() => Klic.GroupFields.Concat(new[] { "DiameterM", "Materiaal" }).Distinct().ToArray();

    public static HashSet<GroupDimension> DefaultKlicMergeDimensions() =>
        new() { GroupDimension.Specificatie, GroupDimension.Uitvoering, GroupDimension.Nummer, GroupDimension.Netbeheerder, GroupDimension.Diameter, GroupDimension.Materiaal };

    [Browsable(false)]
    public List<GroupDimension> NonKlicMergedDimensions { get; set; } = new();

    [Browsable(false)]
    public List<ManualMergeGroup> ManualMergeGroups { get; set; } = new();

    [Browsable(false)]
    public List<MergeRule> MergeRules { get; set; } = new();

    public IReadOnlyCollection<GroupDimension> MergeDimensionsFor(bool klic, NlcsDrawType? type = null) =>
        type is not null && MergeRules.LastOrDefault(r => r.Klic == klic && r.Type == type) is { } rule
            ? rule.Dimensions : klic ? MergedDimensions : NonKlicMergedDimensions;

    public IReadOnlyCollection<GroupDimension> MergeDimensionsFor(LegendEntry entry) =>
        MergeDimensionsFor(entry.IsKlic, entry.LayersByType.Count == 1 ? entry.LayersByType.Keys.First() : null);

    public void SetMergeDimension(bool klic, NlcsDrawType? type, GroupDimension dimension, bool merge)
    {
        MigrateMaterialGrouping();
        ICollection<GroupDimension> values;
        if (type is null) values = klic ? MergedDimensions : NonKlicMergedDimensions;
        else
        {
            if (!MergeRule.Supports(type.Value)) throw new ArgumentOutOfRangeException(nameof(type));
            var rule = MergeRules.LastOrDefault(r => r.Klic == klic && r.Type == type);
            if (rule is null)
            {
                rule = new() { Klic = klic, Type = type.Value, Dimensions = MergeDimensionsFor(klic).ToList() };
                MergeRules.Add(rule);
            }
            values = rule.Dimensions;
        }
        if (merge && !values.Contains(dimension)) values.Add(dimension);
        if (!merge) values.Remove(dimension);
    }

    private void MigrateMaterialGrouping()
    {
        if (Klic.GroupFields.RemoveAll(f => f == "Materiaal") == 0) return;
        MergedDimensions.Remove(GroupDimension.Materiaal);
        foreach (var rule in MergeRules.Where(r => r.Klic)) rule.Dimensions.Remove(GroupDimension.Materiaal);
    }

    public void SetDetailLevel(bool compact)
    {
        foreach (bool klic in new[] { true, false })
        {
            foreach (var type in new[] { NlcsDrawType.Geometrie, NlcsDrawType.Vlak })
            {
                foreach (var dimension in new[] { GroupDimension.Diameter, GroupDimension.Materiaal, GroupDimension.Nummer })
                    SetMergeDimension(klic, type, dimension, compact);
                SetMergeDimension(klic, type, GroupDimension.Soort, false);
            }
        }
        MergeIdenticalStatuses = false;
        ShowMergedValues = !compact;
    }

    public void ResetMergeDimensions(bool klic, NlcsDrawType type) =>
        MergeRules.RemoveAll(r => r.Klic == klic && r.Type == type);

    [Category("Groepering"), DisplayName("Soort samenvoegen"), JsonIgnore,
     Description("Voegt kabels/leidingen samen ongeacht de soort (bijv. alle KL in één regel).")]
    public bool SamenvoegenSoort
    {
        get => MergedDimensions.Contains(GroupDimension.Soort);
        set => SetDimension(GroupDimension.Soort, value);
    }

    [Category("Groepering"), DisplayName("Spanning/druk samenvoegen"), JsonIgnore,
     Description("Voegt bijv. hoog-/midden-/laagspanning of hoge/lage druk samen.")]
    public bool SamenvoegenSpecificatie
    {
        get => MergedDimensions.Contains(GroupDimension.Specificatie);
        set => SetDimension(GroupDimension.Specificatie, value);
    }

    [Category("Groepering"), DisplayName("Uitvoering samenvoegen"), JsonIgnore,
     Description("Voegt mantelbuis en hulpstuk samen met de hoofdregel.")]
    public bool SamenvoegenUitvoering
    {
        get => MergedDimensions.Contains(GroupDimension.Uitvoering);
        set => SetDimension(GroupDimension.Uitvoering, value);
    }

    [Category("Groepering"), DisplayName("Volgnummer samenvoegen"), JsonIgnore,
     Description("Voegt bijv. DATA, DATA2 en DATA3 samen tot één regel.")]
    public bool SamenvoegenNummer
    {
        get => MergedDimensions.Contains(GroupDimension.Nummer);
        set => SetDimension(GroupDimension.Nummer, value);
    }

    private void SetDimension(GroupDimension dim, bool merge)
    {
        if (merge) MergedDimensions.Add(dim);
        else MergedDimensions.Remove(dim);
    }

    [Category("Groepering"), DisplayName("Gelijke statussen samenvoegen"),
     Description("Voegt dezelfde regel uit verschillende statussen samen, maar alleen als lijn, vlak, arcering en symbool er precies hetzelfde uitzien.")]
    public bool MergeIdenticalStatuses { get; set; } = false;

    [Category("Groepering"), DisplayName("KLIC-placeholdertekst weglaten"),
     Description("Laat generieke 'TYPE \\ LABEL \\ OMSCHRIJVING'-placeholders uit KLIC-symbolen weg.")]
    public bool SuppressKlicPlaceholders { get; set; } = true;


    [Category("Schaalbalk"), DisplayName("Schaalbalk tonen")]
    public bool IncludeScaleBar { get; set; } = true;

    [Category("Schaalbalk"), DisplayName("Aantal segmenten")]
    public int ScaleBarSegments { get; set; } = 4;

    [Category("Schaalbalk"), DisplayName("Meters per segment (0 = auto)")]
    public double ScaleBarSegmentMeters { get; set; } = 0.0;

    [Category("Schaalbalk"), DisplayName("Hoogte (mm)")]
    public double ScaleBarHeightMm { get; set; } = 2.0;


    [Category("Viewport"), DisplayName("Viewport zelf tekenen")]
    public bool ViewportManual { get; set; } = false;

    [Category("Viewport"), DisplayName("Plaatsingspunt")]
    public ViewportAnchor ViewportAnchor { get; set; } = ViewportAnchor.Linksboven;

    [Category("Viewport"), DisplayName("Viewportlaag")]
    public string ViewportLayer { get; set; } = "VIEWPORT-NOPLOT";

    [Category("Viewport"), DisplayName("Viewportkader plotten")]
    public bool PlotViewportFrame { get; set; } = false;

    [Category("Viewport"), DisplayName("Marge (mm)")]
    public double ViewportMarginMm { get; set; } = 5.0;


    [Category("Kolommen"), DisplayName("Vast aantal kolommen (0 = auto)")]
    public int Columns { get; set; } = 0;

    [Category("Kolommen"), DisplayName("Max. regels per kolom")]
    public int MaxRowsPerColumn { get; set; } = 30;

    [Category("Kolommen"), DisplayName("Kolommen balanceren")]
    public bool BalanceColumns { get; set; } = true;

    public bool KeepStatusGroupsTogether { get; set; }

    [Category("Kolommen"), DisplayName("Max. hoogte (mm, 0 = uit)")]
    public double MaxLegendHeightMm { get; set; } = 0.0;


    [Category("Maatvoering (mm)"), DisplayName("Swatch breedte")]
    public double SwatchWidthMm { get; set; } = TemplateDefaults.SwatchWidthMm;

    [Category("Maatvoering (mm)"), DisplayName("Swatch hoogte")]
    public double SwatchHeightMm { get; set; } = TemplateDefaults.SwatchHeightMm;

    [Category("Maatvoering (mm)"), DisplayName("Regelafstand")]
    public double RowPitchMm { get; set; } = TemplateDefaults.RowPitchMm;

    [Category("Maatvoering (mm)"), DisplayName("Regelhoogte-factor tekst")]
    public double LineSpacingFactor { get; set; } = TemplateDefaults.LineSpacingFactor;

    [Category("Maatvoering (mm)"), DisplayName("Breedte opmerkingen")]
    public double RemarksWidthMm { get; set; } = TemplateDefaults.RemarksWidthMm;

    [Category("Maatvoering (mm)"), DisplayName("Ruimte swatch-tekst")]
    public double TextGapMm { get; set; } = TemplateDefaults.TextGapMm;

    [Category("Maatvoering (mm)"), DisplayName("Teksthoogte omschrijving")]
    public double TextHeightMm { get; set; } = TemplateDefaults.TextHeightMm;

    [Category("Maatvoering (mm)"), DisplayName("Teksthoogte kopregel")]
    public double HeaderTextHeightMm { get; set; } = TemplateDefaults.HeaderTextHeightMm;

    [Category("Maatvoering (mm)"), DisplayName("Teksthoogte titel")]
    public double TitleTextHeightMm { get; set; } = TemplateDefaults.TitleTextHeightMm;

    [Category("Maatvoering (mm)"), DisplayName("Afstand titel–kop (basislijnen)")]
    public double HeaderSpacingMm { get; set; } = TemplateDefaults.HeaderSpacingMm;

    [Category("Maatvoering (mm)"), DisplayName("Kolombreedte")]
    public double ColumnWidthMm { get; set; } = TemplateDefaults.ColumnWidthMm;

    [Category("Maatvoering (mm)"), DisplayName("Kolomtussenruimte")]
    public double ColumnGapMm { get; set; } = TemplateDefaults.ColumnGapMm;

    [Category("Maatvoering (mm)"), DisplayName("Hoeveelheidkolom breedte")]
    public double QuantityColumnWidthMm { get; set; } = TemplateDefaults.QuantityColumnWidthMm;

    [Category("Maatvoering (mm)"), DisplayName("Kadermarge")]
    public double BorderMarginMm { get; set; } = TemplateDefaults.BorderMarginMm;


    [Category("Lagen"), DisplayName("Kaderlaag")]
    public string FrameLayer { get; set; } = "X-XX-AL-LEGENDA_KADER-G";

    [Category("Lagen"), DisplayName("Hulpkaders (niet plotbaar)")]
    public string SwatchFrameLayer { get; set; } = "X-XX-AL-HULPLIJN-G";

    [Category("Lagen"), DisplayName("Tekstlaag omschrijvingen")]
    public string TextLayer { get; set; } = "X-XX-AL-LEGENDA-T25";

    [Category("Lagen"), DisplayName("Tekstlaag koppen/titel")]
    public string HeaderTextLayer { get; set; } = "X-XX-AL-LEGENDA-T50";


    [Category("Statussen"), DisplayName("Nieuw"), JsonIgnore]
    public bool ToonNieuw { get => IncludedStatuses.Contains(NlcsStatus.Nieuw); set => SetStatus(NlcsStatus.Nieuw, value); }

    [Category("Statussen"), DisplayName("Bestaand"), JsonIgnore]
    public bool ToonBestaand { get => IncludedStatuses.Contains(NlcsStatus.Bestaand); set => SetStatus(NlcsStatus.Bestaand, value); }

    [Category("Statussen"), DisplayName("Vervallen"), JsonIgnore]
    public bool ToonVervallen { get => IncludedStatuses.Contains(NlcsStatus.Vervallen); set => SetStatus(NlcsStatus.Vervallen, value); }

    [Category("Statussen"), DisplayName("Tijdelijk"), JsonIgnore]
    public bool ToonTijdelijk { get => IncludedStatuses.Contains(NlcsStatus.Tijdelijk); set => SetStatus(NlcsStatus.Tijdelijk, value); }

    [Category("Statussen"), DisplayName("Revisie"), JsonIgnore]
    public bool ToonRevisie { get => IncludedStatuses.Contains(NlcsStatus.Revisie); set => SetStatus(NlcsStatus.Revisie, value); }

    private void SetStatus(NlcsStatus status, bool include)
    {
        if (include)
            IncludedStatuses.Add(status);
        else
            IncludedStatuses.Remove(status);
    }

    [Browsable(false)]
    public HashSet<NlcsStatus> IncludedStatuses { get; set; } = new()
    {
        NlcsStatus.Nieuw, NlcsStatus.Bestaand, NlcsStatus.Vervallen,
        NlcsStatus.Tijdelijk, NlcsStatus.Revisie
    };


    [Category("Elementsoorten"), DisplayName("Geometrie / lijnen"), JsonIgnore]
    public bool ToonGeometrie
    {
        get => IncludedDrawTypes.Contains(NlcsDrawType.Geometrie);
        set => SetDrawType(NlcsDrawType.Geometrie, value);
    }

    [Category("Elementsoorten"), DisplayName("Vlakken"), JsonIgnore]
    public bool ToonVlakken
    {
        get => IncludedDrawTypes.Contains(NlcsDrawType.Vlak);
        set => SetDrawType(NlcsDrawType.Vlak, value);
    }

    [Category("Elementsoorten"), DisplayName("Arceringen"), JsonIgnore]
    public bool ToonArceringen
    {
        get => IncludedDrawTypes.Contains(NlcsDrawType.Arcering);
        set => SetDrawType(NlcsDrawType.Arcering, value);
    }

    [Category("Elementsoorten"), DisplayName("Vlakvullingen"), JsonIgnore]
    public bool ToonVlakvullingen
    {
        get => IncludedDrawTypes.Contains(NlcsDrawType.Vlakvulling);
        set => SetDrawType(NlcsDrawType.Vlakvulling, value);
    }

    [Category("Elementsoorten"), DisplayName("Symbolen"), JsonIgnore]
    public bool ToonSymbolen
    {
        get => IncludedDrawTypes.Contains(NlcsDrawType.Symbool);
        set => SetDrawType(NlcsDrawType.Symbool, value);
    }

    private void SetDrawType(NlcsDrawType type, bool include)
    {
        if (include)
            IncludedDrawTypes.Add(type);
        else
            IncludedDrawTypes.Remove(type);
    }

    [Browsable(false)]
    public HashSet<NlcsDrawType> IncludedDrawTypes { get; set; } = new()
    {
        NlcsDrawType.Geometrie, NlcsDrawType.Vlak, NlcsDrawType.Arcering,
        NlcsDrawType.Vlakvulling, NlcsDrawType.Symbool
    };

    public bool IsDrawTypeIncluded(NlcsDrawType type) => IncludedDrawTypes.Contains(type);

    public IReadOnlyList<NlcsDrawType> DisabledDrawTypes()
    {
        var all = new[]
        {
            NlcsDrawType.Geometrie, NlcsDrawType.Vlak, NlcsDrawType.Arcering,
            NlcsDrawType.Vlakvulling, NlcsDrawType.Symbool
        };
        return all.Where(t => !IncludedDrawTypes.Contains(t)).ToList();
    }

    [Browsable(false)]
    public HashSet<string> ExcludedDisciplines { get; set; } = new(StringComparer.OrdinalIgnoreCase) { "XX" };

    [Browsable(false)]
    public HashSet<string> ExcludedHoofdgroepen { get; set; } = new(StringComparer.OrdinalIgnoreCase) { "AL" };

    [Browsable(false)]
    public DescriptionCatalog DescriptionOverrides { get; set; } = new();

    [Browsable(false)]
    public HashSet<string> ExcludedEntries { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    [Browsable(false)]
    public List<ManualEntry> ManualEntries { get; set; } = new();

    [Browsable(false)]
    public List<RowChoice> RowChoices { get; set; } = new();
    [Browsable(false)]
    public List<SourceRow> SourceRows { get; set; } = new();
    [Browsable(false)]
    public List<SourceRow> FinalSourceRows { get; set; } = new();
    public bool FitExistingWindow { get; set; } = true;
    public bool RetainMissingRows { get; set; } = true;
    public bool GenericManholes { get; set; } = true;


    [Browsable(false)]
    public List<BlankEntry> BlankEntries { get; set; } = new();

    [Browsable(false)]
    public Dictionary<string, bool> XrefInclusion { get; set; } =
        new(StringComparer.OrdinalIgnoreCase);

    [Browsable(false)]
    public List<CustomStatus> CustomStatuses { get; set; } = new();

    [Browsable(false)]
    public List<CustomLayerRule> CustomLayerRules { get; set; } = new();

    [Browsable(false)]
    public KlicOptions Klic { get; set; } = new();

    public CustomStatus? FindCustomStatus(string entryKey)
    {
        if (string.IsNullOrEmpty(entryKey))
            return null;
        foreach (var cs in CustomStatuses)
            if (cs.IsValid && (cs.Members.Contains(entryKey, StringComparer.OrdinalIgnoreCase) || cs.Members.Contains(BaseEntryKey(entryKey), StringComparer.OrdinalIgnoreCase) || cs.Members.Contains(WithoutKlicGroup(entryKey), StringComparer.OrdinalIgnoreCase)))
                return cs;
        return null;
    }

    public static string EntryKey(string statusCode, string discipline, string hoofdgroep, string element) =>
        $"{statusCode}|{discipline}|{hoofdgroep}|{element}".ToUpperInvariant();

    public static string EntryKey(LegendEntry entry) =>
        KlicEntryKey(ProviderEntryKey(EntryKey(entry.Status.Code(), entry.Discipline, entry.Hoofdgroep, entry.Element), entry.Netbeheerders), entry.KlicGroupKey);

    public static string EntryKey(NlcsLayerName layer) =>
        KlicEntryKey(ProviderEntryKey(EntryKey(layer.Status.Code(), layer.Discipline, layer.Hoofdgroep, layer.Element), new[] { layer.Netbeheerder }), layer.KlicGroupKey);

    private static string KlicEntryKey(string basic, string group) => group.Length == 0 ? basic : basic + "|KLIC:" + group;

    internal static string WithoutKlicGroup(string key) => key.Split("|KLIC:", 2, StringSplitOptions.None)[0];

    private static string ProviderEntryKey(string basic, IEnumerable<string> providers)
    {
        var names = providers.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p.Trim().ToUpperInvariant()).Distinct().OrderBy(p => p, StringComparer.Ordinal).ToArray();
        return names.Length == 0 ? basic : basic + "|" + System.Text.Json.JsonSerializer.Serialize(names);
    }

    public static string SelectionKey(LegendEntry entry) => SelectionKey(entry, null);

    public static string SelectionKey(LegendEntry entry, string? identity) => entry.RenderIdentity.Length == 0 ? EntryKey(entry)
        : EntryKey(entry) + "|STYLE:" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(identity ?? (entry.SelectionIdentity.Length > 0 ? entry.SelectionIdentity : entry.RenderIdentity))));

    internal static string WithoutStyle(string key) => key.Split("|STYLE:", 2, StringSplitOptions.None)[0];

    public static bool MatchesExclusion(string key, string excluded) =>
        ChoiceAliases(key).Contains(excluded, StringComparer.OrdinalIgnoreCase);

    private static IEnumerable<string> ChoiceAliases(string key)
    {
        yield return key;
        var plain = WithoutStyle(key);
        yield return plain;
        yield return WithoutKlicGroup(plain);
        yield return BaseEntryKey(key);
        var diameter = WithoutDiameterKey(key);
        yield return diameter;
        yield return WithoutStyle(diameter);
        var material = WithoutMaterialKey(key);
        yield return material;
        yield return WithoutStyle(material);
        var both = WithoutDiameterKey(material);
        yield return both;
        yield return WithoutStyle(both);
    }

    private static string WithoutDiameterKey(string key) => WithoutFieldsKey(key, GroupDimension.Diameter);
    internal static string WithoutMaterialKey(string key) => WithoutFieldsKey(key, GroupDimension.Materiaal);

    private static string WithoutFieldsKey(string key, GroupDimension dimension)
    {
        int start = key.IndexOf("|KLIC:", StringComparison.Ordinal);
        if (start < 0) return key;
        int style = key.LastIndexOf("|STYLE:", StringComparison.Ordinal);
        if (style < start) style = key.Length;
        var group = KlicSummary.WithoutMergedFields(key[(start + 6)..style], new[] { dimension });
        return key[..start] + (group.Length == 0 ? "" : "|KLIC:" + group) + key[style..];
    }

    public bool IsEntryExcluded(string key)
    {
        return ExcludedEntries.Count > 0 && ChoiceAliases(key).Any(ExcludedEntries.Contains);
    }

    public void RememberEntries(IEnumerable<LegendEntry> entries)
    {
        var list = entries.ToArray();
        var current = list.Select(SelectionKey).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var migrated = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in list.Where(e => e.LegacySelectionIdentity.Length > 0))
        {
            var legacy = SelectionKey(entry, entry.LegacySelectionIdentity);
            foreach (var old in new[] { legacy, WithoutDiameterKey(legacy) }.Where(ExcludedEntries.Contains))
            {
                ExcludedEntries.Add(SelectionKey(entry));
                if (!current.Contains(old)) migrated.Add(old);
            }
        }
        foreach (var siblings in list.Where(e => !e.IsManual && e.SelectionIdentity.Length > 0).GroupBy(EntryKey))
        {
            var ordered = siblings.OrderBy(e => e.LayersByType.Keys.Min()).ToArray();
            if (ordered.Length < 2 || ordered.Any(e => e.LayersByType.Count != 1)
                || ordered.Select(e => e.LayersByType.Keys.Single()).Distinct().Count() != ordered.Length) continue;
            string identity = string.Join(";", ordered.Select(e => e.SelectionIdentity));
            string combined = SelectionKey(ordered[0], identity);
            if (ExcludedEntries.Contains(combined))
                foreach (var entry in ordered) ExcludedEntries.Add(SelectionKey(entry));
        }
        ExcludedEntries.ExceptWith(migrated);
        KnownEntryKeys.ExceptWith(migrated);
        // volledig uitgezette oude varianten volgen zonder brede uitsluiting toe te voegen
        var fullyExcluded = KnownEntryKeys.GroupBy(WithoutStyle, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1 && g.All(IsEntryExcluded)).Select(g => g.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var key in current.Where(k => !KnownEntryKeys.Contains(k) && fullyExcluded.Contains(WithoutStyle(k))))
            ExcludedEntries.Add(key);
        var previous = KnownEntryKeys.Concat(ExcludedEntries).Distinct(StringComparer.OrdinalIgnoreCase)
            .GroupBy(WithoutStyle, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.ToArray(), StringComparer.OrdinalIgnoreCase);
        // alleen een unieke regel volgen bij gewijzigde weergave
        foreach (var group in current.GroupBy(WithoutStyle, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() == 1 && previous.TryGetValue(g.Key, out var old) && old.Length == 1))
        {
            var old = previous[group.Key][0];
            if (StringComparer.OrdinalIgnoreCase.Equals(old, group.Single())) continue;
            if (ExcludedEntries.Remove(old)) ExcludedEntries.Add(group.Single());
            KnownEntryKeys.Remove(old);
        }
        KnownEntryKeys.UnionWith(current);
    }

    internal static string BaseEntryKey(string key) => string.Join("|", key.Split('|').Take(4));

    public string StatusLabel(NlcsStatus status) => status switch
    {
        NlcsStatus.Nieuw => LabelNieuw,
        NlcsStatus.Bestaand => LabelBestaand,
        NlcsStatus.Vervallen => LabelVervallen,
        NlcsStatus.Tijdelijk => LabelTijdelijk,
        NlcsStatus.Revisie => LabelRevisie,
        _ => status.DisplayName()
    };

    public string FormatScale()
    {
        if (PaperSpace) return "Voorbeelden schematisch";
        try
        {
            var format = CompositeFormat.Parse(ScaleFormat ?? "Schaal 1:{0:0}");
            if (format.MinimumArgumentCount == 0)
                return format.Format.Replace("{{", "{").Replace("}}", "}");
            if (format.MinimumArgumentCount == 1)
                return string.Format(CultureInfo.InvariantCulture, format, Scale);
        }
        catch (FormatException)
        {
            // ongeldige notatie uit een opgeslagen profiel
        }
        return string.Format(CultureInfo.InvariantCulture, "Schaal 1:{0:0}", Scale);
    }

    public string FormatDate(DateTime date)
    {
        var nl = CultureInfo.GetCultureInfo("nl-NL");
        try
        {
            var text = date.ToString(DateFormat, nl);
            return string.IsNullOrEmpty(text) ? date.ToString("d-M-yyyy", nl) : text;
        }
        catch (FormatException)
        {
            return date.ToString("d-M-yyyy", nl);
        }
    }

    [JsonIgnore, Browsable(false)]
    public bool PaperSpace { get; set; }
    [JsonIgnore, Browsable(false)]
    public double RenderScale => PaperSpace ? 1000 : Scale;
    public double ToModel(double paperMm) => paperMm * RenderScale / 1000.0;

    public void CopyFrom(LegendSettings other)
    {
        // collecties afzonderlijk kopiëren voor onafhankelijke legenda’s
        foreach (var p in typeof(LegendSettings).GetProperties().Where(p => p is { CanRead: true, CanWrite: true } && !IsCollectionProperty(p)))
            p.SetValue(this, p.GetValue(other));

        SourceFiles = new(other.SourceFiles);
        SourceViewportHandles = new(other.SourceViewportHandles);
        RowChoices = other.RowChoices.Select(c => c.Clone()).ToList();
        SourceRows = other.SourceRows.Select(r => r.Clone()).ToList();
        FinalSourceRows = other.FinalSourceRows.Select(r => r.Clone()).ToList();
        Klic = other.Klic.Clone();
        ExampleOverrides = new Dictionary<string, string>(other.ExampleOverrides, StringComparer.Ordinal);
        IncludedStatuses = new HashSet<NlcsStatus>(other.IncludedStatuses);
        IncludedDrawTypes = new HashSet<NlcsDrawType>(other.IncludedDrawTypes);
        ExcludedDisciplines = new HashSet<string>(other.ExcludedDisciplines, StringComparer.OrdinalIgnoreCase);
        ExcludedHoofdgroepen = new HashSet<string>(other.ExcludedHoofdgroepen, StringComparer.OrdinalIgnoreCase);
        ExcludedEntries = new HashSet<string>(other.ExcludedEntries, StringComparer.OrdinalIgnoreCase);
        KnownEntryKeys = new(other.KnownEntryKeys, StringComparer.OrdinalIgnoreCase);
        DescriptionOverrides = other.DescriptionOverrides.Clone();
        XrefInclusion = new Dictionary<string, bool>(other.XrefInclusion, StringComparer.OrdinalIgnoreCase);
        ManualEntryOrder = new List<string>(other.ManualEntryOrder);
        ManualEntries = other.ManualEntries.Select(m => m.Clone()).ToList();
        ManualMergeGroups = other.ManualMergeGroups.Select(m => m.Clone()).ToList();
        NonKlicMergedDimensions = new(other.NonKlicMergedDimensions);
        MergeRules = other.MergeRules.Select(r => r.Clone()).ToList();
        BlankEntries = other.BlankEntries.Select(b => b.Clone()).ToList();
        CustomStatuses = other.CustomStatuses.Select(cs => cs.Clone()).ToList();
        CustomLayerRules = other.CustomLayerRules.Select(r => r.Clone()).ToList();
        MergedDimensions = new HashSet<GroupDimension>(other.MergedDimensions);
    }

    public LegendSettings Clone()
    {
        var copy = new LegendSettings();
        copy.CopyFrom(this);
        return copy;
    }

    // bronkeuze en schaal behouden
    public void ResetFormattingToTemplate()
    {
        var d = new LegendSettings();
        SwatchWidthMm = d.SwatchWidthMm;
        SwatchHeightMm = d.SwatchHeightMm;
        RowPitchMm = d.RowPitchMm;
        LineSpacingFactor = d.LineSpacingFactor;
        TextHeightMm = d.TextHeightMm;
        HeaderTextHeightMm = d.HeaderTextHeightMm;
        TitleTextHeightMm = d.TitleTextHeightMm;
        HeaderSpacingMm = d.HeaderSpacingMm;
        TextGapMm = d.TextGapMm;
        ColumnWidthMm = d.ColumnWidthMm;
        ColumnGapMm = d.ColumnGapMm;
        QuantityColumnWidthMm = d.QuantityColumnWidthMm;
        BorderMarginMm = d.BorderMarginMm;
        RemarksWidthMm = d.RemarksWidthMm;
        Columns = d.Columns;
        MaxRowsPerColumn = d.MaxRowsPerColumn;
        BalanceColumns = d.BalanceColumns;
        KeepStatusGroupsTogether = d.KeepStatusGroupsTogether;
        MaxLegendHeightMm = d.MaxLegendHeightMm;
        IncludeGroupHeaders = d.IncludeGroupHeaders;
        IncludeHoofdgroepHeaders = d.IncludeHoofdgroepHeaders;
        IncludeQuantities = d.IncludeQuantities;
        IncludeTotalsRow = d.IncludeTotalsRow;
        InsertSymbolBlocks = d.InsertSymbolBlocks;
        ScaleBarSegments = d.ScaleBarSegments;
        ScaleBarSegmentMeters = d.ScaleBarSegmentMeters;
        ScaleBarHeightMm = d.ScaleBarHeightMm;
        HatchScaleFactor = d.HatchScaleFactor;
        DrawBorder = d.DrawBorder;
        DrawSwatchFrame = d.DrawSwatchFrame;
        ExplodeOnPlace = d.ExplodeOnPlace;
        TextStyle = d.TextStyle;
        FrameLayer = d.FrameLayer;
        SwatchFrameLayer = d.SwatchFrameLayer;
        TextLayer = d.TextLayer;
        HeaderTextLayer = d.HeaderTextLayer;
    }

    private static bool IsCollectionProperty(System.Reflection.PropertyInfo p) =>
        p.Name is nameof(SourceFiles) or nameof(SourceViewportHandles) or nameof(RowChoices) or nameof(SourceRows) or nameof(FinalSourceRows) or nameof(IncludedStatuses) or nameof(IncludedDrawTypes) or nameof(ExcludedDisciplines)
            or nameof(ExcludedHoofdgroepen) or nameof(ExcludedEntries) or nameof(KnownEntryKeys)
            or nameof(XrefInclusion) or nameof(ManualEntries) or nameof(CustomStatuses)
            or nameof(CustomLayerRules) or nameof(BlankEntries) or nameof(ManualMergeGroups) or nameof(NonKlicMergedDimensions)
            or nameof(MergeRules) or nameof(MergedDimensions) or nameof(DescriptionOverrides) or nameof(ManualEntryOrder) or nameof(Klic) or nameof(ExampleOverrides);

    [JsonIgnore, Browsable(false)]
    public double ModelUnitsPerPaperMm => RenderScale / 1000.0;

    public bool IsIncluded(NlcsLayerName layer) => ExplainExclusion(layer) is null;

    public string? ExplainExclusion(NlcsLayerName layer, bool includeException = false)
    {
        var key = EntryKey(layer);
        // uitvinken en xref-uitsluiting vóór eigen status
        if (!includeException && IsEntryExcluded(key)) return "de regel is handmatig uitgevinkt";
        if (layer.IsXref && !IsXrefIncluded(layer.XrefName))
            return $"xref '{layer.XrefName}' wordt niet meegenomen";
        // eigen status boven status-, discipline- en hoofdgroepfilters
        if (FindCustomStatus(key) is not null) return null;
        if (!IncludedStatuses.Contains(layer.Status))
            return $"status '{layer.Status}' staat uit";
        if (ExcludedDisciplines.Contains(layer.Discipline))
            return $"discipline '{layer.Discipline}' is uitgesloten";
        if (ExcludedHoofdgroepen.Contains(layer.Hoofdgroep))
            return $"hoofdgroep '{layer.Hoofdgroep}' is uitgesloten";
        return null;
    }

    public bool IsXrefIncluded(string xrefName)
    {
        if (SourceFiles.Count > 0) return SourceFiles.Any(path =>
            string.Equals(Path.GetFileNameWithoutExtension(path), xrefName, StringComparison.OrdinalIgnoreCase));
        bool included = IncludeXrefLayers;
        string prefix = string.Empty;
        foreach (var part in xrefName.Split('|', StringSplitOptions.RemoveEmptyEntries))
        {
            prefix = prefix.Length == 0 ? part : prefix + "|" + part;
            if (XrefInclusion.TryGetValue(prefix, out var choice)) included = choice;
            if (!included) return false;
        }
        return included;
    }

    public void SetAllXrefs(bool included)
    {
        IncludeXrefLayers = included;
        XrefInclusion.Clear();
    }

    [JsonIgnore, Browsable(false)]
    public static JsonSerializerOptions JsonOptions { get; } = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    public void Save(string path) =>
        File.WriteAllText(path, JsonSerializer.Serialize(this, JsonOptions));

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    // ongevoeligheid voor hoofdletters herstellen na deserialisatie
    public LegendSettings Normalize()
    {
        ProjectDescriptionsPath = (ProjectDescriptionsPath ?? "").Trim();
        if (SourceFiles is null || SourceFiles.Any(f => string.IsNullOrWhiteSpace(f) || !Path.IsPathFullyQualified(f)
            || !string.Equals(Path.GetExtension(f), ".dwg", StringComparison.OrdinalIgnoreCase))
            || SourceFiles.Distinct(StringComparer.OrdinalIgnoreCase).Count() != SourceFiles.Count)
            throw new JsonException("Ongeldige DWG-bron.");
        SourceViewportHandles = (SourceViewportHandles ?? new()).Where(h => !string.IsNullOrWhiteSpace(h)).Select(h => h.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (SchemaVersion < 1 || SchemaVersion > CurrentSchemaVersion)
            throw new NotSupportedException($"Profielversie {SchemaVersion} wordt niet ondersteund.");
        Klic = (Klic ?? new KlicOptions()).Clone();
        IncludedStatuses ??= new HashSet<NlcsStatus>();
        IncludedDrawTypes ??= new HashSet<NlcsDrawType>();
        ManualEntryOrder = (ManualEntryOrder ?? new List<string>()).Where(k => !string.IsNullOrWhiteSpace(k)).Distinct(StringComparer.Ordinal).ToList();
        RowChoices ??= new();
        SourceRows ??= new();
        FinalSourceRows ??= new();
        if (RowChoices.Any(c => c is null || c.Sources is null || c.Sources.Any(s => s is null || !s.IsValid)
                || !Enum.IsDefined(c.Scope) || c.Mode.HasValue && !Enum.IsDefined(c.Mode.Value) || c.SavedRowId is null || c.PreviousRowId is null
                || !double.IsFinite(c.ExampleScale) || c.ExampleScale <= 0)
            || SourceRows.Concat(FinalSourceRows).Any(r => r is null || r.Sources is null
                || r.Sources.Any(s => s is null || !s.IsValid) || r.SelectionKey is null || r.OrderKey is null || r.Description is null))
            throw new JsonException("De opgeslagen bronkoppelingen zijn ongeldig; de bestaande keuzes blijven behouden.");
        ManualEntries ??= new List<ManualEntry>();
        ExampleOverrides = new Dictionary<string, string>(ExampleOverrides ?? new(), StringComparer.Ordinal);
        ExampleLibraryPath ??= string.Empty;
        BlankEntries ??= new List<BlankEntry>();
        CustomStatuses ??= new List<CustomStatus>();
        CustomLayerRules ??= new List<CustomLayerRule>();
        MergedDimensions = (MergedDimensions ?? DefaultKlicMergeDimensions()).Where(d => Enum.IsDefined(d)).ToHashSet();
        MergeRules = (MergeRules ?? new()).Where(r => r is not null && MergeRule.Supports(r.Type))
            .GroupBy(r => (r.Klic, r.Type)).Select(g => g.Last()).Select(r => new MergeRule {
                Klic = r.Klic, Type = r.Type,
                Dimensions = (r.Dimensions ?? new()).Where(d => Enum.IsDefined(d)).Distinct().ToList()
            }).ToList();
        NonKlicMergedDimensions = (NonKlicMergedDimensions ?? new()).Where(d => Enum.IsDefined(d)).Distinct().ToList();
        MigrateMaterialGrouping();
        ManualMergeGroups = (ManualMergeGroups ?? new()).Where(m => m is not null && m.IsValid)
            .Select(m => m.Clone()).ToList();
        ExcludedDisciplines = ToCi(ExcludedDisciplines);
        ExcludedHoofdgroepen = ToCi(ExcludedHoofdgroepen);
        ExcludedEntries = ToCi(ExcludedEntries);
        KnownEntryKeys = ToCi(KnownEntryKeys);
        XrefInclusion = ToCi(XrefInclusion);
        DescriptionOverrides ??= new DescriptionCatalog();
        DescriptionOverrides.Normalize();
        if (ManualEntries.Any(e => e is null) || BlankEntries.Any(e => e is null)
            || CustomStatuses.Any(e => e is null) || CustomLayerRules.Any(e => e is null))
            throw new JsonException("Een profiel bevat een lege regel.");
        foreach (var manual in ManualEntries)
        {
            manual.LinkedSources ??= new(); manual.ComparisonKey ??= "";
            if (!Enum.IsDefined(manual.ExampleMode) || manual.LinkedSources.Any(s => s is null || !s.IsValid)
                || manual.Link is { } link && (link.DrawingId is null || link.SourceName is null || link.ObjectHandle is null || link.ObjectHandle.Length == 0
                    || link.ContainerHandles is null || link.ContainerHandles.Any(h => string.IsNullOrWhiteSpace(h))
                    || link.Component is null || link.ProfileViewHandle is null || link.MapViewportHandle is null || link.Label is null))
                throw new JsonException("Een eigen regel bevat een ongeldige bronkoppeling.");
        }
        foreach (var status in CustomStatuses)
            status.Members ??= new List<string>();
        return this;
    }

    private static HashSet<string> ToCi(HashSet<string>? source) =>
        new(source ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);

    private static Dictionary<string, T> ToCi<T>(Dictionary<string, T>? source)
    {
        var result = new Dictionary<string, T>(StringComparer.OrdinalIgnoreCase);
        if (source is not null)
            foreach (var kv in source)
                result[kv.Key] = kv.Value;
        return result;
    }

    public static LegendSettings FromJson(string? json) =>
        TryParse(json, out var settings) ? settings : new LegendSettings();

    public static bool TryParse(string? json, out LegendSettings settings)
    {
        settings = new LegendSettings();
        if (string.IsNullOrWhiteSpace(json))
            return false;
        try
        {
            var parsed = JsonSerializer.Deserialize<LegendSettings>(json, JsonOptions);
            if (parsed is null)
                return false;
            settings = parsed.Normalize();
            return true;
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or ArgumentException)
        {
            return false;
        }
    }

    public static LegendSettings Load(string path)
    {
        string json;
        try { json = File.ReadAllText(path); }
        catch (FileNotFoundException) { return new LegendSettings(); }
        catch (DirectoryNotFoundException) { return new LegendSettings(); }
        if (!TryParse(json, out var settings))
            throw new InvalidDataException($"Instellingenbestand '{path}' is onleesbaar of heeft een niet-ondersteunde versie.");
        return settings;
    }
}
