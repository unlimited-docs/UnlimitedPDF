using UnlimitedPDF.Demos.BlazorWasm.Samples;
using UnlimitedPDF.Demos.BlazorWasm.Samples.Inputs;

namespace UnlimitedPDF.Tests;

/// <summary>
/// Documents without images or the page layout API keep producing the bytes the library wrote before those features;
/// the page layout goldens pin that API's own output. The one intended change since: every page now names its font in
/// its resources (<c>/Font &lt;&lt; /F1 3 0 R &gt;&gt;</c>), so iPhone and iPad viewers show the text (QF-26111305).
/// </summary>
public class GoldenOutputTests
{
    #region Methods

    #region Public Methods

    [Theory]
    [MemberData(nameof(Documents))]
    public void Golden_documents_are_structurally_valid(string name)
    {
        PdfStructureChecker.AssertValid(GoldenDocuments.Build(name));
    }

    [Theory]
    [MemberData(nameof(Documents))]
    public void Output_matches_golden_bytes(string name)
    {
        var actual = GoldenDocuments.Build(name);
        GoldenFiles.CaptureIfRequested(name, actual);

        var path = GoldenFiles.PathFor(name);
        Assert.True(File.Exists(path), $"Golden file '{path}' is missing. Capture it only from a build without the change under test, with {GoldenFiles.CaptureVariable}=1.");
        Assert.Equal(File.ReadAllBytes(path), actual);
    }

    [Theory]
    [MemberData(nameof(ObjectsDocuments))]
    public void Output_matches_golden_objects(string name)
    {
        // Documents with compressed pictures or fonts are pinned object by object, streams inflated (D-028).
        var bytes = GoldenDocuments.Build(name);
        PdfStructureChecker.AssertValid(bytes);
        AssertMatchesObjectsGolden(name, GoldenFiles.ObjectsText(bytes));
    }

    [Fact]
    public void The_drawing_sample_is_the_same_file_on_every_platform_once_line_ends_are_normalised()
    {
        // AC-16 as D-023 reads it: the browser writes LF and Windows CRLF, and the files are otherwise the same. One
        // golden serves both, so a save on either platform that differs in anything but line ends fails here.
        var picture = PdfImage.FromFile(Path.Combine(Fixtures.DemoWebRoot(), "images", "dock.jpg"));
        var font = PdfFont.FromFile(Path.Combine(Fixtures.DemoWebRoot(), "fonts", "NotoSans-Regular.ttf"));
        byte[] bytes;
        using (new CultureScope(""))
            bytes = PdfPageReader.SaveBytes(DrawingSample.Build(new DrawingInput(), picture, font));

        var text = Encoding.Latin1.GetString(bytes);
        Assert.Equal(Environment.NewLine == "\r\n", text.Contains("\r\n", StringComparison.Ordinal));
        AssertMatchesObjectsGolden(GoldenDocuments.DrawingSample, GoldenFiles.ObjectsText(bytes));
    }

    [Fact]
    public void Without_its_font_the_drawing_sample_draws_everything_but_the_word()
    {
        // AC-28 (CR-001): when the font can't be loaded the page says so (BundledFontsTests) and draws the rest.
        var picture = PdfImage.FromFile(Path.Combine(Fixtures.DemoWebRoot(), "images", "dock.jpg"));
        byte[] bytes = PdfPageReader.SaveBytes(DrawingSample.Build(new DrawingInput(), picture, font: null));

        PdfStructureChecker.AssertValid(bytes);
        string objects = GoldenFiles.ObjectsText(bytes);
        Assert.Contains("/ShadingType 2", objects, StringComparison.Ordinal); // the gradient banner
        Assert.Contains("/Subtype /Image", objects, StringComparison.Ordinal); // the picture
        Assert.Contains("| [8 6] 0 d", objects, StringComparison.Ordinal); // the dashed curve
        Assert.Contains("/PatternType 1", objects, StringComparison.Ordinal); // the hatch strip
        Assert.DoesNotContain("| BT ", objects, StringComparison.Ordinal);
        Assert.DoesNotContain("/FontFile", objects, StringComparison.Ordinal);
    }

    [Fact]
    public void The_orientation_document_has_the_intended_pages_and_is_the_same_in_every_culture()
    {
        // AC-16: the golden file is checked for what it should show, not only for not changing.
        byte[] golden = File.ReadAllBytes(GoldenFiles.PathFor(GoldenDocuments.OrientationMixed));
        const string portrait = "[0 0 595.28 841.89]", landscape = "[0 0 841.89 595.28]";
        var pages = PdfPageReader.Read(golden);
        Assert.Equal(new[] { portrait, landscape, landscape, "[0 0 360 504]", portrait }, pages.Select(page => page.MediaBox));
        Assert.All(pages, page => Assert.True(page.Shows("Site report")));
        Assert.True(pages[2].Shows("No."), "the header row repeats on the continuation page");
        Assert.True(pages[2].Shows("Site 40"));

        using var culture = new CultureScope("de-DE");
        var document = GoldenDocuments.BuildOrientationMixed();
        document.CompressStreams = false;
        Assert.Equal(golden, PdfPageReader.SaveBytes(document));
    }

    #endregion

    #region Private Methods

    private static void AssertMatchesObjectsGolden(string name, string actual)
    {
        GoldenFiles.CaptureObjectsIfRequested(name, actual);
        var expected = GoldenFiles.ReadObjects(name);
        Assert.True(expected is not null, $"Golden file '{GoldenFiles.ObjectsPathFor(name)}' is missing. Capture it only from a build without the change under test, with {GoldenFiles.CaptureVariable}=1.");
        Assert.Equal(expected, actual);
    }

    #endregion

    #endregion

    #region Properties, Indexers

    public static TheoryData<string> Documents => new()
    {
        GoldenDocuments.DocumentProperties,
        GoldenDocuments.DrawingCustomPage,
        GoldenDocuments.DrawingTopLeft,
        GoldenDocuments.FlowKeep,
        GoldenDocuments.HeaderFooter,
        GoldenDocuments.Invoice,
        GoldenDocuments.Merge,
        GoldenDocuments.MiddleTable,
        GoldenDocuments.OrientationMixed,
        GoldenDocuments.PageLimit,
        GoldenDocuments.PaginatedTable,
        GoldenDocuments.TextPages
    };

    public static TheoryData<string> ObjectsDocuments => new()
    {
        GoldenDocuments.DrawingGlyphRun,
        GoldenDocuments.DrawingRawPicture
    };

    #endregion
}
