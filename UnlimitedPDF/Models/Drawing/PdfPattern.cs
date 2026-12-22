namespace UnlimitedPDF;

/// <summary>
/// A fill that repeats a cell across the filled area, for
/// <see cref="PdfPageDrawing.Fill(PdfPath, PdfPattern, PdfFillRule)"/>. Use <see cref="PdfTilingPattern"/> for a
/// cell you draw, or <see cref="PdfImagePattern"/> for a tiled picture.
/// </summary>
public abstract class PdfPattern
{
    #region Fields and Constants

    /// <summary>
    /// The deepest nesting of patterns: a pattern whose cell fills with a pattern, and so on, 8 patterns in all. It
    /// matches the nesting the page preview draws (A06); the preview also bounds how many cells a page makes it draw,
    /// so a pattern that fans out widely at every level may save but not preview.
    /// </summary>
    internal const int MaxDepth = 8;

    // The patterns whose cells are being drawn in this flow of calls, innermost first. It follows the calls into a
    // task a cell starts, so a cell that fills with its own pattern on another thread is still refused, while two
    // independent threads can first use one pattern at once: each draws the same cell and the first to finish is kept.
    private static readonly AsyncLocal<Chain?> _drawingHere = new();

    // The drawn cell with its depth, published together once drawn.
    private Drawn? _drawn;

    #endregion

    #region Constructors and Finalizers

    private protected PdfPattern(double width, double height)
    {
        DrawingNumber.EnsureSize(width, nameof(width));
        DrawingNumber.EnsureSize(height, nameof(height));
        Width = width;
        Height = height;
    }

    #endregion

    #region Methods

    #region Internal Methods

    /// <summary>
    /// Returns the drawn cell, drawing it on first use.
    /// </summary>
    /// <exception cref="InvalidOperationException">The pattern is used inside its own cell, or patterns nest more
    /// than <see cref="MaxDepth"/> deep.</exception>
    internal PatternCell Cell()
    {
        if (Volatile.Read(ref _drawn) is { } known) return known.Cell;
        var outer = _drawingHere.Value;
        for (var link = outer; link is not null; link = link.Outer)
        {
            if (ReferenceEquals(link.Pattern, this)) throw new InvalidOperationException("A pattern cannot be used inside its own cell.");
        }
        // Checked before drawing, so a deep chain stops here rather than exhausting the stack.
        if ((outer?.Count ?? 0) >= MaxDepth) throw TooDeep();

        _drawingHere.Value = new Chain(this, outer, (outer?.Count ?? 0) + 1);
        try
        {
            var commands = new List<DrawingCommand>();
            var surface = new PdfPageDrawing(commands.Add, PdfDrawingOrigin.BottomLeft, Height, isCell: true);
            try
            {
                DrawCell(surface);
            }
            finally
            {
                // A surface kept past the callback refuses to draw rather than drawing into a cell already taken (A10).
                surface.Finish();
            }
            // A pattern drawn earlier keeps its own depth, so a chain built from finished patterns is counted too.
            int depth = surface.DeepestPattern + 1;
            if (depth > MaxDepth) throw TooDeep();
            Interlocked.CompareExchange(ref _drawn, new Drawn(PatternCell.From(commands), depth), null);
        }
        finally
        {
            _drawingHere.Value = outer;
        }
        return _drawn!.Cell;
    }

    /// <summary>
    /// Draws the cell on <paramref name="cell"/>, whose origin is the cell's bottom-left corner.
    /// </summary>
    internal abstract void DrawCell(PdfPageDrawing cell);

    /// <summary>
    /// Returns the matrix from the cell to a surface measuring from <paramref name="origin"/>: on a top-left surface
    /// the cell's top-left corner is at the surface's origin and the cell stays upright.
    /// </summary>
    internal PdfMatrix Placement(PdfDrawingOrigin origin)
    {
        var place = origin == PdfDrawingOrigin.TopLeft ? new PdfMatrix(1, 0, 0, -1, 0, Height) : PdfMatrix.Identity;
        return place.Then(PdfMatrix.CreateTranslation(OffsetX, OffsetY));
    }

    #endregion

    #region Private Methods

    private static InvalidOperationException TooDeep() =>
        new($"Patterns can nest at most {MaxDepth} deep: a pattern's cell may fill with a pattern, up to {MaxDepth} patterns in all.");

    #endregion

    #endregion

    #region Properties, Indexers

    /// <summary>
    /// Gets how many patterns deep the cell reaches: 1, or 1 more than the deepest pattern its cell fills with. Known
    /// once the cell is drawn.
    /// </summary>
    internal int Depth => Volatile.Read(ref _drawn)?.Depth ?? 0;

    /// <summary>
    /// Gets the cell height, which is also the vertical spacing of the tiles, in points.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets the cell height, which is also the vertical spacing of the tiles, in points.")]
    public double Height { get; }

    /// <summary>
    /// Gets how far the tiles are moved across from the surface's origin.
    /// </summary>
    internal virtual double OffsetX => 0;

    /// <summary>
    /// Gets how far the tiles are moved up (or down, on a top-left surface) from the surface's origin.
    /// </summary>
    internal virtual double OffsetY => 0;

    /// <summary>
    /// Gets the cell width, which is also the horizontal spacing of the tiles, in points.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets the cell width, which is also the horizontal spacing of the tiles, in points.")]
    public double Width { get; }

    #endregion

    #region Nested Types

    /// <summary>
    /// A pattern whose cell is being drawn, the one drawing it, and how many are being drawn in all.
    /// </summary>
    private sealed record Chain(PdfPattern Pattern, Chain? Outer, int Count);

    /// <summary>
    /// A drawn cell and how many patterns deep it reaches.
    /// </summary>
    private sealed record Drawn(PatternCell Cell, int Depth);

    #endregion
}
