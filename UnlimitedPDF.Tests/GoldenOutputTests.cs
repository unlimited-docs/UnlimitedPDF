using System.Runtime.CompilerServices;
using System.Text;
using UnlimitedPDF.Demos.BlazorWasm.Samples;
using UnlimitedPDF.Demos.BlazorWasm.Samples.Inputs;
using UnlimitedPDF.Tests.Support;

namespace UnlimitedPDF.Tests;

/// <summary>
/// Documents without images or the page layout API keep producing the bytes the library wrote before those features;
/// the page layout goldens pin that API's own output. The one intended change since: every page now names its font in
/// its resources (<c>/Font &lt;&lt; /F1 3 0 R &gt;&gt;</c>), so iPhone and iPad viewers show the text (QF-26111305).
/// </summary>
public class GoldenOutputTests
{
    #region Fields and Constants

    private const string DrawingSampleGolden = "drawing-sample";

    #endregion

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
        string demo = DemoDirectory();
        var picture = PdfImage.FromFile(Path.Combine(demo, "wwwroot", "images", "dock.jpg"));
        var font = PdfFont.FromFile(Path.Combine(demo, "wwwroot", "fonts", "NotoSans-Regular.ttf"));
        byte[] bytes;
        using (new CultureScope(""))
        {
            var document = DrawingSample.Build(new DrawingInput(), picture, font);
            using var stream = new MemoryStream();
            document.Save(stream);
            bytes = stream.ToArray();
        }

        var text = Encoding.Latin1.GetString(bytes);
        Assert.Equal(Environment.NewLine == "\r\n", text.Contains("\r\n", StringComparison.Ordinal));
        AssertMatchesObjectsGolden(DrawingSampleGolden, GoldenFiles.ObjectsText(bytes));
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

    private static string DemoDirectory([CallerFilePath] string source = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source)!, "..", "UnlimitedPDF.Demos.BlazorWasm"));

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
