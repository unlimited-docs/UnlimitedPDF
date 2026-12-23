namespace UnlimitedPDF;

/// <summary>
/// Provides different extension methods for the <see cref="PdfPageSize"/> enum.
/// </summary>
public static class PdfPageSizeExtensions
{
    #region Fields and Constants

    // Default PPI (points per inch) used in PDF measurements
    private const double DefaultPPI = 72.0;

    #endregion

    #region Methods

    #region Public Methods

    /// <summary>
    /// Returns the width and height of a page size, in points (1/72 in).
    /// </summary>
    /// <param name="pageSize">The page size.</param>
    /// <returns>The width and height, in points.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="pageSize"/> is not a defined value.</exception>
    [AddedVersion("0.0.2")]
    [Description("Returns the width and height of a page size, in points.")]
    public static (double Width, double Height) ToDimensions(this PdfPageSize pageSize)
    {
        return pageSize switch
        {
            PdfPageSize.A0 => (2383.94, 3370.39),
            PdfPageSize.A1 => (1683.78, 2383.94),
            PdfPageSize.A2 => (1190.55, 1683.78),
            PdfPageSize.A3 => (841.89, 1190.55),
            PdfPageSize.A4 => (595.28, 841.89),
            PdfPageSize.A5 => (419.53, 595.28),
            PdfPageSize.A6 => (297.64, 419.53),

            PdfPageSize.Executive => (522.0, 756.0),
            PdfPageSize.Ledger => (1224.0, 792.0),
            PdfPageSize.Legal => (612.0, 1008.0),
            PdfPageSize.Letter => (612.0, 792.0),
            PdfPageSize.Tabloid => (792.0, 1224.0),

            PdfPageSize.B4 => (729.0, 1032.0),
            PdfPageSize.B5 => (516.0, 729.0),
            PdfPageSize.Statement => (396.0, 612.0),
            PdfPageSize.HalfLetter => (396.0, 612.0),

            _ => throw new ArgumentOutOfRangeException(nameof(pageSize), pageSize, null)
        };
    }

    /// <summary>
    /// Returns the width and height of a page size turned to <paramref name="pageOrientation"/>, in points (1/72 in):
    /// the long side across for <see cref="PdfPageOrientation.Landscape"/>, and up and down for
    /// <see cref="PdfPageOrientation.Portrait"/>, whichever way the size is listed (WR-045).
    /// </summary>
    /// <param name="pageSize">The page size.</param>
    /// <param name="pageOrientation">The page orientation.</param>
    /// <returns>The width and height, in points.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="pageSize"/> or <paramref name="pageOrientation"/>
    /// is not a defined value.</exception>
    [AddedVersion("1.3.0")]
    [Description("Returns the width and height of a page size turned to an orientation, in points.")]
    public static (double Width, double Height) ToDimensions(this PdfPageSize pageSize, PdfPageOrientation pageOrientation)
    {
        Guard.Defined(pageOrientation, nameof(pageOrientation));
        var (width, height) = pageSize.ToDimensions();
        return pageOrientation == PdfPageOrientation.Landscape
            ? (Math.Max(width, height), Math.Min(width, height))
            : (Math.Min(width, height), Math.Max(width, height));
    }

    #endregion

    #region Internal Methods

    /// <summary>
    /// Returns the orientation a page size has when none is chosen: Ledger is listed wide and every other size tall
    /// (WR-045). It never throws, so a property can read it.
    /// </summary>
    /// <param name="pageSize">The page size.</param>
    /// <returns>The size's own orientation.</returns>
    internal static PdfPageOrientation OwnOrientation(this PdfPageSize pageSize) =>
        pageSize == PdfPageSize.Ledger ? PdfPageOrientation.Landscape : PdfPageOrientation.Portrait;

    #endregion

    #endregion
}
