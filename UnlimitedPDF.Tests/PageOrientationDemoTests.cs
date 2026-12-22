using System.Runtime.CompilerServices;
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
    [MemberData(nameof(Sizes))]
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
    }

    [Fact]
    public void Text_the_visitor_put_below_the_page_is_left_there()
    {
        var input = new TextBasicsInput { Y = 10 };

        input.ChangePage(PdfPageSize.A4, PdfPageOrientation.Landscape);

        Assert.Equal(10, input.Y);
    }

    [Theory]
    [InlineData("Pages/Tools/HtmlToPdfTool.razor", "html-orientation", "_orientation == orientation")]
    [InlineData("Pages/Playground/Create/TextAndPages.razor", "page-orientation", "_input.PageOrientation == orientation")]
    public void The_control_is_a_named_group_of_buttons_that_say_which_is_pressed(string file, string label, string pressed)
    {
        string page = File.ReadAllText(DemosPath(file)).Replace("\r\n", "\n");

        int size = page.IndexOf("Page size", StringComparison.Ordinal);
        int orientation = page.IndexOf($"<span class=\"field-label\" id=\"{label}\">Orientation</span>", StringComparison.Ordinal);
        Assert.InRange(orientation, size + 1, int.MaxValue);
        Assert.Contains($"<div class=\"segmented\" role=\"group\" aria-labelledby=\"{label}\">", page, StringComparison.Ordinal);
        Assert.Contains($"aria-pressed=\"@({pressed} ? \"true\" : \"false\")\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public void The_images_tool_has_no_orientation_choice()
    {
        // D-013.
        Assert.DoesNotContain("Orientation", File.ReadAllText(DemosPath("Pages/Tools/ImagesToPdfTool.razor")), StringComparison.Ordinal);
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

    private static string DemosPath(string file, [CallerFilePath] string testFile = "") =>
        Path.Combine(Path.GetDirectoryName(testFile)!, "..", "UnlimitedPDF.Demos.BlazorWasm", file);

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
