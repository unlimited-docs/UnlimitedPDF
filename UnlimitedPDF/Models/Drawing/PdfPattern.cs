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
    /// matches what the page preview draws, so every saved document previews (A06).
    /// </summary>
    internal const int MaxDepth = 8;

    private PatternCell? _cell;
    // The patterns whose cells this thread is drawing now.
    [ThreadStatic]
    private static int _cellsDrawing;
    private int _depth;
    private bool _drawing;

    #endregion

    #region Constructors and Finalizers

    private protected PdfPattern(double width, double height)
    {
        Guard.Positive(width, nameof(width));
        Guard.Positive(height, nameof(height));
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
        if (_cell is not null) return _cell;
        if (_drawing) throw new InvalidOperationException("A pattern cannot be used inside its own cell.");
        // Checked before drawing, so a deep chain stops here rather than exhausting the stack.
        if (_cellsDrawing >= MaxDepth) throw TooDeep();

        _drawing = true;
        _cellsDrawing++;
        try
        {
            var commands = new List<DrawingCommand>();
            var surface = new PdfPageDrawing(commands.Add, PdfDrawingOrigin.BottomLeft, Height, isCell: true);
            DrawCell(surface);
            // A pattern drawn earlier keeps its own depth, so a chain built from finished patterns is counted too.
            int depth = surface.DeepestPattern + 1;
            if (depth > MaxDepth) throw TooDeep();
            _cell = PatternCell.From(commands);
            _depth = depth;
        }
        finally
        {
            _drawing = false;
            _cellsDrawing--;
        }
        return _cell;
    }

    /// <summary>
    /// Draws the cell on <paramref name="cell"/>, whose origin is the cell's bottom-left corner.
    /// </summary>
    internal abstract void DrawCell(PdfPageDrawing cell);

    private static InvalidOperationException TooDeep() =>
        new($"Patterns can nest at most {MaxDepth} deep: a pattern's cell may fill with a pattern, up to {MaxDepth} patterns in all.");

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

    #endregion

    #region Properties, Indexers

    /// <summary>
    /// Gets how many patterns deep the cell reaches: 1, or 1 more than the deepest pattern its cell fills with. Known
    /// once the cell is drawn.
    /// </summary>
    internal int Depth => _depth;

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
}
