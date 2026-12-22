using System.Text.RegularExpressions;

namespace UnlimitedPDF.Tests;

/// <summary>
/// The visual-check PDF that testers open on each viewer target is structurally valid. Set
/// <c>UNLIMITEDPDF_VISUAL_CHECK_DIR</c> to also write it to that folder (AC-18, AC-27; WR-025).
/// </summary>
public class VisualCheckTests
{
    #region Methods

    #region Public Methods

    [Fact]
    public void Visual_check_document_is_valid_and_written_on_request()
    {
        using var stream = new MemoryStream();
        VisualCheckDocument.Build().Save(stream);
        var pdf = stream.ToArray();

        PdfStructureChecker.AssertValid(pdf);
        Assert.Equal(5, Regex.Matches(Encoding.Latin1.GetString(pdf), @"/Type /Page\b").Count);

        var directory = Environment.GetEnvironmentVariable(VisualCheckDocument.OutputVariable);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
            File.WriteAllBytes(Path.Combine(directory, "visual-check.pdf"), pdf);
        }
    }

    [Fact]
    public void Layout_visual_check_document_is_valid_and_written_on_request()
    {
        using var stream = new MemoryStream();
        VisualCheckDocument.BuildLayout().Save(stream);
        var pdf = stream.ToArray();

        PdfStructureChecker.AssertValid(pdf);
        var pages = PdfPageReader.Read(pdf);
        Assert.Equal(3, pages.Count);
        Assert.True(pages[2].Shows("Totals block: these three lines stay together on page 3"));

        var directory = Environment.GetEnvironmentVariable(VisualCheckDocument.OutputVariable);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
            File.WriteAllBytes(Path.Combine(directory, "visual-check-layout.pdf"), pdf);
        }
    }

    [Fact]
    public void Orientation_visual_check_document_is_valid_and_written_on_request()
    {
        var pdf = PdfPageReader.SaveBytes(VisualCheckDocument.BuildOrientation());

        const string portrait = "[0 0 595.28 841.89]", landscape = "[0 0 841.89 595.28]";
        Assert.Equal(new[] { portrait, landscape, landscape, portrait }, PdfPageReader.Read(pdf).Select(page => page.MediaBox));

        var directory = Environment.GetEnvironmentVariable(VisualCheckDocument.OutputVariable);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
            File.WriteAllBytes(Path.Combine(directory, "visual-check-orientation.pdf"), pdf);
        }
    }

    #endregion

    #endregion
}
