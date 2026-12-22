using UnlimitedPDF;

namespace UnlimitedPDF.Tests.Support;

/// <summary>
/// Builds the golden documents. Documents without images or the page layout API must stay byte-identical across those
/// features (AC-14 of the image story, AC-18 of the page layout story); the header-footer, flow-keep, and page-limit
/// documents pin the page layout API's own output (WR-030 to WR-033), and the orientation document pins portrait,
/// landscape, and exact-size pages in one file (WR-045). Each builder uses fixed content.
/// </summary>
internal static class GoldenDocuments
{
    #region Fields and Constants

    public const string DocumentProperties = "document-properties";
    public const string DrawingCustomPage = "drawing-custom-page";
    public const string DrawingGlyphRun = "drawing-glyph-run";
    public const string DrawingRawPicture = "drawing-raw-picture";
    public const string DrawingSample = "drawing-sample"; // the Drawing demo's sample, saved by GoldenOutputTests
    public const string DrawingTopLeft = "drawing-top-left";
    public const string FlowKeep = "flow-keep";
    public const string HeaderFooter = "header-footer";
    public const string Invoice = "invoice";
    public const string Merge = "merge";
    public const string MiddleTable = "middle-table";
    public const string OrientationMixed = "orientation-mixed";
    public const string PageLimit = "page-limit";
    public const string PaginatedTable = "paginated-table";
    public const string TextPages = "text-pages";

    #endregion

    #region Methods

    #region Public Methods

    /// <summary>
    /// Builds the named document and returns the bytes <see cref="PdfDocument.Save(Stream)"/> writes.
    /// Numbers are written under the invariant culture, the reference for AC-14. The golden files are the bytes with
    /// <see cref="PdfDocument.CompressStreams"/> off (WR-042), so that is the default here.
    /// </summary>
    /// <param name="name">The golden document's name.</param>
    /// <param name="compressStreams">The value of <see cref="PdfDocument.CompressStreams"/> for the save.</param>
    public static byte[] Build(string name, bool compressStreams = false)
    {
        using var culture = new CultureScope("");
        var document = name switch
        {
            FlowKeep => BuildFlowKeep(),
            HeaderFooter => BuildHeaderFooter(),
            Invoice => BuildInvoice(),
            MiddleTable => BuildMiddleTable(),
            OrientationMixed => BuildOrientationMixed(),
            PageLimit => BuildPageLimit(),
            PaginatedTable => BuildPaginatedTable(),
            TextPages => BuildTextPages(),
            Merge => BuildMerge(),
            DrawingCustomPage => BuildDrawingCustomPage(),
            DrawingTopLeft => BuildDrawingTopLeft(),
            DrawingGlyphRun => BuildDrawingGlyphRun(),
            DrawingRawPicture => BuildDrawingRawPicture(),
            DocumentProperties => BuildDocumentProperties(),
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, "Unknown golden document.")
        };

        document.CompressStreams = compressStreams;
        using var stream = new MemoryStream();
        document.Save(stream);
        return stream.ToArray();
    }

    #endregion

    #region Internal Methods

    /// <summary>
    /// Builds a portrait page, a landscape page whose table continues onto more pages, a page of an exact size, and a
    /// portrait page again, with a header and footer on each (WR-045).
    /// </summary>
    /// <returns>The document, not yet saved.</returns>
    internal static PdfDocument BuildOrientationMixed()
    {
        var document = new PdfDocument { MarginTop = 24, MarginBottom = 24, MarginLeft = 40, MarginRight = 40 };
        document.Header.Height = 30;
        document.Header.AddText("Site report", 0, 6, 14);
        document.Header.AddText("Right edge", 0, 8, 9, PdfTextAlignment.Right);
        document.Footer.Height = 24;
        document.Footer.AddText("Page {page} of {pages}", 0, 8, 9, PdfTextAlignment.Center);

        document.AddPage().AddText("Portrait", 40, 740);

        document.PageOrientation = PdfPageOrientation.Landscape;
        var table = document.AddPage().AddTable(40, 500, 760);
        table.SetColumnWidths(80, 480, 200);
        table.HeaderRowCount = 1;
        table.RepeatHeaderRows = true;
        var header = table.AddRow();
        header.GetCell(0).Text = "No.";
        header.GetCell(1).Text = "Site";
        header.GetCell(2).Text = "Status";
        foreach (var cell in header.Cells) cell.BackgroundColor = PdfColor.LightGray;
        for (int r = 1; r <= 40; r++)
        {
            var row = table.AddRow();
            row.GetCell(0).Text = r.ToString(CultureInfo.InvariantCulture);
            row.GetCell(1).Text = "Site " + r.ToString(CultureInfo.InvariantCulture);
            row.GetCell(2).Text = r % 2 == 0 ? "Open" : "Closed";
        }

        document.AddPage(360, 504).AddText("Exact size", 40, 400);

        document.PageOrientation = PdfPageOrientation.Portrait;
        document.AddPage().AddText("Portrait again", 40, 740);
        return document;
    }

    #endregion

    #region Private Methods

    // A custom-size page with the drawing features of the 1.3.0 story: paths, transforms, clips, opacity, gradients
    // with stop opacity, a tiling pattern, a tiled picture, and a picture (AC-01 to AC-10). Glyph runs need an embedded
    // font, whose program is compressed by the runtime's zlib, so they have their own golden (DrawingGlyphRun).
    private static PdfDocument BuildDrawingCustomPage()
    {
        var document = new PdfDocument();
        var drawing = document.AddPage(400, 300).Drawing;
        var square = new PdfPath().AddRectangle(20, 20, 80, 80);

        drawing.Fill(square, PdfColor.FromRgb(200, 30, 30));
        drawing.Stroke(new PdfPath().MoveTo(20, 120).CurveTo(60, 180, 100, 60, 140, 120), PdfColor.Black,
            new PdfStrokeStyle { Width = 3, Cap = PdfLineCap.Round, Join = PdfLineJoin.Round, Dash = new[] { 6.0, 3.0 } });
        drawing.FillAndStroke(new PdfPath().AddEllipse(120, 20, 80, 60), PdfColor.FromRgb(30, 120, 200), PdfColor.Black, fillOpacity: 0.5, strokeOpacity: 0.75);

        drawing.Save();
        drawing.Translate(260, 60);
        drawing.Rotate(30);
        drawing.Clip(new PdfPath().AddEllipse(-40, -40, 80, 80));
        drawing.Fill(new PdfPath().AddRectangle(-50, -50, 100, 100), new PdfLinearGradient(-40, 0, 40, 0, new[]
        {
            new PdfGradientStop(0, PdfColor.FromRgb(255, 200, 0)),
            new PdfGradientStop(0.5, PdfColor.FromRgb(255, 80, 0), opacity: 0.6),
            new PdfGradientStop(1, PdfColor.FromRgb(120, 0, 160)),
        }));
        drawing.Restore();

        drawing.Fill(new PdfPath().AddEllipse(300, 150, 80, 80), new PdfRadialGradient(330, 180, 0, 340, 190, 40, new[]
        {
            new PdfGradientStop(0, PdfColor.White),
            new PdfGradientStop(1, PdfColor.FromRgb(0, 90, 60)),
        }) { ExtendEnd = false });

        var hatch = new PdfTilingPattern(8, 8, cell => cell.Stroke(new PdfPath().MoveTo(0, 0).LineTo(8, 8), PdfColor.FromRgb(90, 90, 90)));
        drawing.Fill(new PdfPath().AddRectangle(160, 120, 100, 60), hatch);

        // JPEG pictures pass through unchanged; raw pixels are compressed by the runtime's zlib, whose bytes differ
        // between .NET versions, so they have their own golden (DrawingRawPicture), compared as objects. The picture is
        // a real encoded JPEG (red, green, blue, and yellow corners), so the manual viewer check sees it drawn (T-15,
        // WR-025).
        var picture = PdfImage.FromFile(Fixtures.Jpeg("rgb-baseline.jpg"));
        drawing.Fill(new PdfPath().AddRectangle(20, 200, 120, 60), new PdfImagePattern(picture, 20, 20));
        drawing.DrawImage(picture, 160, 200, 40, 40, opacity: 0.8);
        return document;
    }

    // Glyph runs in an embedded font made in code (D-028, PR-011): a ligature (one glyph for two characters), a mark
    // with no text of its own, offsets right and up, a colour and an opacity, on both origins. The font program is
    // compressed by the runtime's zlib, so this golden is compared as objects text (GoldenFiles.ObjectsText).
    private static PdfDocument BuildDrawingGlyphRun()
    {
        var builder = new TestFontBuilder();
        builder.MapCharacters("Hi");
        int ligature = builder.AddGlyph(550, TestFontBuilder.Box(50, 0, 500, 700));
        int mark = builder.AddGlyph(0, TestFontBuilder.Box(-200, 720, -50, 800));
        builder.Map('f', ligature);
        var font = PdfFont.FromBytes(builder.Build());
        int h = font.Font.CharacterMap.GlyphFor('H'), i = font.Font.CharacterMap.GlyphFor('i');

        var run = new PdfGlyphRun(new[] { h, i, ligature, mark }, new[] { 7.5, 6.0, 6.5, 0 }, "Hifi\u0301", new[] { 0, 1, 2, 2 },
            offsetsX: new[] { 0, 0.5, 0, -1 }, offsetsY: new[] { 0, 0, 0, 2.0 });

        var document = new PdfDocument();
        var bottomLeft = document.AddPage(200, 100).Drawing;
        bottomLeft.DrawGlyphs(font, 12, run, 20, 40, PdfColor.Black);
        bottomLeft.DrawGlyphs(font, 18, run, 20, 70, PdfColor.FromRgb(30, 120, 200), opacity: 0.5);

        var topLeft = document.AddPage(200, 100).GetDrawing(PdfDrawingOrigin.TopLeft);
        topLeft.Rotate(10, 20, 40);
        topLeft.DrawGlyphs(font, 12, run, 20, 40, PdfColor.FromRgb(200, 30, 30));
        return document;
    }

    // Pictures from raw pixels (D-028): one with partial transparency, which is written with a soft mask, and one
    // opaque, drawn and tiled on both origins. The pixels are compressed by the runtime's zlib, so this golden is
    // compared as objects text (GoldenFiles.ObjectsText).
    private static PdfDocument BuildDrawingRawPicture()
    {
        const int width = 4, height = 3;
        var translucent = new byte[width * height * 4];
        var opaque = new byte[width * height * 4];
        for (int p = 0; p < width * height; p++)
        {
            translucent[p * 4] = (byte)(p * 20);
            translucent[p * 4 + 1] = (byte)(255 - p * 20);
            translucent[p * 4 + 2] = 128;
            translucent[p * 4 + 3] = (byte)(255 - p * 15);
            opaque[p * 4] = (byte)(p % width * 60);
            opaque[p * 4 + 1] = (byte)(p / width * 100);
            opaque[p * 4 + 2] = 40;
            opaque[p * 4 + 3] = 255;
        }
        var withAlpha = PdfImage.FromPixels(translucent, width, height);
        var withoutAlpha = PdfImage.FromPixels(opaque, width, height);

        var document = new PdfDocument();
        var bottomLeft = document.AddPage(200, 150).Drawing;
        bottomLeft.DrawImage(withAlpha, 10, 10, 80, 60);
        bottomLeft.DrawImage(withoutAlpha, 110, 10, 80, 60, opacity: 0.7);
        bottomLeft.Fill(new PdfPath().AddRectangle(10, 80, 180, 60), new PdfImagePattern(withAlpha, 16, 12));

        var topLeft = document.AddPage(200, 150).GetDrawing(PdfDrawingOrigin.TopLeft);
        topLeft.DrawImage(withAlpha, 10, 10, 80, 60);
        topLeft.Fill(new PdfPath().AddRectangle(10, 80, 180, 60), new PdfImagePattern(withoutAlpha, 16, 12, 4, 2));
        return document;
    }

    // A top-left origin surface: y grows downward, and pictures and pattern cells stay upright (AC-25).
    private static PdfDocument BuildDrawingTopLeft()
    {
        var document = new PdfDocument();
        var drawing = document.AddPage(300, 200).GetDrawing(PdfDrawingOrigin.TopLeft);
        drawing.Fill(new PdfPath().AddRectangle(10, 10, 100, 40), PdfColor.FromRgb(0, 128, 255));
        drawing.Stroke(new PdfPath().MoveTo(10, 60).LineTo(110, 60), PdfColor.Black);
        // Red is the picture's top-left corner, so an upright picture shows red at the top left (AC-25).
        var picture = PdfImage.FromFile(Fixtures.Jpeg("rgb-baseline.jpg"));
        drawing.DrawImage(picture, 130, 10, 20, 40);
        drawing.Fill(new PdfPath().AddRectangle(160, 10, 60, 60), new PdfTilingPattern(10, 10, cell => cell.Fill(new PdfPath().AddRectangle(0, 0, 5, 5), PdfColor.Black)));
        drawing.Translate(20, 100);
        drawing.Scale(2, 1);
        drawing.Fill(new PdfPath().AddRectangle(0, 0, 30, 30), PdfColor.FromRgb(0, 160, 0), opacity: 0.5);
        return document;
    }

    // Document properties in more than one script, a language tag, and fixed dates (AC-14).
    private static PdfDocument BuildDocumentProperties()
    {
        var document = new PdfDocument
        {
            Title = "Quarterly report",
            Author = "Département des finances",
            Subject = "التقرير الفصلي",
            Keywords = "report, quarter, रिपोर्ट",
            Creator = "Golden builder",
            CreationDate = new DateTimeOffset(2026, 12, 1, 9, 30, 0, TimeSpan.FromHours(5.5)),
            ModificationDate = new DateTimeOffset(2026, 12, 2, 18, 15, 0, TimeSpan.Zero),
            Language = "en-US",
        };
        document.AddPage().AddText("Quarterly report", 72, 760);
        return document;
    }

    // Body flow: a heading kept with a table that continues with its header row repeated, a block, a kept table, a
    // page break, and a caller page whose page-coordinate table shares its continuation page with the flow.
    private static PdfDocument BuildFlowKeep()
    {
        var document = new PdfDocument { MarginTop = 36, MarginBottom = 36, MarginLeft = 40, MarginRight = 40 };
        document.Footer.Height = 20;
        document.Footer.AddText("Page {page} of {pages}", 0, 4, 9, PdfTextAlignment.Right);

        var body = document.Body;
        body.AddText("Order lines", fontSize: 14, keepWithNext: true);
        var lines = body.AddTable(515, spacing: 6);
        lines.SetColumnWidths(60, 355, 100);
        lines.HeaderRowCount = 1;
        lines.RepeatHeaderRows = true;
        var header = lines.AddRow();
        header.GetCell(0).Text = "Line";
        header.GetCell(1).Text = "Item";
        header.GetCell(2).Text = "Amount";
        foreach (var cell in header.Cells) cell.BackgroundColor = PdfColor.LightGray;
        for (int r = 1; r <= 45; r++)
        {
            var row = lines.AddRow();
            row.GetCell(0).Text = r.ToString(CultureInfo.InvariantCulture);
            row.GetCell(1).Text = "Item " + r;
            row.GetCell(2).Text = (r * 7.25).ToString("0.00", CultureInfo.InvariantCulture);
            row.GetCell(2).HorizontalAlignment = PdfCellHorizontalAlignment.Right;
        }

        var totals = body.AddBlock(spacing: 12);
        totals.AddRectangle(515, 1, PdfColor.Black);
        totals.AddText("Total 7,498.75", spacing: 4, alignment: PdfTextAlignment.Right);
        totals.AddText("Thank you for your order", spacing: 2, fontSize: 9);

        body.PageBreak();
        var kept = body.AddTable(300, keepWithNext: true);
        kept.AddColumn();
        for (int r = 0; r < 3; r++) kept.AddRow().GetCell(0).Text = "Kept " + r;
        body.AddText("Follows the kept table", spacing: 8);

        var page = document.AddPage();
        var positioned = page.AddTable(40, 300, 250);
        positioned.AddColumn();
        for (int r = 0; r < 20; r++) positioned.AddRow().GetCell(0).Text = "Placed " + r;
        body.AddRectangle(200, 380, PdfColor.LightGray, x: 300);
        body.AddText("Continues below the carried rows", spacing: 10);
        return document;
    }

    // Header and footer bands: margins, clipped band content, a band table, page numbers, the per-page callback, and
    // First and Last page settings, on caller pages and on a page-coordinate table's continuation page.
    private static PdfDocument BuildHeaderFooter()
    {
        var document = new PdfDocument { MarginTop = 24, MarginBottom = 24, MarginLeft = 40, MarginRight = 40 };
        document.Header.Height = 40;
        document.Header.AddText("Quarterly report", 0, 6, 14);
        document.Header.AddText("Confidential", 0, 8, 9, PdfTextAlignment.Right);
        document.Header.AddRectangle(0, 36, 515, 1, PdfColor.Black);
        document.Header.AddRectangle(480, 30, 40, 30, PdfColor.LightGray); // clipped at the band's bottom edge
        document.Footer.Height = 30;
        document.Footer.AddRectangle(0, 0, 515, 0.5, PdfColor.Black);
        document.Footer.AddText("Page {page} of {pages}", 0, 10, 9, PdfTextAlignment.Right);
        document.Footer.SetPageContent((content, info) => content.AddText(info.IsFirst ? "First page" : "Continued", 0, 10, 9));
        document.BodyMarginTop = 12;
        document.BodyMarginBottom = 12;

        var first = document.AddPageSettings(PdfPageTarget.First);
        first.Header.Height = 80;
        first.Header.AddText("Quarterly report", 0, 20, 24, PdfTextAlignment.Center);
        var codes = first.Header.AddTable(0, 56, 200);
        codes.SetColumnWidths(100, 100);
        var codeRow = codes.AddRow();
        codeRow.GetCell(0).Text = "Q3";
        codeRow.GetCell(1).Text = "2026";
        document.AddPageSettings(PdfPageTarget.Last).Footer.AddText("End of report", 0, 10, 9, PdfTextAlignment.Center);

        document.AddPage().AddText("Summary", 40, 640, 12);
        var detail = document.AddPage();
        var table = detail.AddTable(40, 700, 515);
        table.SetColumnWidths(100, 415);
        for (int r = 0; r < 40; r++)
        {
            var row = table.AddRow();
            row.GetCell(0).Text = r.ToString(CultureInfo.InvariantCulture);
            row.GetCell(1).Text = "Detail " + r;
        }
        return document;
    }

    // A strict page limit met exactly: the flow fills two pages and Body.MaxPages is 2.
    private static PdfDocument BuildPageLimit()
    {
        var document = new PdfDocument { MarginTop = 36, MarginBottom = 36, MarginLeft = 40, MarginRight = 40 };
        document.Body.MaxPages = 2;
        for (int i = 1; i <= 100; i++)
            document.Body.AddText("Line " + i.ToString(CultureInfo.InvariantCulture), fontSize: 10);
        return document;
    }

    // Mirrors the demo invoice (UnlimitedPDF.Demo.ConsoleApp/Program.cs at e382ac0) with fixed dates.
    private static PdfDocument BuildInvoice()
    {
        var pdfDocument = new PdfDocument();
        var page1 = pdfDocument.AddPage();

        page1.AddText("INVOICE", 250, 800, 20);

        page1.AddText("Seller:", 50, 760, 10);
        page1.AddText("ABC Electronics Pvt. Ltd.", 50, 748, 10);
        page1.AddText("123 Tech Park, Bangalore, KA 560001", 50, 736, 10);
        page1.AddText("GSTIN: 222222222222225", 50, 724, 10);

        page1.AddText("Buyer:", 350, 760, 10);
        page1.AddText("UnlimitedPDF", 350, 748, 10);
        page1.AddText("456 Code Street, Hyderabad, TS 500001", 350, 736, 10);

        page1.AddText("Invoice No: INV-2026-11-01-001", 50, 690, 10);
        page1.AddText("Date: 01-Nov-2026", 50, 678, 10);

        var itemsTable = page1.AddTable(50, 650, 512);
        itemsTable.SetColumnWidths(40, 210, 60, 100, 102);

        var headerRow = itemsTable.AddRow();
        headerRow.GetCell(0).Text = "S.No.";
        headerRow.GetCell(0).BackgroundColor = PdfColor.LightGray;
        headerRow.GetCell(1).Text = "Item Description";
        headerRow.GetCell(1).BackgroundColor = PdfColor.LightGray;
        headerRow.GetCell(2).Text = "Qty";
        headerRow.GetCell(2).BackgroundColor = PdfColor.LightGray;
        headerRow.GetCell(3).Text = "Rate (INR)";
        headerRow.GetCell(3).BackgroundColor = PdfColor.LightGray;
        headerRow.GetCell(4).Text = "Amount (INR)";
        headerRow.GetCell(4).BackgroundColor = PdfColor.LightGray;

        var item1Row = itemsTable.AddRow();
        item1Row.GetCell(0).Text = "1";
        item1Row.GetCell(1).Text = "Wireless Keyboard";
        item1Row.GetCell(2).Text = "2";
        item1Row.GetCell(2).HorizontalAlignment = PdfCellHorizontalAlignment.Right;
        item1Row.GetCell(3).Text = "1250.00";
        item1Row.GetCell(3).HorizontalAlignment = PdfCellHorizontalAlignment.Right;
        item1Row.GetCell(4).Text = "2500.00";
        item1Row.GetCell(4).HorizontalAlignment = PdfCellHorizontalAlignment.Right;

        var item2Row = itemsTable.AddRow();
        item2Row.GetCell(0).Text = "2";
        item2Row.GetCell(1).Text = "USB-C Docking Station";
        item2Row.GetCell(2).Text = "1";
        item2Row.GetCell(2).HorizontalAlignment = PdfCellHorizontalAlignment.Right;
        item2Row.GetCell(3).Text = "4500.00";
        item2Row.GetCell(3).HorizontalAlignment = PdfCellHorizontalAlignment.Right;
        item2Row.GetCell(4).Text = "4500.00";
        item2Row.GetCell(4).HorizontalAlignment = PdfCellHorizontalAlignment.Right;

        double subtotal = 7000.00;
        double cgst = subtotal * 0.09;
        double sgst = subtotal * 0.09;
        double total = subtotal + cgst + sgst;

        var totalsTable = page1.AddTable(350, 550, 212);
        totalsTable.SetColumnWidths(110, 102);

        totalsTable.GetOrCreateCell(0, 0).Text = "Subtotal";
        var subtotalValueCell = totalsTable.GetOrCreateCell(0, 1);
        subtotalValueCell.Text = subtotal.ToString("F2", CultureInfo.InvariantCulture);
        subtotalValueCell.HorizontalAlignment = PdfCellHorizontalAlignment.Right;

        totalsTable.GetOrCreateCell(1, 0).Text = "CGST @ 9%";
        var cgstValueCell = totalsTable.GetOrCreateCell(1, 1);
        cgstValueCell.Text = cgst.ToString("F2", CultureInfo.InvariantCulture);
        cgstValueCell.HorizontalAlignment = PdfCellHorizontalAlignment.Right;

        totalsTable.GetOrCreateCell(2, 0).Text = "SGST @ 9%";
        var sgstValueCell = totalsTable.GetOrCreateCell(2, 1);
        sgstValueCell.Text = sgst.ToString("F2", CultureInfo.InvariantCulture);
        sgstValueCell.HorizontalAlignment = PdfCellHorizontalAlignment.Right;

        var totalCell = totalsTable.GetOrCreateCell(3, 0);
        totalCell.Text = "Total";
        totalCell.BackgroundColor = PdfColor.LightGray;

        var totalValueCell = totalsTable.GetOrCreateCell(3, 1);
        totalValueCell.Text = total.ToString("F2", CultureInfo.InvariantCulture);
        totalValueCell.HorizontalAlignment = PdfCellHorizontalAlignment.Right;
        totalValueCell.BackgroundColor = PdfColor.LightGray;

        page1.AddText("Terms & Conditions:", 50, 450, 10);
        page1.AddText("1. Payment due within 30 days.", 50, 438, 9);
        page1.AddText("2. Goods once sold will not be taken back.", 50, 426, 9);

        var page2 = pdfDocument.AddPage();
        page2.AddText("This is the first line on the second page.", 50, 750, 12);

        var page3 = pdfDocument.AddPage();
        page3.AddText("This is the first line on the third page.", 50, 750, 12);

        return pdfDocument;
    }

    // Fractional geometry, colors, and every horizontal alignment, all with the default VerticalAlignment Middle.
    private static PdfDocument BuildMiddleTable()
    {
        var document = new PdfDocument(PdfPageSize.Letter);
        var page = document.AddPage();
        page.AddText("Middle-aligned table", 36, 740, 14);

        var table = page.AddTable(36.5, 700.25, 520.75);
        table.RowHeight = 24.5;
        table.SetColumnWidths(100.5, 150.25);
        table.AddColumn();

        var alignments = new[]
        {
            PdfCellHorizontalAlignment.Left,
            PdfCellHorizontalAlignment.Center,
            PdfCellHorizontalAlignment.Right
        };

        for (int r = 0; r < 4; r++)
        {
            var row = table.AddRow();
            for (int c = 0; c < 3; c++)
            {
                var cell = row.GetCell(c);
                cell.Text = $"R{r}C{c} (x)";
                cell.HorizontalAlignment = alignments[(r + c) % 3];
                cell.Padding = 3.5;
                cell.BackgroundColor = r == 0 ? new PdfColor(0.2, 0.4, 0.6) : PdfColor.White;
                cell.BorderLeft.Width = 0.75;
                cell.BorderLeft.Color = new PdfColor(0.1, 0.25, 0.125);
            }
        }

        table.SetText(5, 1, "Auto-expanded");
        return document;
    }

    // A 60-row table with a repeated header continuing across pages inside 36 pt margins, followed by a page the
    // caller added (WR-027, WR-028). Captured when table pagination was added; it locks that layout.
    private static PdfDocument BuildPaginatedTable()
    {
        var document = new PdfDocument { MarginTop = 36, MarginBottom = 36 };
        var page = document.AddPage();
        page.AddText("Paginated table", 50, 780, 14);

        var table = page.AddTable(50, 760, 495);
        table.SetColumnWidths(60, 285, 150);
        table.HeaderRowCount = 1;
        table.RepeatHeaderRows = true;

        var header = table.AddRow();
        header.GetCell(0).Text = "No.";
        header.GetCell(1).Text = "Item";
        header.GetCell(2).Text = "Amount";
        foreach (var cell in header.Cells) cell.BackgroundColor = PdfColor.LightGray;

        for (int r = 1; r <= 60; r++)
        {
            var row = table.AddRow();
            row.GetCell(0).Text = r.ToString(CultureInfo.InvariantCulture);
            row.GetCell(1).Text = "Item " + r;
            row.GetCell(2).Text = (r * 12.5).ToString("0.00", CultureInfo.InvariantCulture);
            row.GetCell(2).HorizontalAlignment = PdfCellHorizontalAlignment.Right;
        }

        document.AddPage().AddText("Next section", 50, 780, 14);
        return document;
    }

    // Plain text on several pages, including a page size change between pages.
    // A merge (WR-036): a built cover page with a numbered footer, then pages 2 to 3 of a file with bookmarks, a link,
    // and a filled field, then a whole second file. The inputs are uncompressed, so the bytes do not depend on the
    // runtime's compressor.
    private static PdfDocument BuildMerge()
    {
        var withExtras = ReaderFixtureBuilder.Document(3, catalogEntries: "/Outlines 40 0 R ")
            .AddObject(40, "<< /Type /Outlines /First 41 0 R /Last 42 0 R /Count 2 >>")
            .AddObject(41, "<< /Title (Summary) /Parent 40 0 R /Next 42 0 R /Dest [6 0 R /Fit] >>")
            .AddObject(42, "<< /Title (Details) /Parent 40 0 R /Prev 41 0 R /Dest [8 0 R /XYZ 0 792 0] >>")
            .ToBytes();
        var plain = ReaderFixtureBuilder.DocumentBytes(2, "(Appendix)");

        var document = new PdfDocument();
        document.Footer.Height = 20;
        document.Footer.AddText("Page {page} of {pages}", 0, 4, 9, PdfTextAlignment.Right);
        document.AddPage().AddText("Merged report", 72, 760, 18);
        document.AddPages(PdfFile.FromBytes(withExtras), firstPage: 2, lastPage: 3, bookmarkTitle: "Report");
        document.AddPages(PdfFile.FromBytes(plain));
        return document;
    }

    private static PdfDocument BuildTextPages()
    {
        var document = new PdfDocument();
        var first = document.AddPage();
        first.AddText("First page", 72, 760);
        first.AddText("Second line, size 9", 72, 740, 9);

        document.PageSize = PdfPageSize.A5;
        var second = document.AddPage();
        second.AddText("A5 page", 40, 560, 16);
        return document;
    }

    #endregion

    #endregion
}
