using UnlimitedPDF;

namespace UnlimitedPDF.Tests;

/// <summary>
/// Everything laid out on a landscape page uses that page's own width and height (WR-045): bands, the body flow, HTML,
/// tables, page breaks, and the remaining height. Imported pages keep every box, and landscape is written as the page
/// box alone, never as a rotation. TS numbers are the story's scenarios.
/// </summary>
public class PageOrientationLayoutTests
{
    #region Fields and Constants

    private const string A4Portrait = "[0 0 595.28 841.89]";
    private const string CoverBox = "[0 0 612 792]";

    // Ten digits of Helvetica at 10 points: 10 x 0.556 x 10.
    private const string Digits = "1234567890";
    private const double DigitsWidth = 55.6;
    private const string LandscapeBox = "[0 0 841.89 595.28]";
    private const double LandscapeHeight = 595.28;
    private const double LandscapeWidth = 841.89;
    private const double LineHeight = 14.4;
    private const int Precision = 2;

    #endregion

    #region Methods

    #region Public Methods

    [Fact]
    public void Centred_and_right_aligned_text_uses_the_landscape_width()
    {
        // TS-14.
        var document = Landscape(margin: 40);
        document.Header.Height = 40;
        document.Header.AddText(Digits, 0, 0, 10, PdfTextAlignment.Center);
        document.Header.AddText(Digits, 0, 20, 10, PdfTextAlignment.Right);
        document.AddPage();

        var texts = PdfPageReader.Save(document).Single().LayoutTexts();

        Assert.Equal(LandscapeWidth / 2, texts[0].X + DigitsWidth / 2, Precision);
        Assert.Equal(LandscapeWidth - 40, texts[1].X + DigitsWidth, Precision);
    }

    [Theory]
    [InlineData(PdfPageOrientation.Landscape, 33, 4)]
    [InlineData(PdfPageOrientation.Portrait, 50, 3)]
    public void A_long_flow_breaks_at_the_page_height_and_stays_between_the_bands(PdfPageOrientation orientation, int linesPerPage, int pageCount)
    {
        // TS-15, TS-18, TS-19, TS-20: margins 20, a 50 point header, and a 30 point footer leave 120 points less than
        // the page height for the body.
        const int lines = 120;
        var document = Banded(orientation);
        AddLines(document, lines);

        var pages = PdfPageReader.Save(document);

        double height = orientation == PdfPageOrientation.Landscape ? LandscapeHeight : LandscapeWidth;
        Assert.Equal(pageCount, pages.Count);
        for (int p = 0; p < pages.Count; p++)
        {
            var texts = pages[p].LayoutTexts();
            var body = texts.Where(t => t.Text.StartsWith("line ", StringComparison.Ordinal)).ToList();
            Assert.Equal(p < pages.Count - 1 ? linesPerPage : lines - linesPerPage * (pages.Count - 1), body.Count);
            Assert.All(body, line => Assert.InRange(line.Baseline, 50, height - 70));
            Assert.InRange(texts.Single(t => t.Text == "Header").Baseline, height - 70, height - 20);
            Assert.InRange(texts.Single(t => t.Text == $"Page {p + 1} of {pages.Count}").Baseline, 20, 50);
        }
    }

    [Fact]
    public void An_html_paragraph_wraps_at_the_landscape_width()
    {
        // TS-16: words of ten digits, so each line's width is known. A portrait line ends before 555.28.
        const double spaceWidth = 2.78;
        var document = Landscape(margin: 40);
        document.Body.AddHtml(PdfHtml.FromString(
            "<p style=\"font-family: Helvetica; font-size: 10pt\">" + string.Join(" ", Enumerable.Repeat(Digits, 200)) + "</p>"));

        var pages = PdfPageReader.Save(document);

        var ends = pages.SelectMany(p => p.LayoutTexts()).Select(line =>
        {
            int words = line.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
            return (line.X, End: line.X + words * DigitsWidth + (words - 1) * spaceWidth);
        }).ToList();
        Assert.All(ends, line => Assert.InRange(line.X, 39.99, LandscapeWidth));
        double widest = ends.Max(line => line.End);
        Assert.InRange(widest, LandscapeWidth - 40 - DigitsWidth - spaceWidth, LandscapeWidth - 40 + 0.01);
    }

    [Fact]
    public void Full_width_tables_span_the_landscape_body()
    {
        // TS-17.
        var html = Landscape(margin: 40);
        html.Body.AddHtml(PdfHtml.FromString("<style>body { margin: 0 }</style><table style=\"width: 100%; background-color: #ff0000\"><tr><td>a</td><td>b</td></tr></table>"));
        var flow = Landscape(margin: 40);
        var table = flow.Body.AddTable(LandscapeWidth - 80);
        table.AddColumn();
        table.AddColumn();
        table.AddRow().GetCell(0).BackgroundColor = PdfColor.FromRgb(255, 0, 0);
        table.GetCell(0, 1).BackgroundColor = PdfColor.FromRgb(255, 0, 0);

        foreach (var document in new[] { html, flow })
        {
            var page = PdfPageReader.Save(document).Single();
            var filled = page.FilledRectangles().Concat(page.LayoutRectangles()).ToList();
            Assert.NotEmpty(filled);
            Assert.Equal(LandscapeBox, page.MediaBox);
            Assert.Equal(40, filled.Min(r => r.X), Precision);
            Assert.Equal(LandscapeWidth - 40, filled.Max(r => r.X + r.Width), Precision);
        }
    }

    [Fact]
    public void Remaining_height_uses_the_landscape_height()
    {
        // TS-21.
        var document = Banded(PdfPageOrientation.Landscape);
        Assert.Equal(475.28, document.Body.RemainingHeight, Precision);

        document.Body.AddText("one line");

        Assert.Equal(475.28 - LineHeight, document.Body.RemainingHeight, Precision);
        PdfPageReader.SaveBytes(document);
    }

    [Fact]
    public void An_empty_documents_remaining_height_is_fresh_after_an_orientation_change()
    {
        // TS-22 (a).
        var document = new PdfDocument();
        Assert.Equal(LandscapeWidth, document.Body.RemainingHeight, Precision);

        document.PageOrientation = PdfPageOrientation.Landscape;

        Assert.Equal(LandscapeHeight, document.Body.RemainingHeight, Precision);
    }

    [Fact]
    public void An_orientation_change_after_the_first_line_does_not_change_that_pages_remaining_height()
    {
        // TS-22 (b): the page took Portrait at its first flow item.
        var document = new PdfDocument();
        document.Body.AddText("one line");
        Assert.Equal(LandscapeWidth - LineHeight, document.Body.RemainingHeight, Precision);

        document.PageOrientation = PdfPageOrientation.Landscape;

        Assert.Equal(LandscapeWidth - LineHeight, document.Body.RemainingHeight, Precision);
        Assert.Equal(A4Portrait, PdfPageReader.Save(document).Single().MediaBox);
    }

    [Fact]
    public void An_orientation_change_that_makes_a_read_wrong_makes_saving_fail_naming_it()
    {
        // TS-23.
        var document = new PdfDocument();
        _ = document.Body.RemainingHeight;
        document.PageOrientation = PdfPageOrientation.Landscape;
        document.Body.AddText("one line");

        using var output = new MemoryStream();
        var error = Assert.Throws<InvalidOperationException>(() => document.Save(output));

        Assert.Contains("the page layout settings (the page size, orientation,", error.Message);
        Assert.Contains("841.89 pt", error.Message);
        Assert.Contains("595.28 pt", error.Message);
        Assert.Equal(0, output.Length);
    }

    [Fact]
    public void A_read_made_wrong_by_an_orientation_that_was_changed_back_still_names_the_settings()
    {
        // AC-07: the page is landscape and the document portrait again, and nothing else was added.
        var document = new PdfDocument();
        _ = document.Body.RemainingHeight;
        document.PageOrientation = PdfPageOrientation.Landscape;
        document.AddPage();
        document.PageOrientation = PdfPageOrientation.Portrait;

        var error = Assert.Throws<InvalidOperationException>(() => PdfPageReader.SaveBytes(document));

        Assert.Contains("the page layout settings", error.Message);
    }

    [Fact]
    public void An_orientation_change_for_later_pages_is_not_blamed_for_a_table_that_grew()
    {
        var document = new PdfDocument();
        document.AddPage();
        var table = document.Body.AddTable(200);
        table.AddColumn();
        table.AddRow();
        _ = document.Body.RemainingHeight;
        document.PageOrientation = PdfPageOrientation.Landscape;
        document.AddPage();
        table.AddRow();

        var error = Assert.Throws<InvalidOperationException>(() => PdfPageReader.SaveBytes(document));

        Assert.Contains("flow item 1 (table) changed its layout", error.Message);
    }

    [Fact]
    public void Imported_pages_keep_their_boxes_and_flow_after_them_is_landscape()
    {
        // TS-26.
        var letter = new PdfDocument(PdfPageSize.Letter);
        letter.AddPage().AddText("imported", 50, 700);
        letter.AddPage();
        var document = Landscape(margin: 40);
        document.AddPages(PdfFile.FromBytes(PdfPageReader.SaveBytes(letter)));
        AddLines(document, 50);

        var pages = PdfPageReader.Save(document);

        Assert.Equal(new[] { CoverBox, CoverBox, LandscapeBox, LandscapeBox }, pages.Select(p => p.MediaBox));
        Assert.All(pages.Skip(2).SelectMany(p => p.LayoutTexts()), line => Assert.InRange(line.Baseline, 40, LandscapeHeight - 40));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(1, true)]
    public void Flow_after_an_import_takes_the_orientation_set_at_its_first_item(int imports, bool addsPage)
    {
        // TS-50.
        var document = new PdfDocument();
        for (int i = 0; i < imports; i++) document.AddPages(Cover());
        document.PageOrientation = PdfPageOrientation.Landscape;
        if (addsPage) document.AddPage();
        AddLines(document, 50);

        var pages = PdfPageReader.Save(document);

        Assert.Equal(Enumerable.Repeat(CoverBox, imports).Concat(new[] { LandscapeBox, LandscapeBox }), pages.Select(p => p.MediaBox));
        Assert.All(pages.Skip(imports).SelectMany(p => p.LayoutTexts()), line => Assert.InRange(line.Baseline, 0, LandscapeHeight));
    }

    [Fact]
    public void Flow_after_an_import_takes_the_page_size_set_at_its_first_item_and_earlier_flow_keeps_its_own()
    {
        // TS-50.
        var document = new PdfDocument();
        document.Body.AddText("before");
        document.AddPages(Cover());
        document.PageSize = PdfPageSize.A5;
        AddLines(document, 50);

        var pages = PdfPageReader.Save(document);

        Assert.Equal(new[] { A4Portrait, CoverBox, "[0 0 419.53 595.28]", "[0 0 419.53 595.28]" }, pages.Select(p => p.MediaBox));
    }

    [Fact]
    public void Flow_after_an_import_keeps_its_orientation_once_it_has_started()
    {
        // TS-51.
        var document = new PdfDocument();
        document.AddPages(Cover());
        document.Body.AddText("first");
        document.PageOrientation = PdfPageOrientation.Landscape;
        AddLines(document, 70);

        var pages = PdfPageReader.Save(document);

        Assert.Equal(new[] { CoverBox, A4Portrait, A4Portrait }, pages.Select(p => p.MediaBox));
    }

    [Fact]
    public void The_remaining_height_after_an_import_follows_the_orientation_until_flow_starts()
    {
        // TS-52.
        var document = new PdfDocument();
        document.AddPages(Cover());
        document.PageOrientation = PdfPageOrientation.Landscape;

        double read = document.Body.RemainingHeight;
        document.Body.AddText("flow");

        Assert.Equal(LandscapeHeight, read, Precision);
        Assert.Equal(new[] { CoverBox, LandscapeBox }, PdfPageReader.Save(document).Select(p => p.MediaBox));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_read_after_an_import_made_wrong_by_an_orientation_change_fails_the_save_naming_the_settings(bool readsAgain)
    {
        // TS-52.
        var document = new PdfDocument();
        document.AddPages(Cover());
        _ = document.Body.RemainingHeight;
        document.PageOrientation = PdfPageOrientation.Landscape;
        if (readsAgain) Assert.Equal(LandscapeHeight, document.Body.RemainingHeight, Precision);
        document.Body.AddText("flow");

        var error = Assert.Throws<InvalidOperationException>(() => PdfPageReader.SaveBytes(document));

        Assert.Contains("the page layout settings", error.Message);
    }

    [Theory]
    [InlineData("nothing", new[] { CoverBox })]
    [InlineData("page", new[] { CoverBox, LandscapeBox })]
    [InlineData("import", new[] { CoverBox, CoverBox, LandscapeBox })]
    public void A_read_after_an_import_that_no_flow_item_follows_stays_valid(string next, string[] expected)
    {
        // TS-53: read before and after the change.
        var document = new PdfDocument();
        document.AddPages(Cover());
        _ = document.Body.RemainingHeight;
        document.PageOrientation = PdfPageOrientation.Landscape;
        _ = document.Body.RemainingHeight;
        if (next == "page") document.AddPage();
        if (next == "import") document.AddPages(Cover());
        if (next != "nothing") document.Body.AddText("flow");

        Assert.Equal(expected, PdfPageReader.Save(document).Select(p => p.MediaBox));
    }

    [Fact]
    public void A_margin_change_still_makes_a_read_after_an_import_wrong_when_no_flow_item_follows()
    {
        // TS-53.
        var document = new PdfDocument();
        document.AddPages(Cover());
        _ = document.Body.RemainingHeight;
        document.MarginTop = 50;

        var error = Assert.Throws<InvalidOperationException>(() => PdfPageReader.SaveBytes(document));

        Assert.Contains("the page layout settings", error.Message);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_orientation_change_is_not_blamed_for_a_table_that_grew_near_an_import(bool importsAfterTable)
    {
        // TS-52: the read follows the table, or follows an import after it that no flow item follows.
        var document = new PdfDocument();
        document.AddPages(Cover());
        var table = document.Body.AddTable(200);
        table.AddColumn();
        table.AddRow();
        if (importsAfterTable) document.AddPages(Cover());
        document.PageOrientation = PdfPageOrientation.Landscape;
        _ = document.Body.RemainingHeight;
        for (int i = 0; i < 80; i++) table.AddRow();

        var error = Assert.Throws<InvalidOperationException>(() => PdfPageReader.SaveBytes(document));

        Assert.Contains("flow item 1 (table) changed its layout", error.Message);
    }

    [Fact]
    public void An_import_refused_for_an_undefined_page_size_leaves_nothing_in_the_document()
    {
        var expected = new PdfDocument();
        expected.AddPage();
        var document = new PdfDocument();
        document.AddPage();
        document.PageSize = (PdfPageSize)999;

        Assert.Throws<ArgumentOutOfRangeException>(() => document.AddPages(Cover()));
        document.PageSize = PdfPageSize.A4;

        Assert.Equal(PdfPageReader.SaveBytes(expected), PdfPageReader.SaveBytes(document));
    }

    [Fact]
    public void A_landscape_page_stays_landscape_through_repeated_imports()
    {
        // TS-27, TS-34.
        var document = Landscape(margin: 0);
        document.AddPage().AddText("first", 50, 500);
        byte[] bytes = PdfPageReader.SaveBytes(document);

        for (int round = 0; round < 3; round++)
        {
            var next = new PdfDocument();
            next.AddPages(PdfFile.FromBytes(bytes));
            bytes = PdfPageReader.SaveBytes(next);

            Assert.Equal(LandscapeBox, PdfPageReader.Read(bytes).Single().MediaBox);
            Assert.DoesNotContain("/Rotate", PageDictionary(bytes));
        }
    }

    [Fact]
    public void An_imported_pages_rotation_and_boxes_are_not_touched()
    {
        // TS-28, TS-29.
        byte[] source = new RawPdfBuilder()
            .AddObject(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .AddObject(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>")
            .AddObject(3, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /CropBox [10 20 585 822] /TrimBox [15 25 580 817] /Rotate 90 /Resources << >> /Contents 4 0 R >>")
            .AddStream(4, "", Encoding.ASCII.GetBytes("0 0 10 10 re f"))
            .ToBytes();
        var document = Landscape(margin: 0);
        document.AddPages(PdfFile.FromBytes(source));

        string page = PageDictionary(PdfPageReader.SaveBytes(document));

        Assert.Contains("/MediaBox [0 0 595 842]", page);
        Assert.Contains("/CropBox [10 20 585 822]", page);
        Assert.Contains("/TrimBox [15 25 580 817]", page);
        Assert.Contains("/Rotate 90", page);
    }

    [Fact]
    public void Landscape_is_the_page_box_alone_and_its_coordinates_are_what_is_seen()
    {
        // TS-30, TS-31, TS-32, TS-34.
        var document = Landscape(margin: 0);
        var added = document.AddPage();
        added.AddRectangle(0, 0, LandscapeWidth, LandscapeHeight, PdfColor.FromRgb(240, 240, 240));
        for (int i = 0; i < 20; i++) document.Body.AddText("line " + i.ToString(CultureInfo.InvariantCulture), x: i * 40);

        byte[] bytes = PdfPageReader.SaveBytes(document);

        string dictionary = PageDictionary(bytes);
        Assert.All(new[] { "/CropBox", "/TrimBox", "/BleedBox", "/ArtBox", "/Rotate" }, key => Assert.DoesNotContain(key, dictionary));
        var page = PdfPageReader.Read(bytes).Single();
        Assert.Equal(LandscapeBox, page.MediaBox);
        Assert.Contains((0, 0, LandscapeWidth, LandscapeHeight), page.FilledRectangles().Concat(page.LayoutRectangles()));
        var lines = page.LayoutTexts();
        Assert.Equal(20, lines.Count);
        Assert.All(lines, line =>
        {
            Assert.InRange(line.X, 0, LandscapeWidth);
            Assert.InRange(line.Baseline, 0, LandscapeHeight);
        });
        Assert.Equal(lines.OrderByDescending(line => line.Baseline), lines);
    }

    [Fact]
    public void The_same_landscape_document_saves_to_the_same_bytes()
    {
        // TS-33: built twice, and one of them saved twice.
        static PdfDocument Build()
        {
            var document = Banded(PdfPageOrientation.Landscape);
            AddLines(document, 60);
            return document;
        }

        var once = Build();
        byte[] first = PdfPageReader.SaveBytes(once);

        Assert.Equal(first, PdfPageReader.SaveBytes(once));
        Assert.Equal(first, PdfPageReader.SaveBytes(Build()));
    }

    #endregion

    #region Private Methods

    private static void AddLines(PdfDocument document, int count)
    {
        for (int i = 0; i < count; i++) document.Body.AddText("line " + i.ToString(CultureInfo.InvariantCulture));
    }

    private static PdfDocument Banded(PdfPageOrientation orientation)
    {
        var document = new PdfDocument(PdfPageSize.A4, orientation) { MarginTop = 20, MarginBottom = 20 };
        document.Header.Height = 50;
        document.Header.AddText("Header", 0, 10);
        document.Footer.Height = 30;
        document.Footer.AddText("Page {page} of {pages}", 0, 5);
        return document;
    }

    private static PdfFile Cover()
    {
        var cover = new PdfDocument(PdfPageSize.Letter);
        cover.AddPage();
        return PdfFile.FromBytes(PdfPageReader.SaveBytes(cover));
    }

    private static PdfDocument Landscape(double margin) => new(PdfPageSize.A4, PdfPageOrientation.Landscape)
    {
        MarginTop = margin, MarginBottom = margin, MarginLeft = margin, MarginRight = margin,
    };

    // The dictionary text of the document's only page.
    private static string PageDictionary(byte[] pdf)
    {
        var inspector = PdfInspector.Read(pdf);
        return inspector.DictionaryText(inspector.Pages().Single());
    }

    #endregion

    #endregion
}
