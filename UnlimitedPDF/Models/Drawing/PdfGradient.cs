namespace UnlimitedPDF;

/// <summary>
/// A gradient for <see cref="PdfPageDrawing.Fill(PdfPath, PdfGradient, PdfFillRule)"/>: 2 to 10 stops with offsets
/// in ascending order, placed in the drawing surface's coordinates. Use <see cref="PdfLinearGradient"/> or
/// <see cref="PdfRadialGradient"/>.
/// </summary>
public abstract class PdfGradient
{
    #region Fields and Constants

    /// <summary>
    /// The most stops a gradient may have.
    /// </summary>
    internal const int MaxStops = 10;

    #endregion

    #region Constructors and Finalizers

    private protected PdfGradient(IEnumerable<PdfGradientStop> stops)
    {
        if (stops is null) throw new ArgumentNullException(nameof(stops));
        var list = stops.ToArray();
        if (list.Length < 2 || list.Length > MaxStops)
            throw new ArgumentException($"A gradient needs 2 to {MaxStops} stops; it has {list.Length}.", nameof(stops));
        for (int i = 0; i < list.Length; i++)
        {
            if (list[i] is null) throw new ArgumentException("A stop is null.", nameof(stops));
            if (i > 0 && list[i].Offset < list[i - 1].Offset)
                throw new ArgumentException("The stops' offsets must be in ascending order.", nameof(stops));
            // Equal offsets make a hard edge; offsets that differ by less than a millionth would be written as one.
            if (i > 0 && list[i].Offset != list[i - 1].Offset && DrawingNumber.Written(list[i].Offset) == DrawingNumber.Written(list[i - 1].Offset))
                throw new ArgumentException("Two stops' offsets differ by less than a millionth, so they would be written as the same offset.", nameof(stops));
            // The gradient runs from 0 to 1, so an offset within a millionth of an end would be written as that end.
            if (list[i].Offset is not 0 and not 1 && DrawingNumber.Written(list[i].Offset) is 0 or 1)
                throw new ArgumentException("A stop's offset is within a millionth of 0 or 1, so it would be written as that end; use 0 or 1.", nameof(stops));
        }
        Stops = Array.AsReadOnly(list);
    }

    #endregion

    #region Properties, Indexers

    /// <summary>
    /// Gets or sets whether the end colour continues after the gradient's end. The default is true.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets or sets whether the end colour continues after the gradient's end.")]
    public bool ExtendEnd { get; set; } = true;

    /// <summary>
    /// Gets or sets whether the start colour continues before the gradient's start. The default is true.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets or sets whether the start colour continues before the gradient's start.")]
    public bool ExtendStart { get; set; } = true;

    /// <summary>
    /// Gets the stops, in ascending order of offset.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets the stops, in ascending order of offset.")]
    public IReadOnlyList<PdfGradientStop> Stops { get; }

    /// <summary>
    /// Gets the shading's type number and coordinates.
    /// </summary>
    internal abstract (int ShadingType, double[] Coords) Geometry { get; }

    #endregion
}
