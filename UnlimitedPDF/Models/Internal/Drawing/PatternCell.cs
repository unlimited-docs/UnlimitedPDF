namespace UnlimitedPDF.Models.Internal.Drawing;

/// <summary>
/// A pattern cell's content with the resources and images it names, which are its own and not the page's.
/// </summary>
internal sealed class PatternCell
{
    #region Constructors and Finalizers

    private PatternCell(string content, IReadOnlyList<(string Name, DrawingResource Resource)> resources, IReadOnlyList<PdfImageData> images)
    {
        Content = content;
        Resources = resources;
        Images = images;
        // A digest of the content and of what it names: a pattern's key holds its cell's key, so a key that held its
        // inner keys whole would grow with the breadth to the power of the nesting depth (review L4-01, A06).
        string whole = content + "\n" + string.Join(";", resources.Select(r => r.Name + "=" + r.Resource.Key)) + "\n" + string.Join(";", images.Select(i => i.ContentKey));
        Key = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(whole)));
    }

    #endregion

    #region Methods

    #region Public Methods

    /// <summary>
    /// Compiles the cell's drawing calls.
    /// </summary>
    public static PatternCell From(IReadOnlyList<DrawingCommand> commands)
    {
        var images = new ImageNames();
        var sb = new StringBuilder();
        // A cell has its own sink: its resources and images are the cell's, not the page's.
        var sink = new PageDrawSink(images.Name);
        foreach (var command in commands)
        {
            command.ToContent(sb, sink);
        }
        return new PatternCell(sb.ToString(), sink.Drawing.Entries.ToArray(), images.Images);
    }

    #endregion

    #endregion

    #region Properties, Indexers

    /// <summary>
    /// Gets the cell's content-stream operators.
    /// </summary>
    public string Content { get; }

    /// <summary>
    /// Gets the images the cell draws, in the order of their names.
    /// </summary>
    public IReadOnlyList<PdfImageData> Images { get; }

    /// <summary>
    /// Gets a key equal for cells with equal content, resources, and images: a SHA-256 digest of them, 64 characters.
    /// </summary>
    public string Key { get; }

    /// <summary>
    /// Gets the resources the cell names, in order of first use.
    /// </summary>
    public IReadOnlyList<(string Name, DrawingResource Resource)> Resources { get; }

    #endregion
}
