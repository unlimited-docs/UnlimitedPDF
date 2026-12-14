namespace UnlimitedPDF.Models.Internal.Drawing;

/// <summary>
/// A stream object the drawing surface writes (a soft-mask group or a tiling pattern), Flate-compressed when the
/// save compresses streams (WR-042). It is written as bytes, like every other stream object.
/// </summary>
internal sealed class DrawingStreamObject : PdfStreamObject
{
    #region Fields and Constants

    private readonly byte[] _data;
    private readonly string _entries;

    #endregion

    #region Constructors and Finalizers

    /// <param name="objectNumber">The object number.</param>
    /// <param name="dictionary">The stream dictionary without <c>/Length</c> and <c>/Filter</c>, from <c>&lt;&lt;</c>
    /// to <c>&gt;&gt;</c>.</param>
    /// <param name="data">The unencoded stream data.</param>
    public DrawingStreamObject(int objectNumber, string dictionary, byte[] data)
        : base(objectNumber, string.Empty)
    {
        // The entries between the brackets; the length and filter are added after them.
        _entries = dictionary.Substring(2, dictionary.Length - 4).Trim();
        _data = data;
        SetData(data, compress: false);
    }

    #endregion

    #region Methods

    #region Public Methods

    /// <summary>
    /// Stores the data compressed or not, for this save (WR-042).
    /// </summary>
    public void ApplyCompression(bool compress) => SetData(_data, compress);

    #endregion

    #region Internal Methods

    internal override string GetStreamDictionary()
    {
        var length = StreamData.Length.ToString(CultureInfo.InvariantCulture);
        return IsFlateEncoded
            ? $"<< {_entries} /Length {length} /Filter {FlateEncoder.FilterName} >>"
            : $"<< {_entries} /Length {length} >>";
    }

    #endregion

    #endregion
}
