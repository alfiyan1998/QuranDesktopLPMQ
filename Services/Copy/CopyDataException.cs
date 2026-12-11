namespace QuranKemenag.Services.Copy;

/// <summary>
/// Data kutipan tidak lengkap atau tidak valid. Pesannya sudah
/// ditulis untuk pengguna dan boleh ditampilkan apa adanya.
/// </summary>
public sealed class CopyDataException : Exception
{
    public CopyDataException(string message)
        : base(message)
    {
    }
}
