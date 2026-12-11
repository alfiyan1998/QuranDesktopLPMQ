using QuranKemenag.Models;

namespace QuranKemenag.Repositories;

/// <summary>
/// Repository untuk mengambil data transliterasi Latin Al-Qur'an.
/// Bentuknya meniru <see cref="ITranslationRepository"/>.
/// </summary>
public interface ITransliterationRepository
{
    /// <summary>
    /// Mengambil seluruh transliterasi untuk satu surah,
    /// diurutkan berdasarkan nomor ayat.
    /// Dipakai oleh Mode Per Ayat (per surah) dan Per Juz (dipanggil per surah).
    /// </summary>
    Task<IReadOnlyList<Transliteration>> GetBySurahAsync(int surahNumber);

    /// <summary>
    /// Mengambil transliterasi pada rentang (lintas surah) dengan SATU query,
    /// diurutkan surah lalu ayat.
    /// </summary>
    Task<IReadOnlyList<Transliteration>> GetByRangeAsync(
        int fromSurah, int fromAyat, int toSurah, int toAyat);
}