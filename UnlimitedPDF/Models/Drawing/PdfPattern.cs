namespace UnlimitedPDF;

/// <summary>
/// A fill that repeats a cell across the filled area, for
/// <see cref="PdfPageDrawing.Fill(PdfPath, PdfPattern, PdfFillRule)"/>. Use <see cref="PdfTilingPattern"/> for a
/// cell you draw, or <see cref="PdfImagePattern"/> for a tiled picture.
/// </summary>
public abstract class PdfPattern
{
    #region Fields and Constants

    private PatternCell? _cell;
    private bool _drawing;

    #endregion

    #region Constructors and Finalizers

    private protected PdfPattern(double width, double height)
    {
        PdfPageDrawing.EnsureSize(width, nameof(width));
        PdfPageDrawing.EnsureSize(height, nameof(height));
        Width = width;
        Height = height;
    }

    #endregion

    #region Methods

    #region Internal Methods

    /// <summary>
    /// Returns the drawn cell, drawing it on first use.
    /// </summary>
    /// <exception cref="InvalidOperationException">The pattern is used inside its own cell.</exception>
    internal PatternCell Cell()
    {
        if (_cell is not null) return _cell;
        if (_drawing) throw new InvalidOperationException("A pattern cannot be used inside its own cell.");

        _drawing = true;
        try
        {
            var commands = new List<DrawingCommand>();
            DrawCell(new PdfPageDrawing(commands.Add, PdfDrawingOrigin.BottomLeft, Height, isCell: true));
            _cell = PatternCell.From(commands);
        }
        finally
        {
            _drawing = false;
        }
        return _cell;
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

    #endregion

    #region Properties, Indexers

    /// <summary>
    /// Gets the cell height, which is also the vertical spacing of the tiles, in points.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets the cell height, which is also the vertical spacing of the tiles, in points.")]
    public double Height { get; }

    /// <summary>
    /// Gets the cell width, which is also the horizontal spacing of the tiles, in points.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets the cell width, which is also the horizontal spacing of the tiles, in points.")]
    public double Width { get; }

    /// <summary>
    /// Gets how far the tiles are moved across from the surface's origin.
    /// </summary>
    internal virtual double OffsetX => 0;

    /// <summary>
    /// Gets how far the tiles are moved up (or down, on a top-left surface) from the surface's origin.
    /// </summary>
    internal virtual double OffsetY => 0;

    #endregion
}
