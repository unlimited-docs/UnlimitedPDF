namespace UnlimitedPDF.Models.Internal.Drawing;

/// <summary>
/// The drawing resources one page or pattern cell names in its content: graphics states, shadings, and patterns,
/// each under one name per distinct resource (WR-043). The document stores each distinct resource once.
/// </summary>
internal sealed class DrawingResources
{
    #region Fields and Constants

    private readonly Dictionary<string, (string Name, DrawingResource Resource)> _byKey = new(StringComparer.Ordinal);
    private readonly List<(string Name, DrawingResource Resource)> _ordered = new();
    private readonly Dictionary<string, int> _counts = new(StringComparer.Ordinal);

    #endregion

    #region Methods

    #region Public Methods

    /// <summary>
    /// Returns the name <paramref name="resource"/> has in this content, giving it one on first use.
    /// </summary>
    /// <param name="resource">The resource.</param>
    /// <returns>The name, with its leading slash.</returns>
    public string Name(DrawingResource resource)
    {
        if (_byKey.TryGetValue(resource.Key, out var known)) return known.Name;
        _counts.TryGetValue(resource.Prefix, out int count);
        _counts[resource.Prefix] = ++count;
        string name = "/" + resource.Prefix + count.ToString(CultureInfo.InvariantCulture);
        _byKey[resource.Key] = (name, resource);
        _ordered.Add((name, resource));
        return name;
    }

    #endregion

    #endregion

    #region Properties, Indexers

    /// <summary>
    /// Gets the named resources in the order they were first used.
    /// </summary>
    public IReadOnlyList<(string Name, DrawingResource Resource)> Entries => _ordered;

    #endregion
}

/// <summary>
/// A resource the drawing surface writes: its category in a resource dictionary, its name prefix, a key equal for
/// equal resources, and how it writes itself.
/// </summary>
internal abstract class DrawingResource
{
    #region Methods

    #region Public Methods

    /// <summary>
    /// Writes the resource's object: its dictionary and, for a stream, its unencoded data.
    /// </summary>
    /// <param name="writer">Gives object numbers of other resources and images it refers to.</param>
    /// <returns>The dictionary text, without <c>/Length</c> or <c>/Filter</c> for a stream, and the stream data or
    /// null.</returns>
    public abstract (string Dictionary, byte[]? Stream) Write(DrawingObjectWriter writer);

    #endregion

    #endregion

    #region Properties, Indexers

    /// <summary>
    /// Gets the resource-dictionary category, such as <c>ExtGState</c>, or null for a resource only other resources
    /// refer to.
    /// </summary>
    public abstract string? Category { get; }

    /// <summary>
    /// Gets a key that is equal for resources that write equal objects.
    /// </summary>
    public abstract string Key { get; }

    /// <summary>
    /// Gets the prefix of the names this resource takes in content, such as <c>GS</c>.
    /// </summary>
    public abstract string Prefix { get; }

    #endregion
}

/// <summary>
/// Gives a resource being written the object numbers of what it refers to, registering them on first use.
/// </summary>
/// <param name="ObjectFor">Returns the object number of a drawing resource.</param>
/// <param name="ImageFor">Returns the object number of an image.</param>
/// <param name="FontFor">Returns the object number of an embedded face's font dictionary.</param>
internal sealed record DrawingObjectWriter(Func<DrawingResource, int> ObjectFor, Func<PdfImageData, int> ImageFor, Func<EmbeddedFace, int> FontFor);
