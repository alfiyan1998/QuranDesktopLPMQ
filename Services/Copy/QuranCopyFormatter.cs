using QuranKemenag.Helpers;
using QuranKemenag.Models;
using QuranKemenag.Models.Copy;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;   // BARU: untuk mencari penanda catatan kaki "N)"

namespace QuranKemenag.Services.Copy;

/// <summary>
/// Mengubah kumpulan ayat menjadi teks siap copy.
///
/// Formatter TIDAK mengetahui database.
/// Formatter hanya menerima data Ayat + CopyOptions
/// kemudian menghasilkan string.
/// </summary>
public sealed class QuranCopyFormatter
{
    private const string OpenParenthesis = "﴿";
    private const string CloseParenthesis = "﴾";

    /// <summary>
    /// Format seluruh ayat menjadi satu string.
    /// </summary>
    /// sebelum selang seling
    //public string Format(
    //    IReadOnlyList<Ayat> ayats,
    //    CopyOptions options,
    //    IReadOnlyDictionary<int, string>? surahNames = null)
    // SEBELUM: public string Format(
    // SESUDAH:
    private string FormatSequential(
        IReadOnlyList<Ayat> ayats,
        CopyOptions options,
        IReadOnlyDictionary<int, string>? surahNames = null)
    {
        if (ayats is null || ayats.Count == 0)
            return string.Empty;

        if (options is null)
            throw new ArgumentNullException(nameof(options));

        var output = new StringBuilder();

        int? previousSurah = null;

        foreach (var ayat in ayats)
        {
            // -----------------------------------------------------
            // Jika berganti surah
            // -----------------------------------------------------

            bool isNewSurah =
                previousSurah.HasValue &&
                previousSurah.Value != ayat.Surah;

            if (isNewSurah)
            {
                AppendNewSurahSeparator(
                    output,
                    ayat,
                    options,
                    surahNames);
            }

            // -----------------------------------------------------
            // Format satu ayat
            // -----------------------------------------------------

            AppendAyat(
                output,
                ayat,
                options,
                surahNames);

            previousSurah = ayat.Surah;
        }

        return output
            .ToString()
            .Trim();
    }

    // =============================================================
    // PENGATUR URUTAN: BIASA (DIKELOMPOKKAN) vs SELANG-SELING
    //
    // Tidak dicentang  : semua Arab -> semua terjemahan -> semua isyarat
    // Dicentang        : per ayat (Arab, terjemahan, Arab, terjemahan, ...)
    //
    // Satu ayat saja (Ayat saat ini) selalu sama, jadi langsung per ayat.
    // Cara kerja: formatter per-ayat (Sequential) dipanggil beberapa kali,
    // satu kali untuk tiap jenis konten, lalu hasilnya disambung.
    // =============================================================

    private static bool ShouldGroupBySection(
        IReadOnlyList<Ayat> ayats,
        CopyOptions options)
    {
        return !options.AlternateContent && ayats.Count > 1;
    }

    /// <summary>
    /// Memecah opsi menjadi beberapa "bagian": Arab, Terjemahan, Isyarat.
    /// Label Surah:ayat hanya dipasang di bagian PERTAMA supaya tidak
    /// muncul berulang.
    /// </summary>
    private static List<CopyOptions> BuildSectionOptions(CopyOptions o)
    {
        var list = new List<CopyOptions>();
        bool first = true;

        if (o.IncludeArabic)
        {
            list.Add(CloneOptions(o, true, false, false, o.AddSurahAyah && first));
            first = false;
        }

        if (o.IncludeSignLanguage)
        {
            list.Add(CloneOptions(o, false, false, true, o.AddSurahAyah && first));
            first = false;
        }

        // BARU: Transliterasi (Latin) berada SETELAH Arab dan SEBELUM
        // Terjemahan, sama dengan urutan di layar baca.
        if (o.IncludeTransliteration)
        {
            list.Add(CloneOptions(
                o, false, false, false, o.AddSurahAyah && first,
                transliteration: true));
            first = false;
        }

        if (o.IncludeTranslation)
        {
            list.Add(CloneOptions(o, false, true, false, o.AddSurahAyah && first));
            first = false;
        }

        

        return list;
    }

    private static CopyOptions CloneOptions(
        CopyOptions o,
        bool arabic,
        bool translation,
        bool signLanguage,
        bool surahAyah,

         // BARU: dulu nilai ini disalin dari "o", akibatnya transliterasi
         // ikut muncul di SETIAP bagian. Sekarang hanya bagian yang
         // memintanya (transliteration: true) yang menyalakan.
        bool transliteration = false)
    {
        return new CopyOptions
        {
            IncludeArabic = arabic,
            IncludeTranslation = translation,
            // BARU: pakai parameter "transliteration", bukan disalin dari "o".
            // Hanya bagian Transliterasi yang memanggil dengan nilai true.
            IncludeTransliteration = transliteration,
            IncludeSignLanguage = signLanguage,
            ArabicFont = o.ArabicFont,
            AddParentheses = o.AddParentheses,
            AlternateContent = false,
            AddAyahNumber = o.AddAyahNumber,
            AddSurahAyah = surahAyah,
            Target = o.Target
        };
    }

    /// <summary>
    /// Format seluruh ayat menjadi satu string.
    /// </summary>
    public string Format(
        IReadOnlyList<Ayat> ayats,
        CopyOptions options,
        IReadOnlyDictionary<int, string>? surahNames = null)
    {
        if (ayats is null || ayats.Count == 0)
            return string.Empty;

        if (options is null)
            throw new ArgumentNullException(nameof(options));

        if (!ShouldGroupBySection(ayats, options))
            return FormatSequential(ayats, options, surahNames);

        var sections = new List<string>();

        foreach (var sectionOptions in BuildSectionOptions(options))
        {
            var text = FormatSequential(ayats, sectionOptions, surahNames);

            if (!string.IsNullOrWhiteSpace(text))
                sections.Add(text);
        }

        return string.Join(
            Environment.NewLine + Environment.NewLine,
            sections);
    }

    /// <summary>
    /// Format ayat menjadi CopyResult (dipakai Word / PowerPoint).
    /// </summary>
    public CopyResult FormatBlocks(
        IReadOnlyList<Ayat> ayats,
        CopyOptions options,
        IReadOnlyDictionary<int, string>? surahNames = null)
    {
        if (ayats is null || ayats.Count == 0)
            return new CopyResult();

        if (options is null)
            throw new ArgumentNullException(nameof(options));

        // REVISI: SELANG-SELING untuk rentang ayat.
        // Per ayat tetap Arab, terjemahan, isyarat, Arab, terjemahan, ...
        // tetapi label Surah:ayat TIDAK lagi di bawah tiap ayat. Label
        // dikumpulkan jadi SATU di akhir tiap surah, misalnya
        // "(Al-Ikhlas/112: 1-4)", sama dengan mode kelompok. Header
        // "[Nama Surah]" juga tidak dipakai (batas surah = label di akhir).
        // Satu ayat saja (Ayat saat ini) tidak berubah.
        if (options.AlternateContent && ayats.Count > 1)
        {
            var alternateOptions =
                CloneOptions(
                    options,
                    options.IncludeArabic,
                    options.IncludeTranslation,
                    options.IncludeSignLanguage,
                    false,
                    // BARU: transliterasi ikut pada mode selang-seling.
                    transliteration: options.IncludeTransliteration);

            // CloneOptions mematikan selang-seling, nyalakan lagi.
            alternateOptions.AlternateContent = true;

            return FormatBlocksBySurah(
                ayats,
                alternateOptions,
                surahNames,
                options.AddSurahAyah);
        }

        if (!ShouldGroupBySection(ayats, options))
            return FormatBlocksSequential(ayats, options, surahNames);

        var result = new CopyResult();

        // REVISI: pada mode kelompok, label Surah:ayat TIDAK lagi per ayat.
        // Setiap bagian (Arab, terjemahan, isyarat) diberi SATU label rentang
        // per surah, misalnya "(An-Nas/114: 1-6)", sehingga batas antar surah
        // dan antar bagian jelas. Header "[Nama Surah]" tidak dipakai lagi.
        bool addLabels = options.AddSurahAyah;

        // BARU: susunan PER SURAH dulu, baru per bagian.
        // Dulu: perulangan luar = bagian (Arab, Isyarat, ...) dan perulangan
        // dalam = surah, sehingga semua surah menyatu di tiap bagian.
        // Sekarang: perulangan luar = surah, perulangan dalam = bagian,
        // jadi tiap surah tampil lengkap sendiri (Arab, Isyarat,
        // Transliterasi, Terjemahan) lalu surah berikutnya.
        var sectionList = BuildSectionOptions(options);

        foreach (var surahGroup in GroupBySurah(ayats))
        {
            foreach (var sectionOptions in sectionList)
            {
                // Label ditangani per surah di bawah, bukan per ayat.
                sectionOptions.AddSurahAyah = false;

                // Bagian yang hanya berisi Arab disambung dalam satu paragraf
                // per surah (gaya mushaf). Terjemahan dan isyarat tetap per
                // ayat.
                bool arabicOnlySection =
                    sectionOptions.IncludeArabic &&
                    !sectionOptions.IncludeTranslation &&
                    !sectionOptions.IncludeTransliteration &&
                    !sectionOptions.IncludeSignLanguage;

                // "surahGroup" berisi ayat SATU surah saja.
                var section = arabicOnlySection
                    ? FormatBlocksArabicInline(surahGroup, sectionOptions, surahNames, addLabels)
                    : FormatBlocksBySurah(surahGroup, sectionOptions, surahNames, addLabels);

                foreach (var block in section.Blocks)
                    result.Blocks.Add(block);
            }
        }

        return result;
    }


    /// <summary>
    /// Format ayat menjadi CopyResult yang mempertahankan
    /// informasi font untuk setiap block.
    /// </summary>
    /// sebelum selang seling 
    //public CopyResult FormatBlocks(
    //    IReadOnlyList<Ayat> ayats,
    //    CopyOptions options,
    //    IReadOnlyDictionary<int, string>? surahNames = null)

    // SEBELUM: public CopyResult FormatBlocks(
    // SESUDAH:


    // =============================================================
    // PEMBANTU UNTUK MODE KELOMPOK
    // =============================================================

    /// <summary>
    /// Mengelompokkan ayat yang berurutan berdasarkan surah.
    /// </summary>
    private static List<List<Ayat>> GroupBySurah(
        IReadOnlyList<Ayat> ayats)
    {
        var groups = new List<List<Ayat>>();

        foreach (var ayat in ayats)
        {
            if (groups.Count == 0 || groups[^1][0].Surah != ayat.Surah)
                groups.Add(new List<Ayat>());

            groups[^1].Add(ayat);
        }

        return groups;
    }

    /// <summary>
    /// Label rentang satu surah, contoh: (An-Nas/114: 1-6).
    /// Jika hanya satu ayat: (An-Nas/114: 3).
    /// </summary>
    private static CopyBlock BuildRangeLabelBlock(
        string surahName,
        int surahNumber,
        int firstAyat,
        int lastAyat)
    {
        string range =
            firstAyat == lastAyat
                ? $"{firstAyat}"
                : $"{firstAyat}-{lastAyat}";

        return new CopyBlock
        {
            Text = $"({surahName}/{surahNumber}: {range})",
            Type = CopyBlockType.SurahInfo,
            FontFamily = null,
            FontSize = 10,
            IsRightToLeft = false
        };
    }

    // =============================================================
    // ARAB DISAMBUNG (satu paragraf per surah)
    // Tiap ayat tetap satu blok (font tulisan tangan bisa berbeda tiap
    // ayat), disambung lewat CopyBlock.JoinWithNext.
    // Tanpa header "[Nama Surah]" dan tanpa Bismillah: batas antar surah
    // ditandai oleh label rentang di bawah tiap paragraf.
    // =============================================================
    private CopyResult FormatBlocksArabicInline(
        IReadOnlyList<Ayat> ayats,
        CopyOptions options,
        IReadOnlyDictionary<int, string>? surahNames,
        bool addLabels)
    {
        var result = new CopyResult();

        foreach (var group in GroupBySurah(ayats))
        {
            var withText = group
                .Where(a => !string.IsNullOrWhiteSpace(a.Teks))
                .ToList();

            for (int i = 0; i < withText.Count; i++)
            {
                var ayat = withText[i];

                result.Blocks.Add(
                    new CopyBlock
                    {
                        Text = BuildArabicText(ayat, options),
                        Type = CopyBlockType.Arabic,
                        FontFamily = GetArabicFontFamily(ayat, options),
                        FontSize = 18,
                        IsRightToLeft = true,

                        // Semua ayat kecuali yang terakhir disambung.
                        JoinWithNext = i < withText.Count - 1
                    });
            }

            if (withText.Count == 0)
                continue;

            if (addLabels)
            {
                result.Blocks.Add(
                    BuildRangeLabelBlock(
                        GetSurahName(group[0].Surah, surahNames),
                        group[0].Surah,
                        withText[0].AyatNumber,
                        withText[^1].AyatNumber));
            }

            result.Blocks.Add(
                new CopyBlock
                {
                    Text = string.Empty,
                    Type = CopyBlockType.Separator
                });
        }

        return result;
    }

    // =============================================================
    // TERJEMAHAN / ISYARAT DIKELOMPOKKAN PER SURAH
    //
    // Tiap ayat tetap satu baris (seperti sebelumnya), tetapi dikelompokkan
    // per surah dan diakhiri satu label rentang "(Surah/no: awal-akhir)"
    // bila addLabels = true. Dengan begitu jelas terjemahan (atau isyarat)
    // ini milik surah mana, dan tiap bagian tidak menyambung dengan
    // bagian berikutnya.
    // =============================================================
    private CopyResult FormatBlocksBySurah(
        IReadOnlyList<Ayat> ayats,
        CopyOptions options,
        IReadOnlyDictionary<int, string>? surahNames,
        bool addLabels)
    {
        var result = new CopyResult();

        foreach (var group in GroupBySurah(ayats))
        {
            // Satu surah saja per panggilan, jadi tidak ada header surah baru.
            var section =
                FormatBlocksSequential(group, options, surahNames);

            bool hasContent =
                section.Blocks.Any(b => b.Type != CopyBlockType.Separator);

            if (!hasContent)
                continue;

            foreach (var block in section.Blocks)
                result.Blocks.Add(block);

            if (addLabels)
            {
                result.Blocks.Add(
                    BuildRangeLabelBlock(
                        GetSurahName(group[0].Surah, surahNames),
                        group[0].Surah,
                        group[0].AyatNumber,
                        group[^1].AyatNumber));
            }

            result.Blocks.Add(
                new CopyBlock
                {
                    Text = string.Empty,
                    Type = CopyBlockType.Separator
                });
        }

        return result;
    }


    private CopyResult FormatBlocksSequential(
            IReadOnlyList<Ayat> ayats,
            CopyOptions options,
            IReadOnlyDictionary<int, string>? surahNames = null)
    {
        if (ayats is null || ayats.Count == 0)
            return new CopyResult();

        if (options is null)
            throw new ArgumentNullException(nameof(options));

        var result = new CopyResult();

        int? previousSurah = null;

        foreach (var ayat in ayats)
        {
            // -----------------------------------------------------
            // Jika berganti surah
            // -----------------------------------------------------

            bool isNewSurah =
                previousSurah.HasValue &&
                previousSurah.Value != ayat.Surah;

            if (isNewSurah)
            {
                AddNewSurahBlocks(
                    result,
                    ayat,
                    options,
                    surahNames);
            }

            // -----------------------------------------------------
            // Format satu ayat
            // -----------------------------------------------------

            AddAyatBlocks(
                result,
                ayat,
                options,
                surahNames);

            previousSurah = ayat.Surah;
        }

        return result;
    }

    private static void AddAyatBlocks(
    CopyResult result,
    Ayat ayat,
    CopyOptions options,
    IReadOnlyDictionary<int, string>? surahNames)
    {
        bool hasArabic =
            options.IncludeArabic &&
            !string.IsNullOrWhiteSpace(ayat.Teks);

        bool hasTranslation =
            options.IncludeTranslation &&
            !string.IsNullOrWhiteSpace(ayat.Terjemahan);

        // BARU: ada transliterasi jika dicentang DAN datanya tidak kosong.
        bool hasTransliteration =
            options.IncludeTransliteration &&
            !string.IsNullOrWhiteSpace(ayat.Transliterasi);

        bool hasSignLanguage =
            options.IncludeSignLanguage &&
            !string.IsNullOrWhiteSpace(ayat.Isyarat);

        // ---------------------------------------------------------
        // SELANG-SELING
        // ---------------------------------------------------------

        if (options.AlternateContent)
        {
            AddAlternateBlocks(
                result,
                ayat,
                options,
                hasArabic,
                hasTransliteration,   // BARU
                hasTranslation,
                hasSignLanguage,
                surahNames);

            return;
        }

        // ---------------------------------------------------------
        // ARAB
        // ---------------------------------------------------------

        if (hasArabic)
        {
            result.Blocks.Add(
                new CopyBlock
                {
                    Text = BuildArabicText(
                        ayat,
                        options),

                    Type = CopyBlockType.Arabic,

                    FontFamily = GetArabicFontFamily(
                        ayat,
                        options),

                    FontSize = 18,

                    IsRightToLeft = true
                });
        }

        // ---------------------------------------------------------
        // BAHASA ISYARAT
        // ---------------------------------------------------------

        if (hasSignLanguage)
        {
            result.Blocks.Add(
                new CopyBlock
                {
                    Text = ayat.Isyarat.Trim(),

                    Type = CopyBlockType.SignLanguage,

                    FontFamily = "LPMQ MSI ISYARAT",

                    FontSize = 18,

                    IsRightToLeft = false
                });
        }


        // ---------------------------------------------------------
        // TRANSLITERASI (BARU)
        // Latin, kiri ke kanan, tepat di bawah Arab.
        // ---------------------------------------------------------

        if (hasTransliteration)
        {
            result.Blocks.Add(
                BuildTransliterationBlock(ayat));
        }

        // ---------------------------------------------------------
        // TERJEMAHAN
        // ---------------------------------------------------------

        if (hasTranslation)
        {
            result.Blocks.Add(
                                new CopyBlock
                                {
                                    // BARU: penanda catatan kaki jadi superskrip.
                                    Text = BuildTranslationText(ayat),

                                    // BARU: nomor ayat untuk kolom kiri (Word/PowerPoint).
                                    Marker = ayat.AyatNumber.ToString(),

                                    Type = CopyBlockType.Translation,

                                    FontFamily = null,

                    FontSize = 11,

                    IsRightToLeft = false
                });

            // Footnote otomatis
            if (!string.IsNullOrWhiteSpace(ayat.TextFn))
            {
                result.Blocks.Add(
                    new CopyBlock
                    {
                        Text = ayat.TextFn.Trim(),

                        Type = CopyBlockType.Footnote,

                        FontFamily = null,

                        FontSize = 10,

                        IsRightToLeft = false
                    });
            }
        }

        

        // ---------------------------------------------------------
        // SURAH : AYAT
        // ---------------------------------------------------------

        if (options.AddSurahAyah)
        {
            string surahName =
                GetSurahName(
                    ayat.Surah,
                    surahNames);

            result.Blocks.Add(
                new CopyBlock
                {
                    Text =
                        $"({surahName}/{ayat.Surah}: {ayat.AyatNumber})",

                    Type = CopyBlockType.SurahInfo,

                    FontFamily = null,

                    FontSize = 10,

                    IsRightToLeft = false
                });
        }

        // Separator antar ayat
        result.Blocks.Add(
            new CopyBlock
            {
                Text = string.Empty,
                Type = CopyBlockType.Separator
            });
    }

    private static string GetArabicFontFamily(
    Ayat ayat,
    CopyOptions options)
    {
        // ---------------------------------------------------------
        // COMPUTER FONT
        // ---------------------------------------------------------

        if (options.ArabicFont == ArabicCopyFont.ComputerFont)
        {
            return "LPMQ Isep Misbah";
        }

        // ---------------------------------------------------------
        // HANDWRITTEN / SYMBOL FONT
        // ---------------------------------------------------------

        if (ayat.KodeFont > 0)
        {
            return $"Lpmq_Hafs_{ayat.KodeFont:00}";
        }

        // ---------------------------------------------------------
        // Fallback
        // ---------------------------------------------------------

        return "LPMQ Isep Misbah";
    }

    // =============================================================
    // AYAT
    // =============================================================

    private static void AppendAyat(
        StringBuilder output,
        Ayat ayat,
        CopyOptions options,
        IReadOnlyDictionary<int, string>? surahNames)
    {
        bool hasArabic =
            options.IncludeArabic &&
            !string.IsNullOrWhiteSpace(ayat.Teks);

        bool hasTranslation =
            options.IncludeTranslation &&
            !string.IsNullOrWhiteSpace(ayat.Terjemahan);

        // BARU: ada transliterasi jika dicentang DAN datanya tidak kosong.
        bool hasTransliteration =
            options.IncludeTransliteration &&
            !string.IsNullOrWhiteSpace(ayat.Transliterasi);

        bool hasSignLanguage =
            options.IncludeSignLanguage &&
            !string.IsNullOrWhiteSpace(ayat.Isyarat);

        // ---------------------------------------------------------
        // SELANG-SELING
        // ---------------------------------------------------------

        if (options.AlternateContent)
        {
            AppendAlternateContent(
                output,
                ayat,
                options,
                hasArabic,
                hasTransliteration,   // BARU:
                hasTranslation,
                hasSignLanguage,
                surahNames);

            return;
        }

        // ---------------------------------------------------------
        // MODE BIASA
        // ---------------------------------------------------------

        if (hasArabic)
        {
            var arabic = BuildArabicText(
                ayat,
                options);

            output.AppendLine(arabic);
        }

        // BARU: transliterasi tepat di bawah Arab.
        if (hasTransliteration)
        {
            AppendTransliteration(
                output,
                ayat);
        }

        if (hasTranslation)
        {
            AppendTranslation(
                output,
                ayat);
        }

        if (hasSignLanguage)
        {
            AppendSignLanguage(
                output,
                ayat);
        }

        AppendSurahAyahIfNeeded(
            output,
            ayat,
            options,
            surahNames);

        output.AppendLine();
    }

    // =============================================================
    // ARAB
    // =============================================================

    private static string BuildArabicText(
    Ayat ayat,
    CopyOptions options)
    {
        string text = ayat.Teks.Trim();

        // Handwritten = karakter pertama berada di area PUA font simbol.
        bool isHandwritten =
            text.Length > 0 &&
            text[0] >= '\uE000' &&
            text[0] <= '\uF8FF';

        // Handwritten: glyph pertama = lingkaran nomor ayat.
        // Tidak dicentang -> buang (hasil polos).
        // Dicentang       -> biarkan, itu nomor dari database.
        if (isHandwritten && !options.AddAyahNumber)
        {
            int cut = text.IndexOfAny(new[] { ' ', '\u00A0' });

            if (cut == 1)
            {
                text = text.Substring(cut + 1).TrimStart();
            }
        }

        // Tanda kurung (handwritten ditata Word kiri-ke-kanan,
        // jadi kurung ditukar supaya menghadap ke dalam)
        if (options.AddParentheses)
        {
            text = isHandwritten
                ? $"{CloseParenthesis} {text} {OpenParenthesis}"
                : $"{OpenParenthesis} {text} {CloseParenthesis}";
        }

        //nomer ayat

        // Angka Arab hanya untuk Computer Font.
        if (options.AddAyahNumber && !isHandwritten)
        {
            string number =
                ArabicNumberHelper.ToArabicNumber(
                    ayat.AyatNumber);

            text += $" {number}";
        }

        return text;
    }


    // =============================================================
    // TEKS TERJEMAHAN DENGAN PENANDA CATATAN KAKI SUPERSKRIP (BARU)
    //
    // Di database, penanda catatan kaki berbentuk "N)" di dalam kalimat
    // (contoh: "Tuhan 1) semesta alam"). Di hasil kutipan, penanda itu
    // diubah menjadi angka superskrip (contoh: "Tuhan¹ semesta alam").
    //
    // Hanya nomor yang MEMANG ada di daftar catatan kaki ayat itu yang
    // diubah, jadi angka lain (misalnya rujukan "QS 3: 7)") tidak ikut.
    // Memakai karakter superskrip Unicode supaya berlaku di semua tujuan
    // (Word, PowerPoint, Salin) tanpa pemformatan khusus.
    // =============================================================

    private static readonly Regex FootnoteMarkerRegex =
        new(@" ?(\d+)\)", RegexOptions.Compiled);

    private static readonly Regex FootnoteLineRegex =
        new(@"^\s*(\d+)\)", RegexOptions.Compiled);

    private static string BuildTranslationText(Ayat ayat)
    {
        string text = ayat.Terjemahan.Trim();

        if (string.IsNullOrWhiteSpace(ayat.TextFn))
            return text;

        // Kumpulkan nomor catatan kaki dari awal tiap baris TextFn
        // (baris dipisah newline), contoh: "1) Allah Swt. ..." -> "1".
        var numbers = new HashSet<string>();

        foreach (var line in ayat.TextFn.Split('\n'))
        {
            var match = FootnoteLineRegex.Match(line);

            if (match.Success)
                numbers.Add(match.Groups[1].Value);
        }

        if (numbers.Count == 0)
            return text;

        // " 1)" atau "1)" -> "¹" (spasi sebelum penanda ikut dibuang).
        return FootnoteMarkerRegex.Replace(
            text,
            m => numbers.Contains(m.Groups[1].Value)
                ? ToSuperscript(m.Groups[1].Value)
                : m.Value);
    }

    private static string ToSuperscript(string digits)
    {
        // Indeks 0..9 = karakter superskrip untuk angka 0..9.
        const string map =
            "\u2070\u00B9\u00B2\u00B3\u2074\u2075\u2076\u2077\u2078\u2079";

        var sb = new StringBuilder(digits.Length);

        foreach (char c in digits)
            sb.Append(c is >= '0' and <= '9' ? map[c - '0'] : c);

        return sb.ToString();
    }

    // =============================================================
    // TRANSLITERASI (BARU)
    //
    // Transliterasi = tulisan Latin dari bacaan Arab, contoh:
    // "Al-ḥamdu lillāhi rabbil-‘ālamīn(a)."
    // Data dari Ayat.Transliterasi (diisi QuranCopyService).
    //
    // Font sengaja NULL: Word/PowerPoint memakai font isi dokumen
    // (sama seperti terjemahan), jadi tidak terpengaruh pilihan font
    // Arab Unicode / Handwritten.
    // =============================================================

    private static CopyBlock BuildTransliterationBlock(Ayat ayat)
    {
        return new CopyBlock
        {
            Text = ayat.Transliterasi.Trim(),

            Type = CopyBlockType.Transliteration,

            FontFamily = null,

            FontSize = 11,

            IsRightToLeft = false
        };
    }

    // BARU: versi TEKS BIASA dari transliterasi. Dipakai AppendAyat dan
    // AppendAlternateContent. Dilewati bila datanya kosong.
    private static void AppendTransliteration(
        StringBuilder output,
        Ayat ayat)
    {
        if (string.IsNullOrWhiteSpace(ayat.Transliterasi))
            return;

        output.AppendLine(
            ayat.Transliterasi.Trim());
    }

    // =============================================================
    // TERJEMAHAN
    // =============================================================

    private static void AppendTranslation(
        StringBuilder output,
        Ayat ayat)
    {
        if (string.IsNullOrWhiteSpace(ayat.Terjemahan))
            return;

        output.AppendLine(
            ayat.Terjemahan.Trim());

        // ---------------------------------------------------------
        // Catatan kaki otomatis
        //
        // Catatan kaki TIDAK mempunyai checkbox sendiri.
        // Jika terjemahan memiliki footnote, ikut disertakan.
        // ---------------------------------------------------------

        if (!string.IsNullOrWhiteSpace(ayat.TextFn))
        {
            output.AppendLine();
            output.AppendLine(
                ayat.TextFn.Trim());
        }

        output.AppendLine();
    }

    // =============================================================
    // ISYARAT
    // =============================================================

    private static void AppendSignLanguage(
        StringBuilder output,
        Ayat ayat)
    {
        output.AppendLine(
            ayat.Isyarat.Trim());

        output.AppendLine();
    }

    // =============================================================
    // SELANG-SELING
    // =============================================================

    private static void AppendAlternateContent(
        StringBuilder output,
        Ayat ayat,
        CopyOptions options,
        bool hasArabic,
        bool hasTransliteration,   // BARU
        bool hasTranslation,
        bool hasSignLanguage,
        IReadOnlyDictionary<int, string>? surahNames)
    {
        if (hasArabic)
        {
            output.AppendLine(
                BuildArabicText(
                    ayat,
                    options));

            output.AppendLine();
        }

        // ---------------------------------------------------------
        // Bahasa Isyarat
        // ---------------------------------------------------------

        if (hasSignLanguage)
        {
            AppendSignLanguage(
                output,
                ayat);
        }

        // ---------------------------------------------------------
        // Transliterasi (BARU)
        // ---------------------------------------------------------

        if (hasTransliteration)
        {
            AppendTransliteration(
                output,
                ayat);

            output.AppendLine();
        }

        // ---------------------------------------------------------
        // Terjemahan
        // ---------------------------------------------------------

        if (hasTranslation)
        {
            AppendTranslation(
                output,
                ayat);
        }

        // ---------------------------------------------------------
        // Bahasa Isyarat
        // ---------------------------------------------------------

        if (hasSignLanguage)
        {
            AppendSignLanguage(
                output,
                ayat);
        }

        // ---------------------------------------------------------
        // Surah : Ayat
        // ---------------------------------------------------------

        AppendSurahAyahIfNeeded(
            output,
            ayat,
            options,
            surahNames);

        output.AppendLine();
    }

    private static void AddNewSurahBlocks(
    CopyResult result,
    Ayat ayat,
    CopyOptions options,
    IReadOnlyDictionary<int, string>? surahNames)
    {
        // ---------------------------------------------------------
        // Separator pergantian surah
        // ---------------------------------------------------------

        result.Blocks.Add(
            new CopyBlock
            {
                Text = string.Empty,
                Type = CopyBlockType.Separator
            });

        result.Blocks.Add(
            new CopyBlock
            {
                Text = string.Empty,
                Type = CopyBlockType.Separator
            });

        // ---------------------------------------------------------
        // Informasi surah
        // ---------------------------------------------------------

        if (options.AddSurahAyah)
        {
            string surahName =
                GetSurahName(
                    ayat.Surah,
                    surahNames);

            result.Blocks.Add(
                new CopyBlock
                {
                    Text = $"[{surahName}]",
                    Type = CopyBlockType.SurahInfo,
                    FontSize = 11,
                    IsRightToLeft = false
                });
        }

        //// ---------------------------------------------------------
        //// Bismillah
        //// ---------------------------------------------------------

        //if (ayat.Surah != 1 &&
        //    ayat.AyatNumber == 1 &&
        //    options.IncludeArabic)
        //{
        //    string bismillah =
        //        "بِسْمِ اللّٰهِ الرَّحْمٰنِ الرَّحِيْمِ";

        //    if (options.AddParentheses)
        //    {
        //        bismillah =
        //            $"{OpenParenthesis} " +
        //            $"{bismillah} " +
        //            $"{CloseParenthesis}";
        //    }

        //    result.Blocks.Add(
        //        new CopyBlock
        //        {
        //            Text = bismillah,

        //            Type = CopyBlockType.Arabic,

        //            FontFamily = GetArabicFontFamily(
        //                ayat,
        //                options),

        //            FontSize = 18,

        //            IsRightToLeft = true
        //        });
        //}
    }

    private static void AddAlternateBlocks(
    CopyResult result,
    Ayat ayat,
    CopyOptions options,
    bool hasArabic,
    bool hasTransliteration,   // BARU
    bool hasTranslation,
    bool hasSignLanguage,
    IReadOnlyDictionary<int, string>? surahNames)
    {
        // ---------------------------------------------------------
        // Arab
        // ---------------------------------------------------------

        if (hasArabic)
        {
            result.Blocks.Add(
                new CopyBlock
                {
                    Text = BuildArabicText(
                        ayat,
                        options),

                    Type = CopyBlockType.Arabic,

                    FontFamily = GetArabicFontFamily(
                        ayat,
                        options),

                    FontSize = 18,

                    IsRightToLeft = true
                });
        }

        // ---------------------------------------------------------
        // Bahasa Isyarat
        // ---------------------------------------------------------

        if (hasSignLanguage)
        {
            result.Blocks.Add(
                new CopyBlock
                {
                    Text = ayat.Isyarat.Trim(),

                    Type = CopyBlockType.SignLanguage,

                    FontFamily = "LPMQ MSI ISYARAT",

                    FontSize = 18,

                    IsRightToLeft = false
                });
        }

        // ---------------------------------------------------------
        // Transliterasi (BARU)
        // ---------------------------------------------------------

        if (hasTransliteration)
        {
            result.Blocks.Add(
                BuildTransliterationBlock(ayat));
        }

        // ---------------------------------------------------------
        // Terjemahan
        // ---------------------------------------------------------

        if (hasTranslation)
        {
            result.Blocks.Add(
                                new CopyBlock
                                {
                                    // BARU: penanda catatan kaki jadi superskrip.
                                    Text = BuildTranslationText(ayat),

                                    // BARU: nomor ayat untuk kolom kiri (Word/PowerPoint).
                                    Marker = ayat.AyatNumber.ToString(),

                                    Type = CopyBlockType.Translation,

                                    FontSize = 11,

                    IsRightToLeft = false
                });

            if (!string.IsNullOrWhiteSpace(ayat.TextFn))
            {
                result.Blocks.Add(
                    new CopyBlock
                    {
                        Text = ayat.TextFn.Trim(),

                        Type = CopyBlockType.Footnote,

                        FontSize = 10,

                        IsRightToLeft = false
                    });
            }
        }

        

        // ---------------------------------------------------------
        // Surah : Ayat
        // ---------------------------------------------------------

        if (options.AddSurahAyah)
        {
            string surahName =
                GetSurahName(
                    ayat.Surah,
                    surahNames);

            result.Blocks.Add(
                new CopyBlock
                {
                    Text =
                        $"({surahName}/{ayat.Surah}: {ayat.AyatNumber})",

                    Type = CopyBlockType.SurahInfo,

                    FontSize = 10,

                    IsRightToLeft = false
                });
        }

        result.Blocks.Add(
            new CopyBlock
            {
                Text = string.Empty,
                Type = CopyBlockType.Separator
            });
    }

    // =============================================================
    // SURAH : AYAT
    // =============================================================

    private static void AppendSurahAyahIfNeeded(
        StringBuilder output,
        Ayat ayat,
        CopyOptions options,
        IReadOnlyDictionary<int, string>? surahNames)
    {
        if (!options.AddSurahAyah)
            return;

        string surahName =
            GetSurahName(
                ayat.Surah,
                surahNames);

        string ayahNumber =
            ayat.AyatNumber.ToString();

        output.AppendLine(
            $"({surahName}/{ayat.Surah}: {ayahNumber})");
    }

    private static string GetSurahName(
        int surahNumber,
        IReadOnlyDictionary<int, string>? surahNames)
    {
        if (surahNames is not null &&
            surahNames.TryGetValue(
                surahNumber,
                out var name) &&
            !string.IsNullOrWhiteSpace(name))
        {
            return name;
        }

        return $"Surah {surahNumber}";
    }

    // =============================================================
    // PERGANTIAN SURAH
    // =============================================================

    private static void AppendNewSurahSeparator(
        StringBuilder output,
        Ayat ayat,
        CopyOptions options,
        IReadOnlyDictionary<int, string>? surahNames)
    {
        output.AppendLine();
        output.AppendLine();

        // ---------------------------------------------------------
        // Informasi surah jika diminta
        // ---------------------------------------------------------

        if (options.AddSurahAyah)
        {
            string surahName =
                GetSurahName(
                    ayat.Surah,
                    surahNames);

            output.AppendLine(
                $"[{surahName}]");

            output.AppendLine();
        }

        // ---------------------------------------------------------
        // Bismillah
        //
        // Al-Fatihah tidak perlu ditambahkan karena ayat 1
        // memang merupakan Bismillah.
        //
        // Untuk surah lain, Bismillah akan ditambahkan saat
        // range memasuki ayat pertama surah tersebut.
        // ---------------------------------------------------------

        //if (ayat.Surah != 1 &&
        //    ayat.AyatNumber == 1 &&
        //    options.IncludeArabic)
        //{
        //    string bismillah =
        //        "بِسْمِ اللّٰهِ الرَّحْمٰنِ الرَّحِيْمِ";

        //    if (options.AddParentheses)
        //    {
        //        bismillah =
        //            $"{OpenParenthesis} " +
        //            $"{bismillah} " +
        //            $"{CloseParenthesis}";
        //    }

        //    output.AppendLine(
        //        bismillah);

        //    output.AppendLine();
        }
    }
