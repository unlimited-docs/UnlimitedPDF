namespace UnlimitedPDF;

/// <summary>
/// A page's drawing surface (WR-043): fills, strokes, and clips separately built paths, places pictures and glyph
/// runs, and keeps a save and restore stack of transforms and clips. Get it from <see cref="PdfPage.Drawing"/> or
/// <see cref="PdfPage.GetDrawing(PdfDrawingOrigin)"/>. Each call is drawn in call order with the page's <c>Add*</c>
/// content, which the surface's transforms and clips never affect. Invalid values are refused at the call, which then
/// draws nothing.
/// </summary>
public sealed class PdfPageDrawing
{
    #region Fields and Constants

    /// <summary>
    /// The deepest the save stack may nest.
    /// </summary>
    internal const int MaxSaveDepth = 28;

    private readonly List<DrawingClip> _clips = new();
    private readonly double _pageHeight;
    private readonly PdfPage _page;
    private readonly Stack<(PdfMatrix Matrix, int ClipCount)> _saved = new();
    private PdfMatrix _matrix;

    #endregion

    #region Constructors and Finalizers

    internal PdfPageDrawing(PdfPage page, PdfDrawingOrigin origin, double pageHeight)
    {
        if (!Enum.IsDefined(typeof(PdfDrawingOrigin), origin))
            throw new ArgumentOutOfRangeException(nameof(origin), origin, "The origin is not a defined value.");

        _page = page;
        _pageHeight = pageHeight;
        Origin = origin;
        _matrix = BaseMatrix;
    }

    #endregion

    #region Methods

    #region Public Methods

    /// <summary>
    /// Clips everything drawn after this call to the inside of <paramref name="path"/>, as it is placed now; clips
    /// nest, and <see cref="Restore"/> ends the clips set since the matching <see cref="Save"/>.
    /// </summary>
    /// <param name="path">The clipping path.</param>
    /// <param name="rule">How overlapping subpaths decide what is inside.</param>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="path"/> is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="rule"/> is not a defined value.</exception>
    [AddedVersion("1.3.0")]
    [Description("Clips everything drawn after this call to the inside of a path.")]
    public void Clip(PdfPath path, PdfFillRule rule = PdfFillRule.NonZero)
    {
        var segments = Segments(path);
        EnsureRule(rule);

        var sb = new StringBuilder();
        DrawingSyntax.AppendPath(sb, segments, _matrix);
        _clips.Add(new DrawingClip(sb.ToString(), rule));
    }

    /// <summary>
    /// Fills <paramref name="path"/> with a colour.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <param name="color">The colour, each channel from 0 to 1.</param>
    /// <param name="opacity">The opacity from 0 (invisible) to 1 (opaque); it multiplies with what is below.</param>
    /// <param name="rule">How overlapping subpaths decide what is inside.</param>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> or <paramref name="color"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="path"/> is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A colour channel or the opacity is outside 0 to 1, or
    /// <paramref name="rule"/> is not a defined value.</exception>
    [AddedVersion("1.3.0")]
    [Description("Fills a path with a colour at an opacity.")]
    public void Fill(PdfPath path, PdfColor color, double opacity = 1, PdfFillRule rule = PdfFillRule.NonZero)
    {
        var segments = Segments(path);
        EnsureColor(color, nameof(color));
        EnsureOpacity(opacity, nameof(opacity));
        EnsureRule(rule);
        var state = GraphicsStateResource.For(opacity, 1);

        Record((sb, context) =>
        {
            GraphicsStateResource.Append(sb, context, state);
            DrawingSyntax.AppendColor(sb, color, stroke: false);
            DrawingSyntax.AppendPath(sb, segments);
            sb.Append(rule == PdfFillRule.EvenOdd ? "f*\n" : "f\n"); // f = fill non-zero, f* = fill even-odd
        });
    }

    /// <summary>
    /// Fills <paramref name="path"/> with one colour and strokes it with another.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <param name="fillColor">The fill colour, each channel from 0 to 1.</param>
    /// <param name="strokeColor">The stroke colour, each channel from 0 to 1.</param>
    /// <param name="style">The stroke style, or null for a solid line one point wide.</param>
    /// <param name="fillOpacity">The fill opacity from 0 to 1.</param>
    /// <param name="strokeOpacity">The stroke opacity from 0 to 1.</param>
    /// <param name="rule">How overlapping subpaths decide what is inside.</param>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> or a colour is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="path"/> is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A colour channel or an opacity is outside 0 to 1, or
    /// <paramref name="rule"/> is not a defined value.</exception>
    [AddedVersion("1.3.0")]
    [Description("Fills a path with one colour and strokes it with another, each at its own opacity.")]
    public void FillAndStroke(PdfPath path, PdfColor fillColor, PdfColor strokeColor, PdfStrokeStyle? style = null, double fillOpacity = 1, double strokeOpacity = 1, PdfFillRule rule = PdfFillRule.NonZero)
    {
        var segments = Segments(path);
        EnsureColor(fillColor, nameof(fillColor));
        EnsureColor(strokeColor, nameof(strokeColor));
        EnsureOpacity(fillOpacity, nameof(fillOpacity));
        EnsureOpacity(strokeOpacity, nameof(strokeOpacity));
        EnsureRule(rule);
        var stroke = (style ?? new PdfStrokeStyle()).Clone();
        var state = GraphicsStateResource.For(fillOpacity, strokeOpacity);

        Record((sb, context) =>
        {
            GraphicsStateResource.Append(sb, context, state);
            DrawingSyntax.AppendColor(sb, fillColor, stroke: false);
            DrawingSyntax.AppendColor(sb, strokeColor, stroke: true);
            DrawingSyntax.AppendStrokeStyle(sb, stroke);
            DrawingSyntax.AppendPath(sb, segments);
            sb.Append(rule == PdfFillRule.EvenOdd ? "B*\n" : "B\n"); // B = fill and stroke non-zero, B* = even-odd
        });
    }

    /// <summary>
    /// Restores the transform and clips saved by the matching <see cref="Save"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">There is no matching <see cref="Save"/>.</exception>
    [AddedVersion("1.3.0")]
    [Description("Restores the transform and clips saved by the matching Save.")]
    public void Restore()
    {
        if (_saved.Count == 0) throw new InvalidOperationException("Restore needs a matching Save.");
        var (matrix, clipCount) = _saved.Pop();
        _matrix = matrix;
        _clips.RemoveRange(clipCount, _clips.Count - clipCount);
    }

    /// <summary>
    /// Rotates later drawing by <paramref name="degrees"/> around (<paramref name="centerX"/>,
    /// <paramref name="centerY"/>); positive angles turn counterclockwise when y goes up.
    /// </summary>
    /// <param name="degrees">The angle, in degrees.</param>
    /// <param name="centerX">The x-coordinate of the centre, in points.</param>
    /// <param name="centerY">The y-coordinate of the centre, in points.</param>
    /// <exception cref="ArgumentOutOfRangeException">A value is not finite.</exception>
    [AddedVersion("1.3.0")]
    [Description("Rotates later drawing by an angle in degrees around a centre point.")]
    public void Rotate(double degrees, double centerX = 0, double centerY = 0) =>
        Transform(PdfMatrix.CreateRotation(degrees, centerX, centerY));

    /// <summary>
    /// Saves the current transform and clips, for the matching <see cref="Restore"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">Saves would nest deeper than 28.</exception>
    [AddedVersion("1.3.0")]
    [Description("Saves the current transform and clips for the matching Restore.")]
    public void Save()
    {
        if (_saved.Count >= MaxSaveDepth)
            throw new InvalidOperationException($"Saves cannot nest deeper than {MaxSaveDepth}.");
        _saved.Push((_matrix, _clips.Count));
    }

    /// <summary>
    /// Scales later drawing by <paramref name="scaleX"/> across and <paramref name="scaleY"/> up.
    /// </summary>
    /// <param name="scaleX">The horizontal factor.</param>
    /// <param name="scaleY">The vertical factor.</param>
    /// <exception cref="ArgumentOutOfRangeException">A factor is not finite.</exception>
    [AddedVersion("1.3.0")]
    [Description("Scales later drawing by a horizontal and a vertical factor.")]
    public void Scale(double scaleX, double scaleY) => Transform(PdfMatrix.CreateScale(scaleX, scaleY));

    /// <summary>
    /// Strokes <paramref name="path"/> with a colour.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <param name="color">The colour, each channel from 0 to 1.</param>
    /// <param name="style">The stroke style, or null for a solid line one point wide.</param>
    /// <param name="opacity">The opacity from 0 (invisible) to 1 (opaque); it multiplies with what is below.</param>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> or <paramref name="color"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="path"/> is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A colour channel or the opacity is outside 0 to 1.</exception>
    [AddedVersion("1.3.0")]
    [Description("Strokes a path with a colour at an opacity.")]
    public void Stroke(PdfPath path, PdfColor color, PdfStrokeStyle? style = null, double opacity = 1)
    {
        var segments = Segments(path);
        EnsureColor(color, nameof(color));
        EnsureOpacity(opacity, nameof(opacity));
        var stroke = (style ?? new PdfStrokeStyle()).Clone();
        var state = GraphicsStateResource.For(1, opacity);

        Record((sb, context) =>
        {
            GraphicsStateResource.Append(sb, context, state);
            DrawingSyntax.AppendColor(sb, color, stroke: true);
            DrawingSyntax.AppendStrokeStyle(sb, stroke);
            DrawingSyntax.AppendPath(sb, segments);
            sb.Append("S\n"); // S = stroke
        });
    }

    /// <summary>
    /// Applies <paramref name="matrix"/> to later drawing, before the transform already in force.
    /// </summary>
    /// <param name="matrix">The transform.</param>
    [AddedVersion("1.3.0")]
    [Description("Applies a matrix to later drawing, before the transform already in force.")]
    public void Transform(PdfMatrix matrix) => _matrix = matrix.Then(_matrix);

    /// <summary>
    /// Moves later drawing by (<paramref name="x"/>, <paramref name="y"/>) points.
    /// </summary>
    /// <param name="x">The horizontal move, in points.</param>
    /// <param name="y">The vertical move, in points.</param>
    /// <exception cref="ArgumentOutOfRangeException">A value is not finite.</exception>
    [AddedVersion("1.3.0")]
    [Description("Moves later drawing by a horizontal and a vertical distance in points.")]
    public void Translate(double x, double y) => Transform(PdfMatrix.CreateTranslation(x, y));

    #endregion

    #region Internal Methods

    /// <summary>
    /// Checks that each channel of <paramref name="color"/> is a finite number from 0 to 1.
    /// </summary>
    internal static void EnsureColor(PdfColor color, string paramName)
    {
        if (color is null) throw new ArgumentNullException(paramName);
        foreach (double channel in new[] { color.R, color.G, color.B })
        {
            if (double.IsNaN(channel) || channel < 0 || channel > 1)
                throw new ArgumentOutOfRangeException(paramName, channel, "Each colour channel must be a number from 0 to 1.");
        }
    }

    /// <summary>
    /// Checks that <paramref name="opacity"/> is a number from 0 to 1.
    /// </summary>
    internal static void EnsureOpacity(double opacity, string paramName)
    {
        if (double.IsNaN(opacity) || opacity < 0 || opacity > 1)
            throw new ArgumentOutOfRangeException(paramName, opacity, "The opacity must be a number from 0 to 1.");
    }

    /// <summary>
    /// Records a drawing command with the clips and transform in force now.
    /// </summary>
    /// <param name="body">Writes the command's own operators.</param>
    internal void Record(Action<StringBuilder, DrawingContext> body) =>
        _page.AddDrawingCommand(new DrawingCommand(_clips.ToArray(), _matrix, body));

    /// <summary>
    /// Returns the segments of a path that may be drawn, or throws.
    /// </summary>
    internal static PathSegment[] Segments(PdfPath path)
    {
        if (path is null) throw new ArgumentNullException(nameof(path));
        if (path.IsEmpty) throw new ArgumentException("The path has no segments.", nameof(path));
        return path.Snapshot();
    }

    #endregion

    #region Private Methods

    private static void EnsureRule(PdfFillRule rule)
    {
        if (!Enum.IsDefined(typeof(PdfFillRule), rule))
            throw new ArgumentOutOfRangeException(nameof(rule), rule, "The fill rule is not a defined value.");
    }

    #endregion

    #endregion

    #region Properties, Indexers

    /// <summary>
    /// Gets where this surface measures from.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets where this surface measures from.")]
    public PdfDrawingOrigin Origin { get; }

    /// <summary>
    /// Gets the transform in force, from the surface's coordinates to the page's bottom-left coordinates.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets the transform in force, from the surface's coordinates to the page's coordinates.")]
    public PdfMatrix CurrentTransform => _matrix;

    /// <summary>
    /// Gets how deep the save stack is now.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets how deep the save stack is now.")]
    public int SaveDepth => _saved.Count;

    /// <summary>
    /// Gets the matrix from this surface's origin to the page's bottom-left origin.
    /// </summary>
    internal PdfMatrix BaseMatrix => Origin == PdfDrawingOrigin.TopLeft ? new PdfMatrix(1, 0, 0, -1, 0, _pageHeight) : PdfMatrix.Identity;

    #endregion
}
