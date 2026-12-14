using System.IO.Compression;

namespace UnlimitedPDF.Models.Internal.Imaging;

/// <summary>
/// Stores caller pixels as a Flate-compressed RGB image with an 8-bit soft mask when some pixel is not opaque
/// (WR-043). Identical pixels give identical data, so they are stored once per document.
/// </summary>
internal static class RawPixels
{
    #region Methods

    #region Public Methods

    /// <summary>
    /// Encodes <paramref name="rgba"/> (already checked to hold width x height x 4 bytes).
    /// </summary>
    public static PdfImageData Encode(byte[] rgba, int width, int height)
    {
        bool hasAlpha = false;
        for (long i = 3; i < rgba.LongLength; i += 4)
        {
            if (rgba[i] != 255)
            {
                hasAlpha = true;
                break;
            }
        }

        using var colorOutput = new MemoryStream();
        using var alphaOutput = new MemoryStream();
        using (var color = new ZLibStream(colorOutput, CompressionLevel.Optimal, leaveOpen: true))
        using (var alpha = new ZLibStream(alphaOutput, CompressionLevel.Optimal, leaveOpen: true))
        {
            var row = new byte[width * 3];
            var alphaRow = new byte[width];
            for (int y = 0; y < height; y++)
            {
                long start = (long)y * width * 4;
                for (int x = 0; x < width; x++)
                {
                    long p = start + x * 4L;
                    row[x * 3] = rgba[p];
                    row[x * 3 + 1] = rgba[p + 1];
                    row[x * 3 + 2] = rgba[p + 2];
                    alphaRow[x] = rgba[p + 3];
                }
                color.Write(row, 0, row.Length);
                if (hasAlpha) alpha.Write(alphaRow, 0, alphaRow.Length);
            }
        }

        PdfImageData? mask = hasAlpha
            ? new PdfImageData(width, height, Entries(width, height, "/DeviceGray"), alphaOutput.ToArray(), null, null)
            : null;
        return new PdfImageData(width, height, Entries(width, height, "/DeviceRGB"), colorOutput.ToArray(), null, null, mask);
    }

    #endregion

    #region Private Methods

    private static List<string> Entries(int width, int height, string colorSpace) => new()
    {
        $"/Width {width}",
        $"/Height {height}",
        $"/ColorSpace {colorSpace}",
        "/BitsPerComponent 8",
        "/Filter /FlateDecode"
    };

    #endregion

    #endregion
}
