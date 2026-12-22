# Changelog

What changed in each release of the [UnlimitedPDF package](https://www.nuget.org/packages/UnlimitedPDF). Upgrading from 0.0.x? See [Upgrading to 1.0.0](docs/guides/upgrading-to-1.0.0.md).

## 1.3.0

- New: drawing on a page (`PdfPage.Drawing`, `PdfPage.GetDrawing`, `PdfPageDrawing`, `PdfDrawingOrigin`, `PdfPath`, `PdfFillRule`, `PdfStrokeStyle`, `PdfLineCap`, `PdfLineJoin`, `PdfMatrix`): fill, stroke, and clip paths in any colour and opacity, with transforms and a save and restore stack, measured from the page's bottom-left or top-left corner. See [Drawing](docs/guides/drawing.md).
- New: gradients and patterns (`PdfGradient`, `PdfLinearGradient`, `PdfRadialGradient`, `PdfGradientStop`, `PdfPattern`, `PdfTilingPattern`, `PdfImagePattern`): linear and radial gradients with 2 to 10 stops, each with its own opacity, and cells or pictures repeated across a shape; a cell may fill with another pattern, up to 8 deep. Each pattern is stored once in the file for each transform it is used under.
- New: pictures and glyph runs on the drawing surface (`PdfPageDrawing.DrawImage`, `PdfImage.FromPixels`, `PdfPageDrawing.DrawGlyphs`, `PdfGlyphRun`): pictures from JPEG, PNG, or raw pixels, and glyphs a layout engine has chosen and placed, which embed only the glyphs used and copy and search as the run's text.
- New: portrait and landscape pages (`PdfPageOrientation`, `PdfDocument.PageOrientation`, `PdfDocument(pageSize, pageOrientation)`, `PdfDocument.AddPage(pageOrientation)`, `PdfPageSizeExtensions.ToDimensions(pageSize, pageOrientation)`), also for HTML to PDF in one call (`PdfHtmlConvertOptions.PageOrientation`). Set it for the whole document or for a single page; each page keeps the orientation it was added with, so one document can mix both; without a choice, pages are as before. Asked for in [#80](https://github.com/unlimited-docs/UnlimitedPDF/issues/80) and first proposed by [@pallu](https://github.com/pallu) in [#81](https://github.com/unlimited-docs/UnlimitedPDF/pull/81). See [Create PDFs](docs/guides/create-pdfs.md#portrait-and-landscape).
- New: pages of any size (`PdfDocument.AddPage(width, height)`), from 3 to 14,400 points. Headers, footers, margins, and the body flow apply at the page's size, and the pages a table or the flow continues onto keep it.
- New: one face of a font collection (`.ttc`, `.otc`) with `PdfFontLoadOptions.FaceIndex`, and a font's embedding permission before you load it (`PdfFont.GetEmbeddingPermission`, `PdfFontEmbedding`, `PdfFontEmbeddingPermission`). See [Fonts and languages](docs/guides/fonts-and-languages.md).
- New: document properties (`PdfDocument.Title`, `Author`, `Subject`, `Keywords`, `Creator`, `CreationDate`, `ModificationDate`, `Language`). Viewers show the title in place of the file name, and screen readers use the language.
- New: `PdfDocument.CompressStreams`, on by default. Saving compresses the page content and the other streams the library writes itself with `/Filter /FlateDecode`, the lossless compression every PDF reader supports, so pages look exactly as before.
- Changed: saved PDFs are smaller; a page of text is a small fraction of its 1.2.0 size. Set `CompressStreams` to false for uncompressed output, for example to compare saved bytes or read page operators directly; the file is then the same as 1.2.0 writes. Pages copied from an existing PDF, font programs, and images are written as before.
- Changed: body flow that starts right after `AddPages` uses the page size and orientation set when its first item is added, as it does in a document without added pages. Before, it used the `PageSize` set when `AddPages` was called, so only documents that change `PageSize` between the two differ. If you read `Body.RemainingHeight` after `AddPages`, set the size first: changing it between that read and the first item now fails the save, as it already does before the first page.

## 1.2.0

- New: right-to-left documents (`PdfTextDirection`, `PdfDocument.TextDirection`, `PdfTextOptions`, `PdfTable.Direction`, `PdfCellText.Direction`): text in Arabic, Persian, Urdu, Pashto, Kurdish (Sorani), Sindhi, Uyghur, Malay (Jawi), Hebrew, and Dhivehi reads from the right, and a right-to-left table draws its first column at the right. Set the direction once on the document, for one call with a `PdfTextOptions` argument after the call's required arguments, for one table, or for one cell. See [Fonts and languages](docs/guides/fonts-and-languages.md).
- New: lines are ordered by the Unicode Bidirectional Algorithm (Unicode 17.0.0), so Latin words, numbers, and brackets inside Arabic or Hebrew text read correctly. Copy, search, and read-aloud return the text in reading order.
- New: Arabic-script letters take their joined forms, required ligatures such as Lam with Alef, their marks, and the cursive attachment Nastaliq fonts use; Hebrew points and Thaana vowel signs sit on their letters.
- New: `Start` and `End` alignment (`PdfTextAlignment`, `PdfCellHorizontalAlignment`), which follow the text's direction.
- New: direction in HTML: the `dir` attribute (`ltr`, `rtl`, `auto`), CSS `direction`, `<bdi>`, and `<bdo>`; `text-align: start` and `end`, table columns, and list markers follow it.
- New: ten more scripts. Bengali-Assamese, Gujarati, Gurmukhi, Odia, Kannada, and Malayalam are shaped with the font's own rules, and Greek, Cyrillic, Armenian, and Georgian each use their own script's font rules.
- Changed: every alignment default is `Start` instead of `Left`. Left-to-right text draws byte for byte as before, and right-to-left text lands at the right edge without an argument. Text that sets no direction takes it from its first letter, so documents without right-to-left text keep their direction and alignment.
- Changed: Devanagari, Telugu, and Tamil use the same OpenType Indic rules as the new scripts. A Devanagari reph goes after the vowel signs that come before post-base forms, Telugu vowel signs go before or after below-base forms as the model places them, and halant + ZWJ forms an explicit half form in every script, so some Hindi and Telugu words draw differently from 1.1.0.
- Changed: HTML `text-transform` follows the `lang` attribute for Turkish and Azerbaijani, so `istanbul` in uppercase is `İSTANBUL`, and uppercase turns dotless `ı` into `I` in every language.
- Changed: right-to-left letters of scripts that aren't shaped, such as Syriac and N'Ko, are reported by `FindMissingCharacters`, `FailOnMissingCharacters`, and the HTML `MissingCharacter` warning even when the font has them. Bidirectional marks and controls are no longer reported, since they draw nothing.
- The package's copyright holder is Vikram Reddy.

## 1.1.0

- New: your own fonts and more languages (`PdfFont`, `PdfFontLoadOptions`, `PdfFontException`, `PdfFontErrorReason`): text in Hindi, Telugu, Tamil, and languages written in Latin letters, shaped by the font's rules, on every text call (`PdfPage.AddText`, headers, footers, the body flow, flow blocks, and table cells with `PdfCellText` and `PdfTable.SetText`). PDFs embed only the glyphs they use. See [Fonts and languages](docs/guides/fonts-and-languages.md).
- New: fallback fonts and missing characters (`PdfDocument.FontFallback`, `PdfDocument.FindMissingCharacters`, `PdfDocument.FailOnMissingCharacters`, `PdfTextException`).
- New: fonts in HTML (`PdfHtmlLoadOptions.Fonts`, `PdfHtmlFontCollection`, `PdfHtmlLoadOptions.SynthesizeMissingStyles`, `PdfHtmlConvertOptions.FontFallback`), and the warning kinds `MissingCharacter`, `MissingFontFace`, and `FontFaceIgnored`.
- New: extract and remove pages (`PdfOperations.Extract`, `ExtractAsync`, `Remove`, `RemoveAsync`): write the pages you choose to a new PDF in your order, or write a PDF without them, keeping bookmarks, links between the kept pages, and the file's title and author, with only the fonts and images those pages use. See [Extract and remove pages](docs/guides/extract-and-remove-pages.md).
- New: page lists as text (`PdfPageRange.Parse`), such as `2, 5, 7-9` or `9-7`, for `Extract`, `Remove`, and `Split`, and `PdfDocument.AddPages(file, ranges, bookmarkTitle)`, which adds the chosen pages to a document under one bookmark.
- Changed: text drawn without a font now shows Western European characters such as `é`, `ü`, `€`, dashes, and curly quotes instead of `?`. Documents with only ASCII text are written exactly as before.
- Changed: HTML reports each character it draws as `?` with a `MissingCharacter` warning, so `FailOnWarning` now fails on such characters, and reports `@font-face` as `FontFaceIgnored` instead of `UnsupportedProperty`.
- Changed: in HTML, a word wider than its line is split only between whole characters, so an emoji or a letter with its accent stays together.
- Changed: a call that passes `null` as a page number by position, such as `AddPages(file, null, 7)`, no longer compiles because of the new `AddPages` overload; name the argument instead: `AddPages(file, lastPage: 7)`. Built apps keep working.
- Fixed: table cell positions, sizes, and border widths are always written as plain decimal numbers. A very small or very large value used to be written in exponent form, such as `1E-05`, which PDF readers don't accept.
- Fixed: loading a damaged PDF to merge or split stays fast and small. Compressed data with out-of-range predictor settings is reported as a damaged file, and oversized named-destination names are skipped, instead of taking large amounts of memory and time.
- The package includes `THIRD-PARTY-NOTICES.txt`, the license of the Unicode data the script tables are built from.

## 1.0.1

- Fixed: text didn't show when a PDF was opened on an iPhone or iPad (Safari, Chrome, and other apps that use Apple's PDF viewer); only lines, fills, and images appeared. Every page now names the font its text uses. PDFs look the same in every other viewer, and the API is unchanged.

## 1.0.0

- New: merge PDFs (`PdfFile`, `PdfFileLoadOptions`, `PdfFileException`, `PdfDocument.AddPages`, `PdfOperations.Merge`): load existing PDFs, join whole files in one call, or add page ranges next to pages you build.
- New: split PDFs (`PdfOperations.Split`, `PdfOperations.SplitAsync`, `PdfPageRange`, `PdfSplitPart`, `PdfSplitException`): split a PDF every N pages or into one file per page range, written to a folder or to a stream per part.
- New: HTML to PDF (`PdfHtml`, `PdfHtmlLoadOptions`, `PdfHtmlWarning`, `PdfHtmlException`, `PdfBodyFlow.AddHtml`, `PdfOperations.ConvertHtml`, `PdfOperations.ConvertHtmlAsync`, `PdfHtmlConvertOptions`): convert HTML with CSS, nested tables and lists, images, and links into PDF with a built-in renderer, in one call or next to other content.
- New: tables continue on new pages when they pass the bottom of the page (`PdfDocument.MarginTop`, `PdfDocument.MarginBottom`, `PdfTable.HeaderRowCount`, `PdfTable.RepeatHeaderRows`). Tables that fit their page are drawn exactly as before.
- New: headers, footers, and body flow (`PdfDocument.Header`, `PdfDocument.Footer`, `PdfDocument.Body`, `PdfDocument.BodyMarginTop`, `PdfDocument.BodyMarginBottom`, `PdfDocument.AddPageSettings`, `PdfDocument.MarginLeft`, `PdfDocument.MarginRight`), and filled rectangles (`PdfPage.AddRectangle`).
- New: images (`PdfImage`, `PdfPage.AddImage`), images and stacked content in table cells, row height modes (`PdfRowHeightMode`), and unit conversion (`PdfUnits`).
- New: colors from 0–255 channels or hex strings (`PdfColor.FromRgb(0, 172, 140)`, `PdfColor.FromHex("#002A73")`).
- New: .NET 11 support (`net11.0`), alongside .NET 6, 8, 9, and 10.
- Renamed: see [Upgrading to 1.0.0](docs/guides/upgrading-to-1.0.0.md).
- `PdfCell.Text` now reads and writes the cell's first text item; text-only cells behave as before.
- Table cells with `VerticalAlignment` set to `Top` or `Bottom` are now drawn that way (it had no effect before).
- Text containing a backslash or an unbalanced parenthesis is now escaped wherever it appears (table cells, `PdfPage.AddText`, headers, footers, and the body flow), so it displays as written. Text without those characters is written exactly as before.
- Table numbers are written the same way in every culture, so documents saved under comma-decimal cultures are valid.
