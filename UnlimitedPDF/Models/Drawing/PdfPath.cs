using UnlimitedPDF.Models.Internal.Drawing;

namespace UnlimitedPDF;

/// <summary>
/// A shape built from straight lines and cubic Bézier curves, in one or more subpaths, for a page's drawing surface to
/// fill, stroke, or clip with (WR-043). Points are in the surface's coordinates at the time it is drawn. One path can
/// be drawn any number of times; changes after a draw call do not change what that call drew.
/// </summary>
public sealed class PdfPath
{
    #region Fields and Constants

    // Kappa: the control-point distance, as a fraction of the radius, that makes four cubic curves an ellipse.
    private const double Kappa = 0.5522847498307936;
    private const string SizeMessage = "The value must be a finite number of points, zero or greater.";

    private readonly List<PathSegment> _segments = new();
    private bool _open;

    #endregion

    #region Constructors and Finalizers

    /// <summary>
    /// Initializes an empty path.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Initializes an empty path.")]
    public PdfPath()
    {
    }

    #endregion

    #region Methods

    #region Public Methods

    /// <summary>
    /// Adds a closed ellipse subpath that fits the box whose bottom-left corner is (<paramref name="x"/>,
    /// <paramref name="y"/>), drawn as four cubic curves.
    /// </summary>
    /// <param name="x">The x-coordinate of the box's corner, in points.</param>
    /// <param name="y">The y-coordinate of the box's corner, in points.</param>
    /// <param name="width">The box width, in points.</param>
    /// <param name="height">The box height, in points.</param>
    /// <returns>This path.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A value is not finite or is past 2,147,483,647, or a size is negative.</exception>
    [AddedVersion("1.3.0")]
    [Description("Adds a closed ellipse subpath that fits a box.")]
    public PdfPath AddEllipse(double x, double y, double width, double height)
    {
        DrawingNumber.Ensure(x, nameof(x));
        DrawingNumber.Ensure(y, nameof(y));
        DrawingNumber.EnsureNonNegative(width, nameof(width), SizeMessage);
        DrawingNumber.EnsureNonNegative(height, nameof(height), SizeMessage);
        EnsureFarEdges(x, y, width, height);

        double rx = width / 2, ry = height / 2, cx = x + rx, cy = y + ry, kx = rx * Kappa, ky = ry * Kappa;
        // cx + rx can round a step past x + width at the limit, so every point is checked before any is added (L4-09).
        foreach (double px in new[] { cx - rx, cx - kx, cx + kx, cx + rx }) DrawingNumber.Ensure(px, nameof(width));
        foreach (double py in new[] { cy - ry, cy - ky, cy + ky, cy + ry }) DrawingNumber.Ensure(py, nameof(height));
        MoveTo(cx + rx, cy);
        CurveTo(cx + rx, cy + ky, cx + kx, cy + ry, cx, cy + ry);
        CurveTo(cx - kx, cy + ry, cx - rx, cy + ky, cx - rx, cy);
        CurveTo(cx - rx, cy - ky, cx - kx, cy - ry, cx, cy - ry);
        CurveTo(cx + kx, cy - ry, cx + rx, cy - ky, cx + rx, cy);
        return Close();
    }

    /// <summary>
    /// Adds a closed rectangle subpath with its corner at (<paramref name="x"/>, <paramref name="y"/>).
    /// </summary>
    /// <param name="x">The x-coordinate of the corner, in points.</param>
    /// <param name="y">The y-coordinate of the corner, in points.</param>
    /// <param name="width">The width, in points.</param>
    /// <param name="height">The height, in points.</param>
    /// <returns>This path.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A value is not finite or is past 2,147,483,647, or a size is negative.</exception>
    [AddedVersion("1.3.0")]
    [Description("Adds a closed rectangle subpath.")]
    public PdfPath AddRectangle(double x, double y, double width, double height)
    {
        DrawingNumber.Ensure(x, nameof(x));
        DrawingNumber.Ensure(y, nameof(y));
        DrawingNumber.EnsureNonNegative(width, nameof(width), SizeMessage);
        DrawingNumber.EnsureNonNegative(height, nameof(height), SizeMessage);
        EnsureFarEdges(x, y, width, height);

        MoveTo(x, y);
        LineTo(x + width, y);
        LineTo(x + width, y + height);
        LineTo(x, y + height);
        return Close();
    }

    /// <summary>
    /// Closes the current subpath with a straight line back to its start point.
    /// </summary>
    /// <returns>This path.</returns>
    /// <exception cref="InvalidOperationException">No subpath is open.</exception>
    [AddedVersion("1.3.0")]
    [Description("Closes the current subpath with a straight line back to its start point.")]
    public PdfPath Close()
    {
        if (!_open) throw new InvalidOperationException("Close needs an open subpath: call MoveTo first.");
        _segments.Add(new PathSegment(PathSegmentKind.Close, Array.Empty<double>()));
        _open = false;
        return this;
    }

    /// <summary>
    /// Adds a cubic Bézier curve from the current point to (<paramref name="x"/>, <paramref name="y"/>) with control
    /// points (<paramref name="x1"/>, <paramref name="y1"/>) and (<paramref name="x2"/>, <paramref name="y2"/>).
    /// </summary>
    /// <param name="x1">The first control point's x-coordinate, in points.</param>
    /// <param name="y1">The first control point's y-coordinate, in points.</param>
    /// <param name="x2">The second control point's x-coordinate, in points.</param>
    /// <param name="y2">The second control point's y-coordinate, in points.</param>
    /// <param name="x">The end point's x-coordinate, in points.</param>
    /// <param name="y">The end point's y-coordinate, in points.</param>
    /// <returns>This path.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A value is not finite or is past 2,147,483,647.</exception>
    /// <exception cref="InvalidOperationException">No subpath is open.</exception>
    [AddedVersion("1.3.0")]
    [Description("Adds a cubic Bezier curve from the current point to an end point through two control points.")]
    public PdfPath CurveTo(double x1, double y1, double x2, double y2, double x, double y)
    {
        DrawingNumber.Ensure(x1, nameof(x1));
        DrawingNumber.Ensure(y1, nameof(y1));
        DrawingNumber.Ensure(x2, nameof(x2));
        DrawingNumber.Ensure(y2, nameof(y2));
        DrawingNumber.Ensure(x, nameof(x));
        DrawingNumber.Ensure(y, nameof(y));
        EnsureOpen(nameof(CurveTo));
        _segments.Add(new PathSegment(PathSegmentKind.Curve, new[] { x1, y1, x2, y2, x, y }));
        return this;
    }

    /// <summary>
    /// Adds a straight line from the current point to (<paramref name="x"/>, <paramref name="y"/>).
    /// </summary>
    /// <param name="x">The end point's x-coordinate, in points.</param>
    /// <param name="y">The end point's y-coordinate, in points.</param>
    /// <returns>This path.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A value is not finite or is past 2,147,483,647.</exception>
    /// <exception cref="InvalidOperationException">No subpath is open.</exception>
    [AddedVersion("1.3.0")]
    [Description("Adds a straight line from the current point to an end point.")]
    public PdfPath LineTo(double x, double y)
    {
        DrawingNumber.Ensure(x, nameof(x));
        DrawingNumber.Ensure(y, nameof(y));
        EnsureOpen(nameof(LineTo));
        _segments.Add(new PathSegment(PathSegmentKind.Line, new[] { x, y }));
        return this;
    }

    /// <summary>
    /// Starts a new subpath at (<paramref name="x"/>, <paramref name="y"/>).
    /// </summary>
    /// <param name="x">The start point's x-coordinate, in points.</param>
    /// <param name="y">The start point's y-coordinate, in points.</param>
    /// <returns>This path.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A value is not finite or is past 2,147,483,647.</exception>
    [AddedVersion("1.3.0")]
    [Description("Starts a new subpath at a point.")]
    public PdfPath MoveTo(double x, double y)
    {
        DrawingNumber.Ensure(x, nameof(x));
        DrawingNumber.Ensure(y, nameof(y));
        _segments.Add(new PathSegment(PathSegmentKind.Move, new[] { x, y }));
        _open = true;
        return this;
    }

    #endregion

    #region Internal Methods

    /// <summary>
    /// Returns a copy of the segments as they are now, so later changes to the path do not reach a draw call.
    /// </summary>
    /// <returns>The segments.</returns>
    internal PathSegment[] Snapshot() => _segments.ToArray();

    #endregion

    #region Private Methods

    // Checks a box's far edges before any segment is added, so a refused box leaves the path as it was and names the
    // size that goes too far (review Pass 4, L4-08).
    private static void EnsureFarEdges(double x, double y, double width, double height)
    {
        DrawingNumber.Ensure(x + width, nameof(width));
        DrawingNumber.Ensure(y + height, nameof(height));
    }

    private void EnsureOpen(string method)
    {
        if (!_open) throw new InvalidOperationException($"{method} needs an open subpath: call MoveTo first.");
    }

    #endregion

    #endregion

    #region Properties, Indexers

    /// <summary>
    /// Gets whether the path has no segments.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets whether the path has no segments.")]
    public bool IsEmpty => _segments.Count == 0;

    #endregion
}
