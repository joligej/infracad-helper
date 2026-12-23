namespace NlcsLegenda.Core;

public sealed class XrefSelection
{
    private readonly Dictionary<string, bool> _choices;
    private bool _includeOthers;
    private bool? _includeNew;
    private bool _edited;

    public IReadOnlyList<string> Names { get; }
    public int IncludedCount => Names.Count(IsIncluded);
    public int AutomaticCount => _includeOthers ? Names.Count(name => !_choices.ContainsKey(name)) : 0;

    public bool IncludeNew
    {
        get => _includeNew ?? (!_edited && _includeOthers);
        set => _includeNew = value;
    }

    public XrefSelection(IEnumerable<string> names, LegendSettings settings)
    {
        Names = names.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        _choices = new(settings.XrefInclusion, StringComparer.OrdinalIgnoreCase);
        _includeOthers = settings.IncludeXrefLayers;
    }

    public bool IsIncluded(string name) => _choices.GetValueOrDefault(name, _includeOthers);

    public void SetIncluded(string name, bool included)
    {
        _choices[name] = included;
        _edited = true;
    }

    public void KeepOwnChoices()
    {
        _includeOthers = false;
        IncludeNew = false;
    }

    public Dictionary<string, bool> Choices()
    {
        var choices = new Dictionary<string, bool>(_choices, StringComparer.OrdinalIgnoreCase);
        // huidige selectie behouden bij een andere standaard voor nieuwe xrefs
        if (IncludeNew != _includeOthers)
            foreach (var name in Names)
                choices.TryAdd(name, _includeOthers);
        return choices;
    }

    public void ApplyTo(LegendSettings settings)
    {
        settings.XrefInclusion = Choices();
        settings.IncludeXrefLayers = IncludeNew;
    }
}
