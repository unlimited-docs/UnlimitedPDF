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
        Key = content + "\n" + string.Join(";", resources.Select(r => r.Name + "=" + r.Resource.Key)) + "\n" + string.Join(";", images.Select(i => i.ContentKey));
    }

    #endregion

    #region Methods

    #region Public Methods

    /// <summary>
    /// Compiles the cell's drawing calls.
    /// </summary>
    public static PatternCell From(IReadOnlyList<DrawingCommand> commands)
    {
        var images = new List<PdfImageData>();
        var names = new Dictionary<string, string>(StringComparer.Ordinal);

        string NameFor(PdfImageData image)
        {
            if (!names.TryGetValue(image.ContentKey, out var name))
            {
                images.Add(image);
                name = "/Im" + images.Count.ToString(CultureInfo.InvariantCulture);
                names[image.ContentKey] = name;
            }
            return name;
        }

        var sb = new StringBuilder();
        // A cell has its own sink: its resources and images are the cell's, not the page's.
        var sink = new PageDrawSink(NameFor);
        foreach (var command in commands)
        {
            command.ToContent(sb, sink);
        }
        return new PatternCell(sb.ToString(), sink.Drawing.Entries.ToArray(), images);
    }

    #endregion

    #endregion

    #region Properties, Indexers

    public string Content { get; }

    public IReadOnlyList<PdfImageData> Images { get; }

    public string Key { get; }

    public IReadOnlyList<(string Name, DrawingResource Resource)> Resources { get; }

    #endregion
}
