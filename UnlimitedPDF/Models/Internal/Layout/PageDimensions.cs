
namespace UnlimitedPDF.Models.Internal.Layout;

/// <summary>
/// The width and height of one page, in points, fixed when the page is added (WR-001, WR-044): a named
/// <see cref="PdfPageSize"/> or an exact size the caller gives.
/// </summary>
/// <param name="Width">The page width, in points.</param>
/// <param name="Height">The page height, in points.</param>
internal readonly record struct PageDimensions(double Width, double Height)
{
    #region Fields and Constants

    /// <summary>
    /// The largest side a page may have, in points.
    /// </summary>
    public const double MaximumSide = 14400;

    /// <summary>
    /// The smallest side a page may have, in points.
    /// </summary>
    public const double MinimumSide = 3;

    #endregion

    #region Methods

    #region Public Methods

    /// <summary>
    /// Returns the dimensions of a named page size, turned to <paramref name="orientation"/> when one is chosen
    /// (WR-045).
    /// </summary>
    /// <param name="size">The page size.</param>
    /// <param name="orientation">The chosen orientation, or null for the size's own shape.</param>
    /// <returns>The dimensions.</returns>
    public static PageDimensions From(PdfPageSize size, PdfPageOrientation? orientation = null)
    {
        var (width, height) = orientation is { } chosen ? size.ToDimensions(chosen) : size.ToDimensions();
        return new PageDimensions(width, height);
    }

    /// <summary>
    /// Returns exact dimensions after checking that each side is a finite number from
    /// <see cref="MinimumSide"/> to <see cref="MaximumSide"/> points (AC-01).
    /// </summary>
    /// <param name="width">The page width, in points.</param>
    /// <param name="height">The page height, in points.</param>
    /// <returns>The dimensions.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A side is not finite or is outside the allowed range.</exception>
    public static PageDimensions Exact(double width, double height)
    {
        EnsureSide(width, nameof(width));
        EnsureSide(height, nameof(height));
        return new PageDimensions(width, height);
    }

    /// <summary>
    /// Returns the page's media box, <c>[0 0 width height]</c>, with invariant numbers.
    /// </summary>
    /// <returns>The media box array.</returns>
    public string ToMediaBoxString() =>
        $"[0 0 {Width.ToString(CultureInfo.InvariantCulture)} {Height.ToString(CultureInfo.InvariantCulture)}]";

    /// <summary>
    /// Returns the width and height with invariant numbers, for fingerprints that must not depend on the culture.
    /// </summary>
    /// <returns>The text.</returns>
    public override string ToString() =>
        Width.ToString("R", CultureInfo.InvariantCulture) + "x" + Height.ToString("R", CultureInfo.InvariantCulture);

    #endregion

    #region Private Methods

    private static void EnsureSide(double value, string paramName)
    {
        if (double.IsNaN(value) || double.IsInfinity(value) || value < MinimumSide || value > MaximumSide)
            throw new ArgumentOutOfRangeException(
                paramName,
                value,
                string.Format(CultureInfo.InvariantCulture, "A page side must be a finite number of points from {0} to {1}.", MinimumSide, MaximumSide));
    }

    #endregion

    #endregion
}
