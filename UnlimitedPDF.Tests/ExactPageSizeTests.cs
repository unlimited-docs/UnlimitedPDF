using System.Globalization;
using UnlimitedPDF;

namespace UnlimitedPDF.Tests;

/// <summary>
/// Exact page sizes (WR-044): a page added with a width and height has exactly that media box, sizes differ per page,
/// sides outside 3 to 14,400 points are refused, and such a page is an ordinary page for the page layout API.
/// </summary>
public class ExactPageSizeTests
{
    #region Fields and Constants

    private const int Precision = 6;

    #endregion

    #region Methods

    #region Public Methods

    [Fact]
    public void Each_page_has_exactly_the_size_it_was_added_with()
    {
        var document = new PdfDocument();
        document.AddPage(360, 504).AddText("card", 20, 20);
        document.AddPage(612, 792).AddText("letter", 20, 20);
        document.AddPage().AddText("a4", 20, 20);
        document.AddPage(250.5, 100.25);

        var pages = PdfPageReader.Save(document);

        Assert.Equal(new[] { "[0 0 360 504]", "[0 0 612 792]", "[0 0 595.28 841.89]", "[0 0 250.5 100.25]" }, pages.Select(p => p.MediaBox));
    }

    [Theory]
    [InlineData(3, 3)]
    [InlineData(14400, 14400)]
    [InlineData(3, 14400)]
    public void The_smallest_and_largest_sides_are_accepted(double width, double height)
    {
        var document = new PdfDocument();
        document.AddPage(width, height);

        var pages = PdfPageReader.Save(document);

        Assert.Equal(
            string.Format(CultureInfo.InvariantCulture, "[0 0 {0} {1}]", width, height),
            pages[0].MediaBox);
    }

    [Theory]
    [InlineData(2.99, 100, "width")]
    [InlineData(14400.01, 100, "width")]
    [InlineData(100, 2.99, "height")]
    [InlineData(100, 14400.01, "height")]
    [InlineData(double.NaN, 100, "width")]
    [InlineData(100, double.PositiveInfinity, "height")]
    [InlineData(-100, 100, "width")]
    [InlineData(0, 100, "width")]
    public void Sides_outside_the_pdf_range_are_refused_and_no_page_is_added(double width, double height, string paramName)
    {
        var document = new PdfDocument();

        var error = Assert.Throws<ArgumentOutOfRangeException>(() => document.AddPage(width, height));

        Assert.Equal(paramName, error.ParamName);
        document.AddPage();
        Assert.Single(PdfPageReader.Save(document));
    }

    [Fact]
    public void Page_size_changes_after_an_exact_page_do_not_change_it()
    {
        var document = new PdfDocument(PdfPageSize.Letter);
        document.AddPage(360, 504);
        document.PageSize = PdfPageSize.A5;
        document.AddPage();

        var pages = PdfPageReader.Save(document);

        Assert.Equal("[0 0 360 504]", pages[0].MediaBox);
        Assert.Equal("[0 0 419.53 595.28]", pages[1].MediaBox);
    }

    [Fact]
    public void Bands_and_side_margins_apply_at_the_exact_page_size_and_draw_after_its_content()
    {
        var document = new PdfDocument();
        document.MarginTop = 10;
        document.MarginLeft = 15;
        document.Header.Height = 30;
        document.Header.AddText("H", 0, 0);
        document.Footer.Height = 20;
        document.Footer.AddText("F", 0, 0);
        var card = document.AddPage(360, 504);
        card.AddRectangle(0, 0, 360, 504, new PdfColor(0.9, 0.9, 1));

        var pages = PdfPageReader.Save(document);

        var page = pages[0];
        Assert.Equal("[0 0 360 504]", page.MediaBox);
        var header = page.LayoutTexts().Single(t => t.Text == "H");
        Assert.Equal(15, header.X, Precision);
        Assert.True(header.Baseline < 504 - 10 && header.Baseline > 504 - 10 - 30, $"header baseline {header.Baseline}");
        var footer = page.LayoutTexts().Single(t => t.Text == "F");
        Assert.True(footer.Baseline < 20 && footer.Baseline > 0, $"footer baseline {footer.Baseline}");
        int content = page.Content.IndexOf("0 0 360 504 re f", StringComparison.Ordinal);
        int band = page.Content.IndexOf("(H) Tj", StringComparison.Ordinal);
        Assert.True(content >= 0 && band > content, "the bands draw on top of the page's own content");
    }

    [Fact]
    public void Body_flow_after_an_exact_page_lays_out_at_its_size()
    {
        var document = new PdfDocument();
        document.AddPage(360, 504);
        document.Body.AddText("flow");

        var pages = PdfPageReader.Save(document);

        Assert.Single(pages);
        var line = pages[0].LayoutTexts().Single(t => t.Text == "flow");
        Assert.True(line.Baseline > 504 - 20 && line.Baseline < 504, $"flow baseline {line.Baseline}");
    }

    [Fact]
    public void Body_flow_that_continues_from_an_exact_page_keeps_its_size_on_every_page()
    {
        // The guide and readme say flow continuation pages keep the root page's size (AC-26; review S-08).
        var document = new PdfDocument();
        document.AddPage(360, 504);
        for (int i = 0; i < 120; i++) document.Body.AddText("line " + i.ToString(CultureInfo.InvariantCulture));

        var pages = PdfPageReader.Save(document);

        Assert.True(pages.Count > 1, "the flow continues onto more pages");
        Assert.All(pages, p => Assert.Equal("[0 0 360 504]", p.MediaBox));
        Assert.All(pages, p => Assert.All(p.LayoutTexts(), t => Assert.True(t.Baseline > 0 && t.Baseline < 504 && t.X < 360, $"{t.Text} at {t.X}, {t.Baseline}")));
        var drawn = pages.SelectMany(p => p.LayoutTexts()).Select(t => t.Text).ToList();
        Assert.Equal(Enumerable.Range(0, 120).Select(i => "line " + i.ToString(CultureInfo.InvariantCulture)), drawn);
    }

    [Fact]
    public void Odd_and_even_page_settings_apply_to_exact_pages()
    {
        // Page settings choose pages by position whatever their size (AC-26; review S-08).
        var document = new PdfDocument();
        document.Header.Height = 30;
        document.Header.AddText("H", 0, 0);
        document.AddPageSettings(PdfPageTarget.Even).Header.IsHidden = true;
        document.AddPage(360, 504);
        document.AddPage(504, 360);
        document.AddPage(200, 300);

        var pages = PdfPageReader.Save(document);

        Assert.Equal(new[] { "[0 0 360 504]", "[0 0 504 360]", "[0 0 200 300]" }, pages.Select(p => p.MediaBox));
        Assert.True(pages[0].LayoutTexts().Single(t => t.Text == "H").Baseline is > 504 - 30 and < 504);
        Assert.DoesNotContain(pages[1].LayoutTexts(), t => t.Text == "H");
        Assert.True(pages[2].LayoutTexts().Single(t => t.Text == "H").Baseline is > 300 - 30 and < 300);
    }

    [Fact]
    public void Remaining_height_reads_the_exact_page_size()
    {
        var document = new PdfDocument();
        document.AddPage(360, 504);

        Assert.Equal(504, document.Body.RemainingHeight, Precision);
        PdfPageReader.Save(document);
    }

    [Fact]
    public void Pages_a_table_continues_onto_keep_the_exact_size()
    {
        var document = new PdfDocument();
        var table = document.AddPage(360, 504).AddTable(20, 480, 300);
        table.AddColumn();
        for (int i = 0; i < 80; i++) table.AddRow().GetCell(0).Text = "row " + i;

        var pages = PdfPageReader.Save(document);

        Assert.True(pages.Count > 1, "the table continues onto more pages");
        Assert.All(pages, p => Assert.Equal("[0 0 360 504]", p.MediaBox));
    }

    [Fact]
    public void A_document_with_exact_pages_and_no_layout_writes_no_layout_content()
    {
        var document = new PdfDocument();
        document.AddPage(360, 504).AddText("only", 20, 20);

        var pages = PdfPageReader.Save(document);

        Assert.Empty(pages[0].LayoutTexts());
        Assert.Empty(pages[0].LayoutRectangles());
    }

    [Fact]
    public void A_named_size_page_is_byte_identical_to_the_same_document_before()
    {
        static byte[] Build(Func<PdfDocument, PdfPage> add)
        {
            var document = new PdfDocument { CompressStreams = false };
            add(document).AddText("same", 72, 700);
            return PdfPageReader.SaveBytes(document);
        }

        var named = Build(d => d.AddPage());
        var exact = Build(d => d.AddPage(595.28, 841.89));

        Assert.Equal(named, exact);
    }

    #endregion

    #endregion
}
