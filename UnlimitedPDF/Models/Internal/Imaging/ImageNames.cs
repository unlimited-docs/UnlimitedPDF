namespace UnlimitedPDF.Models.Internal.Imaging;

/// <summary>
/// The image resource names of one page or pattern cell: <c>/Im1</c>, <c>/Im2</c>, ... in order of first use.
/// Identical images share one name and so one stored object.
/// </summary>
internal sealed class ImageNames
{
    #region Fields and Constants

    private readonly List<PdfImageData> _images = new();
    private readonly Dictionary<string, string> _names = new(StringComparer.Ordinal);

    #endregion

    #region Methods

    #region Public Methods

    /// <summary>
    /// Returns the name <paramref name="image"/> has in this content, giving it one on first use.
    /// </summary>
    /// <param name="image">The image.</param>
    /// <returns>The name, with its leading slash.</returns>
    public string Name(PdfImageData image)
    {
        if (!_names.TryGetValue(image.ContentKey, out var name))
        {
            _images.Add(image);
            name = "/Im" + _images.Count.ToString(CultureInfo.InvariantCulture);
            _names[image.ContentKey] = name;
        }
        return name;
    }

    #endregion

    #endregion

    #region Properties, Indexers

    /// <summary>
    /// Gets the distinct images, in resource-name order.
    /// </summary>
    public IReadOnlyList<PdfImageData> Images => _images;

    #endregion
}
