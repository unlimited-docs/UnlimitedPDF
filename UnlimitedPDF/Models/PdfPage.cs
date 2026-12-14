namespace UnlimitedPDF;

/// <summary>
/// A page of the document: text, images, tables, and filled rectangles placed at page coordinates in points, from the
/// bottom-left corner. Every <c>Add*</c> method here takes the position first (<c>x</c>, <c>y</c>), then the size, then
/// the style (PR-016).
/// </summary>
public class PdfPage
{
    #region Fields and Constants

    private readonly List<object> _contentElements = new();
    private readonly PdfPageContentStream _contentStream;
    private readonly int _pageNumber;
    private PdfPageDrawing? _drawing;

    #endregion

    #region Constructors and Finalizers

    internal PdfPage(PdfPageContentStream contentStream, int pageNumber = 1, int continuationIndex = 0, PageDimensions? size = null)
    {
        _contentStream = contentStream;
        _pageNumber = pageNumber;
        ContinuationIndex = continuationIndex;
        Size = size ?? PageDimensions.From(PdfPageSize.A4);
    }

    #endregion

    #region Methods

    #region Public Methods

    /// <summary>
    /// Adds an image to the page with its bottom-left corner at (<paramref name="x"/>, <paramref name="y"/>), in points
    /// from the page's bottom-left corner. With a width and a height the image fills that box (see
    /// <see cref="PdfImagePlacementOptions.Fit"/>); with one of them the other follows the image's aspect ratio; with
    /// neither the image is drawn at 96 pixels per inch (1 px = 0.75 pt). Content is drawn in the order it is added.
    /// </summary>
    /// <param name="image">The image to draw. One image can be placed any number of times and is stored once.</param>
    /// <param name="x">The x-coordinate of the image's bottom-left corner, in points. Off-page values are allowed.</param>
    /// <param name="y">The y-coordinate of the image's bottom-left corner, in points. Off-page values are allowed.</param>
    /// <param name="width">The width in points, or null.</param>
    /// <param name="height">The height in points, or null.</param>
    /// <param name="options">Placement options, or null for the defaults.</param>
    /// <exception cref="ArgumentNullException"><paramref name="image"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A coordinate is not finite, or a size is zero, negative, or not finite.</exception>
    [AddedVersion("1.0.0")]
    [Description("Adds an image to the page with its bottom-left corner at the given position, in points.")]
    public void AddImage(PdfImage image, double x, double y, double? width = null, double? height = null, PdfImagePlacementOptions? options = null)
    {
        if (image is null) throw new ArgumentNullException(nameof(image));
        EnsureFinite(x, nameof(x));
        EnsureFinite(y, nameof(y));
        if (width is double w) EnsurePositive(w, nameof(width));
        if (height is double h) EnsurePositive(h, nameof(height));

        var box = ImageBox.Compute(image, width, height, options);
        double drawX = x + box.OffsetX, drawY = y + box.OffsetY, drawWidth = box.DrawWidth, drawHeight = box.DrawHeight;

        _contentElements.Add(new PdfImageElement(image.Data, drawX, drawY, drawWidth, drawHeight));
    }

    /// <summary>
    /// Adds a filled rectangle with its bottom-left corner at (<paramref name="x"/>, <paramref name="y"/>), in points from
    /// the page's bottom-left corner, for example a rule, a band, or a box. A rectangle never continues onto another
    /// page and is drawn in the order it is added.
    /// </summary>
    /// <param name="x">The x-coordinate of the bottom-left corner, in points.</param>
    /// <param name="y">The y-coordinate of the bottom-left corner, in points.</param>
    /// <param name="width">The width in points.</param>
    /// <param name="height">The height in points.</param>
    /// <param name="color">The fill color.</param>
    /// <exception cref="ArgumentNullException"><paramref name="color"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A coordinate is not finite, or a size is zero, negative, or not finite.</exception>
    [AddedVersion("1.0.0")]
    [Description("Adds a filled rectangle to the page with its bottom-left corner at the given position, in points.")]
    public void AddRectangle(double x, double y, double width, double height, PdfColor color)
    {
        if (color is null) throw new ArgumentNullException(nameof(color));
        EnsureFinite(x, nameof(x));
        EnsureFinite(y, nameof(y));
        EnsurePositive(width, nameof(width));
        EnsurePositive(height, nameof(height));
        _contentElements.Add(new PdfRectangleElement(x, y, width, height, color));
    }

    /// <summary>
    /// Adds a new table to the page at the specified position and with the given width.
    /// </summary>
    /// <param name="x">The x-coordinate of the table's top-left corner.</param>
    /// <param name="y">The y-coordinate of the table's top-left corner.</param>
    /// <param name="width">The total width of the table.</param>
    /// <returns>A <see cref="PdfTable"/> object for configuration.</returns>
    [AddedVersion("0.0.3")]
    [Description("Adds a new table to the page at the specified position and with the given width.")]
    public PdfTable AddTable(double x, double y, double width)
    {
        var table = new PdfTable
        {
            X = x,
            Y = y,
            Width = width
        };
        _contentElements.Add(table);
        return table;
    }

    /// <summary>
    /// Adds text at a page position, drawn with the document's font (Helvetica).
    /// </summary>
    /// <param name="text">The text to add. Cannot be null.</param>
    /// <param name="x">The x-coordinate of the text's start, in points from the page's left edge.</param>
    /// <param name="y">The y-coordinate of the text's baseline, in points from the page's bottom edge.</param>
    /// <param name="fontSize">The font size, in points. The default is 12.</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A coordinate is not finite, or the font size is zero, negative, or not finite.</exception>
    [AddedVersion("0.0.2")]
    [Description("Adds text at a page position, drawn with the document's font.")]
    public void AddText(string text, double x, double y, double fontSize = 12)
    {
        if (text is null) throw new ArgumentNullException(nameof(text));
        Guard.Finite(x, nameof(x));
        Guard.Finite(y, nameof(y));
        Guard.Positive(fontSize, nameof(fontSize));

        _contentElements.Add(new PdfTextElement
        {
            Text = text,
            X = x,
            Y = y,
            FontSize = fontSize
        });
    }

    /// <summary>
    /// Adds text at a page position, drawn with a caller font: characters the font lacks use the document's
    /// <see cref="PdfDocument.FontFallback"/> fonts, then the built-in font (WR-039).
    /// </summary>
    /// <param name="text">The text to add. Cannot be null.</param>
    /// <param name="font">The font to draw with. Cannot be null.</param>
    /// <param name="x">The x-coordinate of the text's start, in points from the page's left edge.</param>
    /// <param name="y">The y-coordinate of the text's baseline, in points from the page's bottom edge.</param>
    /// <param name="fontSize">The font size, in points. The default is 12.</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> or <paramref name="font"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A coordinate is not finite, or the font size is zero, negative, or not finite.</exception>
    [AddedVersion("1.1.0")]
    [Description("Adds text at a page position, drawn with a caller font.")]
    public void AddText(string text, PdfFont font, double x, double y, double fontSize = 12)
    {
        if (text is null) throw new ArgumentNullException(nameof(text));
        if (font is null) throw new ArgumentNullException(nameof(font));
        Guard.Finite(x, nameof(x));
        Guard.Finite(y, nameof(y));
        Guard.Positive(fontSize, nameof(fontSize));

        _contentElements.Add(new PdfTextElement
        {
            Text = text,
            Font = font,
            X = x,
            Y = y,
            FontSize = fontSize
        });
    }

    /// <summary>
    /// Adds text at a page position with settings of its own, such as its direction, drawn with the document's font
    /// (Helvetica) and its <see cref="PdfDocument.FontFallback"/> fonts. The text's start is its left end in either
    /// direction; a right-to-left text reads from that line's right end.
    /// </summary>
    /// <param name="text">The text to add. Cannot be null.</param>
    /// <param name="x">The x-coordinate of the text's left end, in points from the page's left edge.</param>
    /// <param name="y">The y-coordinate of the text's baseline, in points from the page's bottom edge.</param>
    /// <param name="options">Settings for this text, such as its direction (WR-041). Cannot be null.</param>
    /// <param name="fontSize">The font size, in points. The default is 12.</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> or <paramref name="options"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A coordinate is not finite, or the font size is zero, negative, or not finite.</exception>
    [AddedVersion("1.2.0")]
    [Description("Adds text at a page position with text options, such as its direction.")]
    public void AddText(string text, double x, double y, PdfTextOptions options, double fontSize = 12) =>
        AddTextElement(text, null, x, y, fontSize, options ?? throw new ArgumentNullException(nameof(options)));

    /// <summary>
    /// Adds text at a page position with settings of its own, such as its direction, drawn with a caller font:
    /// characters the font lacks use the document's <see cref="PdfDocument.FontFallback"/> fonts, then the built-in
    /// font (WR-039). The text's start is its left end in either direction.
    /// </summary>
    /// <param name="text">The text to add. Cannot be null.</param>
    /// <param name="font">The font to draw with. Cannot be null.</param>
    /// <param name="x">The x-coordinate of the text's left end, in points from the page's left edge.</param>
    /// <param name="y">The y-coordinate of the text's baseline, in points from the page's bottom edge.</param>
    /// <param name="options">Settings for this text, such as its direction (WR-041). Cannot be null.</param>
    /// <param name="fontSize">The font size, in points. The default is 12.</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/>, <paramref name="font"/>, or <paramref name="options"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A coordinate is not finite, or the font size is zero, negative, or not finite.</exception>
    [AddedVersion("1.2.0")]
    [Description("Adds text at a page position with text options, drawn with a caller font.")]
    public void AddText(string text, PdfFont font, double x, double y, PdfTextOptions options, double fontSize = 12) =>
        AddTextElement(text, font ?? throw new ArgumentNullException(nameof(font)), x, y, fontSize, options ?? throw new ArgumentNullException(nameof(options)));

    /// <summary>
    /// Returns a new drawing surface for this page that measures from <paramref name="origin"/> (WR-043). Each call
    /// returns a surface with its own save stack, transform, and clips; every surface draws in call order with the
    /// page's other content.
    /// </summary>
    /// <param name="origin">Where the surface measures from.</param>
    /// <returns>The drawing surface.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="origin"/> is not a defined value.</exception>
    [AddedVersion("1.3.0")]
    [Description("Returns a new drawing surface for this page that measures from the given origin.")]
    public PdfPageDrawing GetDrawing(PdfDrawingOrigin origin) => new(this, origin, Size.Height);

    #endregion

    #region Internal Methods

    /// <summary>
    /// Adds a drawing surface call as a page element, drawn in call order (WR-015).
    /// </summary>
    internal void AddDrawingCommand(DrawingCommand command) => _contentElements.Add(command);

    /// <summary>
    /// Compiles the content elements into content stream bytes without changing the page, drawing every table whole
    /// on this page. Layout errors are thrown here, before the document commits anything.
    /// </summary>
    /// <returns>The compiled content and the distinct images it draws, in resource-name order.</returns>
    /// <summary>
    /// Adds glyphs of a caller font at a page position, each with the text it stands for (the drawing step of WR-039;
    /// the text pipeline chooses the glyphs).
    /// </summary>
    internal void AddGlyphs(PdfFont font, IReadOnlyList<(int Glyph, string Text)> glyphs, double x, double y, double fontSize = 12)
    {
        // Each glyph is its own cluster, advancing by its width in the font (the public glyph run path, AC-11).
        var clusters = new int[glyphs.Count];
        var text = new StringBuilder();
        for (int i = 0; i < glyphs.Count; i++)
        {
            clusters[i] = text.Length;
            text.Append(glyphs[i].Text);
        }
        double scale = fontSize / font.Font.UnitsPerEm;
        var run = new PdfGlyphRun(glyphs.Select(g => g.Glyph), glyphs.Select(g => font.Instance.Advance(g.Glyph) * scale), text.ToString(), clusters);
        Drawing.DrawGlyphs(font, fontSize, run, x, y, PdfColor.Black);
    }

    private void AddTextElement(string text, PdfFont? font, double x, double y, double fontSize, PdfTextOptions options)
    {
        if (text is null) throw new ArgumentNullException(nameof(text));
        Guard.Finite(x, nameof(x));
        Guard.Finite(y, nameof(y));
        Guard.Positive(fontSize, nameof(fontSize));

        _contentElements.Add(new PdfTextElement
        {
            Text = text,
            Font = font,
            X = x,
            Y = y,
            FontSize = fontSize,
            Direction = options.Direction
        });
    }

    internal PdfPageContent BuildContent() => BuildContent(plans: null, carriedParts: Array.Empty<(PdfTable, TablePart)>(), after: null);

    /// <summary>
    /// Compiles the page's content into content stream bytes without changing the page: first the parts of tables
    /// from earlier pages that continue here, then the page's own elements in the order they were added, each of
    /// its tables drawn as its first part when <paramref name="plans"/> is given.
    /// </summary>
    /// <param name="plans">Each table's page plan, or null to draw every table whole on this page.</param>
    /// <param name="carriedParts">Parts of tables from earlier pages that are drawn on this page, in drawing order.</param>
    /// <param name="after">Draws the page's body flow content and its header and footer after the page's own content,
    /// or null.</param>
    /// <returns>The compiled content and the distinct images it draws, in resource-name order.</returns>
    internal PdfPageContent BuildContent(
        IReadOnlyDictionary<PdfTable, TablePlan>? plans,
        IReadOnlyList<(PdfTable Table, TablePart Part)> carriedParts,
        Action<StringBuilder, PageDrawSink>? after,
        EmbeddedFonts? fonts = null)
    {
        var sb = new StringBuilder();
        var images = new List<PdfImageData>();
        var names = new Dictionary<string, string>(StringComparer.Ordinal);

        // Identical images, on the page or in its tables, share one resource name and so one stored object.
        string NameFor(PdfImageData image)
        {
            if (!names.TryGetValue(image.ContentKey, out var name))
            {
                images.Add(image);
                name = $"/Im{images.Count}";
                names[image.ContentKey] = name;
            }
            return name;
        }

        var sink = new PageDrawSink(NameFor, fonts);
        foreach (var (carriedTable, part) in carriedParts)
        {
            sb.Append(PdfTableRenderer.RenderPart(carriedTable, plans![carriedTable], part, sink));
        }

        int tableNumber = 0;
        foreach (var element in _contentElements)
        {
            if (element is PdfTable table)
            {
                if (plans is null)
                {
                    sb.Append(PdfTableRenderer.Render(table, _pageNumber, ++tableNumber, sink));
                }
                else
                {
                    var plan = plans[table];
                    sb.Append(PdfTableRenderer.RenderPart(table, plan, plan.Parts[0], sink));
                }
            }
            else if (element is PdfImageElement image)
            {
                sb.AppendLine(image.ToContent(NameFor(image.Image)));
            }
            else if (element is PdfTextElement text)
            {
                text.ToContent(sb, sink);
                sb.AppendLine();
            }
            else if (element is DrawingCommand command)
            {
                command.ToContent(sb, new DrawingContext(sink, NameFor, sink.Drawing));
            }
            else
            {
                sb.AppendLine(element.ToString());
            }
        }
        after?.Invoke(sb, sink);
        return new PdfPageContent(TrimmedAscii(sb), images, sink);
    }

    /// <summary>
    /// Stores compiled content in the page's content stream, compressed when <paramref name="compress"/> is true
    /// (WR-042).
    /// </summary>
    /// <param name="content">Bytes from <see cref="BuildContent"/>.</param>
    /// <param name="compress">Whether to store the content compressed (<see cref="PdfDocument.CompressStreams"/>).</param>
    internal void CommitContent(byte[] content, bool compress)
    {
        _contentStream.SetData(content, compress);
    }

    /// <summary>
    /// Returns the bytes <c>Encoding.ASCII.GetBytes(sb.ToString().Trim())</c> gives, encoded straight from the
    /// builder's chunks, so the page content is not copied into two strings first. One encoder spans the chunks, so a
    /// surrogate pair split across two chunks encodes as it does in one string.
    /// </summary>
    /// <param name="sb">The page content.</param>
    /// <returns>The trimmed content in ASCII, with '?' for any other character.</returns>
    internal static byte[] TrimmedAscii(StringBuilder sb)
    {
        int start = 0, end = sb.Length;
        while (start < end && char.IsWhiteSpace(sb[start])) start++;
        while (end > start && char.IsWhiteSpace(sb[end - 1])) end--;

        var bytes = new byte[end - start];
        var encoder = Encoding.ASCII.GetEncoder();
        int position = 0, written = 0;
        foreach (var chunk in sb.GetChunks())
        {
            var chars = chunk.Span;
            int from = Math.Max(start - position, 0), to = Math.Min(end - position, chars.Length);
            position += chars.Length;
            if (from < to) written += encoder.GetBytes(chars.Slice(from, to - from), bytes.AsSpan(written), flush: position >= end);
        }

        // Each character gives at most one byte; a surrogate pair may give a single '?', so trim to what was written.
        if (written < bytes.Length) Array.Resize(ref bytes, written);
        return bytes;
    }

    #endregion

    #region Private Methods

    private static void EnsureFinite(double value, string paramName)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
            throw new ArgumentOutOfRangeException(paramName, value, "The value must be a finite number.");
    }

    private static void EnsurePositive(double value, string paramName)
    {
        if (double.IsNaN(value) || double.IsInfinity(value) || value <= 0)
            throw new ArgumentOutOfRangeException(paramName, value, "The size must be a finite number greater than zero.");
    }

    #endregion

    #endregion

    #region Properties, Indexers

    /// <summary>
    /// Gets the page's drawing surface, which measures from the page's bottom-left corner with y going up, like the
    /// page's <c>Add*</c> methods (WR-043). The same surface is returned on every read; use
    /// <see cref="GetDrawing(PdfDrawingOrigin)"/> to measure from the top-left corner.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets the page's drawing surface, which measures from the page's bottom-left corner.")]
    public PdfPageDrawing Drawing => _drawing ??= new PdfPageDrawing(this, PdfDrawingOrigin.BottomLeft, Size.Height);

    /// <summary>
    /// Gets the page's width and height, fixed when the page was added (WR-001, WR-044).
    /// </summary>
    internal PageDimensions Size { get; }

    /// <summary>
    /// Gets the page's position among the continuation pages of its caller page (1 for the first), or 0 for a page
    /// the caller added.
    /// </summary>
    internal int ContinuationIndex { get; }

    /// <summary>
    /// Gets a description of the page for error messages, for example "page 2" or "continuation page 1 of page 2".
    /// </summary>
    internal string Description => ContinuationIndex == 0
        ? string.Format(CultureInfo.InvariantCulture, "page {0}", _pageNumber)
        : string.Format(CultureInfo.InvariantCulture, "continuation page {0} of page {1}", ContinuationIndex, _pageNumber);

    /// <summary>
    /// Gets the 1-based number of the caller page this page is, or continues.
    /// </summary>
    internal int PageNumber => _pageNumber;

    /// <summary>
    /// Gets the tables added to this page, in the order they were added.
    /// </summary>
    internal IEnumerable<PdfTable> Tables => _contentElements.OfType<PdfTable>();

    #endregion
}
