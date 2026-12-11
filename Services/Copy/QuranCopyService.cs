using QuranKemenag.Models;
using QuranKemenag.Models.Copy;
using QuranKemenag.Repositories;
using QuranKemenag.Services.Text;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace QuranKemenag.Services.Copy;

/// <summary>
/// Mengambil data ayat untuk fitur Copy/Kutip.
///
/// Prinsip:
/// - Seluruh rentang (termasuk lintas surah) diambil dengan SATU query per
///   database, BUKAN per ayat dan bukan per surah.
/// - Handwritten: teks glyph dan kode_font TIAP AYAT dibaca dari
///   msi_simbol.db, lalu diproses SymbolTextProcessor (aturan yang sama
///   dengan Reader). Tidak ada pengganti Unicode.
/// - Tidak memakai ReaderContext, jadi mode Reader yang sedang tampil di
///   layar tidak pernah diubah selama proses kutipan.
/// - Hasil divalidasi terhadap jumlah ayat resmi sebelum dikembalikan.
///   Data parsial tidak pernah dikembalikan; yang ada hanya hasil lengkap
///   atau <see cref="CopyDataException"/>.
/// </summary>
public sealed class QuranCopyService
{
    private readonly IQuranRepository _quranRepository;
    private readonly ISymbolRepository _symbolRepository;
    private readonly ISymbolTextProcessor _symbolProcessor;
    private readonly ITranslationRepository _translationRepository;
    private readonly ITransliterationRepository _transliterationRepository;

    public QuranCopyService(
        IQuranRepository quranRepository,
        ISymbolRepository symbolRepository,
        ISymbolTextProcessor symbolProcessor,
        ITranslationRepository translationRepository,
        ITransliterationRepository transliterationRepository)
    {
        _quranRepository =
            quranRepository ?? throw new ArgumentNullException(nameof(quranRepository));

        _symbolRepository =
            symbolRepository ?? throw new ArgumentNullException(nameof(symbolRepository));

        _symbolProcessor =
            symbolProcessor ?? throw new ArgumentNullException(nameof(symbolProcessor));

        _translationRepository =
            translationRepository ?? throw new ArgumentNullException(nameof(translationRepository));

        _transliterationRepository =
            transliterationRepository ?? throw new ArgumentNullException(nameof(transliterationRepository));
    }

    /// <summary>
    /// Mengambil rentang ayat untuk kebutuhan Copy.
    ///
    /// Contoh: Yasin 1 -> Yasin 83 = satu query ke tiap database
    /// (Quran/Symbol, terjemahan, transliterasi), bukan 83 query.
    ///
    /// Rentang terbalik dinormalisasi otomatis.
    /// </summary>
    /// <exception cref="CopyDataException">
    /// Rentang tidak valid, ayat hilang/ganda/tidak berurutan, atau glyph
    /// Handwritten belum tersedia.
    /// </exception>
    public async Task<IReadOnlyList<Ayat>> GetRangeAsync(
    int fromSurah,
    int fromAyah,
    int toSurah,
    int toAyah,
    ArabicCopyFont font,
    CancellationToken cancellationToken = default,
    IProgress<int>? progress = null)
    {
        // 1. Normalisasi rentang terbalik.
        if (fromSurah > toSurah ||
            (fromSurah == toSurah && fromAyah > toAyah))
        {
            (fromSurah, toSurah) = (toSurah, fromSurah);
            (fromAyah, toAyah) = (toAyah, fromAyah);
        }

        // 2. Validasi rentang terhadap jumlah ayat resmi (sebelum menyentuh DB).
        CopyIntegrityValidator.ValidateRange(
            fromSurah, fromAyah, toSurah, toAyah);

        cancellationToken.ThrowIfCancellationRequested();

        bool handwritten = font == ArabicCopyFont.Handwritten;

        var stopwatch = Stopwatch.StartNew();

        // 3. Ambil semua data sekaligus. Keempat sumber berbeda file DB dan
        //    memakai koneksi masing-masing, jadi aman dijalankan bersamaan.
        //    Unicode selalu diambil: sumber Arab (mode Unicode) atau sumber
        //    Isyarat (mode Handwritten).
        var unicodeTask =
            _quranRepository.GetAyatByRangeAsync(
                fromSurah, fromAyah, toSurah, toAyah);

        var symbolTask =
            handwritten
                ? _symbolRepository.GetAyatByRangeAsync(
                    fromSurah, fromAyah, toSurah, toAyah)
                : Task.FromResult<IReadOnlyList<AyatSymbol>>(
                    Array.Empty<AyatSymbol>());

        var translationTask =
            _translationRepository.GetTranslationsByRangeAsync(
                fromSurah, fromAyah, toSurah, toAyah);

        var transliterationTask =
            _transliterationRepository.GetByRangeAsync(
                fromSurah, fromAyah, toSurah, toAyah);

        // Pantau penyelesaian setiap query database.
        int completedQueries = 0;

        void ReportQueryProgress()
        {
            completedQueries++;

            int percentage = 10 + (completedQueries * 40 / 4);

            progress?.Report(percentage);

            Debug.WriteLine(
                $"[COPY PROGRESS] Query selesai: " +
                $"{completedQueries}/4 ({percentage}%)");
        }


        // Daftar task database yang benar-benar digunakan.
        List<Task> queryTasks = new()
{
    unicodeTask,
    translationTask,
    transliterationTask
};

        // Data simbol hanya diperlukan untuk font Handwritten.
        if (handwritten)
        {
            queryTasks.Add(symbolTask);
        }

        // Pantau penyelesaian setiap query.
        while (queryTasks.Any(task => !task.IsCompleted))
        {
            var completedTask = await Task.WhenAny(
                queryTasks.Where(task => !task.IsCompleted));

            await completedTask.ConfigureAwait(false);

            completedQueries++;

            int percentage = 10 +
                (completedQueries * 40 / queryTasks.Count);

            progress?.Report(percentage);

            Debug.WriteLine(
                $"[COPY PROGRESS] Query selesai: " +
                $"{completedQueries}/{queryTasks.Count} ({percentage}%)");
        }

        // Pastikan seluruh task selesai dengan sukses.
        await Task.WhenAll(queryTasks).ConfigureAwait(false);


        long fetchMs = stopwatch.ElapsedMilliseconds;

        cancellationToken.ThrowIfCancellationRequested();

        var unicode = unicodeTask.Result;

        // 4. Sumber Arab.
        //    Unicode    : baris dari quran.kemenag apa adanya.
        //    Handwritten: baris dari msi_simbol.db (glyph + kode_font tiap
        //                 ayat) diproses SymbolTextProcessor; Isyarat
        //                 dilengkapi dari quran.kemenag. Ayat yang tidak ada
        //                 di msi_simbol.db TIDAK ditambah dari Unicode.
        List<Ayat> ayats;

        if (handwritten)
        {
            ayats = _symbolProcessor
                .Process(symbolTask.Result)
                .ToList();

            var isyaratByAyat =
                new Dictionary<(int, int), string>(unicode.Count);

            foreach (var u in unicode)
                isyaratByAyat[(u.Surah, u.AyatNumber)] = u.Isyarat ?? string.Empty;

            foreach (var a in ayats)
            {
                a.Isyarat =
                    isyaratByAyat.TryGetValue((a.Surah, a.AyatNumber), out var isyarat)
                        ? isyarat
                        : string.Empty;
            }
        }
        else
        {
            ayats = unicode.ToList();
        }

        // 5. Validasi kelengkapan SEBELUM digabung dan diformat.
        CopyIntegrityValidator.Validate(
            ayats,
            fromSurah,
            fromAyah,
            toSurah,
            toAyah,
            requireGlyph: handwritten);

        // 6. Gabungkan terjemahan dan transliterasi lewat Dictionary
        //    (terjemahan yang tidak ada TIDAK dianggap ayat hilang).
        var translationByAyat =
            new Dictionary<(int, int), Translation>(translationTask.Result.Count);

        foreach (var t in translationTask.Result)
            translationByAyat[(t.Sura, t.Aya)] = t;

        var transliterationByAyat =
            new Dictionary<(int, int), string>(transliterationTask.Result.Count);

        foreach (var t in transliterationTask.Result)
            transliterationByAyat[(t.Surah, t.Ayat)] = t.Teks;

        foreach (var ayat in ayats)
        {
            var key = (ayat.Surah, ayat.AyatNumber);

            ayat.Transliterasi =
                transliterationByAyat.TryGetValue(key, out var latin)
                    ? latin
                    : string.Empty;

            if (translationByAyat.TryGetValue(key, out var translation))
            {
                ayat.Terjemahan = translation.Text;
                ayat.NoFn = translation.NoFn;
                ayat.TextFn = translation.TextFn ?? string.Empty;
            }
            else
            {
                ayat.Terjemahan = string.Empty;
                ayat.NoFn = null;
                ayat.TextFn = string.Empty;
            }
        }

#if DEBUG
        Debug.WriteLine(
            $"[COPY DATA] {fromSurah}:{fromAyah}-{toSurah}:{toAyah} " +
            $"ayat={ayats.Count} font={font} " +
            $"fetch={fetchMs}ms total={stopwatch.ElapsedMilliseconds}ms");
#endif

        return ayats;
    }
}
