namespace UnlimitedPDF;

/// <summary>
/// Which way a page of a named size (<see cref="PdfPageSize"/>) is turned (WR-045).
/// </summary>
public enum PdfPageOrientation
{
    /// <summary>
    /// The long side runs up and down.
    /// </summary>
    Portrait,

    /// <summary>
    /// The long side runs across.
    /// </summary>
    Landscape,
}
