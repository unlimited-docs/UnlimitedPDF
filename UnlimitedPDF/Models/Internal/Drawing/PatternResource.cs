namespace UnlimitedPDF.Models.Internal.Drawing;

/// <summary>
/// A coloured tiling pattern (AC-08): the cell's content as a stream with its own resources, repeated at the cell's
/// size with constant spacing, placed by a matrix to the page's coordinates.
/// </summary>
internal sealed class PatternResource : DrawingResource
{
    #region Fields and Constants

    private readonly PatternCell _cell;
    private readonly double _height;
    private readonly string _key;
    private readonly PdfMatrix _matrix;
    private readonly double _width;

    #endregion

    #region Constructors and Finalizers

    /// <summary>
    /// Creates a tiling pattern from a cell, its size in points, and its placement in page space.
    /// </summary>
    public PatternResource(PatternCell cell, double width, double height, PdfMatrix matrix)
    {
        _cell = cell;
        _width = width;
        _height = height;
        _matrix = matrix;
        _key = $"pat:{PdfNumber.Format(_width)},{PdfNumber.Format(_height)};{DrawingSyntax.Matrix(_matrix)}\n{_cell.Key}";
    }

    #endregion

    #region Methods

    #region Public Methods

    /// <inheritdoc/>
    public override (string Dictionary, byte[]? Stream) Write(DrawingObjectWriter writer)
    {
        var resources = DrawingResources.Dictionaries(_cell.Resources, _cell.Images, writer.ObjectFor, writer.ImageFor)
            .Select(d => $"/{d.Category} {d.Value}").ToList();

        string w = PdfNumber.Format(_width), h = PdfNumber.Format(_height);
        // PaintType 1 = the cell sets its own colours; TilingType 1 = constant spacing.
        string dictionary = $"<< /Type /Pattern /PatternType 1 /PaintType 1 /TilingType 1 /BBox [0 0 {w} {h}] /XStep {w} /YStep {h} " +
                            $"/Matrix [{DrawingSyntax.Matrix(_matrix)}] /Resources {(resources.Count == 0 ? "<< >>" : $"<< {string.Join(" ", resources)} >>")} >>";
        return (dictionary, Encoding.Latin1.GetBytes(_cell.Content));
    }

    #endregion

    #endregion

    #region Properties, Indexers

    /// <inheritdoc/>
    public override string? Category => "Pattern";

    /// <inheritdoc/>
    public override string Key => _key;

    /// <inheritdoc/>
    public override string Prefix => "P";

    #endregion
}
