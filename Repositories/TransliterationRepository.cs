using Dapper;
using QuranKemenag.Models;
using QuranKemenag.Services;

namespace QuranKemenag.Repositories;

/// <summary>
/// Membaca database Transliterasi.db (tabel "transliterasi").
/// </summary>
public sealed class TransliterationRepository : ITransliterationRepository
{
    private readonly DatabaseService _databaseService;

    public TransliterationRepository(DatabaseService databaseService)
    {
        _databaseService = databaseService
            ?? throw new ArgumentNullException(nameof(databaseService));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Transliteration>> GetByRangeAsync(
        int fromSurah, int fromAyat, int toSurah, int toAyat)
    {
        const string sql = """
            SELECT
                id    AS Id,
                surah AS Surah,
                ayat  AS Ayat,
                juz   AS Juz,
                teks  AS Teks
            FROM transliterasi
            WHERE (surah > @FromSurah OR (surah = @FromSurah AND ayat >= @FromAyat))
              AND (surah < @ToSurah   OR (surah = @ToSurah   AND ayat <= @ToAyat))
            ORDER BY surah ASC, ayat ASC;
            """;

        await using var connection =
            await _databaseService
                .OpenConnectionAsync(DatabaseType.Transliteration)
                .ConfigureAwait(false);

        var rows = await connection
            .QueryAsync<Transliteration>(
                sql,
                new { FromSurah = fromSurah, FromAyat = fromAyat, ToSurah = toSurah, ToAyat = toAyat })
            .ConfigureAwait(false);

        return rows.ToList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Transliteration>> GetBySurahAsync(int surahNumber)
    {
        // "AS ..." menyamakan nama kolom database (huruf kecil)
        // dengan nama properti C# (Dapper mencocokkan berdasarkan nama).
        const string sql = """
            SELECT
                id    AS Id,
                surah AS Surah,
                ayat  AS Ayat,
                juz   AS Juz,
                teks  AS Teks
            FROM transliterasi
            WHERE surah = @SurahNumber
            ORDER BY ayat ASC;
            """;

        await using var connection =
            await _databaseService
                .OpenConnectionAsync(DatabaseType.Transliteration)
                .ConfigureAwait(false);

        var rows = await connection
            .QueryAsync<Transliteration>(sql, new { SurahNumber = surahNumber })
            .ConfigureAwait(false);

        return rows.ToList();
    }
}