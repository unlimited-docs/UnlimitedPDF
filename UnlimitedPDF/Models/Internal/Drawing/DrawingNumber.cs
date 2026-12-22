namespace UnlimitedPDF.Models.Internal.Drawing;

/// <summary>
/// Checks the numbers the page drawing surface writes, so a value that would be written badly is refused at the call
/// that passes it, naming the parameter (D-010, D-020).
/// </summary>
internal static class DrawingNumber
{
    #region Fields and Constants

    /// <summary>
    /// The largest whole number PDF readers are required to handle (2,147,483,647); larger values are refused.
    /// </summary>
    private const double MaxMagnitude = int.MaxValue;

    private const string TooLargeMessage = "The value is past 2,147,483,647, the largest whole number PDF readers are required to handle.";

    #endregion

    #region Methods

    #region Public Methods

    /// <summary>
    /// Returns whether a transform, as it is written, has no area, so everything drawn under it would vanish: a
    /// singular matrix, or a scale small enough to be written as 0.
    /// </summary>
    /// <param name="matrix">The transform.</param>
    /// <returns>True when the written transform collapses the page.</returns>
    public static bool Collapses(PdfMatrix matrix)
    {
        // The written values are whole numbers of millionths, so the area is compared exactly in 128 bits: in doubles,
        // a written singular matrix such as 0.1 0.3 0.3 0.9 gives a tiny non-zero area.
        long high = Math.BigMul(Millionths(matrix.A), Millionths(matrix.D), out long low);
        long otherHigh = Math.BigMul(Millionths(matrix.B), Millionths(matrix.C), out long otherLow);
        return high == otherHigh && low == otherLow;
    }

    /// <summary>
    /// Throws when <paramref name="value"/> is not finite or is past <see cref="MaxMagnitude"/>.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="paramName">The caller's parameter.</param>
    /// <param name="message">The message when the value is not finite; null for <see cref="Guard"/>'s own.</param>
    /// <exception cref="ArgumentOutOfRangeException">The value is not finite or is too large to write.</exception>
    public static void Ensure(double value, string paramName, string? message = null)
    {
        if (message is null) Guard.Finite(value, paramName);
        else Guard.Finite(value, paramName, message);
        if (IsTooLarge(value)) throw new ArgumentOutOfRangeException(paramName, value, TooLargeMessage);
    }

    /// <summary>
    /// Throws when <paramref name="value"/> is negative, not finite, or past <see cref="MaxMagnitude"/>.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="paramName">The caller's parameter.</param>
    /// <param name="message">The message when the value is negative or not finite.</param>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative, not finite, or too large to write.</exception>
    public static void EnsureNonNegative(double value, string paramName, string message)
    {
        Guard.NonNegative(value, paramName, message);
        if (IsTooLarge(value)) throw new ArgumentOutOfRangeException(paramName, value, TooLargeMessage);
    }

    /// <summary>
    /// Throws when <paramref name="value"/> is not a size greater than zero that is written as more than 0 and is not
    /// past <see cref="MaxMagnitude"/>.
    /// </summary>
    /// <param name="value">The size.</param>
    /// <param name="paramName">The caller's parameter.</param>
    /// <exception cref="ArgumentOutOfRangeException">The size is not positive, too small to write, or too large.</exception>
    public static void EnsureSize(double value, string paramName)
    {
        Guard.Positive(value, paramName);
        Ensure(value, paramName);
        if (Written(value) == 0)
            throw new ArgumentOutOfRangeException(paramName, value, "The size is too small to write: it would be written as 0.");
    }

    /// <summary>
    /// Returns whether <paramref name="value"/> is past <see cref="MaxMagnitude"/>.
    /// </summary>
    /// <param name="value">A finite value.</param>
    /// <returns>True when the value is too large to write.</returns>
    public static bool IsTooLarge(double value) => Math.Abs(value) > MaxMagnitude;

    /// <summary>
    /// Returns whether a value that is not 0 is written as 0.
    /// </summary>
    /// <param name="value">A finite value.</param>
    /// <returns>True when the value is not 0 but is written as 0.</returns>
    public static bool IsWrittenAsZero(double value) => value != 0 && Written(value) == 0;

    /// <summary>
    /// Returns <paramref name="value"/> as it is written, at most six decimals (PR-006).
    /// </summary>
    /// <param name="value">A finite value.</param>
    /// <returns>The written value.</returns>
    public static double Written(double value) => double.Parse(PdfNumber.Format(value), CultureInfo.InvariantCulture);

    #endregion

    #region Private Methods

    // A value at most MaxMagnitude, as it is written, in whole millionths (at most about 2.1e15, so it fits a long).
    private static long Millionths(double value) =>
        (long)(decimal.Parse(PdfNumber.Format(value), NumberStyles.Float, CultureInfo.InvariantCulture) * 1_000_000m);

    #endregion

    #endregion
}
