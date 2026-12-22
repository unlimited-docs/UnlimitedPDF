namespace UnlimitedPDF;

/// <summary>
/// A gradient between two circles: from the start circle to the end circle.
/// </summary>
public sealed class PdfRadialGradient : PdfGradient
{
    #region Fields and Constants

    private const string RadiusMessage = "The radius must be a finite number of at least 0.";

    #endregion

    #region Constructors and Finalizers

    /// <summary>
    /// Creates a radial gradient from a start circle to an end circle. For a simple round gradient, give both the
    /// same centre, a start radius of 0, and the outer radius as the end radius.
    /// </summary>
    /// <param name="startX">The x-coordinate of the start circle's centre, in points.</param>
    /// <param name="startY">The y-coordinate of the start circle's centre, in points.</param>
    /// <param name="startRadius">The start circle's radius, in points, at least 0.</param>
    /// <param name="endX">The x-coordinate of the end circle's centre, in points.</param>
    /// <param name="endY">The y-coordinate of the end circle's centre, in points.</param>
    /// <param name="endRadius">The end circle's radius, in points, at least 0.</param>
    /// <param name="stops">2 to 10 stops, offsets ascending.</param>
    /// <exception cref="ArgumentNullException"><paramref name="stops"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A coordinate or radius is past 2,147,483,647, a coordinate is not finite, or a radius is negative or not
    /// finite.</exception>
    /// <exception cref="ArgumentException">There are fewer than 2 or more than 10 stops, a stop is null, the
    /// offsets descend, two offsets differ by less than a millionth, an offset is within a millionth of 0 or 1 without
    /// being it, or both radii are under a millionth, so they would be written as 0.</exception>
    [AddedVersion("1.3.0")]
    [Description("Creates a radial gradient from a start circle to an end circle.")]
    public PdfRadialGradient(double startX, double startY, double startRadius, double endX, double endY, double endRadius, IEnumerable<PdfGradientStop> stops)
        : base(stops)
    {
        DrawingNumber.Ensure(startX, nameof(startX));
        DrawingNumber.Ensure(startY, nameof(startY));
        DrawingNumber.Ensure(endX, nameof(endX));
        DrawingNumber.Ensure(endY, nameof(endY));
        DrawingNumber.EnsureNonNegative(startRadius, nameof(startRadius), RadiusMessage);
        DrawingNumber.EnsureNonNegative(endRadius, nameof(endRadius), RadiusMessage);
        // A radius under a millionth is written as 0 (D-020).
        if (DrawingNumber.Written(startRadius) == 0 && DrawingNumber.Written(endRadius) == 0)
            throw new ArgumentException("At least one radius must be greater than zero, written as at least a millionth.", nameof(endRadius));

        StartX = startX;
        StartY = startY;
        StartRadius = startRadius;
        EndX = endX;
        EndY = endY;
        EndRadius = endRadius;
    }

    #endregion

    #region Properties, Indexers

    /// <summary>
    /// Gets the end circle's radius.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets the end circle's radius.")]
    public double EndRadius { get; }

    /// <summary>
    /// Gets the x-coordinate of the end circle's centre.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets the x-coordinate of the end circle's centre.")]
    public double EndX { get; }

    /// <summary>
    /// Gets the y-coordinate of the end circle's centre.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets the y-coordinate of the end circle's centre.")]
    public double EndY { get; }

    /// <summary>
    /// Gets the start circle's radius.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets the start circle's radius.")]
    public double StartRadius { get; }

    /// <summary>
    /// Gets the x-coordinate of the start circle's centre.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets the x-coordinate of the start circle's centre.")]
    public double StartX { get; }

    /// <summary>
    /// Gets the y-coordinate of the start circle's centre.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets the y-coordinate of the start circle's centre.")]
    public double StartY { get; }

    /// <inheritdoc/>
    internal override (int ShadingType, double[] Coords) Geometry => (3, new[] { StartX, StartY, StartRadius, EndX, EndY, EndRadius });

    #endregion
}
