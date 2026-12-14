namespace UnlimitedPDF.Models.Internal.Drawing;

/// <summary>
/// A clip in force for a drawing command: the clipping path already moved to page space, and its fill rule.
/// </summary>
/// <param name="PagePath">The path's construction operators in page space.</param>
/// <param name="Rule">The fill rule.</param>
internal sealed record DrawingClip(string PagePath, PdfFillRule Rule);

/// <summary>
/// What a drawing command needs from the page or pattern cell it is drawn on: resource names and the page's sink.
/// </summary>
/// <param name="Sink">The page's sink, which records fonts and glyphs.</param>
/// <param name="ImageName">Returns the resource name of an image.</param>
/// <param name="Resources">The drawing resources of this content.</param>
internal sealed record DrawingContext(PageDrawSink? Sink, Func<PdfImageData, string> ImageName, DrawingResources Resources);

/// <summary>
/// One call of a page's drawing surface, a page element drawn in call order with the page's other elements (WR-015).
/// It is self-contained: it saves the graphics state, sets the clips and the transform in force when it was called,
/// draws, and restores, so the page's other content is never transformed or clipped by it and every save is balanced
/// (WR-043).
/// </summary>
internal sealed class DrawingCommand
{
    #region Fields and Constants

    private readonly Action<StringBuilder, DrawingContext> _body;
    private readonly IReadOnlyList<DrawingClip> _clips;
    private readonly PdfMatrix _matrix;

    #endregion

    #region Constructors and Finalizers

    public DrawingCommand(IReadOnlyList<DrawingClip> clips, PdfMatrix matrix, Action<StringBuilder, DrawingContext> body)
    {
        _clips = clips;
        _matrix = matrix;
        _body = body;
    }

    #endregion

    #region Methods

    #region Public Methods

    /// <summary>
    /// Appends the command's content.
    /// </summary>
    /// <param name="sb">The content.</param>
    /// <param name="context">The page or cell the command is drawn on.</param>
    public void ToContent(StringBuilder sb, DrawingContext context)
    {
        sb.Append("q\n"); // q = save the graphics state
        foreach (var clip in _clips)
        {
            // W = clip with non-zero, W* = clip with even-odd, n = end the path without painting it
            sb.Append(clip.PagePath).Append(clip.Rule == PdfFillRule.EvenOdd ? "W* n\n" : "W n\n");
        }
        if (_matrix != PdfMatrix.Identity) DrawingSyntax.AppendMatrix(sb, _matrix);
        _body(sb, context);
        sb.Append("Q\n"); // Q = restore the graphics state
    }

    #endregion

    #endregion
}
