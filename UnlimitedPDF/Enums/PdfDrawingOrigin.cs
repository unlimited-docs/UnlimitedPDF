namespace UnlimitedPDF;

/// <summary>
/// Where a page's drawing surface measures from (WR-043).
/// </summary>
public enum PdfDrawingOrigin
{
    /// <summary>
    /// Points from the page's bottom-left corner, with y going up, as the page's <c>Add*</c> methods use.
    /// </summary>
    BottomLeft,

    /// <summary>
    /// Points from the page's top-left corner, with y going down. Glyph runs and pictures stay upright.
    /// </summary>
    TopLeft,
}
