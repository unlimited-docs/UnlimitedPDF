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

    #endregion
}
