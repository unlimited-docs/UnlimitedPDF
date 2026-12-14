namespace UnlimitedPDF;

/// <summary>
/// What a font's own embedding permission allows (PR-022), from <see cref="PdfFont.GetEmbeddingPermission"/>.
/// </summary>
public sealed class PdfFontEmbedding
{
    #region Constructors and Finalizers

    /// <summary>
    /// Creates the result from a font's permission and flags.
    /// </summary>
    internal PdfFontEmbedding(PdfFontEmbeddingPermission permission, bool allowsSubsetting, bool bitmapOnly, bool canEmbed)
    {
        Permission = permission;
        AllowsSubsetting = allowsSubsetting;
        BitmapOnly = bitmapOnly;
        CanEmbed = canEmbed;
    }

    #endregion

    #region Properties, Indexers

    /// <summary>
    /// Gets whether the font may be subset; when it may not, a PDF embeds all of its glyphs.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets whether the font may be subset.")]
    public bool AllowsSubsetting { get; }

    /// <summary>
    /// Gets whether the font allows only bitmap embedding, which the library does not do.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets whether the font allows only bitmap embedding.")]
    public bool BitmapOnly { get; }

    /// <summary>
    /// Gets whether the library embeds the font without
    /// <see cref="PdfFontLoadOptions.IgnoreEmbeddingRestrictions"/>: the permission is not restricted and the font is
    /// not bitmap-only.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets whether the library embeds the font without asserting the rights.")]
    public bool CanEmbed { get; }

    /// <summary>
    /// Gets the font's usage permission.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets the font's usage permission.")]
    public PdfFontEmbeddingPermission Permission { get; }

    #endregion
}
