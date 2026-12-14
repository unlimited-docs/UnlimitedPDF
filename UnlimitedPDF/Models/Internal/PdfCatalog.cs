namespace UnlimitedPDF.Models.Internal;

/// <summary>
/// Represents the document catalog, the root object of a PDF's object hierarchy.
/// </summary>
internal sealed class PdfCatalog
{
    public PdfCatalog(PdfIndirectReference pages)
    {
        Pages = pages;
    }

    /// <summary>
    /// Gets or sets the copied XMP metadata stream, or null when the document has none (WR-040).
    /// </summary>
    /// <summary>
    /// Gets or sets whether viewers show the document's title rather than its file name (<c>/DisplayDocTitle</c>).
    /// </summary>
    public bool DisplayDocTitle { get; set; }

    /// <summary>
    /// Gets or sets the document's language tag (<c>/Lang</c>), already checked to be a BCP 47 tag.
    /// </summary>
    public string? Language { get; set; }

    public PdfIndirectReference? Metadata { get; set; }

    /// <summary>
    /// Gets or sets the bookmark tree root, or null when the document has no bookmarks (WR-036).
    /// </summary>
    public PdfIndirectReference? Outlines { get; set; }

    /// <summary>
    /// Gets or sets the optional content (layers) dictionary as PDF syntax, or null when the document has no layers
    /// (WR-036).
    /// </summary>
    public string? OptionalContent { get; set; }

    /// <summary>
    /// Gets the indirect reference to the page tree root (<see cref="PdfPages"/> object).
    /// </summary>
    public PdfIndirectReference Pages { get; }

    /// <summary>
    /// Returns the string representation of the PDF catalog dictionary.
    /// </summary>
    /// <returns>A string representing the catalog dictionary.</returns>
    public override string ToString()
    {
        var sb = new StringBuilder();
        sb.AppendLine("<<");
        sb.AppendLine("/Type /Catalog");
        sb.AppendLine($"/Pages {Pages}");
        if (Outlines is not null) sb.AppendLine($"/Outlines {Outlines}");
        if (Metadata is not null) sb.AppendLine($"/Metadata {Metadata}");
        if (OptionalContent is not null) sb.AppendLine($"/OCProperties {OptionalContent}");
        // The tag holds only letters, digits, and hyphens, so it needs no escaping in a literal string.
        if (Language is not null) sb.AppendLine($"/Lang ({Language})");
        if (DisplayDocTitle) sb.AppendLine("/ViewerPreferences << /DisplayDocTitle true >>");
        sb.AppendLine(">>");
        return sb.ToString();
    }
}
