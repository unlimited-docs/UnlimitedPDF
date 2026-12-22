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

    private readonly Action<DrawingCommand> _add;
    private readonly List<DrawingClip> _clips = new();
    private bool _finished;
    private PdfMatrix _matrix;
    private readonly double _pageHeight;
    private readonly Stack<(PdfMatrix Matrix, int ClipCount)> _saved = new();

    #endregion

    #region Constructors and Finalizers

    /// <summary>
    /// Creates the surface of a page.
    /// </summary>
    internal PdfPageDrawing(PdfPage page, PdfDrawingOrigin origin, double pageHeight)
        : this(page.AddDrawingCommand, origin, pageHeight, isCell: false)
    {
    }

    /// <summary>
    /// Creates a surface that hands each call to <paramref name="add"/>: a page's, or a pattern cell's.
    /// </summary>
    internal PdfPageDrawing(Action<DrawingCommand> add, PdfDrawingOrigin origin, double pageHeight, bool isCell)
    {
        if (!Enum.IsDefined(typeof(PdfDrawingOrigin), origin))
            throw new ArgumentOutOfRangeException(nameof(origin), origin, "The origin is not a defined value.");

        _add = add;
        IsCell = isCell;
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
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="rule"/> is not a defined value, or a point of
    /// <paramref name="path"/> is not finite or is past 2,147,483,647 under the transform in force.</exception>
    [AddedVersion("1.3.0")]
    [Description("Clips everything drawn after this call to the inside of a path.")]
    public void Clip(PdfPath path, PdfFillRule rule = PdfFillRule.NonZero)
    {
        var segments = Segments(path);
        EnsureRule(rule);

        var sb = new StringBuilder();
        try
        {
            DrawingSyntax.AppendPath(sb, segments, _matrix);
        }
        catch (ArgumentOutOfRangeException)
        {
            throw new ArgumentOutOfRangeException(nameof(path), "Under the transform in force, a point of the path is not finite or is past 2,147,483,647.");
        }
        _clips.Add(new DrawingClip(sb.ToString(), rule));
    }

    /// <summary>
    /// Draws a run of glyphs a layout engine has chosen and placed, in one colour, with the first glyph's pen at
    /// (<paramref name="x"/>, <paramref name="y"/>) on the baseline, under the transform and clips in force. The text
    /// runs left to right and stays upright on either origin; it copies and searches as the run's text. Any loaded
    /// font works, including a weight instance of a variable font.
    /// </summary>
    /// <param name="font">The font the glyph IDs belong to.</param>
    /// <param name="fontSize">The font size, in points.</param>
    /// <param name="run">The glyphs.</param>
    /// <param name="x">The x-coordinate of the first glyph's pen, in points.</param>
    /// <param name="y">The y-coordinate of the baseline, in points.</param>
    /// <param name="color">The colour, each channel from 0 to 1.</param>
    /// <param name="opacity">The opacity from 0 to 1.</param>
    /// <exception cref="ArgumentNullException"><paramref name="font"/>, <paramref name="run"/>, or
    /// <paramref name="color"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The font size is not a finite number greater than zero, is
    /// written as 0, or is past 2,147,483,647, a coordinate is not finite or is past 2,147,483,647, a colour channel or the
    /// opacity is outside 0 to 1, a glyph ID is not in the font, or at this font size the run's advances and offsets
    /// place a glyph where the written position is not finite or is past 2,147,483,647.</exception>
    /// <exception cref="InvalidOperationException">The surface draws a pattern's cell.</exception>
    [AddedVersion("1.3.0")]
    [Description("Draws a run of chosen and placed glyphs in one colour.")]
    public void DrawGlyphs(PdfFont font, double fontSize, PdfGlyphRun run, double x, double y, PdfColor color, double opacity = 1)
    {
        if (font is null) throw new ArgumentNullException(nameof(font));
        DrawingNumber.EnsureSize(fontSize, nameof(fontSize));
        if (run is null) throw new ArgumentNullException(nameof(run));
        DrawingNumber.Ensure(x, nameof(x));
        DrawingNumber.Ensure(y, nameof(y));
        EnsureColor(color, nameof(color));
        EnsureOpacity(opacity, nameof(opacity));
        int glyphCount = font.Font.GlyphCount;
        foreach (int glyph in run.GlyphIds)
        {
            if (glyph >= glyphCount)
                throw new ArgumentOutOfRangeException(nameof(run), glyph, $"Glyph {glyph} is not in the font, which has {glyphCount} glyphs.");
        }
        if (IsCell) throw new InvalidOperationException("Glyph runs cannot be drawn in a pattern's cell.");
        if (run.GlyphIds.Count == 0) return;
        var adjustments = GlyphRunSyntax.Adjustments(font, fontSize, run)
            ?? throw new ArgumentOutOfRangeException(nameof(run), "At this font size, the run's advances and offsets place a glyph past what a PDF reader handles.");

        var state = GraphicsStateResource.For(opacity, 1);
        bool flip = Origin == PdfDrawingOrigin.TopLeft;
        Record((sb, sink) =>
        {
            GraphicsStateResource.Append(sb, sink, state);
            DrawingSyntax.AppendColor(sb, color, stroke: false);
            GlyphRunSyntax.Append(sb, sink, font, fontSize, run, adjustments, x, y, flip);
        });
    }

    /// <summary>
    /// Draws <paramref name="image"/> in the box at (<paramref name="x"/>, <paramref name="y"/>) with the given size,
    /// under the transform and clips in force. The box's corner is its bottom-left on a bottom-left surface and its
    /// top-left on a top-left surface; the picture is upright either way. Use <see cref="Clip"/> to crop it.
    /// </summary>
    /// <param name="image">The image.</param>
    /// <param name="x">The x-coordinate of the box's corner, in points.</param>
    /// <param name="y">The y-coordinate of the box's corner, in points.</param>
    /// <param name="width">The box width, in points.</param>
    /// <param name="height">The box height, in points.</param>
    /// <param name="opacity">The opacity from 0 to 1; it multiplies with the image's own transparency.</param>
    /// <exception cref="ArgumentNullException"><paramref name="image"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A coordinate is not finite or is past 2,147,483,647, a size is not a
    /// finite number greater than zero, is written as 0, or is past 2,147,483,647, the box's far corner is not finite or is
    /// past 2,147,483,647, or the opacity is outside 0 to 1.</exception>
    [AddedVersion("1.3.0")]
    [Description("Draws an image in a box under the transform and clips in force.")]
    public void DrawImage(PdfImage image, double x, double y, double width, double height, double opacity = 1)
    {
        if (image is null) throw new ArgumentNullException(nameof(image));
        DrawingNumber.Ensure(x, nameof(x));
        DrawingNumber.Ensure(y, nameof(y));
        DrawingNumber.EnsureSize(width, nameof(width));
        DrawingNumber.EnsureSize(height, nameof(height));
        EnsureOpacity(opacity, nameof(opacity));

        var data = image.Data;
        var (a, b, c, d, e, f) = PdfImageElement.OrientationMatrix(data.Orientation, width, height);
        var box = new PdfMatrix(a, b, c, d, e, f);
        // Both far corners are checked whatever the picture's orientation, under the parameter that moves them.
        Corner(x + width, nameof(x));
        double far = Corner(y + height, nameof(y));
        // On a top-left surface y goes down, so the box is flipped back to keep the picture upright.
        var place = Combine(box, Origin == PdfDrawingOrigin.TopLeft
            ? new PdfMatrix(1, 0, 0, -1, x, far)
            : PdfMatrix.CreateTranslation(x, y), nameof(x), nameof(y));
        var state = GraphicsStateResource.For(opacity, 1);

        Record((sb, sink) =>
        {
            GraphicsStateResource.Append(sb, sink, state);
            DrawingSyntax.AppendMatrix(sb, place);
            sb.Append(sink.ImageName(data)).Append(" Do\n"); // Do = draw the image
        });
    }

    /// <summary>
    /// Fills <paramref name="path"/> with a gradient placed in this surface's coordinates, under the transform and
    /// clips in force. Stops with an opacity below 1 fade the fill through a soft mask.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <param name="gradient">The gradient.</param>
    /// <param name="rule">How overlapping subpaths decide what is inside.</param>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> or <paramref name="gradient"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="path"/> is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="rule"/> is not a defined value.</exception>
    [AddedVersion("1.3.0")]
    [Description("Fills a path with a linear or radial gradient.")]
    public void Fill(PdfPath path, PdfGradient gradient, PdfFillRule rule = PdfFillRule.NonZero)
    {
        var segments = Segments(path);
        if (gradient is null) throw new ArgumentNullException(nameof(gradient));
        EnsureRule(rule);

        var colors = ShadingResource.Colors(gradient);
        GraphicsStateResource? state = null;
        if (gradient.Stops.Any(stop => stop.Opacity < 1))
            state = new GraphicsStateResource(1, 1, new SoftMaskResource(ShadingResource.Opacities(gradient), DrawingSyntax.Bounds(segments)));

        Record((sb, sink) =>
        {
            GraphicsStateResource.Append(sb, sink, state);
            DrawingSyntax.AppendPath(sb, segments);
            sb.Append(rule == PdfFillRule.EvenOdd ? "W* n\n" : "W n\n"); // W n = clip to the path, W* n = even-odd
            sb.Append(sink.Drawing.Name(colors)).Append(" sh\n"); // sh = paint the shading over the clip
        });
    }

    /// <summary>
    /// Fills <paramref name="path"/> with a pattern: a tiled cell (<see cref="PdfTilingPattern"/>) or a tiled picture
    /// (<see cref="PdfImagePattern"/>), placed in this surface's coordinates under the transform in force. The
    /// pattern's cell is drawn once, when the pattern is first used.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <param name="pattern">The pattern.</param>
    /// <param name="rule">How overlapping subpaths decide what is inside.</param>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> or <paramref name="pattern"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="path"/> is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="rule"/> is not a defined value, or the
    /// pattern placed under the transform in force is not finite or is past 2,147,483,647.</exception>
    /// <exception cref="InvalidOperationException">The pattern is used inside its own cell, or patterns nest more
    /// than 8 deep.</exception>
    [AddedVersion("1.3.0")]
    [Description("Fills a path with a tiled cell or a tiled picture.")]
    public void Fill(PdfPath path, PdfPattern pattern, PdfFillRule rule = PdfFillRule.NonZero)
    {
        var segments = Segments(path);
        if (pattern is null) throw new ArgumentNullException(nameof(pattern));
        EnsureRule(rule);

        // The placement is checked before the cell is drawn, so a refused fill draws no cell and adds no depth.
        PdfMatrix placement;
        try
        {
            placement = pattern.Placement(Origin);
        }
        catch (ArgumentOutOfRangeException)
        {
            throw new ArgumentOutOfRangeException(nameof(pattern), "The pattern's offset and size give a placement that is not finite or is past 2,147,483,647.");
        }
        var matrix = Combine(placement, _matrix, nameof(pattern), nameof(pattern));
        var cell = pattern.Cell();
        DeepestPattern = Math.Max(DeepestPattern, pattern.Depth);
        var resource = new PatternResource(cell, pattern.Width, pattern.Height, matrix);

        Record((sb, sink) =>
        {
            // cs and scn = fill with the named pattern
            sb.Append("/Pattern cs ").Append(sink.Drawing.Name(resource)).Append(" scn\n");
            DrawingSyntax.AppendPath(sb, segments);
            sb.Append(rule == PdfFillRule.EvenOdd ? "f*\n" : "f\n"); // f = fill non-zero, f* = fill even-odd
        });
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

        Record((sb, sink) =>
        {
            GraphicsStateResource.Append(sb, sink, state);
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

        Record((sb, sink) =>
        {
            GraphicsStateResource.Append(sb, sink, state);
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
    /// <exception cref="ArgumentOutOfRangeException">A value is not finite, or the rotation around the centre moves
    /// points past what a number holds or, with the transform in force, past 2,147,483,647.</exception>
    [AddedVersion("1.3.0")]
    [Description("Rotates later drawing by an angle in degrees around a centre point.")]
    public void Rotate(double degrees, double centerX = 0, double centerY = 0)
    {
        var rotation = PdfMatrix.CreateRotation(degrees, centerX, centerY);
        // The angle sets the axes; the centre sets only the offsets, and under a rotation already in force either
        // coordinate can move either offset, so centerX is named when it goes too far alone, else centerY.
        var aroundX = PdfMatrix.CreateRotation(degrees, centerX, 0);
        string centre = MovesTooFar(aroundX.E, aroundX.F) ? nameof(centerX) : nameof(centerY);
        _matrix = Combine(rotation, _matrix, nameof(degrees), nameof(degrees), centre, centre);
    }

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
    /// <exception cref="ArgumentOutOfRangeException">A factor is not finite, or with the transform in force the scale
    /// would be written with no area (a factor written as 0) or past 2,147,483,647.</exception>
    [AddedVersion("1.3.0")]
    [Description("Scales later drawing by a horizontal and a vertical factor.")]
    public void Scale(double scaleX, double scaleY) => _matrix = Combine(PdfMatrix.CreateScale(scaleX, scaleY), _matrix, nameof(scaleX), nameof(scaleY));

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

        Record((sb, sink) =>
        {
            GraphicsStateResource.Append(sb, sink, state);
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
    /// <exception cref="ArgumentOutOfRangeException">With the transform in force, the matrix gives a transform that is
    /// not finite, is past 2,147,483,647, or would be written with no area (a singular matrix).</exception>
    [AddedVersion("1.3.0")]
    [Description("Applies a matrix to later drawing, before the transform already in force.")]
    public void Transform(PdfMatrix matrix) => _matrix = Combine(matrix, _matrix, nameof(matrix), nameof(matrix));

    /// <summary>
    /// Moves later drawing by (<paramref name="x"/>, <paramref name="y"/>) points.
    /// </summary>
    /// <param name="x">The horizontal move, in points.</param>
    /// <param name="y">The vertical move, in points.</param>
    /// <exception cref="ArgumentOutOfRangeException">A value is not finite, or with the transform in force it moves the
    /// page past 2,147,483,647.</exception>
    [AddedVersion("1.3.0")]
    [Description("Moves later drawing by a horizontal and a vertical distance in points.")]
    public void Translate(double x, double y)
    {
        var move = PdfMatrix.CreateTranslation(x, y);
        // Under a rotation in force either value can move either offset, so x is named when it goes too far alone.
        string name = MovesTooFar(x, 0) ? nameof(x) : nameof(y);
        _matrix = Combine(move, _matrix, name, name);
    }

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
    /// Ends a pattern cell's surface once its callback returns: later drawing calls are refused.
    /// </summary>
    internal void Finish() => _finished = true;

    #endregion

    #region Private Methods

    // Combines two transforms; the current one is kept when the result is refused. The caller's parameter is named
    // when the result would be written badly (D-020): not finite, past what a PDF reader handles, or with no area, so
    // everything drawn under it would vanish. A cause in the x axis names xName and one in the y axis yName; a cause
    // in the offsets names offsetXName or offsetYName, which default to the axis names.
    private static PdfMatrix Combine(PdfMatrix first, PdfMatrix then, string xName, string yName, string? offsetXName = null, string? offsetYName = null)
    {
        offsetXName ??= xName;
        offsetYName ??= yName;
        PdfMatrix result;
        try
        {
            result = first.Then(then);
        }
        catch (ArgumentOutOfRangeException)
        {
            throw new ArgumentOutOfRangeException(offsetXName, "Combined with the transform in force, the value gives a transform that is not finite.");
        }

        const string TooLarge = "Combined with the transform in force, the value moves or scales the page past what a PDF reader handles.";
        if (DrawingNumber.IsTooLarge(result.A) || DrawingNumber.IsTooLarge(result.B)) throw new ArgumentOutOfRangeException(xName, TooLarge);
        if (DrawingNumber.IsTooLarge(result.C) || DrawingNumber.IsTooLarge(result.D)) throw new ArgumentOutOfRangeException(yName, TooLarge);
        if (DrawingNumber.IsTooLarge(result.E)) throw new ArgumentOutOfRangeException(offsetXName, TooLarge);
        if (DrawingNumber.IsTooLarge(result.F)) throw new ArgumentOutOfRangeException(offsetYName, TooLarge);
        if (DrawingNumber.Collapses(result))
        {
            // The y axis is named only when it alone is written as 0; otherwise the x axis, or the whole, is the cause.
            bool xGone = DrawingNumber.Written(result.A) == 0 && DrawingNumber.Written(result.B) == 0;
            bool yGone = DrawingNumber.Written(result.C) == 0 && DrawingNumber.Written(result.D) == 0;
            string name = yGone && !xGone ? yName : xName;
            throw new ArgumentOutOfRangeException(name, "Combined with the transform in force, the value collapses later drawing: the transform would be written with no area.");
        }

        return result;
    }

    // Returns a corner coordinate made from finite values, naming the caller's parameter when it is not finite.
    private static double Corner(double value, string paramName)
    {
        DrawingNumber.Ensure(value, paramName, "The box's position and size give a corner that is not finite.");
        return value;
    }

    private static void EnsureRule(PdfFillRule rule)
    {
        if (!Enum.IsDefined(typeof(PdfFillRule), rule))
            throw new ArgumentOutOfRangeException(nameof(rule), rule, "The fill rule is not a defined value.");
    }

    // Returns whether moving by (dx, dy) under the transform in force puts the offset past what a PDF reader handles
    // (or makes it not finite).
    private bool MovesTooFar(double dx, double dy)
    {
        var (e, f) = _matrix.TransformPoint(dx, dy);
        return !double.IsFinite(e) || !double.IsFinite(f) || DrawingNumber.IsTooLarge(e) || DrawingNumber.IsTooLarge(f);
    }

    // Records a drawing command with the clips and transform in force now.
    private void Record(Action<StringBuilder, PageDrawSink> body)
    {
        if (_finished) throw new InvalidOperationException("A pattern cell's surface can be used only inside its drawCell callback.");
        _add(new DrawingCommand(_clips.ToArray(), _matrix, body));
    }

    // Returns the segments of a path that may be drawn, or throws.
    private static PathSegment[] Segments(PdfPath path)
    {
        if (path is null) throw new ArgumentNullException(nameof(path));
        if (path.IsEmpty) throw new ArgumentException("The path has no segments.", nameof(path));
        return path.Snapshot();
    }

    #endregion

    #endregion

    #region Properties, Indexers

    /// <summary>
    /// Gets the matrix from this surface's origin to the page's bottom-left origin.
    /// </summary>
    private PdfMatrix BaseMatrix => Origin == PdfDrawingOrigin.TopLeft ? new PdfMatrix(1, 0, 0, -1, 0, _pageHeight) : PdfMatrix.Identity;

    /// <summary>
    /// Gets the transform in force, from the surface's coordinates to the page's bottom-left coordinates.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets the transform in force, from the surface's coordinates to the page's coordinates.")]
    public PdfMatrix CurrentTransform => _matrix;

    /// <summary>
    /// Gets the deepest pattern this surface has filled with, in patterns (0 for none).
    /// </summary>
    internal int DeepestPattern { get; private set; }

    /// <summary>
    /// Gets whether this surface draws a pattern's cell rather than a page.
    /// </summary>
    private bool IsCell { get; }

    /// <summary>
    /// Gets where this surface measures from.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets where this surface measures from.")]
    public PdfDrawingOrigin Origin { get; }

    /// <summary>
    /// Gets how deep the save stack is now.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets how deep the save stack is now.")]
    public int SaveDepth => _saved.Count;

    #endregion
}
