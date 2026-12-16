namespace UnlimitedPDF;

/// <summary>
/// A picture repeated edge to edge across the filled area, each tile at a set size, starting at an offset from the
/// surface's origin.
/// </summary>
public sealed class PdfImagePattern : PdfPattern
{
    #region Fields and Constants

    private readonly double _offsetX;
    private readonly double _offsetY;

    #endregion

    #region Constructors and Finalizers

    /// <summary>
    /// Creates a tiled picture.
    /// </summary>
    /// <param name="image">The picture.</param>
    /// <param name="width">The width of each tile, in points.</param>
    /// <param name="height">The height of each tile, in points.</param>
    /// <param name="offsetX">How far the tiles are moved across, in points.</param>
    /// <param name="offsetY">How far the tiles are moved along the surface's y-axis, in points.</param>
    /// <exception cref="ArgumentNullException"><paramref name="image"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A size is not a finite number greater than zero, is written as 0,
    /// or is past 2,147,483,647, or an offset is not finite or is past 2,147,483,647.</exception>
    [AddedVersion("1.3.0")]
    [Description("Creates a picture tiled at a size, starting at an offset.")]
    public PdfImagePattern(PdfImage image, double width, double height, double offsetX = 0, double offsetY = 0)
        : base(width, height)
    {
        Image = image ?? throw new ArgumentNullException(nameof(image));
        DrawingNumber.Ensure(offsetX, nameof(offsetX));
        DrawingNumber.Ensure(offsetY, nameof(offsetY));
        _offsetX = offsetX;
        _offsetY = offsetY;
    }

    #endregion

    #region Methods

    #region Internal Methods

    /// <inheritdoc/>
    internal override void DrawCell(PdfPageDrawing cell) => cell.DrawImage(Image, 0, 0, Width, Height);

    #endregion

    #endregion

    #region Properties, Indexers

    /// <summary>
    /// Gets the picture.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets the picture.")]
    public PdfImage Image { get; }

    /// <inheritdoc/>
    internal override double OffsetX => _offsetX;

    /// <inheritdoc/>
    internal override double OffsetY => _offsetY;

    #endregion
}
