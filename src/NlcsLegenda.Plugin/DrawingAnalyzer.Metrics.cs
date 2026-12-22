using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using NlcsLegenda.Core;

namespace NlcsLegenda.Plugin;

public static partial class DrawingAnalyzer
{
    private static void AddMetric(Entity ent, string localLayer, Collector c, Matrix3d transform, bool automatic = true)
    {
        c.Metrics.TryGetValue(localLayer, out var metric);
        bool identity = transform.IsEqualTo(Matrix3d.Identity);

        double length = 0, area = 0;
        switch (ent)
        {
            case Hatch h:
                try { area = ReadHatchArea(h) * AreaScale(transform, h.Normal); }
                catch (Autodesk.AutoCAD.Runtime.Exception ex) when (ex.ErrorStatus is Autodesk.AutoCAD.Runtime.ErrorStatus.NotApplicable or Autodesk.AutoCAD.Runtime.ErrorStatus.InvalidInput)
                {
                    metric = metric with { AreaIssue = LayerMetric.MergeIssues(metric.AreaIssue,
                        $"Arcering {h.Handle} op {h.Layer}: oppervlak niet meetbaar; controleer de contouren.") };
                }
                break;
            case Curve curve:
                if (identity)
                {
                    length = SafeLength(curve);
                    if (curve.Closed) area = SafeArea(() => curve.Area);
                }
                else
                {
                    (length, area) = MeasureTransformed(curve, transform);
                }
                break;
        }

        if (automatic)
        {
            // contourlengte zonder dubbeltelling van het arceringsoppervlak
            var type = c.Parsed[localLayer].DrawType;
            if (type == NlcsDrawType.Geometrie) area = 0;
            else if (type is NlcsDrawType.Vlak or NlcsDrawType.Arcering or NlcsDrawType.Vlakvulling) length = 0;
        }
        c.Metrics[localLayer] = metric.Add(1, length, area);
    }

    private static double ReadHatchArea(Hatch hatch)
    {
        try { return Math.Abs(hatch.Area); }
        catch (Autodesk.AutoCAD.Runtime.Exception ex) when (ex.ErrorStatus == Autodesk.AutoCAD.Runtime.ErrorStatus.NotApplicable
            && hatch.NumberOfLoops > 0)
        {
            return RecalculateHatchArea(hatch);
        }
    }

    internal static double RecalculateHatchArea(Hatch hatch)
    {
        // contouren meten zonder bronarcering of associaties te wijzigen
        using var measure = new Hatch();
        measure.SetHatchPattern(HatchPatternType.PreDefined, "SOLID");
        measure.HatchStyle = hatch.NumberOfLoops == 1 ? HatchStyle.Normal : hatch.HatchStyle;
        var loops = Enumerable.Range(0, hatch.NumberOfLoops).Select(hatch.GetLoopAt)
            .OrderBy(loop => loop.LoopType.HasFlag(HatchLoopTypes.External) ? 0 : 1);
        foreach (var loop in loops)
        {
            var type = hatch.NumberOfLoops == 1 ? HatchLoopTypes.External
                : loop.LoopType & (HatchLoopTypes.External | HatchLoopTypes.Outermost | HatchLoopTypes.Textbox);
            if (loop.IsPolyline)
            {
                var points = new Point2dCollection();
                var bulges = new DoubleCollection();
                foreach (BulgeVertex vertex in loop.Polyline) { points.Add(vertex.Vertex); bulges.Add(vertex.Bulge); }
                measure.AppendLoop(type | HatchLoopTypes.Polyline, points, bulges);
            }
            else
            {
                var types = new IntegerCollection();
                foreach (Curve2d curve in loop.Curves)
                    types.Add(curve switch { LineSegment2d => 1, CircularArc2d => 2, EllipticalArc2d => 3, NurbCurve2d => 4,
                        _ => throw new InvalidOperationException("Onbekende arceringsgrens; oppervlak niet betrouwbaar meetbaar.") });
                measure.AppendLoop(type, loop.Curves, types);
            }
        }
        measure.EvaluateHatch(true);
        return Math.Abs(measure.Area);
    }

    private static void AddMetricMasked(Entity ent, string key, Collector c, Matrix3d transform, CustomQuantityMode mode)
    {
        if (mode == CustomQuantityMode.Geen)
        {
            if (!c.Metrics.ContainsKey(key)) c.Metrics[key] = LayerMetric.Empty;
            return;
        }
        var before = c.Metrics.TryGetValue(key, out var m) ? m : LayerMetric.Empty;
        AddMetric(ent, key, c, transform, automatic: mode == CustomQuantityMode.Auto);
        if (mode == CustomQuantityMode.Auto) return;

        var after = c.Metrics[key];
        var delta = after.Add(-before.Count, -before.Length, -before.Area);
        var masked = mode switch
        {
            CustomQuantityMode.Aantal => before.Add(delta.Count, 0, 0),
            CustomQuantityMode.Lengte => before.Add(0, delta.Length, 0),
            CustomQuantityMode.Oppervlak => before.Add(0, 0, delta.Area) with { AreaIssue = after.AreaIssue },
            _ => after
        };
        c.Metrics[key] = masked;
    }

    private static (double length, double area) MeasureTransformed(Curve curve, Matrix3d transform)
    {
        try
        {
            using var copy = (Curve)curve.GetTransformedCopy(transform);
            double length = SafeLength(copy);
            double area = copy.Closed ? SafeArea(() => copy.Area) : 0;
            return (length, area);
        }
        catch (Autodesk.AutoCAD.Runtime.Exception ex)
        {
            throw new InvalidOperationException($"Lengte/oppervlak van '{curve.Layer}' kan onder deze transformatie niet betrouwbaar worden bepaald.", ex);
        }
    }

    private static double AreaScale(Matrix3d transform, Vector3d normal)
    {
        var x = normal.GetPerpendicularVector().GetNormal();
        var y = normal.CrossProduct(x).GetNormal();
        return x.TransformBy(transform).CrossProduct(y.TransformBy(transform)).Length;
    }

    private static double SafeLength(Curve curve)
    {
        try
        {
            return curve.GetDistanceAtParameter(curve.EndParam) -
                   curve.GetDistanceAtParameter(curve.StartParam);
        }
        catch (Autodesk.AutoCAD.Runtime.Exception)
        {
            return 0.0;
        }
    }

    private static double SafeArea(Func<double> area)
    {
        try { return Math.Abs(area()); }
        catch (Autodesk.AutoCAD.Runtime.Exception) { return 0.0; }
    }
}
