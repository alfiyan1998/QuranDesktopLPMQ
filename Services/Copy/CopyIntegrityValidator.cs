using QuranKemenag.Models;
using System.Collections.Generic;
using System.Text;

namespace QuranKemenag.Services.Copy;

/// <summary>
/// Memeriksa bahwa daftar ayat HASIL QUERY persis sama dengan rentang yang
/// diminta, berdasarkan jumlah ayat resmi (QuranCanon). Fungsi murni,
/// tanpa database dan tanpa UI, sehingga mudah diuji.
/// </summary>
public static class CopyIntegrityValidator
{
    /// <summary>
    /// Rentang harus sudah dinormalisasi (awal tidak setelah akhir).
    /// Melempar <see cref="CopyDataException"/> bila ada masalah.
    /// </summary>
    /// <param name="ayats">Hasil query, urutan sebagaimana dari database.</param>
    /// <param name="requireGlyph">
    /// True untuk Handwritten: teks tidak boleh kosong dan kode font harus ada.
    /// Tidak ada pengganti Unicode.
    /// </param>
    public static void Validate(
        IReadOnlyList<Ayat> ayats,
        int fromSurah,
        int fromAyat,
        int toSurah,
        int toAyat,
        bool requireGlyph)
    {
        ValidateRange(fromSurah, fromAyat, toSurah, toAyat);

        int index = 0;
        var missing = new List<string>();
        var badGlyph = new List<string>();

        for (int surah = fromSurah; surah <= toSurah; surah++)
        {
            int first = surah == fromSurah ? fromAyat : 1;
            int last = surah == toSurah ? toAyat : QuranCanon.GetAyatCount(surah);

            for (int ayat = first; ayat <= last; ayat++)
            {
                if (index >= ayats.Count)
                {
                    missing.Add($"{surah}:{ayat}");
                    continue;
                }

                var item = ayats[index];

                if (item.Surah == surah && item.AyatNumber == ayat)
                {
                    if (requireGlyph &&
                        (string.IsNullOrWhiteSpace(item.Teks) || item.KodeFont <= 0))
                    {
                        badGlyph.Add($"{surah}:{ayat}");
                    }
                    else if (!requireGlyph && string.IsNullOrWhiteSpace(item.Teks))
                    {
                        missing.Add($"{surah}:{ayat}");
                    }

                    index++;
                }
                else if (Compare(item.Surah, item.AyatNumber, surah, ayat) < 0)
                {
                    // Item sebelum posisi yang diharapkan: duplikat atau urutan salah.
                    throw new CopyDataException(
                        $"Data ayat tidak berurutan atau ganda di sekitar " +
                        $"{item.Surah}:{item.AyatNumber}. Kutipan dibatalkan.");
                }
                else
                {
                    // Item berada SETELAH posisi yang diharapkan: ayat ini hilang.
                    missing.Add($"{surah}:{ayat}");
                }
            }
        }

        if (index < ayats.Count)
        {
            var extra = ayats[index];

            throw new CopyDataException(
                $"Data berisi ayat di luar rentang ({extra.Surah}:{extra.AyatNumber}). " +
                "Kutipan dibatalkan.");
        }

        if (badGlyph.Count > 0)
        {
            throw new CopyDataException(
                "Tulisan tangan (Handwritten) belum tersedia untuk ayat " +
                Summarize(badGlyph) +
                ". Kutipan dibatalkan; gunakan Computer Font atau pilih rentang lain.");
        }

        if (missing.Count > 0)
        {
            throw new CopyDataException(
                "Ayat tidak ditemukan di database: " +
                Summarize(missing) +
                ". Kutipan dibatalkan agar hasil tidak parsial.");
        }
    }

    /// <summary>Memeriksa rentang terhadap jumlah ayat resmi.</summary>
    public static void ValidateRange(
        int fromSurah,
        int fromAyat,
        int toSurah,
        int toAyat)
    {
        CheckPoint(fromSurah, fromAyat, "awal");
        CheckPoint(toSurah, toAyat, "akhir");

        if (Compare(fromSurah, fromAyat, toSurah, toAyat) > 0)
        {
            throw new CopyDataException(
                "Ayat akhir tidak boleh berada sebelum ayat awal.");
        }
    }

    private static void CheckPoint(int surah, int ayat, string label)
    {
        if (surah < 1 || surah > QuranCanon.SurahCount)
        {
            throw new CopyDataException(
                $"Surah {label} ({surah}) tidak valid.");
        }

        if (ayat < 1 || ayat > QuranCanon.GetAyatCount(surah))
        {
            throw new CopyDataException(
                $"Ayat {label} ({surah}:{ayat}) tidak valid. " +
                $"Surah {surah} memiliki {QuranCanon.GetAyatCount(surah)} ayat.");
        }
    }

    private static int Compare(int surahA, int ayatA, int surahB, int ayatB) =>
        surahA != surahB ? surahA.CompareTo(surahB) : ayatA.CompareTo(ayatB);

    private static string Summarize(List<string> items)
    {
        const int Max = 8;

        var sb = new StringBuilder();

        for (int i = 0; i < items.Count && i < Max; i++)
        {
            if (i > 0)
                sb.Append(", ");

            sb.Append(items[i]);
        }

        if (items.Count > Max)
            sb.Append($" (+{items.Count - Max} lainnya)");

        return sb.ToString();
    }
}
