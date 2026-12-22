namespace UnlimitedPDF.Models.Internal.Drawing;

/// <summary>
/// An axial or radial shading for a gradient (AC-07): the stops become exponential functions joined by a stitching
/// function, in RGB for the colours or in gray for the stops' opacities (the soft mask).
/// </summary>
internal sealed class ShadingResource : DrawingResource
{
    #region Fields and Constants

    private readonly string _dictionary;

    #endregion

    #region Constructors and Finalizers

    private ShadingResource(string dictionary) => _dictionary = dictionary;

    #endregion

    #region Methods

    #region Public Methods

    /// <summary>
    /// Returns the colour shading of <paramref name="gradient"/>.
    /// </summary>
    public static ShadingResource Colors(PdfGradient gradient) =>
        new(Build(gradient, "/DeviceRGB", stop => new[] { stop.Color.R, stop.Color.G, stop.Color.B }));

    /// <summary>
    /// Returns the gray shading of <paramref name="gradient"/>'s opacities, for its soft mask.
    /// </summary>
    public static ShadingResource Opacities(PdfGradient gradient) =>
        new(Build(gradient, "/DeviceGray", stop => new[] { stop.Opacity }));

    /// <inheritdoc/>
    public override (string Dictionary, byte[]? Stream) Write(DrawingObjectWriter writer) => (_dictionary, null);

    #endregion

    #region Private Methods

    private static string Build(PdfGradient gradient, string colorSpace, Func<PdfGradientStop, double[]> values)
    {
        var (type, coords) = gradient.Geometry;
        var sb = new StringBuilder();
        sb.Append("<< /ShadingType ").Append(type)
          .Append(" /ColorSpace ").Append(colorSpace)
          .Append(" /Coords ").Append(DrawingSyntax.NumberArray(coords))
          .Append(" /Function ").Append(Function(gradient.Stops, values))
          .Append(" /Extend [").Append(gradient.ExtendStart ? "true" : "false").Append(' ').Append(gradient.ExtendEnd ? "true" : "false").Append("] >>");
        return sb.ToString();
    }

    // The stops padded to cover 0 to 1 and joined: one exponential function per span, stitched when there are
    // several. A span of zero length (two stops at one offset) is a hard edge and is left out.
    private static string Function(IReadOnlyList<PdfGradientStop> stops, Func<PdfGradientStop, double[]> values)
    {
        var points = stops.Select(s => (s.Offset, Values: values(s))).ToList();
        if (points[0].Offset > 0) points.Insert(0, (0, points[0].Values));
        if (points[^1].Offset < 1) points.Add((1, points[^1].Values));

        var spans = new List<(double Start, double End, double[] From, double[] To)>();
        for (int i = 1; i < points.Count; i++)
        {
            if (points[i].Offset > points[i - 1].Offset) spans.Add((points[i - 1].Offset, points[i].Offset, points[i - 1].Values, points[i].Values));
        }

        static string Exponential((double Start, double End, double[] From, double[] To) span) =>
            $"<< /FunctionType 2 /Domain [0 1] /C0 {DrawingSyntax.NumberArray(span.From)} /C1 {DrawingSyntax.NumberArray(span.To)} /N 1 >>";

        if (spans.Count == 1) return Exponential(spans[0]);

        var bounds = spans.Skip(1).Select(s => s.Start);
        var encode = string.Join(" ", spans.Select(_ => "0 1"));
        return $"<< /FunctionType 3 /Domain [0 1] /Functions [{string.Join(" ", spans.Select(Exponential))}] /Bounds {DrawingSyntax.NumberArray(bounds)} /Encode [{encode}] >>";
    }

    #endregion

    #endregion

    #region Properties, Indexers

    /// <inheritdoc/>
    public override string? Category => "Shading";

    /// <inheritdoc/>
    public override string Key => "sh:" + _dictionary;

    /// <inheritdoc/>
    public override string Prefix => "Sh";

    #endregion
}
