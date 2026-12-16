using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace UnlimitedPDF.Tests.Support;

/// <summary>
/// Locates the committed golden files: PDFs compared byte for byte, and objects text for documents whose compressed
/// streams differ between .NET versions (<see cref="ObjectsText"/>). Golden files are write-once: they were captured
/// from the library before the change under test, and a test never overwrites an existing one.
/// </summary>
internal static class GoldenFiles
{
    #region Fields and Constants

    /// <summary>
    /// Set to <c>1</c> to capture golden files that do not exist yet.
    /// </summary>
    public const string CaptureVariable = "UNLIMITEDPDF_CAPTURE_GOLDEN";

    private const int HexBytesPerLine = 32;

    // A stream's /Length, which follows the compressed size; /Length1 and the like are kept.
    private static readonly Regex LengthPattern = new(@"/Length\s+\d+(\s+\d+\s+R)?", RegexOptions.CultureInvariant);

    #endregion

    #region Methods

    #region Public Methods

    /// <summary>
    /// Writes <paramref name="bytes"/> as the golden file for <paramref name="name"/> when capture is requested and
    /// no golden file exists yet.
    /// </summary>
    /// <param name="name">The golden document's name.</param>
    /// <param name="bytes">The saved PDF.</param>
    public static void CaptureIfRequested(string name, byte[] bytes) => Capture(PathFor(name), bytes);


    /// <summary>
    /// Writes <paramref name="text"/> as the objects golden file for <paramref name="name"/> when capture is
    /// requested and no golden file exists yet.
    /// </summary>
    /// <param name="name">The golden document's name.</param>
    /// <param name="text">The objects text (<see cref="ObjectsText"/>).</param>
    public static void CaptureObjectsIfRequested(string name, string text) => Capture(ObjectsPathFor(name), Encoding.UTF8.GetBytes(text));


    /// <summary>
    /// Returns the objects golden file path for <paramref name="name"/>: one file for every line-ending flavor.
    /// </summary>
    /// <param name="name">The golden document's name.</param>
    /// <returns>The path.</returns>
    public static string ObjectsPathFor(string name) => Path.Combine(ProjectDirectory(), "Golden", $"{name}.objects.txt");

    /// <summary>
    /// Returns the objects of <paramref name="pdf"/> as text that is the same on every platform and .NET version:
    /// each object's dictionary with its line ends read as LF and its <c>/Length</c> left out, then its stream data,
    /// inflated when compressed, as text when it is plain ASCII and as hex otherwise. Compressed bytes differ between
    /// .NET versions and line ends between platforms, so the byte goldens cannot pin documents with compressed
    /// pictures or fonts; this form does (D-028), and compares an LF save with a CRLF save (AC-16, D-023).
    /// </summary>
    /// <param name="pdf">The complete PDF file bytes.</param>
    /// <returns>The objects text, with LF line ends.</returns>
    public static string ObjectsText(byte[] pdf)
    {
        var file = PdfInspector.Read(pdf);
        var text = new StringBuilder();
        text.Append("root ").Append(file.Root.ToString(CultureInfo.InvariantCulture)).Append('\n');
        foreach (int number in file.ObjectNumbers)
        {
            var dictionary = file.DictionaryText(number).Replace("\r\n", "\n", StringComparison.Ordinal);
            text.Append("obj ").Append(number.ToString(CultureInfo.InvariantCulture)).Append('\n')
                .Append(LengthPattern.Replace(dictionary, "/Length *").Trim('\n')).Append('\n');
            if (!file.HasStream(number)) continue;

            var data = file.StreamData(number);
            if (data.All(b => b == (byte)'\n' || (b >= 0x20 && b < 0x7F)))
            {
                text.Append("text ").Append(data.Length.ToString(CultureInfo.InvariantCulture)).Append('\n');
                foreach (var line in Encoding.ASCII.GetString(data).Split('\n')) text.Append("| ").Append(line).Append('\n');
            }
            else
            {
                text.Append("hex ").Append(data.Length.ToString(CultureInfo.InvariantCulture)).Append('\n');
                for (int i = 0; i < data.Length; i += HexBytesPerLine)
                    text.Append(Convert.ToHexString(data, i, Math.Min(HexBytesPerLine, data.Length - i))).Append('\n');
            }
        }
        return text.ToString();
    }


    /// <summary>
    /// Returns the golden file path for <paramref name="name"/>. The library writes the platform line ending,
    /// so each line-ending flavor has its own file.
    /// </summary>
    /// <param name="name">The golden document's name.</param>
    /// <returns>The path for this platform's line ending.</returns>
    public static string PathFor(string name)
    {
        var lineEnding = Environment.NewLine == "\r\n" ? "crlf" : "lf";
        return Path.Combine(ProjectDirectory(), "Golden", $"{name}.{lineEnding}.pdf");
    }


    /// <summary>
    /// Returns the objects golden file for <paramref name="name"/>, with its line ends read as LF whatever Git wrote,
    /// or null when it does not exist.
    /// </summary>
    /// <param name="name">The golden document's name.</param>
    /// <returns>The golden text, or null.</returns>
    public static string? ReadObjects(string name)
    {
        var path = ObjectsPathFor(name);
        return File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8).Replace("\r\n", "\n", StringComparison.Ordinal) : null;
    }


    #endregion

    #region Private Methods

    private static void Capture(string path, byte[] bytes)
    {
        if (Environment.GetEnvironmentVariable(CaptureVariable) != "1" || File.Exists(path))
            return;

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, bytes);
    }

    private static string ProjectDirectory([CallerFilePath] string sourcePath = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(sourcePath)!, ".."));

    #endregion

    #endregion
}
