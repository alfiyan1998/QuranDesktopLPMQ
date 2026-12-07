namespace QuranKemenag.Models.Copy;

public enum CopyBlockType
{
    Arabic,
    Translation,
    Transliteration,
    SignLanguage,
    Footnote,
    SurahInfo,
    Separator
}

public sealed class CopyBlock
{
    public string Text { get; set; } = string.Empty;

    public CopyBlockType Type { get; set; }

    /// <summary>
    /// Font yang digunakan untuk block ini.
    /// Hanya relevan untuk target yang mendukung formatting,
    /// seperti Word dan PowerPoint.
    /// </summary>
    public string? FontFamily { get; set; }

    public double FontSize { get; set; }

    public bool IsRightToLeft { get; set; }

    /// <summary>
    /// BARU: penanda di kolom kiri blok (saat ini: nomor ayat pada blok
    /// Terjemahan). Dipakai Word/PowerPoint; jenis salinan lain
    /// (misalnya tombol Salin) mengabaikannya.
    /// </summary>
    public string? Marker { get; set; }

    /// <summary>
    /// True = blok ini DISAMBUNG ke blok berikutnya dalam paragraf yang
    /// sama (hanya dipisah spasi, tanpa paragraf baru).
    /// Dipakai agar ayat-ayat Arab tampil mengalir dalam satu paragraf
    /// (gaya mushaf) pada mode tanpa selang-seling.
    /// Word/PowerPoint: jika true, tulis spasi, bukan paragraf baru.
    /// </summary>
    public bool JoinWithNext { get; set; }
}