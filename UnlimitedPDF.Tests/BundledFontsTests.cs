using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using UnlimitedPDF.Demos.BlazorWasm.Samples;
using UnlimitedPDF.Demos.BlazorWasm.Samples.Inputs;
using UnlimitedPDF.Demos.BlazorWasm.Services;

namespace UnlimitedPDF.Tests;

/// <summary>
/// The free fonts the Fonts and languages demo includes (CR-001, D-030, D-031, FD-016, QF-26112401): every language
/// invoice draws without a missing character in both drawing modes, the files match their readme and carry their
/// license, each file downloads once, only the pages that draw other scripts download them (Fonts and languages,
/// Right-to-left documents, and HTML to PDF for right-to-left HTML, 65-right-to-left-scripts CR-001), the right-to-left
/// HTML templates draw with them without a missing character, and neither the package nor its tests carry a font file.
/// </summary>
public class BundledFontsTests
{
    #region Methods

    #region Public Methods

    [Theory]
    [InlineData(DrawMode.TextCalls)]
    [InlineData(DrawMode.Html)]
    public void Every_language_invoice_draws_without_a_missing_character_with_the_included_fonts(DrawMode mode)
    {
        var slots = LoadAll();

        foreach (var preset in LanguageInvoices.All)
        {
            var input = new FontsAndLanguagesInput { Mode = mode, FailOnMissingCharacters = true };
            input.Apply(preset);

            Assert.Empty(FontsAndLanguagesSample.MissingCharacters(input, slots.Select(s => s.Font.Font).ToList()));
            PdfDocument document;
            if (mode == DrawMode.Html)
            {
                document = FontsAndLanguagesHtmlSample.Build(input, slots.Select(s => (s.Script, s.Font.Font)).ToList(), out var html);
                Assert.DoesNotContain(html.Warnings, w => w.Kind == PdfHtmlWarningKind.MissingCharacter);
            }
            else
            {
                var fonts = slots.Select(s => s.Font.Font).ToList();
                document = FontsAndLanguagesSample.Build(input, fonts, fonts);
            }

            // FailOnMissingCharacters makes saving throw on any character drawn as '?'.
            using var output = new MemoryStream();
            document.Save(output);
            Assert.True(output.Length > 0, preset.Id);
        }
    }

    [Fact]
    public void Each_included_font_fills_its_slot_and_matches_its_readme_entry()
    {
        string readme = File.ReadAllText(FontsFile("README.md"));
        Assert.Equal(FontSlots.Scripts, BundledFonts.All.Select(f => f.Script));

        foreach (var bundled in BundledFonts.All)
        {
            byte[] bytes = File.ReadAllBytes(FontsFile(bundled.FileName));
            string hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            Assert.Contains($"| `{bundled.FileName}` | {bundled.Name} Regular |", readme, StringComparison.Ordinal);
            Assert.Contains(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"| {bytes.Length:N0} bytes | `{hash}` |"), readme, StringComparison.Ordinal);

            var font = UploadedFontLoader.Load(bundled.FileName, bytes).Font;
            Assert.NotNull(font);
            Assert.True(FontSlots.Covers(font.Font, bundled.Script), bundled.Name);
        }
    }

    [Fact]
    public async Task Each_font_file_downloads_once_and_noto_sans_fills_the_latin_greek_and_cyrillic_slots()
    {
        // QF-26112401: one Noto Sans file has Latin, Greek, and Cyrillic, so its three slots share one download and font.
        var requests = new List<string>();
        using var http = new HttpClient(new FontsFolderHandler(requests)) { BaseAddress = new Uri("http://localhost/") };

        var slots = await BundledFonts.LoadAsync(http);

        Assert.Equal(FontSlots.Scripts.Order(), slots.Keys.Order());
        Assert.Equal(BundledFonts.All.Select(f => "/fonts/" + f.FileName).Distinct().Order(StringComparer.Ordinal), requests.Order(StringComparer.Ordinal));
        Assert.Same(slots[FontScript.Latin].Font, slots[FontScript.Greek].Font);
        Assert.Same(slots[FontScript.Latin].Font, slots[FontScript.Cyrillic].Font);
        Assert.All(slots, slot => Assert.Equal(slot.Key, slot.Value.Bundled!.Script));
        Assert.Equal("NotoSans-Regular.ttf", slots[FontScript.Cyrillic].Bundled!.FileName);
    }

    [Fact]
    public async Task The_right_to_left_scripts_alone_download_only_their_fonts()
    {
        var requests = new List<string>();
        using var http = new HttpClient(new FontsFolderHandler(requests)) { BaseAddress = new Uri("http://localhost/") };

        var slots = await BundledFonts.LoadAsync(http, [FontScript.Arabic, FontScript.Hebrew, FontScript.Thaana]);

        Assert.Equal(new[] { FontScript.Arabic, FontScript.Hebrew, FontScript.Thaana }.Order(), slots.Keys.Order());
        Assert.Equal(new[] { "/fonts/NotoSansArabic-Regular.ttf", "/fonts/NotoSansHebrew-Regular.ttf", "/fonts/NotoSansThaana-Regular.ttf" }, requests.Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("invoice")]
    [InlineData("letter")]
    public async Task The_right_to_left_html_templates_draw_without_a_missing_character_with_the_included_fonts(string template)
    {
        string html = template == "invoice" ? HtmlTemplates.RightToLeftInvoice : HtmlTemplates.RightToLeftLetter;
        var fonts = LoadAll().Where(s => s.Script is FontScript.Arabic or FontScript.Hebrew or FontScript.Thaana).Select(s => s.Font.Font).ToList();

        var (document, loaded) = await HtmlToPdfSample.BuildAsync(html, (_, _) => Task.FromResult<Stream?>(null), fonts);
        document.FailOnMissingCharacters = true;

        Assert.Empty(loaded.Warnings);
        using var output = new MemoryStream();
        document.Save(output);
        Assert.True(output.Length > 0, template);
    }

    [Fact]
    public void The_license_goes_with_the_fonts_and_each_slot_credits_it()
    {
        string license = File.ReadAllText(FontsFile("OFL.txt"));
        Assert.Contains("SIL OPEN FONT LICENSE Version 1.1", license, StringComparison.Ordinal);
        foreach (string family in new[] { "devanagari", "telugu", "tamil", "gujarati", "gurmukhi", "oriya", "kannada", "malayalam", "latin-greek-cyrillic", "armenian", "georgian" })
            Assert.Contains($"Copyright 2022 The Noto Project Authors (https://github.com/notofonts/{family})", license, StringComparison.Ordinal);
        Assert.Contains("Copyright 2025 The Noto Project Authors (https://github.com/notofonts/bengali)", license, StringComparison.Ordinal);
        Assert.Contains("Copyright 2022 The Noto Project Authors (https://github.com/notofonts/arabic)", license, StringComparison.Ordinal);
        Assert.Contains("Copyright 2024 The Noto Project Authors (https://github.com/notofonts/hebrew)", license, StringComparison.Ordinal);
        Assert.Contains("Copyright 2022 The Noto Project Authors (https://github.com/notofonts/thaana)", license, StringComparison.Ordinal);

        Assert.Equal("fonts/OFL.txt", BundledFonts.LicensePath);
        string slot = DemosFile("Components/FontSlot.razor");
        Assert.Contains("@bundled.Name (included)", slot, StringComparison.Ordinal);
        Assert.Contains("<a href=\"@BundledFonts.LicensePath\" target=\"_blank\" rel=\"noopener\">@BundledFonts.LicenseName</a>, included only for this demo.", slot, StringComparison.Ordinal);
        Assert.Contains("Use your own font: drop a .ttf or .otf", slot, StringComparison.Ordinal);
    }

    [Fact]
    public void Only_the_pages_that_draw_other_scripts_download_the_fonts_and_their_first_preview_waits_for_them()
    {
        string page = DemosFile("Pages/Playground/Languages/FontsAndLanguages.razor");
        Assert.Contains("_defaults = LoadDefaultsAsync();", page, StringComparison.Ordinal);
        Assert.Contains("_bundled = await BundledFonts.LoadAsync(Http);", page, StringComparison.Ordinal);
        Assert.Contains("if (_defaults is not null) await _defaults;", page, StringComparison.Ordinal);
        Assert.Contains("foreach (var (script, font) in _bundled) _slots.TryAdd(script, font);", page, StringComparison.Ordinal);
        Assert.Contains("Loading the included fonts...", page, StringComparison.Ordinal);

        // The Drawing demo loads only Noto Sans, for its glyph run, and says so when it fails rather than leaving the
        // word out silently (D-027).
        string drawing = DemosFile("Pages/Playground/Create/Drawing.razor");
        Assert.Contains("role=\"status\">The included font couldn't be loaded, so the word drawn as a glyph run is left out. Reload the page to try again.</p>", drawing, StringComparison.Ordinal);
        Assert.Contains("_fontMissing = font is null;", drawing, StringComparison.Ordinal);

        // It fetches only the site's own picture and font, through site-relative paths, and uploads nothing (AC-28,
        // D-027): its only services are the picture store and the site's HttpClient, used once each, and it names no
        // address, makes no client of its own, and has no script calls, uploads, or markup that loads anything.
        Assert.Equal(new[] { "@inject SampleImageStore ImageStore", "@inject HttpClient Http" },
            drawing.Split('\n').Select(line => line.Trim()).Where(line => line.StartsWith("@inject", StringComparison.Ordinal)));
        Assert.Equal(1, CountOf(drawing, "ImageStore."));
        Assert.Equal(1, CountOf(drawing, "ImageStore.GetAsync(\"dock.jpg\")"));
        Assert.Equal(1, CountOf(drawing, "BundledFonts.LoadAsync(Http, [FontScript.Latin])"));
        Assert.Equal(2, Regex.Matches(drawing, @"\bHttp\b").Count); // the injection and the font loader
        foreach (var request in new[] { "://", "HttpClient(", "[Inject]", "IJSRuntime", "JS.", "fetch(", "InputFile", "<img", "src=", "href=" })
            Assert.DoesNotContain(request, drawing, StringComparison.Ordinal);
        Assert.Contains("_http.GetByteArrayAsync($\"images/{fileName}\")", DemosFile("Services/SampleImageStore.cs"), StringComparison.Ordinal);
        Assert.Contains("http.GetByteArrayAsync(\"fonts/\" + fileName)", DemosFile("Services/BundledFonts.cs"), StringComparison.Ordinal);
        Assert.Contains("new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) }", DemosFile("Program.cs"), StringComparison.Ordinal);

        // Right-to-left documents waits for them too; HTML to PDF loads only the right-to-left fonts, and only for HTML
        // that has their letters.
        string rightToLeft = DemosFile("Pages/Playground/Languages/RightToLeftDocuments.razor");
        Assert.Contains("_fonts = await BundledFonts.LoadAsync(Http);", rightToLeft, StringComparison.Ordinal);
        Assert.Contains("if (_loading is not null) await _loading;", rightToLeft, StringComparison.Ordinal);
        string htmlToPdf = DemosFile("Pages/Playground/Html/HtmlToPdf.razor");
        Assert.Contains("if (needed.Count > 0)", htmlToPdf, StringComparison.Ordinal);
        Assert.Contains("await BundledFonts.LoadAsync(Http, RightToLeftScripts);", htmlToPdf, StringComparison.Ordinal);
        var callers = Directory.EnumerateFiles(RepositoryFile("UnlimitedPDF.Demos.BlazorWasm/Pages"), "*.razor", SearchOption.AllDirectories)
            .Where(path => File.ReadAllText(path).Contains("BundledFonts.LoadAsync", StringComparison.Ordinal))
            .Select(Path.GetFileName)
            .Order(StringComparer.Ordinal);
        Assert.Equal(["Drawing.razor", "FontsAndLanguages.razor", "HtmlToPdf.razor", "RightToLeftDocuments.razor"], callers);

        // Nothing else on the site names the font folder, so the first visit downloads no font. The demos' console
        // programs (Programs/) name font addresses only in their setup steps: text the code tab shows, never fetched.
        string root = RepositoryFile("UnlimitedPDF.Demos.BlazorWasm");
        var others = Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}Programs{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                        && !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                        && !path.Contains($"{Path.DirectorySeparatorChar}fonts{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                        && (path.EndsWith(".razor", StringComparison.Ordinal) || path.EndsWith(".cs", StringComparison.Ordinal)
                            || path.EndsWith(".html", StringComparison.Ordinal) || path.EndsWith(".css", StringComparison.Ordinal)
                            || path.EndsWith(".js", StringComparison.Ordinal)))
            .Where(path => File.ReadAllText(path).Contains("fonts/", StringComparison.Ordinal))
            .Select(path => Path.GetRelativePath(root, path).Replace('\\', '/'))
            .Order(StringComparer.Ordinal)
            .ToList();
        Assert.Equal(["Services/BundledFonts.cs"], others);
    }

    [Fact]
    public void Neither_the_package_nor_its_tests_carry_a_font_file()
    {
        foreach (string project in new[] { "UnlimitedPDF", "UnlimitedPDF.Tests" })
        {
            var fonts = Directory.EnumerateFiles(RepositoryFile(project), "*.*", SearchOption.AllDirectories)
                .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                            && !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
                .Where(path => Path.GetExtension(path).ToLowerInvariant() is ".ttf" or ".otf" or ".ttc" or ".woff" or ".woff2");
            Assert.Empty(fonts);
        }
    }

    [Fact]
    public void The_page_and_the_readmes_say_what_custom_fonts_need()
    {
        string page = DemosFile("Pages/Playground/Languages/FontsAndLanguages.razor");
        Assert.Contains("<CollapsibleSection Title=\"Before you use your own fonts\" InitiallyOpen=\"false\">", page, StringComparison.Ordinal);
        foreach (string need in new[] { "The right to embed the font in a PDF.", "<code>IgnoreEmbeddingRestrictions</code>", "<code>PdfHtmlLoadOptions.Fonts</code>", "<code>FindMissingCharacters</code>", "Scripts: Latin, Greek, Cyrillic (Russian, Ukrainian, Bulgarian, and others), Armenian, Georgian, Devanagari" })
            Assert.Contains(need, page, StringComparison.Ordinal);

        foreach (string readme in new[] { "docs/guides/fonts-and-languages.md", "nuget/README.md" })
        {
            string text = File.ReadAllText(RepositoryFile(readme));
            Assert.Contains("Before you start, you need:", text, StringComparison.Ordinal);
            Assert.Contains("The package includes no fonts; ship the font files with your app.", text, StringComparison.Ordinal);
        }
    }

    #endregion

    #region Private Methods

    private static int CountOf(string text, string value)
    {
        int count = 0;
        for (int at = text.IndexOf(value, StringComparison.Ordinal); at >= 0; at = text.IndexOf(value, at + value.Length, StringComparison.Ordinal)) count++;
        return count;
    }

    private static string DemosFile(string relative) => File.ReadAllText(RepositoryFile("UnlimitedPDF.Demos.BlazorWasm/" + relative));

    private static string FontsFile(string name) => RepositoryFile("UnlimitedPDF.Demos.BlazorWasm/wwwroot/fonts/" + name);

    // The included fonts, loaded as the page loads them, in slot order.
    private static List<(FontScript Script, UploadedFont Font)> LoadAll() =>
        BundledFonts.All.Select(b => (b.Script, UploadedFontLoader.Load(b.FileName, File.ReadAllBytes(FontsFile(b.FileName))).Font! with { Bundled = b })).ToList();

    private static string RepositoryFile(string relative, [CallerFilePath] string source = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source)!, "..", relative));

    #endregion

    #endregion

    #region Nested Types

    // Serves the demo's font folder from disk and records each requested path.
    private sealed class FontsFolderHandler(List<string> requests) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string path = request.RequestUri!.AbsolutePath;
            lock (requests) requests.Add(path);
            var content = new ByteArrayContent(File.ReadAllBytes(FontsFile(Path.GetFileName(path))));
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = content });
        }
    }

    #endregion
}
