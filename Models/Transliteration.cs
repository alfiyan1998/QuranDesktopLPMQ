namespace QuranKemenag.Models;

/// <summary>
/// Data transliterasi (tulisan Latin dari bacaan Arab) untuk SATU ayat.
/// Sumber: tabel "transliterasi" pada Database\Transliterasi.db.
///
/// Pola ini sengaja sama dengan <see cref="Translation"/> (terjemahan),
/// supaya programmer berikutnya mudah memahaminya.
/// </summary>
public sealed class Transliteration
{
    /// <summary>ID record pada database (urutan 1..6236).</summary>
    public int Id { get; set; }

    /// <summary>Nomor surah (1..114).</summary>
    public int Surah { get; set; }

    /// <summary>Nomor ayat di dalam surah.</summary>
    public int Ayat { get; set; }

    /// <summary>Nomor juz (1..30).</summary>
    public int Juz { get; set; }

    /// <summary>
    /// Teks transliterasi Latin. Contoh: "Al-ḥamdu lillāhi rabbil-‘ālamīn(a)."
    /// Memakai huruf diakritik (ā ī ū ḥ ṣ ḍ ṭ ẓ ż ṡ ‘), jadi font yang dipakai
    /// untuk menampilkannya harus mendukung karakter tersebut
    /// (Calibri / Segoe UI mendukung).
    /// </summary>
    public string Teks { get; set; } = string.Empty;
}