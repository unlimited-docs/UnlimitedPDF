using UnlimitedPDF.Demos.BlazorWasm.Samples;
using UnlimitedPDF.Demos.BlazorWasm.Samples.Inputs;
using UnlimitedPDF.Demos.BlazorWasm.Services.Tools;

namespace UnlimitedPDF.Tests;

/// <summary>
/// The Portrait and Landscape choice of the HTML to PDF tool and the Text and pages demo: the PDF has the chosen
/// orientation, the demo's text keeps its distance from the top of the page, and both controls are named button groups.
/// </summary>
public class PageOrientationDemoTests
{
    #region Methods

    #region Public Methods

    [Theory]
    [InlineData(PdfPageSize.A4, PdfPageOrientation.Portrait, "[0 0 595.28 841.89]")]
    [InlineData(PdfPageSize.A4, PdfPageOrientation.Landscape, "[0 0 841.89 595.28]")]
    [InlineData(PdfPageSize.Letter, PdfPageOrientation.Landscape, "[0 0 792 612]")]
    public async Task The_html_tool_makes_pages_of_the_chosen_orientation(PdfPageSize size, PdfPageOrientation orientation, string box)
    {
        var result = await ToolOperations.HtmlToPdfAsync(HtmlTemplates.Statement(), new Dictionary<string, byte[]>(), size, orientation, "statement.pdf");

        Assert.True(result.Succeeded, result.Error);
        PdfStructureChecker.AssertValid(result.File!.Bytes);
        var pages = PdfPageReader.Read(result.File.Bytes);
        Assert.True(pages.Count > 1);
        Assert.All(pages, page => Assert.Equal(box, page.MediaBox));
    }

    [Fact]
    public void The_text_keeps_its_distance_from_the_top_and_returns_when_the_page_does()
    {
        // TS-45.
        var input = new TextBasicsInput();
        AssertTextOnPage(input, 760);

        input.ChangePage(PdfPageSize.A4, PdfPageOrientation.Landscape);
        AssertTextOnPage(input, 513);

        input.ChangePage(PdfPageSize.A4, PdfPageOrientation.Portrait);
        AssertTextOnPage(input, 760);

        input.ChangePage(PdfPageSize.A5, PdfPageOrientation.Portrait);
        AssertTextOnPage(input, 513);
    }

    [Theory]
    [MemberData(nameof(PageOrientationTests.Sizes), MemberType = typeof(PageOrientationTests))]
    public void The_default_text_is_on_the_page_for_every_size_and_orientation(PdfPageSize size)
    {
        foreach (var orientation in Enum.GetValues<PdfPageOrientation>())
        {
            var input = new TextBasicsInput();
            input.ChangePage(size, orientation);
            AssertTextOnPage(input, input.Y);
        }
    }

    [Theory]
    [InlineData(200, 44)] // 200 - 247 is below the page
    [InlineData(44, 44)] // already at the lowest place that shows the body line
    [InlineData(300, 53)] // still fits, so it moves the whole way
    public void Low_text_stops_at_the_bottom_of_a_shorter_page(int y, int expected)
    {
        // TS-45: the body line's baseline ends 4 points up.
        var input = new TextBasicsInput { Y = y };

        input.ChangePage(PdfPageSize.A4, PdfPageOrientation.Landscape);

        AssertTextOnPage(input, expected);

        // It goes back to its own distance from the top, not to the one it was held at.
        input.ChangePage(PdfPageSize.A4, PdfPageOrientation.Portrait);
        AssertTextOnPage(input, y);
    }

    [Fact]
    public void Many_changes_do_not_move_the_text_and_a_typed_position_counts_from_then_on()
    {
        var input = new TextBasicsInput();
        for (int i = 0; i < 50; i++)
        {
            input.ChangePage(PdfPageSize.A1, PdfPageOrientation.Landscape);
            input.ChangePage(PdfPageSize.A0, PdfPageOrientation.Portrait);
            input.ChangePage(PdfPageSize.A4, PdfPageOrientation.Portrait);
        }
        AssertTextOnPage(input, 760);

        input.ChangePage(PdfPageSize.A4, PdfPageOrientation.Landscape);
        input.Y = 400;
        input.ChangePage(PdfPageSize.A4, PdfPageOrientation.Portrait);
        AssertTextOnPage(input, 647);
    }

    [Fact]
    public void Text_the_visitor_put_below_the_page_is_left_there()
    {
        var input = new TextBasicsInput { Y = 10 };

        input.ChangePage(PdfPageSize.A4, PdfPageOrientation.Landscape);

        Assert.Equal(10, input.Y);
        input.ChangePage(PdfPageSize.A4, PdfPageOrientation.Portrait);
        Assert.Equal(10, input.Y);
    }

    [Theory]
    [InlineData("Pages/Tools/HtmlToPdfTool.razor", "html-orientation", "_orientation == orientation", "_orientation = orientation")]
    [InlineData("Pages/Playground/Create/TextAndPages.razor", "page-orientation", "_input.PageOrientation == orientation", "SetOrientation(orientation)")]
    public void The_control_is_a_named_group_of_buttons_that_say_which_is_pressed(string file, string label, string pressed, string clicked)
    {
        string page = DemosFile(file);

        int size = page.IndexOf("Page size", StringComparison.Ordinal);
        int orientation = page.IndexOf($"<span class=\"field-label\" id=\"{label}\">Orientation</span>", StringComparison.Ordinal);
        Assert.InRange(orientation, size + 1, int.MaxValue);
        Assert.Contains($"<div class=\"segmented\" role=\"group\" aria-labelledby=\"{label}\">", page, StringComparison.Ordinal);
        Assert.Contains($"aria-pressed=\"@({pressed} ? \"true\" : \"false\")\" @onclick=\"() => {clicked}\">", page, StringComparison.Ordinal);
    }

    [Fact]
    public void Choosing_an_orientation_in_the_demo_says_the_shown_pdf_is_out_of_date()
    {
        // A button raises no input event, so the page is told (as Images and Tables tell it).
        string page = DemosFile("Pages/Playground/Create/TextAndPages.razor");

        Assert.Contains("<SamplePage @ref=\"_page\"", page, StringComparison.Ordinal);
        Assert.Matches(@"void SetOrientation\(PdfPageOrientation orientation\)\s*\{\s*_input\.ChangePage\(_input\.PageSize, orientation\);\s*_page\?\.NotifyInputsChanged\(\);", page);
    }

    [Fact]
    public void The_images_tool_has_no_orientation_choice()
    {
        // D-013.
        Assert.DoesNotContain("Orientation", DemosFile("Pages/Tools/ImagesToPdfTool.razor"), StringComparison.Ordinal);
    }

    #endregion

    #region Private Methods

    private static void AssertTextOnPage(TextBasicsInput input, int expectedY)
    {
        Assert.Equal(expectedY, input.Y);
        var (width, height) = input.PageSize.ToDimensions(input.PageOrientation);
        var page = PdfPageReader.Save(TextBasicsSample.Build(input))[0];
        Assert.Equal(string.Format(CultureInfo.InvariantCulture, "[0 0 {0} {1}]", width, height), page.MediaBox);
        Assert.True(page.Shows(input.Heading));
        Assert.True(page.Shows(input.Body));

        // Capital letters are at most three quarters of the font size tall.
        Assert.InRange(input.Y, 0, height - 0.75 * input.FontSize);
        Assert.InRange(input.Y - input.FontSize - 14, 4, height);
    }

    private static string DemosFile(string file) => RepositoryDocs.Read(Path.Combine("UnlimitedPDF.Demos.BlazorWasm", file));

    #endregion

    #endregion
}
