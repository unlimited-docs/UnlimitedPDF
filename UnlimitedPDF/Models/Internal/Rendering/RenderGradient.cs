using UnlimitedPDF.Models.Internal.Reading;

namespace UnlimitedPDF.Models.Internal.Rendering;

/// <summary>
/// An axial or radial shading as the SVG gradient that shows it: the geometry in shading space, whether it extends
/// past each end, and its colour stops. A radial shading is kept with its start circle inside its end circle, the
/// arrangement SVG draws; one whose circles cross is not drawn.
/// </summary>
internal sealed class RenderGradient
{
    #region Constructors and Finalizers

    private RenderGradient(bool radial, double[] coords, bool extendStart, bool extendEnd, IReadOnlyList<(double Offset, (double Red, double Green, double Blue) Color)> stops)
    {
        Radial = radial;
        Coords = coords;
        ExtendStart = extendStart;
        ExtendEnd = extendEnd;
        Stops = stops;
    }

    #endregion

    #region Methods

    #region Public Methods

    /// <summary>
    /// Creates a gradient to draw from a shading read from the page, turning a radial one whose end circle lies inside its start circle around.
    /// </summary>
    public static RenderGradient Create(bool radial, double[] coords, bool extendStart, bool extendEnd, List<(double Offset, (double Red, double Green, double Blue) Color)> stops)
    {
        if (!radial) return new RenderGradient(false, coords, extendStart, extendEnd, stops);

        double distance = Math.Sqrt(Square(coords[3] - coords[0]) + Square(coords[4] - coords[1]));
        if (distance + coords[2] <= coords[5] + 1e-9) return new RenderGradient(true, coords, extendStart, extendEnd, stops);
        if (distance + coords[5] <= coords[2] + 1e-9)
        {
            // The end circle is inside the start circle: the same shading drawn from the other end.
            var reversed = stops.Select(s => (1 - s.Offset, s.Color)).Reverse().ToList();
            return new RenderGradient(true, new[] { coords[3], coords[4], coords[5], coords[0], coords[1], coords[2] }, extendEnd, extendStart, reversed);
        }
        throw new PageRenderException("The page has a radial shading whose circles cross, which this preview doesn't draw.");
    }

    /// <summary>
    /// Returns the path, in shading space, of the area the shading paints within a box that covers what can be seen:
    /// the strip between the ends of an axial shading, or the circle of a radial one, widened where it extends.
    /// </summary>
    /// <param name="visible">The box, in shading space, around what can be seen.</param>
    /// <param name="evenOdd">Whether the path is filled with the even-odd rule, to leave out a radial shading's start circle.</param>
    public string Region((double X0, double Y0, double X1, double Y1) visible, out bool evenOdd)
    {
        evenOdd = false;
        if (Radial)
        {
            string outer = ExtendEnd ? Rectangle(visible) : Circle(Coords[3], Coords[4], Coords[5]);
            if (ExtendStart || Coords[2] <= 0) return outer;
            evenOdd = true;
            return outer + Circle(Coords[0], Coords[1], Coords[2]);
        }

        double x0 = Coords[0], y0 = Coords[1], dx = Coords[2] - x0, dy = Coords[3] - y0;
        double length = Math.Sqrt(dx * dx + dy * dy);
        double ux = dx / length, uy = dy / length, nx = -uy, ny = ux;
        double reach = length + new[] { (visible.X0, visible.Y0), (visible.X1, visible.Y0), (visible.X1, visible.Y1), (visible.X0, visible.Y1) }
            .Max(p => Math.Sqrt(Square(p.Item1 - x0) + Square(p.Item2 - y0)));
        double from = ExtendStart ? -reach : 0, to = ExtendEnd ? length + reach : length;
        var corners = new[] { (from, reach), (to, reach), (to, -reach), (from, -reach) }
            .Select(c => (X: x0 + ux * c.Item1 + nx * c.Item2, Y: y0 + uy * c.Item1 + ny * c.Item2)).ToArray();
        var sb = new StringBuilder();
        for (int i = 0; i < corners.Length; i++)
            sb.Append(i == 0 ? 'M' : 'L').Append(SvgText.Number(corners[i].X)).Append(' ').Append(SvgText.Number(corners[i].Y));
        return sb.Append('Z').ToString();
    }

    #endregion

    #region Private Methods

    private static string Circle(double cx, double cy, double r)
    {
        string radius = SvgText.Number(r);
        return $"M{SvgText.Number(cx + r)} {SvgText.Number(cy)}A{radius} {radius} 0 1 0 {SvgText.Number(cx - r)} {SvgText.Number(cy)}" +
               $"A{radius} {radius} 0 1 0 {SvgText.Number(cx + r)} {SvgText.Number(cy)}Z";
    }

    private static string Rectangle((double X0, double Y0, double X1, double Y1) r) =>
        $"M{SvgText.Number(r.X0)} {SvgText.Number(r.Y0)}L{SvgText.Number(r.X1)} {SvgText.Number(r.Y0)}L{SvgText.Number(r.X1)} {SvgText.Number(r.Y1)}L{SvgText.Number(r.X0)} {SvgText.Number(r.Y1)}Z";

    private static double Square(double value) => value * value;

    #endregion

    #endregion

    #region Properties, Indexers

    /// <summary>
    /// Gets the shading coordinates: x0 y0 x1 y1 for an axial shading, x0 y0 r0 x1 y1 r1 for a radial one.
    /// </summary>
    public double[] Coords { get; }

    /// <summary>
    /// Gets whether the colour continues past the end.
    /// </summary>
    public bool ExtendEnd { get; }

    /// <summary>
    /// Gets whether the colour continues before the start.
    /// </summary>
    public bool ExtendStart { get; }

    /// <summary>
    /// Gets whether the shading paints nothing: an axial shading whose ends meet, or a radial one with no size.
    /// </summary>
    public bool IsEmpty => Radial
        ? Coords[5] <= 0
        : Coords[0] == Coords[2] && Coords[1] == Coords[3];

    /// <summary>
    /// Gets whether the shading is radial.
    /// </summary>
    public bool Radial { get; }

    /// <summary>
    /// Gets the colour stops, offsets ascending.
    /// </summary>
    public IReadOnlyList<(double Offset, (double Red, double Green, double Blue) Color)> Stops { get; }

    #endregion
}

/// <summary>
/// A shading's colour function: exponential (type 2), or stitching (type 3) of exponential functions. Sampled and
/// PostScript functions, and stitching that nests, are not drawn.
/// </summary>
internal sealed class ShadingFunction
{
    #region Fields and Constants

    private readonly double[] _bounds;
    private readonly double[] _domain;
    private readonly double[] _encode;
    private readonly (double[] Domain, double[] C0, double[] C1, double N)[] _parts;

    // The most functions a stitching function joins; each adds at least one colour stop.
    private const int MaxParts = 256;

    #endregion

    #region Constructors and Finalizers

    private ShadingFunction(double[] domain, (double[] Domain, double[] C0, double[] C1, double N)[] parts, double[] bounds, double[] encode)
    {
        _domain = domain;
        _parts = parts;
        _bounds = bounds;
        _encode = encode;
    }

    #endregion

    #region Methods

    #region Public Methods

    /// <summary>
    /// Reads a shading function; throws PageRenderException for one the renderer does not draw.
    /// </summary>
    public static ShadingFunction Read(PdfReadValue? value, Func<PdfReadValue?, PdfReadValue?> resolve, int components)
    {
        if (value is not PdfReadDictionary function)
            throw new PageRenderException("The page uses a shading function this preview doesn't draw.");
        int type = Integer(resolve(function["FunctionType"]));
        var domain = Numbers(resolve(function["Domain"]), resolve, 2);
        if (!(domain[1] > domain[0])) throw new PageRenderException("A shading function's domain is not valid.");
        if (type == 2) return new ShadingFunction(domain, new[] { Exponential(function, resolve, components) }, Array.Empty<double>(), new double[] { 0, 1 });
        if (type != 3) throw new PageRenderException("The page uses a shading function this preview doesn't draw.");

        if (resolve(function["Functions"]) is not PdfReadArray { Count: > 0 and <= MaxParts } list)
            throw new PageRenderException("A shading function is not valid.");
        var parts = list.Items.Select(item => resolve(item) is PdfReadDictionary part && Integer(resolve(part["FunctionType"])) == 2
            ? Exponential(part, resolve, components)
            : throw new PageRenderException("The page uses a shading function this preview doesn't draw.")).ToArray();
        var bounds = Numbers(resolve(function["Bounds"]), resolve, parts.Length - 1);
        var encode = Numbers(resolve(function["Encode"]), resolve, parts.Length * 2);
        for (int i = 0; i < bounds.Length; i++)
        {
            double low = i == 0 ? domain[0] : bounds[i - 1];
            if (bounds[i] < low || bounds[i] > domain[1]) throw new PageRenderException("A shading function's bounds are not valid.");
        }
        return new ShadingFunction(domain, parts, bounds, encode);
    }

    /// <summary>
    /// Returns the colour at an input. At a bound between two functions, the one above is used when
    /// <paramref name="fromAbove"/> is true, so a sharp step keeps both of its colours.
    /// </summary>
    public double[] Evaluate(double x, bool fromAbove)
    {
        x = Math.Clamp(x, _domain[0], _domain[1]);
        int k = 0;
        while (k < _bounds.Length && (fromAbove ? x >= _bounds[k] : x > _bounds[k])) k++;
        double low = k == 0 ? _domain[0] : _bounds[k - 1];
        double high = k == _bounds.Length ? _domain[1] : _bounds[k];
        double e0 = _encode[2 * k], e1 = _encode[2 * k + 1];
        double t = high > low ? e0 + (x - low) * (e1 - e0) / (high - low) : e0;

        var (domain, c0, c1, n) = _parts[k];
        t = Math.Clamp(t, domain[0], domain[1]);
        double p = n == 1 ? t : Math.Pow(t, n);
        var result = new double[c0.Length];
        for (int i = 0; i < result.Length; i++) result[i] = Math.Clamp(c0[i] + p * (c1[i] - c0[i]), 0, 1);
        return result;
    }

    #endregion

    #region Private Methods

    private static (double[] Domain, double[] C0, double[] C1, double N) Exponential(PdfReadDictionary function,
        Func<PdfReadValue?, PdfReadValue?> resolve, int components)
    {
        var domain = Numbers(resolve(function["Domain"]), resolve, 2);
        var c0 = function.ContainsKey("C0") ? Numbers(resolve(function["C0"]), resolve, components) : components == 1 ? new double[] { 0 } : throw Invalid();
        var c1 = function.ContainsKey("C1") ? Numbers(resolve(function["C1"]), resolve, components) : components == 1 ? new double[] { 1 } : throw Invalid();
        double n = resolve(function["N"]) is PdfReadNumber exponent && double.IsFinite(exponent.Value) ? exponent.Value : throw Invalid();
        if (!(domain[1] >= domain[0]) || (n != Math.Floor(n) && domain[0] < 0) || (n < 0 && domain[0] <= 0 && domain[1] >= 0)) throw Invalid();
        return (domain, c0, c1, n);
    }

    private static PageRenderException Invalid() => new("A shading function is not valid.");

    private static int Integer(PdfReadValue? value) =>
        value is PdfReadNumber { IsInteger: true } number ? (int)number.IntegerValue : -1;

    private static double[] Numbers(PdfReadValue? value,
        Func<PdfReadValue?, PdfReadValue?> resolve, int count)
    {
        if (value is not PdfReadArray array || array.Count != count) throw Invalid();
        return array.Items.Select(item => resolve(item) is PdfReadNumber n && double.IsFinite(n.Value) ? n.Value : throw Invalid()).ToArray();
    }

    #endregion

    #endregion

    #region Properties, Indexers

    /// <summary>
    /// Gets the inputs where one stitched function hands over to the next.
    /// </summary>
    public IReadOnlyList<double> Breaks => _bounds;

    /// <summary>
    /// Gets whether every function is linear, so the colours between two breaks need no samples.
    /// </summary>
    public bool IsLinear => _parts.All(part => part.N == 1);

    #endregion
}

/// <summary>
/// A pattern selected as a fill or stroke colour: its pattern-to-output transformation, and a drawn tiling cell with
/// its tile, or a gradient.
/// </summary>
internal sealed record RenderPattern(RenderMatrix ToOutput, string? CellId, (double X, double Y, double Width, double Height) Tile, RenderGradient? Gradient);
