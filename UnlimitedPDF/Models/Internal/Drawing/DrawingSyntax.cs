namespace UnlimitedPDF.Models.Internal.Drawing;

/// <summary>
/// Writes the content-stream operators of the page drawing surface (WR-043), with invariant numbers (PR-006).
/// </summary>
internal static class DrawingSyntax
{
    #region Methods

    #region Public Methods

    /// <summary>
    /// Appends a fill colour (<c>rg</c>) or stroke colour (<c>RG</c>).
    /// </summary>
    /// <param name="sb">The content.</param>
    /// <param name="color">The colour.</param>
    /// <param name="stroke">True for the stroke colour.</param>
    public static void AppendColor(StringBuilder sb, PdfColor color, bool stroke)
    {
        sb.Append(PdfNumber.Format(color.R)).Append(' ')
            .Append(PdfNumber.Format(color.G)).Append(' ')
            .Append(PdfNumber.Format(color.B))
            .Append(stroke ? " RG\n" : " rg\n");
    }

    /// <summary>
    /// Appends a matrix as a <c>cm</c> operator.
    /// </summary>
    /// <param name="sb">The content.</param>
    /// <param name="matrix">The matrix.</param>
    public static void AppendMatrix(StringBuilder sb, PdfMatrix matrix)
    {
        // cm = concatenate the matrix to the current transform
        sb.Append(Matrix(matrix)).Append(" cm\n");
    }

    /// <summary>
    /// Appends a path's construction operators, each point moved by <paramref name="transform"/> when given.
    /// </summary>
    /// <param name="sb">The content.</param>
    /// <param name="segments">The path segments.</param>
    /// <param name="transform">The matrix that moves each point, or null to write them as they are.</param>
    public static void AppendPath(StringBuilder sb, IReadOnlyList<PathSegment> segments, PdfMatrix? transform = null)
    {
        foreach (var segment in segments)
        {
            var p = segment.Points;
            switch (segment.Kind)
            {
                case PathSegmentKind.Move: // m = begin a subpath
                    AppendPoint(sb, p[0], p[1], transform);
                    sb.Append(" m\n");
                    break;
                case PathSegmentKind.Line: // l = straight line
                    AppendPoint(sb, p[0], p[1], transform);
                    sb.Append(" l\n");
                    break;
                case PathSegmentKind.Curve: // c = cubic Bézier curve
                    AppendPoint(sb, p[0], p[1], transform);
                    sb.Append(' ');
                    AppendPoint(sb, p[2], p[3], transform);
                    sb.Append(' ');
                    AppendPoint(sb, p[4], p[5], transform);
                    sb.Append(" c\n");
                    break;
                default: // h = close the subpath
                    sb.Append("h\n");
                    break;
            }
        }
    }

    /// <summary>
    /// Appends the line style operators of a stroke style.
    /// </summary>
    /// <param name="sb">The content.</param>
    /// <param name="style">The style.</param>
    public static void AppendStrokeStyle(StringBuilder sb, PdfStrokeStyle style)
    {
        // w = line width, J = cap, j = join, M = miter limit, d = dash pattern and phase
        sb.Append(PdfNumber.Format(style.Width)).Append(" w ")
            .Append((int)style.Cap).Append(" J ")
            .Append((int)style.Join).Append(" j ")
            .Append(PdfNumber.Format(style.MiterLimit)).Append(" M\n");
        if (style.Dash is { } dash)
        {
            sb.Append(NumberArray(dash)).Append(' ')
                .Append(PdfNumber.Format(style.DashPhase)).Append(" d\n");
        }
    }

    /// <summary>
    /// Returns the bounds of a path's points: left, bottom, right, top.
    /// </summary>
    /// <param name="segments">The path segments.</param>
    /// <returns>The four bounds.</returns>
    public static double[] Bounds(IReadOnlyList<PathSegment> segments)
    {
        // A curve lies inside the hull of its control points, so the points' bounds cover the whole path.
        double left = double.MaxValue, bottom = double.MaxValue, right = double.MinValue, top = double.MinValue;
        foreach (var segment in segments)
        {
            for (int i = 0; i + 1 < segment.Points.Length; i += 2)
            {
                left = Math.Min(left, segment.Points[i]);
                right = Math.Max(right, segment.Points[i]);
                bottom = Math.Min(bottom, segment.Points[i + 1]);
                top = Math.Max(top, segment.Points[i + 1]);
            }
        }
        return new[] { left, bottom, right, top };
    }

    /// <summary>
    /// Returns a matrix as six invariant numbers.
    /// </summary>
    /// <param name="matrix">The matrix.</param>
    /// <returns>The text, for example <c>1 0 0 1 10 20</c>.</returns>
    public static string Matrix(PdfMatrix matrix) =>
        $"{PdfNumber.Format(matrix.A)} {PdfNumber.Format(matrix.B)} {PdfNumber.Format(matrix.C)} {PdfNumber.Format(matrix.D)} {PdfNumber.Format(matrix.E)} {PdfNumber.Format(matrix.F)}";

    /// <summary>
    /// Returns numbers as a PDF array of invariant numbers.
    /// </summary>
    /// <param name="values">The numbers.</param>
    /// <returns>The text, for example <c>[0 0.5 1]</c>.</returns>
    public static string NumberArray(IEnumerable<double> values) => "[" + string.Join(" ", values.Select(PdfNumber.Format)) + "]";

    #endregion

    #region Private Methods

    private static void AppendPoint(StringBuilder sb, double x, double y, PdfMatrix? transform)
    {
        // Path points are checked where they are added; only a point moved by a transform (a clip's) can go too far.
        if (transform is { } m)
        {
            (x, y) = m.TransformPoint(x, y);
            if (DrawingNumber.IsTooLarge(x) || DrawingNumber.IsTooLarge(y))
                throw new ArgumentOutOfRangeException(nameof(transform), "A moved point is past what a PDF reader handles.");
        }
        sb.Append(PdfNumber.Format(x)).Append(' ').Append(PdfNumber.Format(y));
    }

    #endregion

    #endregion
}
