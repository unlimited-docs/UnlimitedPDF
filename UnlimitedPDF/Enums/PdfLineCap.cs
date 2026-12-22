namespace UnlimitedPDF;

/// <summary>
/// How a stroke ends at the open ends of a path and of each dash.
/// </summary>
public enum PdfLineCap
{
    /// <summary>
    /// The stroke stops square at the end point.
    /// </summary>
    Butt,

    /// <summary>
    /// The stroke ends in a half circle around the end point; a zero-length dash shows a dot.
    /// </summary>
    Round,

    /// <summary>
    /// The stroke ends square, half the line width past the end point.
    /// </summary>
    Square,
}
