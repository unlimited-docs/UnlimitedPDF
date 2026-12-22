namespace UnlimitedPDF;

/// <summary>
/// How a stroke turns the corner where two segments of a path meet.
/// </summary>
public enum PdfLineJoin
{
    /// <summary>
    /// A sharp corner, cut to a bevel when it would reach past the miter limit.
    /// </summary>
    Miter,

    /// <summary>
    /// A rounded corner.
    /// </summary>
    Round,

    /// <summary>
    /// A corner cut straight across.
    /// </summary>
    Bevel,
}
