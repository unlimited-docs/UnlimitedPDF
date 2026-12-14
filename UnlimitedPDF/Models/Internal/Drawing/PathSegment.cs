namespace UnlimitedPDF.Models.Internal.Drawing;

/// <summary>
/// The kind of one path segment.
/// </summary>
internal enum PathSegmentKind
{
    Move,
    Line,
    Curve,
    Close,
}

/// <summary>
/// One segment of a <see cref="PdfPath"/>: its kind and its points as x, y pairs (none for a close).
/// </summary>
/// <param name="Kind">The segment kind.</param>
/// <param name="Points">The points, as x, y pairs.</param>
internal readonly record struct PathSegment(PathSegmentKind Kind, double[] Points);
