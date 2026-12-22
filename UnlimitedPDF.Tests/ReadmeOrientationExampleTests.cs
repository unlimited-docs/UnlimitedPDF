namespace UnlimitedPDF.Tests;

/// <summary>
/// The "Portrait and landscape" example in docs/guides/create-pdfs.md and nuget/README.md compiles and runs as written,
/// and the guide and the package readme show the same section (80-page-orientation TS-43, PR-012).
/// </summary>
public sealed class ReadmeOrientationExampleTests : IDisposable
{
    #region Fields and Constants

    private const string Heading = "## Portrait and landscape";

    private readonly string _root = Directory.CreateTempSubdirectory("readme-orientation-").FullName;

    #endregion

    #region Methods

    #region Public Methods

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void The_orientation_sample_runs_as_written()
    {
        string At(string path) => Path.Combine(_root, path);

        var document = new PdfDocument(PdfPageSize.A4, PdfPageOrientation.Landscape);
        document.AddPage().AddText("This page is landscape.", 50, 540, 18);

        // Pages added after a change take the new orientation; earlier pages keep theirs.
        document.PageOrientation = PdfPageOrientation.Portrait;
        document.AddPage().AddText("This page is portrait.", 50, 780, 18);

        document.Save(At("landscape-and-portrait.pdf"));

        var pages = PdfPageReader.Read(File.ReadAllBytes(At("landscape-and-portrait.pdf")));
        Assert.Equal(new[] { "[0 0 841.89 595.28]", "[0 0 595.28 841.89]" }, pages.Select(page => page.MediaBox));
        Assert.True(pages[0].Shows("This page is landscape."));
        Assert.True(pages[1].Shows("This page is portrait."));
    }

    [Fact]
    public void The_guide_shows_the_code_above_and_matches_the_package_readme()
    {
        string guide = RepositoryDocs.SectionBody(RepositoryDocs.Read(Path.Combine("docs", "guides", "create-pdfs.md")), Heading);
        string nuget = RepositoryDocs.Read(Path.Combine("nuget", "README.md"));
        Assert.Equal(RepositoryDocs.WithoutLinkTargets(RepositoryDocs.SectionBody(nuget, Heading)), RepositoryDocs.WithoutLinkTargets(guide));

        // Every line of the shown code is a line of the test above, which compiles it and runs it.
        const string fence = "```cs\n";
        int start = guide.IndexOf(fence, StringComparison.Ordinal) + fence.Length;
        string code = guide[start..guide.IndexOf("```", start, StringComparison.Ordinal)];
        var compiled = RepositoryDocs.Read(Path.Combine("UnlimitedPDF.Tests", "ReadmeOrientationExampleTests.cs")).Split('\n').Select(line => line.Trim()).ToHashSet();
        Assert.All(
            code.Split('\n').Where(line => line.Length > 0 && line != "using UnlimitedPDF;"),
            line => Assert.Contains(line.Replace("Save(\"landscape-and-portrait.pdf\")", "Save(At(\"landscape-and-portrait.pdf\"))", StringComparison.Ordinal), compiled));

        // The readmes reach readers before 1.3.0 is on NuGet, so they say which version brings it.
        Assert.StartsWith("Available from UnlimitedPDF 1.3.0.\n", guide, StringComparison.Ordinal);
        Assert.Contains("- [Portrait and landscape](#portrait-and-landscape)", nuget, StringComparison.Ordinal);
        Assert.Contains("portrait and landscape pages (from 1.3.0)", RepositoryDocs.Read("README.md"), StringComparison.Ordinal);
        Assert.Contains("- Portrait and landscape pages, from 1.3.0 (not in 1.2.0): ", RepositoryDocs.Read(Path.Combine("UnlimitedPDF.Demos.BlazorWasm", "wwwroot", "llms.txt")), StringComparison.Ordinal);
        Assert.Contains("It needs UnlimitedPDF 1.3.0 or later.", RepositoryDocs.Read(Path.Combine("UnlimitedPDF.Demos.BlazorWasm", "Programs", "TextBasicsProgram.cs")), StringComparison.Ordinal);
    }

    [Fact]
    public void The_changelog_lists_orientation_and_credits_its_contributor()
    {
        string release = RepositoryDocs.SectionBody(RepositoryDocs.Read("CHANGELOG.md"), "## 1.3.0");

        string entry = Assert.Single(release.Split('\n'), line => line.StartsWith("- New: portrait and landscape pages", StringComparison.Ordinal));
        Assert.Contains("https://github.com/unlimited-docs/UnlimitedPDF/issues/80", entry, StringComparison.Ordinal);
        Assert.Contains("https://github.com/unlimited-docs/UnlimitedPDF/pull/81", entry, StringComparison.Ordinal);
        Assert.Contains("[@pallu](https://github.com/pallu)", entry, StringComparison.Ordinal);
    }

    #endregion

    #endregion
}
