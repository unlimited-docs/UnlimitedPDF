namespace UnlimitedPDF;

/// <summary>
/// A gradient along the line from a start point to an end point.
/// </summary>
public sealed class PdfLinearGradient : PdfGradient
{
    #region Constructors and Finalizers

    /// <summary>
    /// Creates a linear gradient from (<paramref name="startX"/>, <paramref name="startY"/>) to
    /// (<paramref name="endX"/>, <paramref name="endY"/>).
    /// </summary>
    /// <param name="startX">The x-coordinate of the start, in points.</param>
    /// <param name="startY">The y-coordinate of the start, in points.</param>
    /// <param name="endX">The x-coordinate of the end, in points.</param>
    /// <param name="endY">The y-coordinate of the end, in points.</param>
    /// <param name="stops">2 to 10 stops, offsets ascending.</param>
    /// <exception cref="ArgumentNullException"><paramref name="stops"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A coordinate is not finite or is past 2,147,483,647.</exception>
    /// <exception cref="ArgumentException">There are fewer than 2 or more than 10 stops, a stop is null, the
    /// offsets descend, two offsets differ by less than a millionth, an offset is within a millionth of 0 or 1 without
    /// being it, or the start and end are less than a millionth apart, so they would be written as one point.</exception>
    [AddedVersion("1.3.0")]
    [Description("Creates a linear gradient from a start point to an end point.")]
    public PdfLinearGradient(double startX, double startY, double endX, double endY, IEnumerable<PdfGradientStop> stops)
        : base(stops)
    {
        DrawingNumber.Ensure(startX, nameof(startX));
        DrawingNumber.Ensure(startY, nameof(startY));
        DrawingNumber.Ensure(endX, nameof(endX));
        DrawingNumber.Ensure(endY, nameof(endY));
        // Points closer than a millionth are written as the same point (D-020).
        if (DrawingNumber.Written(startX) == DrawingNumber.Written(endX) && DrawingNumber.Written(startY) == DrawingNumber.Written(endY))
            throw new ArgumentException("The start and end must be different points, at least a millionth apart.", nameof(endX));

        StartX = startX;
        StartY = startY;
        EndX = endX;
        EndY = endY;
    }

    #endregion

    #region Properties, Indexers

    /// <summary>
    /// Gets the x-coordinate of the end.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets the x-coordinate of the end.")]
    public double EndX { get; }

    /// <summary>
    /// Gets the y-coordinate of the end.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets the y-coordinate of the end.")]
    public double EndY { get; }

    /// <summary>
    /// Gets the x-coordinate of the start.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets the x-coordinate of the start.")]
    public double StartX { get; }

    /// <summary>
    /// Gets the y-coordinate of the start.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets the y-coordinate of the start.")]
    public double StartY { get; }

    /// <inheritdoc/>
    internal override (int ShadingType, double[] Coords) Geometry => (2, new[] { StartX, StartY, EndX, EndY });

    #endregion
}
