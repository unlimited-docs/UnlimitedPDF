using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace UnlimitedPDF.Tests;

/// <summary>
/// Usability guarantees of the demos Home page, Playground, and FAQ that markup and styles can prove: the skip link,
/// the keyboard focus ring, phone tap targets, the demo pages' breadcrumb, and "Back to options"
/// (26111103 V-03); the FAQ search field border, the copy-link icon, the FAQ phone sizes, the scenario list's inset
/// ring, and the gap above Remove buttons (26111201 V-03). Contrast, sizes, and fit are measured in the browser
/// (26111103 V-01, V-02; 26111201 V-01, V-02).
/// </summary>
public class DemoUsabilityTests
{
    #region Fields and Constants

    private const string Site = "UnlimitedPDF.Demos.BlazorWasm/";

    #endregion

    #region Methods

    #region Public Methods

    [Theory]
    [InlineData("Components/SamplePage")]
    [InlineData("Components/SplitPartsPage")]
    public void A_narrow_output_offers_back_to_options(string page)
    {
        var markup = Read(page + ".razor");
        var code = Read(page + ".razor.cs");

        Assert.Contains("id=\"@($\"{_id}-options\")\" tabindex=\"-1\" @ref=\"_optionsSection\"", markup, StringComparison.Ordinal);
        Assert.Contains("class=\"btn btn-sm btn-text back-to-options\" @onclick=\"BackToOptionsAsync\"", markup, StringComparison.Ordinal);
        Assert.Contains("> Back to options", markup, StringComparison.Ordinal);
        Assert.Contains("await Interop.ScrollToElementAsync($\"{_id}-options\", smooth: true)", code, StringComparison.Ordinal);

        // Shown only where the data sits above the PDF (below 900 px).
        var css = Read("wwwroot/css/app.css");
        Assert.Contains(".output-actions .btn.back-to-options { display: none; }", css, StringComparison.Ordinal);
        Assert.Matches(@"@media \(max-width: 899\.98px\) \{\s*\.output-actions \.btn\.back-to-options \{ display: inline-flex;", css);
    }

    [Fact]
    public void Changed_components_never_render_raw_markup()
    {
        // A guard against typed option values reaching the page as markup (A05).
        var files = new[]
        {
            "Layout/MainLayout.razor", "Layout/MainLayout.razor.cs", "Layout/PlaygroundLayout.razor", "Layout/PlaygroundLayout.razor.cs",
            "Components/SamplePage.razor", "Components/SamplePage.razor.cs", "Components/SplitPartsPage.razor", "Components/SplitPartsPage.razor.cs",
            "Pages/Playground/Create/HeadersFooters.razor",
            "Components/FaqQuestionItem.razor", "Components/Icon.razor", "Pages/Playground/Html/CommonProblems.razor",
            "Pages/Playground/Merge/BookmarksAndNumbers.razor", "Pages/Playground/Merge/CoverAndRanges.razor"
        };

        Assert.All(files, file => Assert.DoesNotContain("MarkupString", Read(file), StringComparison.Ordinal));

        var script = Read("wwwroot/js/app.js");
        Assert.All(new[] { "innerHTML", "outerHTML", "insertAdjacentHTML", "eval(" }, sink => Assert.DoesNotContain(sink, script, StringComparison.Ordinal));
    }

    [Fact]
    public void Every_page_starts_with_a_skip_link_to_its_main_content()
    {
        var layout = Read("Layout/MainLayout.razor");

        int skip = layout.IndexOf("<a class=\"skip-link\" href=\"#main-content\"", StringComparison.Ordinal);
        int firstOther = Regex.Matches(layout, "<(a|NavLink|button)\\b").Select(m => m.Index).Where(i => i != skip).Min();
        Assert.True(skip >= 0 && skip < firstOther, "The skip link is the first focusable element of the layout.");
        Assert.Contains(">Skip to content</a>", layout, StringComparison.Ordinal);
        Assert.Contains("@onclick:preventDefault", layout, StringComparison.Ordinal);
        Assert.Matches("<main id=\"main-content\"[^>]*tabindex=\"-1\"", layout);
        Assert.Contains("FocusSkipTargetAsync", Read("Layout/MainLayout.razor.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void Every_page_ends_with_the_site_footer()
    {
        // QF-26111207: the footer is in the layout, after the page content, so every page shows it, and Home has no
        // second one.
        var layout = Read("Layout/MainLayout.razor");

        int main = layout.IndexOf("</main>", StringComparison.Ordinal);
        int footer = layout.IndexOf("<footer class=\"footer\">", StringComparison.Ordinal);
        Assert.True(main >= 0 && footer > main, "The footer follows the page content.");
        Assert.Contains("Designed and built with <Icon Name=\"heart\"", layout, StringComparison.Ordinal);
        Assert.Contains("<span class=\"visually-hidden\">love</span>", layout, StringComparison.Ordinal);
        // QF-26112602: one author and no contributors, so the credit names the copyright owner.
        Assert.Contains("<span class=\"visually-hidden\">love</span> by Vikram Reddy.</p>", layout, StringComparison.Ordinal);
        Assert.DoesNotContain("contributors", layout, StringComparison.Ordinal);
        Assert.Contains("Powered by .NET 11 · Open source under the <span class=\"text-nowrap\">Apache-2.0</span> license · Demo data is fictional.", layout, StringComparison.Ordinal);
        Assert.DoesNotContain("<footer", Read("Pages/Home.razor"), StringComparison.Ordinal);
    }

    [Fact]
    public void Every_page_shows_the_library_version_beside_the_logo()
    {
        // QF-26111209: a "v1.0.0" pill follows the logo in the top bar, and Home announces the release above its
        // headline; both link to the release notes. The version is read from the built library, so it always matches
        // the package version.
        var layout = Read("Layout/MainLayout.razor");

        int brand = layout.IndexOf("<a class=\"brand\"", StringComparison.Ordinal);
        int badge = layout.IndexOf("<a class=\"version-link\" href=\"@LibraryRelease.NotesUrl\" target=\"_blank\" rel=\"noopener\">", StringComparison.Ordinal);
        int nav = layout.IndexOf("<nav class=\"topnav\"", StringComparison.Ordinal);
        Assert.True(brand >= 0 && badge > brand && nav > badge, "The version pill sits between the logo and the main menu.");
        Assert.Contains("<span class=\"version-badge\">v@(LibraryRelease.Version)</span><span class=\"visually-hidden\"> release notes</span>", layout, StringComparison.Ordinal);

        var home = Read("Pages/Home.razor");
        int release = home.IndexOf("<a class=\"hero-release\" href=\"@LibraryRelease.NotesUrl\" target=\"_blank\" rel=\"noopener\">", StringComparison.Ordinal);
        Assert.True(release >= 0 && release < home.IndexOf("<h1>", StringComparison.Ordinal), "Home announces the release above its headline.");
        Assert.Contains("<span class=\"hero-release-version\">v@(LibraryRelease.Version)</span>", home, StringComparison.Ordinal);

        var source = Read("Services/LibraryRelease.cs");
        Assert.Contains("NotesUrl = \"https://github.com/unlimited-docs/UnlimitedPDF/releases\"", source, StringComparison.Ordinal);
        Assert.Contains("Version = ReadVersion(typeof(PdfDocument).Assembly)", source, StringComparison.Ordinal);

        // The library's informational version, without the "+commit" suffix, is the package version.
        var project = File.ReadAllText(RepositoryFile("UnlimitedPDF/UnlimitedPDF.csproj"));
        string version = Regex.Match(project, "<Version>([^<]+)</Version>").Groups[1].Value;
        string? informational = typeof(PdfDocument).Assembly
            .GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
            .Cast<System.Reflection.AssemblyInformationalVersionAttribute>().SingleOrDefault()?.InformationalVersion;
        Assert.NotEmpty(version);
        Assert.Equal(version, informational?.Split('+')[0]);

        // 44 px tap areas on phones, like every other control.
        var phone = string.Join("\n", PhoneBlocks(Read("wwwroot/css/app.css")));
        Assert.Contains(".version-link { min-height: 44px; }", phone, StringComparison.Ordinal);
        Assert.Contains(".hero-release { min-height: 44px; }", phone, StringComparison.Ordinal);
    }

    [Fact]
    public void Every_browser_gets_the_pdf_drawn_in_the_page_with_its_real_text_and_nothing_else()
    {
        // D-010, D-014, D-016: the library draws every page in the page, on every browser and phone, instead of a
        // frame that needs the browser's own PDF viewer. The drawing is checked in the browser before it is placed:
        // only the elements and attributes the renderer writes, links to web pages, mail, or another page, and images
        // as PNG or JPEG data (A05).
        var script = Read("wwwroot/js/app.js");
        Assert.DoesNotContain("canShowPdfInPage", script, StringComparison.Ordinal);
        Assert.DoesNotContain("showInFrame", script, StringComparison.Ordinal);
        Assert.Contains("new DOMParser().parseFromString(text, \"image/svg+xml\")", script, StringComparison.Ordinal);
        Assert.Contains("const svgElements = new Set([\"svg\", \"defs\", \"rect\", \"path\", \"clipPath\", \"g\", \"text\", \"use\", \"image\", \"a\", \"title\",\n    \"linearGradient\", \"radialGradient\", \"stop\", \"pattern\", \"mask\"]);", script.Replace("\r\n", "\n"), StringComparison.Ordinal);
        Assert.Contains("case \"image\": return /^data:image\\/(png|jpeg);base64,", script, StringComparison.Ordinal);
        Assert.Contains("case \"a\": return /^#[A-Za-z0-9_-]+$/.test(value) || /^(https?:|mailto:)/i.test(value);", script, StringComparison.Ordinal);
        Assert.Contains("canvas.replaceChildren(drawing);", script, StringComparison.Ordinal);

        var code = Read("Components/PdfPreview.razor.cs");
        Assert.Contains("PdfPageRenderer.Render(_file, number - 1, ", code, StringComparison.Ordinal);
        Assert.Contains("await Interop.PlacePageAsync(_scroll, version, number, page.Svg)", code, StringComparison.Ordinal);
        // A drawing fills only a page of the PDF it was made from, so one that arrives after a new PDF is dropped.
        Assert.Contains("`.viewer-page[data-version=\"${version}\"][data-page=\"${number}\"] .viewer-canvas`", script, StringComparison.Ordinal);
        Assert.Contains("data-version=\"@_version\"", Read("Components/PdfPreview.razor"), StringComparison.Ordinal);
        Assert.Contains("_failed[number] = page.Reason", code, StringComparison.Ordinal);

        // A page that can't be drawn says why and opens the PDF at that page; Open PDF and Download use the exact bytes.
        var markup = Read("Components/PdfPreview.razor");
        Assert.DoesNotContain("<iframe", markup, StringComparison.Ordinal);
        Assert.Contains("<strong>Page @number can't be drawn here.</strong>", markup, StringComparison.Ordinal);
        Assert.Contains("@onclick=\"() => OpenAtPageAsync(number)\"", markup, StringComparison.Ordinal);
        Assert.Contains("@onclick=\"OpenInNewTabAsync\"", markup, StringComparison.Ordinal);
        Assert.Contains("@onclick=\"() => DownloadAsync(_fileName)\"", markup, StringComparison.Ordinal);
        Assert.Contains("string url = await Interop.CreateObjectUrlAsync(pdfBytes, \"application/pdf\");", code, StringComparison.Ordinal);
        // The URL replaced is read after the new one exists, so two quick calls never revoke the same one twice.
        Assert.Matches(@"string url = await Interop\.CreateObjectUrlAsync\(pdfBytes, ""application/pdf""\);\s*var previous = _url;\s*_url = url;", code);
    }

    [Fact]
    public void Faq_topic_chips_and_clear_search_are_44_pixels_on_phones()
    {
        var phone = string.Join("\n", PhoneBlocks(Read("wwwroot/css/app.css")));

        // Topic chips have their own rule; "Clear search" is a .btn and takes the shared phone size (26111201 AC-03, AC-04).
        Assert.Matches(new Regex(@"(^|[,}])\s*\.faq-index a\s*\{[^}]*min-height: 44px", RegexOptions.Multiline), phone);
        Assert.Matches(new Regex(@"(^|[,}])\s*\.btn\s*[,{][^}]*min-height: 44px", RegexOptions.Multiline), phone);
        Assert.Matches("<button type=\"button\" class=\"btn [^\"]*\" @onclick=\"ClearSearchAsync\">Clear search</button>", Read("Pages/Faq.razor"));
    }

    [Fact]
    public void Links_buttons_tabs_and_fields_share_one_solid_focus_ring()
    {
        var css = Read("wwwroot/css/app.css");
        var rule = Regex.Match(css, @"((?:[^{}]*:focus-visible,\s*)+[^{}]*:focus-visible)\s*\{\s*outline: 2px solid var\(--app-focus\);\s*outline-offset: 2px;\s*\}");

        Assert.True(rule.Success, "A shared :focus-visible rule draws a 2 px focus-color outline.");
        var selectors = rule.Groups[1].Value;
        Assert.All(
            new[] { "a:focus-visible", "button:focus-visible", ".btn:focus-visible", "[role=\"tab\"]:focus-visible", "input:focus-visible", "select:focus-visible", "textarea:focus-visible" },
            selector => Assert.Contains(selector, selectors, StringComparison.Ordinal));
    }

    [Fact]
    public void Phone_controls_are_at_least_44_pixels()
    {
        var css = Read("wwwroot/css/app.css");
        var phone = string.Join("\n", PhoneBlocks(css));

        Assert.All(
            new[]
            {
                ".brand", ".topnav-link", ".btn", ".breadcrumbs a", ".viewer-tool", ".form-control", ".row-remove", ".check-field",
                ".install button", ".cap-link", ".questions-more", ".demo-choice-option", ".site-search .site-search-field"
            },
            // The selector starts a rule (line start, after a comma, or after a closing brace), so ".btn" does not match
            selector => Assert.Matches(new Regex(@"(^|[,}])\s*" + Regex.Escape(selector) + @"\s*[,{][^}]*min-height: 44px", RegexOptions.Multiline), phone));
    }

    [Theory]
    [InlineData("Pages/Playground/Merge/BookmarksAndNumbers.razor")]
    [InlineData("Pages/Playground/Merge/CoverAndRanges.razor")]
    public void Remove_buttons_keep_a_gap_below_their_field(string page)
    {
        // The same gap as between fields, instead of touching the field above (26111201 AC-06).
        // The tag's own @onclick holds "=>", so the match runs to the button's text rather than to the first ">".
        var remove = Regex.Match(Read(page), "<button type=\"button\" class=\"(?<classes>[^\"]*)\"(?:(?!</button>).)*?>Remove</button>", RegexOptions.Singleline);

        Assert.True(remove.Success, "The page has a Remove button.");
        Assert.Contains("field-action", remove.Groups["classes"].Value.Split(' '));
        Assert.Contains("margin-top: 0.7rem;", RuleBody(Read("wwwroot/css/app.css"), ".field-action"), StringComparison.Ordinal);
    }

    [Fact]
    public void Scrolling_to_the_output_honors_reduced_motion()
    {
        var script = Read("wwwroot/js/app.js");
        var helper = Regex.Match(script, @"export function scrollIntoViewOnNarrow\(element\) \{(?<body>.*?)\n\}", RegexOptions.Singleline).Groups["body"].Value;

        Assert.Contains("(prefers-reduced-motion: reduce)", helper, StringComparison.Ordinal);
        Assert.Contains("behavior: reduced ? \"auto\" : \"smooth\"", helper, StringComparison.Ordinal);
    }

    [Fact]
    public void The_code_copy_button_gets_a_phone_tap_area_without_growing_over_the_code()
    {
        var css = Read("wwwroot/css/app.css");
        var phone = string.Join("\n", PhoneBlocks(css));

        // A transparent layer around the button is the target; the button itself keeps its size (26111103 R-02).
        Assert.Contains(".code-copy::before { content: \"\"; position: absolute; inset: -7px -4px; }", phone, StringComparison.Ordinal);
        Assert.DoesNotMatch(new Regex(@"(^|[,}])\s*\.code-copy\s*\{[^}]*min-height", RegexOptions.Multiline), phone);
    }

    [Fact]
    public void Demo_pages_lead_back_to_the_gallery_and_their_capability()
    {
        // D-023: no sidebar; a breadcrumb names the gallery and the demo's capability, and follows the address.
        var layout = Read("Layout/PlaygroundLayout.razor");
        var code = Read("Layout/PlaygroundLayout.razor.cs");

        Assert.Contains("<nav class=\"breadcrumb-nav\" aria-label=\"Breadcrumb\">", layout, StringComparison.Ordinal);
        Assert.Contains("<li><a href=\"@ScenarioGallery.Route\">Scenarios</a></li>", layout, StringComparison.Ordinal);
        Assert.Contains("<li><a href=\"@ScenarioGallery.Address(category.Id, null)\">@category.Title</a></li>", layout, StringComparison.Ordinal);
        Assert.DoesNotContain("sidebar", layout, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Navigation.LocationChanged += OnLocationChanged", code, StringComparison.Ordinal);
        Assert.Contains("Navigation.LocationChanged -= OnLocationChanged", code, StringComparison.Ordinal);
        Assert.DoesNotContain("revealActiveLink", Read("wwwroot/js/app.js"), StringComparison.Ordinal);
    }

    [Fact]
    public void The_faq_copy_link_control_shows_a_link_icon_in_the_muted_color()
    {
        var item = Read("Components/FaqQuestionItem.razor");
        var button = Regex.Match(item, "<button type=\"button\" class=\"faq-link\"[^>]*>(?<content>.*?)</button>", RegexOptions.Singleline);

        // The icon replaces the "#" glyph; the spoken label and the copy behavior stay (26111201 AC-02).
        Assert.True(button.Success, "The copy-link button is present.");
        Assert.Equal("<Icon Name=\"link\" Size=\"18\" />", button.Groups["content"].Value.Trim());
        Assert.Contains("aria-label=\"@($\"Copy a link to this question: {Question.Text}\")\"", button.Value, StringComparison.Ordinal);
        Assert.Contains("@onclick=\"CopyLinkAsync\"", button.Value, StringComparison.Ordinal);
        Assert.Contains("case \"link\":", Read("Components/Icon.razor"), StringComparison.Ordinal);
        Assert.Contains("color: var(--app-muted);", RuleBody(Read("wwwroot/css/app.css"), ".faq-link"), StringComparison.Ordinal);
    }

    [Fact]
    public void The_faq_search_field_uses_the_shared_field_border()
    {
        // 3.5:1 on white instead of the earlier 1.35:1 (26111201 AC-01).
        var rule = RuleBody(Read("wwwroot/css/app.css"), ".faq-search-input");

        Assert.Contains("border: 1px solid var(--app-field-border);", rule, StringComparison.Ordinal);
    }

    [Fact]
    public void The_playground_skip_target_is_the_demo_past_the_breadcrumb()
    {
        var playground = Read("Layout/PlaygroundLayout.razor");

        Assert.Matches("<div class=\"playground-content\" data-skip-target tabindex=\"-1\">", playground);
        Assert.True(
            playground.IndexOf("breadcrumb-nav", StringComparison.Ordinal) is >= 0 and var crumbs && crumbs < playground.IndexOf("data-skip-target", StringComparison.Ordinal),
            "The skip target comes after the breadcrumb.");

        var script = Read("wwwroot/js/app.js");
        Assert.Contains("export function focusSkipTarget()", script, StringComparison.Ordinal);
        Assert.Contains("document.querySelector(\"[data-skip-target]\") ?? document.getElementById(\"main-content\")", script, StringComparison.Ordinal);
    }

    [Fact]
    public void The_scenario_list_draws_its_focus_ring_inside_each_link()
    {
        // The list scrolls on its own below 1,280 px, so an outer ring would be clipped at its edges (26111201 AC-05).
        Assert.Contains(".scenario-list a:focus-visible { outline-offset: -2px; }", Read("wwwroot/css/app.css"), StringComparison.Ordinal);
    }

    [Fact]
    public void Page_drawings_refuse_attribute_values_that_could_spell_a_url_in_css_escapes()
    {
        // Every attribute of a drawn page goes through the one check (review SEC-02, A05); the check's behaviour is in
        // Page_drawings_keep_only_the_attribute_values_the_renderer_writes.
        var script = Read("wwwroot/js/app.js");
        Assert.Contains("export function keepsAttribute(element, name, value) {", script, StringComparison.Ordinal);
        Assert.Contains("if (!keepsAttribute(element, attribute.name, attribute.value)) {", script, StringComparison.Ordinal);
    }

    [NodeFact]
    public void Page_drawings_keep_only_the_attribute_values_the_renderer_writes()
    {
        // Values a crafted page could carry: CSS functions that fetch, escapes that spell url(, and link values the
        // renderer never writes (review SEC-02, R-SEC03; A05).
        var hostile = new (string Element, string Name, string Value)[]
        {
            ("path", "mask", "image-set('https://example.com/a.png' 1x)"),
            ("path", "mask", "-webkit-image-set(\"https://example.com/a.png\" 1x)"),
            ("path", "mask", "image-set(type('image/png') 'https://example.com/a.png')"),
            ("path", "fill", "src('https://example.com/a.png')"),
            ("path", "fill", "image('https://example.com/a.png')"),
            ("path", "mask", "element(#a)"),
            ("path", "mask", "-moz-element(#a)"),
            ("path", "fill", "paint(worklet)"),
            ("path", "fill", "linear-gradient(red, blue)"),
            ("path", "clip-path", "inset(0)"),
            ("path", "fill", "\\75 rl(https://example.com/a.png)"),
            ("path", "fill", "URL(https://example.com/a.png)"),
            ("path", "fill", "url(#a) , url(https://example.com/a.png)"),
            ("path", "transform", "matrix(1 0 0 1 0 0) url(https://example.com/a.png)"),
            ("path", "d", "M0 0 url(https://example.com/a.png)"),
            ("a", "target", "_top"),
            ("a", "rel", "opener"),
            ("text", "font-family", "x; background: url(https://example.com/a.png)"),
            ("path", "id", "a b"),
        };
        // Every attribute of real drawn pages: text, links, pictures, gradients, patterns, masks, and clips.
        var drawn = RenderedAttributes();
        foreach (string name in new[] { "mask", "patternTransform", "gradientTransform", "clip-path", "stop-color", "target", "rel", "font-family", "href" })
            Assert.True(drawn.Any(attribute => attribute.Name == name), $"No drawn page has {name}.");

        var kept = KeepsAttribute(hostile.Concat(drawn).ToList());

        for (int i = 0; i < hostile.Length; i++)
            Assert.False(kept[i], $"<{hostile[i].Element} {hostile[i].Name}=\"{hostile[i].Value}\"> is kept.");
        for (int i = 0; i < drawn.Count; i++)
            Assert.True(kept[hostile.Length + i], $"<{drawn[i].Element} {drawn[i].Name}=\"{drawn[i].Value}\"> from a drawn page is dropped.");
    }

    #endregion

    #region Private Methods

    // Runs the demo's own attribute check under Node on each (element, attribute, value).
    private static bool[] KeepsAttribute(IReadOnlyList<(string Element, string Name, string Value)> attributes)
    {
        string app = new Uri(RepositoryFile(Site + "wwwroot/js/app.js")).AbsoluteUri;
        string module = $$"""
            import { keepsAttribute } from {{System.Text.Json.JsonSerializer.Serialize(app)}};
            let input = "";
            process.stdin.on("data", chunk => input += chunk);
            process.stdin.on("end", () => console.log(JSON.stringify(JSON.parse(input).map(a => keepsAttribute({ localName: a[0] }, a[1], a[2])))));
            """;
        string input = System.Text.Json.JsonSerializer.Serialize(attributes.Select(a => new[] { a.Element, a.Name, a.Value }));
        return System.Text.Json.JsonSerializer.Deserialize<bool[]>(NodeScript.Run(module, input))!;
    }

    // Every attribute of the drawn pages of the golden documents and of an HTML page with a link and styled text, as
    // the browser reads them (entities decoded).
    private static List<(string Element, string Name, string Value)> RenderedAttributes()
    {
        var html = new PdfDocument();
        html.Body.AddHtml(PdfHtml.FromString("<p><a href=\"https://example.com/a(b)\">A link</a>, <i>italic</i>, <b>bold</b>, and <code>code</code>.</p>"));
        // A shading pattern, which a visitor's file may use, carries its own gradientTransform.
        byte[] shadingPattern = Rendering.RenderTestFiles.OnePage(
            "/Pattern cs /P0 scn 0 0 50 50 re f",
            "<< /Pattern << /P0 << /PatternType 2 /Matrix [2 0 0 1 10 10] /Shading << /ShadingType 2 /ColorSpace /DeviceRGB /Coords [0 0 50 0] /Function << /FunctionType 2 /Domain [0 1] /C0 [1 0 0] /C1 [0 0 1] /N 1 >> /Extend [true true] >> >> >> >>");
        var turned = new PdfDocument();
        var drawing = turned.AddPage(200, 200).Drawing;
        drawing.Rotate(30, 100, 100);
        var stops = new[] { new PdfGradientStop(0, PdfColor.White), new PdfGradientStop(1, PdfColor.Black, 0.5) };
        drawing.Fill(new PdfPath().AddRectangle(20, 20, 80, 80), new PdfLinearGradient(20, 20, 100, 100, stops));
        drawing.Fill(new PdfPath().AddRectangle(100, 100, 80, 80), new PdfRadialGradient(140, 140, 0, 140, 140, 40, stops));
        var files = new[]
        {
            GoldenDocuments.DrawingCustomPage, GoldenDocuments.DrawingTopLeft, GoldenDocuments.Invoice, GoldenDocuments.TextPages,
        }.Select(name => GoldenDocuments.Build(name)).Append(PdfPageReader.SaveBytes(html)).Append(PdfPageReader.SaveBytes(turned)).Append(shadingPattern);

        var attributes = new List<(string, string, string)>();
        foreach (byte[] file in files)
        {
            foreach (var page in Rendering.RenderTestFiles.RenderAll(file))
            {
                Assert.True(page.IsDrawn, page.Reason);
                foreach (Match element in Regex.Matches(page.Svg!, @"<([A-Za-z]+)((?:\s+[^\s=/>]+=""[^""]*"")*)\s*/?>"))
                {
                    foreach (Match attribute in Regex.Matches(element.Groups[2].Value, @"([^\s=]+)=""([^""]*)"""))
                        attributes.Add((element.Groups[1].Value, attribute.Groups[1].Value, System.Net.WebUtility.HtmlDecode(attribute.Groups[2].Value)));
                }
            }
        }
        return attributes.Distinct().ToList();
    }

    // The bodies of the stylesheet's phone media blocks (max-width 575.98px).
    private static IEnumerable<string> PhoneBlocks(string css)
    {
        const string Start = "@media (max-width: 575.98px) {";
        for (int at = css.IndexOf(Start, StringComparison.Ordinal); at >= 0; at = css.IndexOf(Start, at + 1, StringComparison.Ordinal))
        {
            int depth = 1, i = at + Start.Length;
            for (; i < css.Length && depth > 0; i++)
            {
                depth += css[i] == '{' ? 1 : css[i] == '}' ? -1 : 0;
            }

            yield return css[(at + Start.Length)..(i - 1)];
        }
    }

    private static string Read(string relative) => File.ReadAllText(RepositoryFile(Site + relative));

    private static string RepositoryFile(string relative, [CallerFilePath] string source = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source)!, "..", relative));

    // The declarations of the first rule, in any block, whose selector is exactly the given one.
    private static string RuleBody(string css, string selector)
    {
        var rule = Regex.Match(css, @"(^|\})\s*" + Regex.Escape(selector) + @"\s*\{(?<body>[^}]*)\}", RegexOptions.Multiline);
        Assert.True(rule.Success, $"The stylesheet has a {selector} rule.");
        return rule.Groups["body"].Value;
    }

    #endregion

    #endregion
}
