using System.IO;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using NlcsLegenda.Core;
using Color = Autodesk.AutoCAD.Colors.Color;

namespace NlcsLegenda.Plugin;

public static partial class LegendBuilder
{
    // aparte laag voor afwijkende stijlen
    private static string ResolveSampleLayer(Transaction tr, Database db, SymbolImportSession imports,
        AnalysisResult analysis, LegendEntry entry, string layer) =>
        !entry.IsManual && analysis.LayerStyles.TryGetValue(layer, out var style)
            ? EnsureStyledLayer(tr, db, imports, layer, style)
            : ResolveManualLayer(tr, db, imports, layer);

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

        // gedeelde stijl ongemoeid laten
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
