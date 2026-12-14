using System.Buffers.Binary;

namespace UnlimitedPDF.Tests.Support;

/// <summary>
/// Builds a font collection (<c>.ttc</c> or <c>.otc</c>) from single fonts in test code (PR-011): the collection
/// header, then each font with its table offsets moved to count from the collection's start.
/// </summary>
internal static class FontCollectionBuilder
{
    #region Methods

    #region Public Methods

    public static byte[] Build(params byte[][] fonts)
    {
        int header = 12 + 4 * fonts.Length;
        var bases = new int[fonts.Length];
        int at = Align(header);
        for (int i = 0; i < fonts.Length; i++)
        {
            bases[i] = at;
            at = Align(at + fonts[i].Length);
        }

        var data = new byte[at];
        Encoding.ASCII.GetBytes("ttcf").CopyTo(data, 0);
        BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(4), 0x00010000);
        BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(8), (uint)fonts.Length);
        for (int i = 0; i < fonts.Length; i++)
        {
            BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(12 + 4 * i), (uint)bases[i]);
            fonts[i].CopyTo(data, bases[i]);
            int tables = BinaryPrimitives.ReadUInt16BigEndian(fonts[i].AsSpan(4));
            for (int t = 0; t < tables; t++)
            {
                var offset = data.AsSpan(bases[i] + 12 + 16 * t + 8, 4);
                BinaryPrimitives.WriteUInt32BigEndian(offset, BinaryPrimitives.ReadUInt32BigEndian(offset) + (uint)bases[i]);
            }
        }
        return data;
    }

    #endregion

    #region Private Methods

    private static int Align(int value) => (value + 3) & ~3;

    #endregion

    #endregion
}
