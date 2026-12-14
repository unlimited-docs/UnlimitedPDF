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
    }

    #endregion

    #region Methods

    #region Public Methods

    /// <inheritdoc/>
    public override (string Dictionary, byte[]? Stream) Write(DrawingObjectWriter writer)
    {
        var resources = new List<string>();
        foreach (var category in _cell.Resources.GroupBy(e => e.Resource.Category).Where(g => g.Key is not null))
        {
            var entries = category.Select(e => $"{e.Name} {new PdfIndirectReference(writer.ObjectFor(e.Resource))}");
            resources.Add($"/{category.Key} << {string.Join(" ", entries)} >>");
        }
        if (_cell.Images.Count > 0)
        {
            var entries = _cell.Images.Select((image, i) => $"/Im{(i + 1).ToString(CultureInfo.InvariantCulture)} {new PdfIndirectReference(writer.ImageFor(image))}");
            resources.Add($"/XObject << {string.Join(" ", entries)} >>");
        }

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
    public override string Key => $"pat:{PdfNumber.Format(_width)},{PdfNumber.Format(_height)};{DrawingSyntax.Matrix(_matrix)}\n{_cell.Key}";

    /// <inheritdoc/>
    public override string Prefix => "P";

    #endregion
}
