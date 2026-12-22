namespace UnlimitedPDF;

/// <summary>
/// How a filled or clipping path decides which areas are inside when its subpaths overlap or cross.
/// </summary>
public enum PdfFillRule
{
    /// <summary>
    /// An area is inside unless the path winds around it as often one way as the other (a five-point star is filled).
    /// </summary>
    NonZero,

    /// <summary>
    /// An area is inside when a line from it crosses the path an odd number of times (a five-point star is hollow).
    /// </summary>
    EvenOdd,
}
