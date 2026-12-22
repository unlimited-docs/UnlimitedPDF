namespace UnlimitedPDF;

/// <summary>
/// A pattern whose cell you draw through a <see cref="PdfPageDrawing"/>, repeated edge to edge across the filled
/// area, for example a hatch or a grid. The cell is drawn once, when the pattern is first used; text (glyph runs)
/// cannot be drawn in a cell.
/// </summary>
public sealed class PdfTilingPattern : PdfPattern
{
    #region Fields and Constants

    private readonly Action<PdfPageDrawing> _drawCell;

    #endregion

    #region Constructors and Finalizers

    /// <summary>
    /// Creates a tiling pattern.
    /// </summary>
    /// <param name="width">The cell width and horizontal spacing, in points.</param>
    /// <param name="height">The cell height and vertical spacing, in points.</param>
    /// <param name="drawCell">Draws the cell on a surface whose origin is the cell's bottom-left corner; drawing
    /// outside the cell is cut off. It must not fill with this pattern, on any thread: that is refused with
    /// <see cref="InvalidOperationException"/> when the pattern is first used, also inside tasks or threads the
    /// callback starts, but not when the callback turns off execution-context flow (for example with
    /// <c>ExecutionContext.SuppressFlow</c>), where the cell would be drawn again without end. Use the surface only
    /// during the call: drawing on it afterwards throws <see cref="InvalidOperationException"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="drawCell"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A size is not a finite number greater than zero, is written as 0,
    /// or is past 2,147,483,647.</exception>
    [AddedVersion("1.3.0")]
    [Description("Creates a tiling pattern whose cell is drawn through a drawing surface.")]
    public PdfTilingPattern(double width, double height, Action<PdfPageDrawing> drawCell)
        : base(width, height)
    {
        _drawCell = drawCell ?? throw new ArgumentNullException(nameof(drawCell));
    }

    #endregion

    #region Methods

    #region Internal Methods

    /// <inheritdoc/>
    internal override void DrawCell(PdfPageDrawing cell) => _drawCell(cell);

    #endregion

    #endregion
}
