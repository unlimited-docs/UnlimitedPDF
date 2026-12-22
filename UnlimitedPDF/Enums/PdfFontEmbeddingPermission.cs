namespace UnlimitedPDF;

/// <summary>
/// A font's usage permission (the OS/2 <c>fsType</c> bits 0 to 3, PR-022).
/// </summary>
public enum PdfFontEmbeddingPermission
{
    /// <summary>
    /// The font may be embedded and installed with no restriction.
    /// </summary>
    Installable,

    /// <summary>
    /// The font may not be embedded (restricted license).
    /// </summary>
    Restricted,

    /// <summary>
    /// The font may be embedded for viewing and printing only.
    /// </summary>
    PreviewAndPrint,

    /// <summary>
    /// The font may be embedded in documents that can be viewed, printed, and edited.
    /// </summary>
    Editable
}
