using UnlimitedPDF;

namespace UnlimitedPDF.Demos.BlazorWasm.Samples.Inputs;

/// <summary>
/// The options of the Text and pages demo, with working defaults.
/// </summary>
public sealed class TextBasicsInput
{
    #region Fields and Constants

    // How far below the heading's size the body line sits, and the room the letters under its baseline need.
    private const int BodyLineDepth = 4;
    private const int BodyLineDrop = 14;

    // Where ChangePage last put the text, and its distance from the top before rounding and the bottom edge.
    private double _distanceFromTop;
    private int? _placedY;

    #endregion

    #region Methods

    #region Public Methods

    /// <summary>
    /// Changes the page and keeps the text at the same distance from the top of it, because positions are measured
    /// from the bottom. Text that was on the page stops at its bottom edge, and goes back to its distance when the page
    /// has room again, unless <see cref="Y"/> was changed in between.
    /// </summary>
    /// <param name="pageSize">The new page size.</param>
    /// <param name="pageOrientation">The new page orientation.</param>
    public void ChangePage(PdfPageSize pageSize, PdfPageOrientation pageOrientation)
    {
        if (Y != _placedY) _distanceFromTop = PageSize.ToDimensions(PageOrientation).Height - Y;
        int moved = (int)Math.Round(pageSize.ToDimensions(pageOrientation).Height - _distanceFromTop);
        int lowest = FontSize + BodyLineDrop + BodyLineDepth;

        PageSize = pageSize;
        PageOrientation = pageOrientation;
        Y = Math.Max(moved, Math.Min(Y, lowest));
        _placedY = Y;
    }

    #endregion

    #endregion

    #region Properties, Indexers

    /// <summary>
    /// Gets or sets the body line under the heading.
    /// </summary>
    public string Body { get; set; } = "This PDF was generated in your browser by UnlimitedPDF, a pure .NET library.";

    /// <summary>
    /// Gets or sets the heading font size, in points.
    /// </summary>
    public int FontSize { get; set; } = 26;

    /// <summary>
    /// Gets or sets the heading text.
    /// </summary>
    public string Heading { get; set; } = "Hello from UnlimitedPDF";

    /// <summary>
    /// Gets or sets how many pages the document has.
    /// </summary>
    public int PageCount { get; set; } = 2;

    /// <summary>
    /// Gets the page orientation. <see cref="ChangePage"/> changes it and moves the text with the page's top.
    /// </summary>
    public PdfPageOrientation PageOrientation { get; private set; } = PdfPageOrientation.Portrait;

    /// <summary>
    /// Gets the page size. <see cref="ChangePage"/> changes it and moves the text with the page's top.
    /// </summary>
    public PdfPageSize PageSize { get; private set; } = PdfPageSize.A4;

    /// <summary>
    /// Gets or sets the heading's left edge, in points from the page's left edge.
    /// </summary>
    public int X { get; set; } = 50;

    /// <summary>
    /// Gets or sets the heading's baseline, in points from the page's bottom edge.
    /// </summary>
    public int Y { get; set; } = 760;

    #endregion
}
