namespace UnlimitedPDF.Models.Internal.Rendering;

/// <summary>
/// Reads the numbers and colours the renderer's operators and dictionaries share.
/// </summary>
internal static class RenderValues
{
    #region Methods

    #region Public Methods

    /// <summary>
    /// Returns an RGB colour from 1 (gray), 3 (RGB), or 4 (CMYK, by the PDF specification's conversion) components.
    /// </summary>
    /// <param name="c">The components, from 0 to 1.</param>
    /// <returns>The red, green, and blue components.</returns>
    public static (double Red, double Green, double Blue) ColorOf(double[] c) => c.Length switch
    {
        3 => (c[0], c[1], c[2]),
        4 => (1 - Math.Min(1, c[0] + c[3]), 1 - Math.Min(1, c[1] + c[3]), 1 - Math.Min(1, c[2] + c[3])),
        _ => (c[0], c[0], c[0]),
    };

    /// <summary>
    /// Reads an array of exactly <paramref name="count"/> finite numbers, resolving references.
    /// </summary>
    /// <param name="value">The array, or a reference to it.</param>
    /// <param name="resolve">Resolves a reference to its object.</param>
    /// <param name="count">The number of entries required.</param>
    /// <param name="reason">The reason given when the array is not valid.</param>
    /// <returns>The numbers.</returns>
    /// <exception cref="PageRenderException">The value is not such an array.</exception>
    public static double[] FiniteArray(PdfReadValue? value, Func<PdfReadValue?, PdfReadValue?> resolve, int count, string reason)
    {
        if (resolve(value) is not PdfReadArray array || array.Count != count) throw new PageRenderException(reason);
        return array.Items.Select(item => resolve(item) is PdfReadNumber n && double.IsFinite(n.Value) ? n.Value : throw new PageRenderException(reason)).ToArray();
    }

    #endregion

    #endregion
}
