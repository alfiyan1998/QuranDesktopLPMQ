namespace QuranKemenag.Models.Copy;

/// <summary>
/// Hasil pengiriman ke satu tujuan (Word / PowerPoint).
/// Tidak ada "sukses diam-diam": kegagalan selalu membawa pesan.
/// </summary>
public sealed class CopyOutputResult
{
    public bool Success { get; private init; }

    public string ErrorMessage { get; private init; } = string.Empty;

    public TimeSpan Duration { get; init; }

    public static CopyOutputResult Ok(TimeSpan duration) =>
        new() { Success = true, Duration = duration };

    public static CopyOutputResult Fail(string message, TimeSpan duration = default) =>
        new() { Success = false, ErrorMessage = message, Duration = duration };
}
