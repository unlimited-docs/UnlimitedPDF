using UnlimitedPDF;

namespace UnlimitedPDF.Tests;

/// <summary>
/// Page orientation (WR-045): Landscape puts a named size's long side across and Portrait puts it up and down, each
/// page keeps the orientation it was added with, pages the library adds follow their root page, exact sizes are never
/// turned, and until an orientation is set every size keeps its own shape. TS numbers are the story's scenarios.
/// </summary>
public class PageOrientationTests
{
    #region Fields and Constants

    private const string A4Landscape = "[0 0 841.89 595.28]";
    private const string A4Portrait = "[0 0 595.28 841.89]";
    private const PdfPageOrientation Undefined = (PdfPageOrientation)5;

    #endregion

    #region Methods

    #region Public Methods

    [Theory]
    [InlineData(PdfPageSize.A4, 595.28, 841.89)]
    [InlineData(PdfPageSize.Letter, 612, 792)]
    [InlineData(PdfPageSize.A6, 297.64, 419.53)]
    public void Dimensions_are_swapped_for_landscape(PdfPageSize size, double width, double height)
    {
        // TS-01.
        Assert.Equal((width, height), size.ToDimensions(PdfPageOrientation.Portrait));
        Assert.Equal((height, width), size.ToDimensions(PdfPageOrientation.Landscape));
        Assert.Equal((width, height), size.ToDimensions());
    }

    [Fact]
    public void A_document_that_sets_no_orientation_is_portrait()
    {
        // TS-02.
        var document = new PdfDocument();
        document.AddPage();

        Assert.Equal(new[] { A4Portrait }, Boxes(document));
    }

    [Theory]
    [InlineData(PdfPageSize.A4, A4Landscape)]
    [InlineData(PdfPageSize.Letter, "[0 0 792 612]")]
    [InlineData(PdfPageSize.A6, "[0 0 419.53 297.64]")]
    public void A_landscape_document_has_landscape_pages(PdfPageSize size, string box)
    {
        // TS-03.
        var document = new PdfDocument(size, PdfPageOrientation.Landscape);
        document.AddPage();
        document.AddPage();

        Assert.Equal(new[] { box, box }, Boxes(document));
    }

    [Fact]
    public void Choosing_landscape_when_made_or_before_the_first_page_gives_the_same_bytes()
    {
        // TS-04.
        var made = new PdfDocument(PdfPageSize.A4, PdfPageOrientation.Landscape);
        var set = new PdfDocument { PageOrientation = PdfPageOrientation.Landscape };
        foreach (var document in new[] { made, set })
        {
            document.Header.Height = 30;
            document.Header.AddText("Header", 0, 5);
            document.AddPage().AddText("Body", 50, 300);
        }

        Assert.Equal(PdfPageReader.SaveBytes(made), PdfPageReader.SaveBytes(set));
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public void The_long_side_follows_the_orientation_for_every_size(PdfPageSize size)
    {
        // TS-05, TS-08: whichever way the size is listed, and whichever is set first.
        var (landscapeWidth, landscapeHeight) = size.ToDimensions(PdfPageOrientation.Landscape);
        var (portraitWidth, portraitHeight) = size.ToDimensions(PdfPageOrientation.Portrait);
        Assert.True(landscapeWidth > landscapeHeight, $"{size} landscape is {landscapeWidth} by {landscapeHeight}");
        Assert.True(portraitHeight > portraitWidth, $"{size} portrait is {portraitWidth} by {portraitHeight}");
        Assert.Equal((portraitHeight, portraitWidth), (landscapeWidth, landscapeHeight));

        foreach (var orientation in new[] { PdfPageOrientation.Portrait, PdfPageOrientation.Landscape })
        {
            var sizeFirst = new PdfDocument { PageSize = size };
            sizeFirst.PageOrientation = orientation;
            sizeFirst.AddPage();
            var orientationFirst = new PdfDocument { PageOrientation = orientation };
            orientationFirst.PageSize = size;
            orientationFirst.AddPage();

            Assert.Equal(new[] { Box(size.ToDimensions(orientation)) }, Boxes(sizeFirst));
            Assert.Equal(Boxes(sizeFirst), Boxes(orientationFirst));
        }
    }

    [Fact]
    public void Setting_an_orientation_again_never_turns_the_page_twice()
    {
        // TS-06, TS-07.
        var twice = new PdfDocument(PdfPageSize.A4, PdfPageOrientation.Landscape) { PageOrientation = PdfPageOrientation.Landscape };
        twice.AddPage();
        var back = new PdfDocument { PageOrientation = PdfPageOrientation.Landscape };
        back.PageOrientation = PdfPageOrientation.Portrait;
        back.PageOrientation = PdfPageOrientation.Landscape;
        back.AddPage();

        Assert.Equal(new[] { A4Landscape }, Boxes(twice));
        Assert.Equal(new[] { A4Landscape }, Boxes(back));
    }

    [Fact]
    public void A_change_after_a_page_was_added_leaves_its_box_and_bands_as_they_were()
    {
        // TS-09.
        var document = Banded(new PdfDocument());
        document.AddPage();
        document.PageOrientation = PdfPageOrientation.Landscape;

        var page = Assert.Single(PdfPageReader.Save(document));

        Assert.Equal(A4Portrait, page.MediaBox);
        AssertBandsInside(page, 841.89);
    }

    [Fact]
    public void Portrait_and_landscape_pages_mix_and_each_has_its_bands_inside_its_own_box()
    {
        // TS-10.
        var document = Banded(new PdfDocument());
        document.AddPage();
        document.PageOrientation = PdfPageOrientation.Landscape;
        document.AddPage();
        document.PageOrientation = PdfPageOrientation.Portrait;
        document.AddPage();

        var pages = PdfPageReader.Save(document);

        Assert.Equal(new[] { A4Portrait, A4Landscape, A4Portrait }, pages.Select(p => p.MediaBox));
        AssertBandsInside(pages[0], 841.89);
        AssertBandsInside(pages[1], 595.28);
        AssertBandsInside(pages[2], 841.89);
    }

    [Fact]
    public void An_imported_portrait_page_between_landscape_pages_stays_portrait()
    {
        // TS-11.
        var source = new PdfDocument(PdfPageSize.Letter);
        source.AddPage().AddText("imported", 50, 700);
        var document = new PdfDocument(PdfPageSize.A4, PdfPageOrientation.Landscape);
        document.AddPage();
        document.AddPages(PdfFile.FromBytes(PdfPageReader.SaveBytes(source)));
        document.AddPage();

        Assert.Equal(new[] { A4Landscape, "[0 0 612 792]", A4Landscape }, Boxes(document));
    }

    [Theory]
    [InlineData(PdfPageOrientation.Portrait, PdfPageOrientation.Landscape, A4Portrait)]
    [InlineData(PdfPageOrientation.Landscape, PdfPageOrientation.Portrait, A4Landscape)]
    public void Pages_a_table_continues_onto_follow_the_page_it_started_on(PdfPageOrientation first, PdfPageOrientation later, string box)
    {
        // TS-12.
        var document = new PdfDocument(PdfPageSize.A4, first) { MarginTop = 30, MarginBottom = 30 };
        var table = document.AddPage().AddTable(50, 500, 400);
        table.AddColumn();
        for (int i = 0; i < 90; i++) table.AddRow().GetCell(0).Text = "row " + i.ToString(CultureInfo.InvariantCulture);
        document.PageOrientation = later;

        var boxes = Boxes(document);

        Assert.True(boxes.Count > 2, "the table continues onto more pages");
        Assert.All(boxes, b => Assert.Equal(box, b));
    }

    [Fact]
    public void The_first_flow_page_takes_the_orientation_in_effect_at_the_first_flow_item()
    {
        // TS-13.
        var document = Banded(new PdfDocument());
        for (int i = 0; i < 100; i++)
        {
            document.Body.AddText("line " + i.ToString(CultureInfo.InvariantCulture));
            document.PageOrientation = PdfPageOrientation.Landscape;
        }

        var pages = PdfPageReader.Save(document);

        Assert.True(pages.Count > 1, "the flow continues onto more pages");
        Assert.All(pages, page =>
        {
            Assert.Equal(A4Portrait, page.MediaBox);
            AssertBandsInside(page, 841.89);
        });
    }

    [Theory]
    [InlineData(PdfPageOrientation.Portrait, PdfPageOrientation.Landscape, A4Portrait, A4Landscape)]
    [InlineData(PdfPageOrientation.Landscape, PdfPageOrientation.Portrait, A4Landscape, A4Portrait)]
    public void One_page_can_have_its_own_orientation_and_the_document_keeps_its_own(
        PdfPageOrientation documentOrientation, PdfPageOrientation pageOrientation, string documentBox, string pageBox)
    {
        // TS-46.
        var document = Banded(new PdfDocument(PdfPageSize.A4, documentOrientation));
        document.AddPage();
        document.AddPage(pageOrientation).AddText("turned", 50, 300);
        Assert.Equal(documentOrientation, document.PageOrientation);
        document.AddPage();

        var changedAndBack = Banded(new PdfDocument(PdfPageSize.A4, documentOrientation));
        changedAndBack.AddPage();
        changedAndBack.PageOrientation = pageOrientation;
        changedAndBack.AddPage().AddText("turned", 50, 300);
        changedAndBack.PageOrientation = documentOrientation;
        changedAndBack.AddPage();

        Assert.Equal(new[] { documentBox, pageBox, documentBox }, Boxes(document));
        Assert.Equal(PdfPageReader.SaveBytes(changedAndBack), PdfPageReader.SaveBytes(document));
    }

    [Fact]
    public void Tables_and_flow_continue_in_the_orientation_of_the_page_they_started_on()
    {
        // TS-47: a table page, then a flow page, each with its own orientation, then a page of the document's.
        var document = Banded(new PdfDocument());
        var table = document.AddPage(PdfPageOrientation.Landscape).AddTable(50, 500, 400);
        table.AddColumn();
        for (int i = 0; i < 60; i++) table.AddRow().GetCell(0).Text = "row " + i.ToString(CultureInfo.InvariantCulture);
        document.AddPage(PdfPageOrientation.Landscape);
        Assert.Equal(595.28 - 100, document.Body.RemainingHeight, 6);
        for (int i = 0; i < 60; i++) document.Body.AddText("line " + i.ToString(CultureInfo.InvariantCulture));
        document.AddPage();

        var pages = PdfPageReader.Save(document);

        var turned = pages.Take(pages.Count - 1).ToList();
        Assert.True(turned.Count(page => page.Content.Contains("(row ", StringComparison.Ordinal)) > 1, "the table continues");
        Assert.True(turned.Count(page => page.Content.Contains("(line ", StringComparison.Ordinal)) > 1, "the flow continues");
        Assert.All(turned, page =>
        {
            Assert.Equal(A4Landscape, page.MediaBox);
            AssertBandsInside(page, 595.28);
        });
        Assert.Equal(A4Portrait, pages[^1].MediaBox);
        AssertBandsInside(pages[^1], 841.89);
    }

    [Fact]
    public void A_pages_own_orientation_turns_the_current_size_and_leaves_an_unset_document_unset()
    {
        // TS-48: Ledger is wide until an orientation is chosen for the document.
        var document = new PdfDocument(PdfPageSize.Ledger);
        document.AddPage();
        document.AddPage(PdfPageOrientation.Portrait);
        document.AddPage();
        document.PageSize = PdfPageSize.A5;
        document.AddPage(PdfPageOrientation.Landscape);
        document.AddPage();

        Assert.Equal(
            new[] { "[0 0 1224 792]", "[0 0 792 1224]", "[0 0 1224 792]", "[0 0 595.28 419.53]", "[0 0 419.53 595.28]" },
            Boxes(document));
    }

    [Fact]
    public void An_undefined_orientation_is_refused_by_name_and_changes_nothing()
    {
        // TS-35.
        Assert.Equal("pageOrientation", Assert.Throws<ArgumentOutOfRangeException>(() => new PdfDocument(PdfPageSize.A4, Undefined)).ParamName);
        Assert.Equal("pageOrientation", Assert.Throws<ArgumentOutOfRangeException>(() => PdfPageSize.A4.ToDimensions(Undefined)).ParamName);
        Assert.Equal("pageSize", Assert.Throws<ArgumentOutOfRangeException>(() => ((PdfPageSize)99).ToDimensions(PdfPageOrientation.Landscape)).ParamName);

        var document = new PdfDocument(PdfPageSize.A4, PdfPageOrientation.Landscape);
        Assert.Equal("value", Assert.Throws<ArgumentOutOfRangeException>(() => document.PageOrientation = Undefined).ParamName);
        Assert.Equal(PdfPageOrientation.Landscape, document.PageOrientation);
        document.AddPage();

        // TS-49.
        Assert.Equal("pageOrientation", Assert.Throws<ArgumentOutOfRangeException>(() => document.AddPage(Undefined)).ParamName);
        Assert.Equal(new[] { A4Landscape }, Boxes(document));
    }

    [Fact]
    public void An_exact_size_is_never_turned()
    {
        // TS-41.
        var document = new PdfDocument(PdfPageSize.A4, PdfPageOrientation.Landscape);
        document.AddPage(360, 504);
        document.AddPage(500, 500);
        document.AddPage();

        Assert.Equal(new[] { "[0 0 360 504]", "[0 0 500 500]", A4Landscape }, Boxes(document));
    }

    [Fact]
    public void Ledger_stays_wide_until_an_orientation_is_chosen()
    {
        // TS-44: every other size is listed tall.
        const string wide = "[0 0 1224 792]", tall = "[0 0 792 1224]";
        var document = new PdfDocument(PdfPageSize.Ledger);
        document.AddPage();
        document.PageOrientation = PdfPageOrientation.Portrait;
        document.AddPage();
        document.PageOrientation = PdfPageOrientation.Landscape;
        document.AddPage();

        Assert.Equal(new[] { wide, tall, wide }, Boxes(document));
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public void Until_set_the_orientation_reads_as_the_shape_the_size_has(PdfPageSize size)
    {
        // TS-44: a wide size added to PdfPageSize later fails here until OwnOrientation knows it.
        var (width, height) = size.ToDimensions();
        var document = new PdfDocument(size);

        Assert.Equal(width > height ? PdfPageOrientation.Landscape : PdfPageOrientation.Portrait, document.PageOrientation);

        document.PageSize = PdfPageSize.Ledger;
        Assert.Equal(PdfPageOrientation.Landscape, document.PageOrientation);
        document.PageOrientation = PdfPageOrientation.Portrait;
        document.PageSize = size;
        Assert.Equal(PdfPageOrientation.Portrait, document.PageOrientation);
    }

    #endregion

    #region Private Methods

    private static void AssertBandsInside(PdfPageReader.Page page, double height)
    {
        // Banded puts a 30 point header under a 20 point margin and a 30 point footer over one.
        var header = page.LayoutTexts().Single(t => t.Text == "Header");
        Assert.InRange(header.Baseline, height - 50, height - 20);
        var footer = page.LayoutTexts().Single(t => t.Text == "Footer");
        Assert.InRange(footer.Baseline, 20, 50);
    }

    private static PdfDocument Banded(PdfDocument document)
    {
        document.MarginTop = document.MarginBottom = 20;
        document.Header.Height = document.Footer.Height = 30;
        document.Header.AddText("Header", 0, 5);
        document.Footer.AddText("Footer", 0, 5);
        return document;
    }

    private static string Box((double Width, double Height) size) =>
        string.Format(CultureInfo.InvariantCulture, "[0 0 {0} {1}]", size.Width, size.Height);

    private static IReadOnlyList<string> Boxes(PdfDocument document) => PdfPageReader.Save(document).Select(p => p.MediaBox).ToList();

    #endregion

    #endregion

    #region Properties, Indexers

    public static TheoryData<PdfPageSize> Sizes
    {
        get
        {
            var data = new TheoryData<PdfPageSize>();
            foreach (var size in Enum.GetValues<PdfPageSize>()) data.Add(size);
            return data;
        }
    }

    #endregion
}
