using QuranKemenag.Models.Copy;
using System;
using System.Diagnostics;
using System.Reflection.Metadata;
using System.Runtime.InteropServices;
using System.Text;                          // BARU: StringBuilder
using System.Text.RegularExpressions;
using System.Collections.Generic;// BARU: membaca "N)" di catatan kaki
using System.Threading;

namespace QuranKemenag.Services.Copy;

public sealed class WordCopyService
{
    // ============================================================
    // WINDOWS COM API
    // ============================================================

    [DllImport(
        "oleaut32.dll",
        CharSet = CharSet.Unicode,
        PreserveSig = false)]
    private static extern void GetActiveObject(
        ref Guid rclsid,
        IntPtr reserved,
        [MarshalAs(UnmanagedType.Interface)]
        out object ppunk);

    // ============================================================
    // COPY TO WORD
    // ============================================================

    public void CopyToWord(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            Debug.WriteLine(
                "[WORD COPY] Text kosong.");

            return;
        }

        object? wordApp = null;
        object? document = null;
        object? selection = null;

        try
        {
            // ====================================================
            // 1. CARI MICROSOFT WORD YANG SUDAH TERBUKA
            // ====================================================

            wordApp = GetRunningWord();

            if (wordApp != null)
            {
                Debug.WriteLine(
                    "[WORD COPY] Word sedang terbuka.");
            }
            else
            {
                // =================================================
                // 2. WORD BELUM TERBUKA
                // =================================================

                Type? wordType =
                    Type.GetTypeFromProgID(
                        "Word.Application");

                if (wordType == null)
                {
                    throw new InvalidOperationException(
                        "Microsoft Word tidak ditemukan.");
                }

                wordApp =
                    Activator.CreateInstance(
                        wordType);

                Debug.WriteLine(
                    "[WORD COPY] Word belum terbuka. Membuka Word...");
            }

            // ====================================================
            // 3. WORD VISIBLE
            // ====================================================

            dynamic app = wordApp!;

            app.Visible = true;

            // ====================================================
            // 4. CEK DOCUMENT
            // ====================================================

            dynamic documents =
                app.Documents;

            if (documents.Count > 0)
            {
                document =
                    app.ActiveDocument;

                Debug.WriteLine(
                    "[WORD COPY] Menggunakan dokumen aktif.");
            }
            else
            {
                document =
                    documents.Add();

                Debug.WriteLine(
                    "[WORD COPY] Membuat dokumen baru.");
            }

            // ====================================================
            // 5. AMBIL SELECTION
            // ====================================================

            selection =
                app.Selection;

            dynamic currentSelection =
                selection;

            // ====================================================
            // 6. POSISI CURSOR DI AKHIR DOKUMEN
            // ====================================================

            currentSelection.Collapse(0);

            // ====================================================
            // 7. FORMAT DAN MASUKKAN TEXT
            // ====================================================

            InsertFormattedText(
                currentSelection,
                text);

            Debug.WriteLine(
                "[WORD COPY] Text berhasil dimasukkan ke Word.");
        }
        catch (Exception ex)
        {
            Debug.WriteLine(
                "[WORD COPY] ERROR:");

            Debug.WriteLine(ex);
        }
        finally
        {
            // ====================================================
            // WORD JANGAN DITUTUP
            // ====================================================

            selection = null;
            document = null;
            wordApp = null;
        }
    }

    // ============================================================
    // COPY COPYRESULT TO WORD
    // ============================================================


    public CopyOutputResult CopyToWord(
        CopyResult result,
        IProgress<int>? progress = null)
    {
        if (result == null || result.IsEmpty)
        {
            Debug.WriteLine(
                "[WORD COPY] CopyResult kosong.");

            return CopyOutputResult.Fail(
                "Tidak ada isi yang dapat dikirim ke Word.");
        }

        var stopwatch = Stopwatch.StartNew();

        object? wordApp = null;
        object? document = null;
        object? selection = null;

        bool createdNewWord = false;
        bool originalScreenUpdating = true;
        bool screenUpdatingChanged = false;

        Exception? processingError = null;

        try
        {
            // 1. Cari Word yang sudah berjalan.
            wordApp = GetRunningWord();

            // 2. Jika belum berjalan, buat instance Word baru.
            if (wordApp == null)
            {
                Type? wordType =
                    Type.GetTypeFromProgID("Word.Application");

                if (wordType == null)
                {
                    throw new InvalidOperationException(
                        "Microsoft Word tidak ditemukan.");
                }

                wordApp = Activator.CreateInstance(wordType);
                createdNewWord = true;

                Debug.WriteLine(
                    "[WORD COPY] Membuat instance Word baru.");
            }
            else
            {
                Debug.WriteLine(
                    "[WORD COPY] Menggunakan Word yang sudah terbuka.");
            }

            dynamic app = wordApp!;

            // 3. Word baru disembunyikan selama pemrosesan.
            // Word yang sudah terbuka tidak diubah visibilitasnya.
            if (createdNewWord)
            {
                app.Visible = false;
            }

            // 4. Matikan pembaruan tampilan sementara.
            originalScreenUpdating = (bool)app.ScreenUpdating;
            app.ScreenUpdating = false;
            screenUpdatingChanged = true;

            // 5. Gunakan dokumen aktif atau buat dokumen baru.
            dynamic documents = app.Documents;

            if (documents.Count > 0)
            {
                document = app.ActiveDocument;

                Debug.WriteLine(
                    "[WORD COPY] Menggunakan dokumen aktif.");
            }
            else
            {
                document = documents.Add();

                Debug.WriteLine(
                    "[WORD COPY] Membuat dokumen baru.");
            }

            // 6. Ambil posisi kursor.
            selection = app.Selection;

            dynamic currentSelection = selection;

            // Posisikan kursor di akhir seleksi.
            currentSelection.Collapse(0);

            // 7. Masukkan dan format seluruh blok ayat.
            InsertCopyBlocks(
                currentSelection,
                result,
                progress);

            Debug.WriteLine(
                "[WORD COPY] Seluruh blok berhasil diproses.");
        }
        catch (Exception ex)
        {
            processingError = ex;

            Debug.WriteLine(
                "[WORD COPY] ERROR:");

            Debug.WriteLine(ex);
        }
        finally
        {
            // 8. Kembalikan pembaruan tampilan Word.
            if (screenUpdatingChanged && wordApp != null)
            {
                try
                {
                    dynamic app = wordApp;
                    app.ScreenUpdating = originalScreenUpdating;
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(
                        "[WORD COPY] Gagal mengembalikan ScreenUpdating: "
                        + ex.Message);
                }
            }

            // 9. Jika Word dibuat oleh aplikasi,
            // tampilkan setelah proses penyisipan dan formatting selesai.
            if (createdNewWord && wordApp != null)
            {
                try
                {
                    dynamic app = wordApp;

                    app.Visible = true;

                    if (document != null)
                    {
                        dynamic newDocument = document;
                        newDocument.Activate();
                    }

                    app.Activate();

                    Debug.WriteLine(
                        "[WORD COPY] Word ditampilkan setelah pemrosesan.");
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(
                        "[WORD COPY] Gagal menampilkan Word: "
                        + ex.Message);
                }
            }

            // Jangan menutup Word.
            selection = null;
            document = null;
            wordApp = null;
        }

        stopwatch.Stop();

        // 10. Laporkan hasil setelah seluruh proses selesai.
        if (processingError != null)
        {
            return CopyOutputResult.Fail(
                "Gagal mengirim ke Microsoft Word: "
                + processingError.Message,
                stopwatch.Elapsed);
        }

        progress?.Report(100);

        Debug.WriteLine(
            $"[WORD COPY] Total waktu: {stopwatch.ElapsedMilliseconds} ms");

        return CopyOutputResult.Ok(stopwatch.Elapsed);
    }


    // ============================================================
    // INSERT FORMATTED TEXT
    // ============================================================

    private static void InsertFormattedText(
        dynamic selection,
        string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return;

        // Normalisasi line ending
        text = text.Replace(
            "\r\n",
            "\n");

        text = text.Replace(
            "\r",
            "\n");

        string[] lines =
            text.Split(
                '\n',
                StringSplitOptions.None);

        // ========================================================
        // KASUS KHUSUS
        //
        // Jika isi hanya terdiri dari Arab + referensi,
        // seluruh ayat Arab digabung menjadi satu paragraph.
        //
        // Tujuannya agar Word sendiri yang melakukan wrapping
        // sesuai lebar halaman.
        // ========================================================

        bool containsTranslation =
            ContainsTranslation(lines);

        if (!containsTranslation)
        {
            InsertArabicOnly(
                selection,
                lines);

            return;
        }

        // ========================================================
        // MODE ARAB + TERJEMAHAN
        // ========================================================

        InsertArabicAndTranslation(
            selection,
            lines);
    }

    //Export diword dan powerpoint kanan kiri 
    private static bool IsHandwrittenFont(string? fontFamily)
    {
        return !string.IsNullOrEmpty(fontFamily) &&
               fontFamily.StartsWith(
                   "Lpmq_Hafs_",
                   StringComparison.OrdinalIgnoreCase);
    }

    private static string ToLogicalRtlText(string text)
    {
        char[] chars = text.Trim().ToCharArray();

        Array.Reverse(chars);

        // U+202E = paksa kanan-ke-kiri, U+202C = akhiri.
        return "\u202E" + new string(chars) + "\u202C";
    }

    // ============================================================
    // INSERT COPY BLOCKS
    // ============================================================



    private static void InsertCopyBlocks(
    dynamic selection,
    CopyResult result,
    IProgress<int>? progress = null)
    {
        if (result == null || result.IsEmpty)
            return;

        string defaultFontName = string.Empty;

        try
        {
            defaultFontName = (string)selection.Font.Name;
        }
        catch
        {
            // Abaikan jika font tidak dapat dibaca.
        }

        double translationIndent = GetTranslationIndent(result);

        // Menampung seluruh teks sebelum dikirim ke Word.
        var textBuilder = new StringBuilder();

        // Menyimpan posisi setiap blok untuk proses formatting.
        var blockRanges = new List<(
            CopyBlock Block,
            int Start,
            int End,
            int MarkerLength,
            string TypedText)>();

        foreach (CopyBlock block in result.Blocks)
        {
            if (string.IsNullOrWhiteSpace(block.Text))
                continue;

            string textToInsert = block.Text;
            int markerLength = 0;

            // Handwritten Arabic.
            if (block.Type == CopyBlockType.Arabic &&
                IsHandwrittenFont(block.FontFamily))
            {
                textToInsert = ToLogicalRtlText(block.Text);
            }

            // Informasi surah.
            if (block.Type == CopyBlockType.SurahInfo)
            {
                textToInsert =
                    "\u202D" + block.Text + "\u202C";
            }

            // Terjemahan dengan nomor ayat.
            if (block.Type == CopyBlockType.Translation &&
                !string.IsNullOrEmpty(block.Marker))
            {
                markerLength = block.Marker.Length;

                textToInsert =
                    block.Marker + ".\t" + block.Text;
            }
            // Catatan kaki.
            else if (block.Type == CopyBlockType.Footnote)
            {
                textToInsert =
                    BuildFootnoteText(block.Text);
            }

            // Posisi awal relatif terhadap teks gabungan.
            int start = textBuilder.Length;

            textBuilder.Append(textToInsert);

            // Posisi akhir teks blok.
            int end = textBuilder.Length;

            blockRanges.Add((
                block,
                start,
                end,
                markerLength,
                textToInsert));

            // Pertahankan aturan penyambungan antarblok.
            if (block.JoinWithNext)
                textBuilder.Append(' ');
            else
                textBuilder.Append('\r');
        }

        if (textBuilder.Length == 0)
            return;

        // Simpan posisi awal di dokumen Word.
        int insertionStart = GetSelectionStart(selection);

        // ========================================================
        // TAHAP 1: KIRIM SELURUH TEKS SEKALI SAJA
        // ========================================================

        var insertStopwatch = Stopwatch.StartNew();


        int nullCount = 0;
        int controlCount = 0;
        int firstControlIndex = -1;

        for (int i = 0; i < textBuilder.Length; i++)
        {
            char c = textBuilder[i];

            if (c == '\0')
                nullCount++;

            if (char.IsControl(c) && c != '\r' && c != '\n' && c != '\t')
            {
                controlCount++;

                if (firstControlIndex < 0)
                    firstControlIndex = i;
            }
        }

        Debug.WriteLine(
            $"[WORD TEXT CHECK] TextLength={textBuilder.Length}");

        Debug.WriteLine(
            $"[WORD TEXT CHECK] NullCount={nullCount}");

        Debug.WriteLine(
            $"[WORD TEXT CHECK] ControlCount={controlCount}");

        Debug.WriteLine(
            $"[WORD TEXT CHECK] FirstControlIndex={firstControlIndex}");

        


        // Masukkan seluruh teks ke Microsoft Word.
        selection.TypeText(textBuilder.ToString());

        // Pemeriksaan hasil penyisipan.
        Debug.WriteLine(
            $"[WORD INSERT CHECK] TextLength={textBuilder.Length}");

        Debug.WriteLine(
            $"[WORD INSERT CHECK] SelectionStart={selection.Start}");

        Debug.WriteLine(
            $"[WORD INSERT CHECK] SelectionEnd={selection.End}");

        Debug.WriteLine(
            $"[WORD INSERT CHECK] DocumentEnd={selection.Document.Content.End}");

        progress?.Report(5);

        insertStopwatch.Stop();

        Debug.WriteLine(
            $"[WORD COPY] Waktu memasukkan teks: {insertStopwatch.ElapsedMilliseconds} ms");

        // ========================================================
        // TAHAP 2: FORMAT SETIAP BLOK BERDASARKAN RENTANGNYA
        // ========================================================

        var formatStopwatch = Stopwatch.StartNew();

        int arabicGroups = 0;

        for (int i = 0; i < blockRanges.Count;)
        {
            var item = blockRanges[i];
            CopyBlock block = item.Block;

            // Kelompokkan blok Arab berurutan
            // yang menggunakan font dan ukuran sama.
            if (block.Type == CopyBlockType.Arabic)
            {
                int groupEndIndex = i;

                while (groupEndIndex + 1 < blockRanges.Count)
                {
                    var next = blockRanges[groupEndIndex + 1];

                    bool sameFont =
                        string.Equals(
                            next.Block.FontFamily,
                            block.FontFamily,
                            StringComparison.OrdinalIgnoreCase);

                    bool sameSize =
                        Math.Abs(next.Block.FontSize - block.FontSize) < 0.001;

                    if (next.Block.Type != CopyBlockType.Arabic ||
                        !sameFont ||
                        !sameSize)
                    {
                        break;
                    }

                    groupEndIndex++;
                }

                var first = blockRanges[i];
                var last = blockRanges[groupEndIndex];

                int start = insertionStart + first.Start;
                int end = insertionStart + last.End;

                // Format seluruh kelompok sekaligus.
                FormatArabicBlock(selection, start, end, block);

                arabicGroups++;

                progress?.Report(
                    5 + (int)Math.Round(
                        90.0 * (groupEndIndex + 1) / blockRanges.Count));

                i = groupEndIndex + 1;
                continue;
            }

            // Blok selain Arab tetap diformat satu per satu.
            int blockStart = insertionStart + item.Start;
            int blockEnd = insertionStart + item.End;

            switch (block.Type)
            {
                case CopyBlockType.Transliteration:
                    FormatTransliterationRange(
                        selection,
                        blockStart,
                        blockEnd);
                    break;

                case CopyBlockType.Translation:
                    FormatTranslationBlock(
                        selection,
                        blockStart,
                        blockEnd,
                        item.MarkerLength,
                        translationIndent);
                    break;

                case CopyBlockType.SignLanguage:
                    FormatSignLanguageRange(
                        selection,
                        blockStart,
                        blockEnd,
                        block);
                    break;

                case CopyBlockType.Footnote:
                    FormatFootnoteBlock(
                        selection,
                        blockStart,
                        blockEnd,
                        item.TypedText,
                        translationIndent);
                    break;

                case CopyBlockType.SurahInfo:
                    FormatReferenceRange(
                        selection,
                        blockStart,
                        blockEnd);
                    break;

                case CopyBlockType.Separator:
                    break;
            }

            progress?.Report(
    5 + (int)Math.Round(
        90.0 * (i + 1) / blockRanges.Count));

            

            i++;
        }

        formatStopwatch.Stop();

        Debug.WriteLine(
            $"[WORD COPY] Waktu formatting: {formatStopwatch.ElapsedMilliseconds} ms");

        Debug.WriteLine(
            $"[WORD COPY] {blockRanges.Count} blok diproses, " +
            $"{arabicGroups} kelompok Arab diformat.");

        progress?.Report(95);


    }


    // ============================================================
    // ARAB ONLY
    // ============================================================

    private static void InsertArabicOnly(
        dynamic selection,
        string[] lines)
    {
        string arabicText = string.Empty;
        string? reference = null;

        foreach (string rawLine in lines)
        {
            string line =
                rawLine.Trim();

            if (string.IsNullOrWhiteSpace(line))
                continue;

            // ----------------------------------------------------
            // Reference
            // ----------------------------------------------------

            if (IsReferenceLine(line))
            {
                reference = line;
                continue;
            }

            // ----------------------------------------------------
            // Arabic
            // ----------------------------------------------------

            if (ContainsArabic(line))
            {
                if (!string.IsNullOrWhiteSpace(arabicText))
                {
                    arabicText += " ";
                }

                arabicText += line;
            }
        }

        // ========================================================
        // MASUKKAN ARAB
        // ========================================================

        if (!string.IsNullOrWhiteSpace(arabicText))
        {
            int start =
                GetSelectionStart(selection);

            selection.TypeText(
                arabicText);

            int end =
                GetSelectionStart(selection);

            FormatArabicRange(
                selection,
                start,
                end);

            // Paragraph baru setelah Arab
            selection.TypeParagraph();
        }

        // ========================================================
        // REFERENCE
        // ========================================================

        if (!string.IsNullOrWhiteSpace(reference))
        {
            int start =
                GetSelectionStart(selection);

            selection.TypeText(
                reference);

            int end =
                GetSelectionStart(selection);

            FormatReferenceRange(
                selection,
                start,
                end);

            selection.TypeParagraph();
        }

        Debug.WriteLine(
            "[WORD COPY] Mode = Arabic Only");
    }

    // ============================================================
    // ARAB + TRANSLATION
    // ============================================================

    private static void InsertArabicAndTranslation(
        dynamic selection,
        string[] lines)
    {
        int i = 0;

        while (i < lines.Length)
        {
            string line =
                lines[i].Trim();

            // ----------------------------------------------------
            // Lewati baris kosong
            // ----------------------------------------------------

            if (string.IsNullOrWhiteSpace(line))
            {
                i++;
                continue;
            }

            // ----------------------------------------------------
            // Reference
            // ----------------------------------------------------

            if (IsReferenceLine(line))
            {
                InsertReference(
                    selection,
                    line);

                i++;
                continue;
            }

            // ----------------------------------------------------
            // Arabic
            // ----------------------------------------------------

            if (ContainsArabic(line))
            {
                InsertArabic(
                    selection,
                    line);

                i++;

                // ------------------------------------------------
                // Cari terjemahan setelah Arabic
                // ------------------------------------------------

                while (
                    i < lines.Length &&
                    string.IsNullOrWhiteSpace(lines[i]))
                {
                    i++;
                }

                if (i < lines.Length)
                {
                    string translation =
                        lines[i].Trim();

                    // Jika bukan Arab dan bukan reference,
                    // anggap sebagai terjemahan.
                    if (
                        !string.IsNullOrWhiteSpace(translation) &&
                        !ContainsArabic(translation) &&
                        !IsReferenceLine(translation))
                    {
                        InsertTranslation(
                            selection,
                            translation);

                        i++;
                    }
                }

                continue;
            }

            // ----------------------------------------------------
            // Teks biasa
            //
            // Misalnya catatan kaki.
            // ----------------------------------------------------

            InsertNormalText(
                selection,
                line);

            i++;
        }

        Debug.WriteLine(
            "[WORD COPY] Mode = Arabic + Translation");
    }

    // ============================================================
    // INSERT ARABIC
    // ============================================================

    private static void InsertArabic(
        dynamic selection,
        string arabic)
    {
        int start =
            GetSelectionStart(selection);

        selection.TypeText(
            arabic);

        int end =
            GetSelectionStart(selection);

        FormatArabicRange(
            selection,
            start,
            end);

        selection.TypeParagraph();
    }

    // ============================================================
    // INSERT TRANSLATION
    // ============================================================

    private static void InsertTranslation(
        dynamic selection,
        string translation)
    {
        int start =
            GetSelectionStart(selection);

        selection.TypeText(
            translation);

        int end =
            GetSelectionStart(selection);

        FormatTranslationRange(
            selection,
            start,
            end);

        selection.TypeParagraph();
    }

    // ============================================================
    // INSERT REFERENCE
    // ============================================================

    private static void InsertReference(
        dynamic selection,
        string reference)
    {
        int start =
            GetSelectionStart(selection);

        selection.TypeText(
            reference);

        int end =
            GetSelectionStart(selection);

        FormatReferenceRange(
            selection,
            start,
            end);

        selection.TypeParagraph();
    }

    // ============================================================
    // INSERT NORMAL TEXT
    // ============================================================

    private static void InsertNormalText(
        dynamic selection,
        string text)
    {
        int start =
            GetSelectionStart(selection);

        selection.TypeText(
            text);

        int end =
            GetSelectionStart(selection);

        FormatTranslationRange(
            selection,
            start,
            end);

        selection.TypeParagraph();
    }


    // ============================================================
    // FORMAT ARABIC BLOCK
    // ============================================================

    //private static void FormatArabicBlock(
    //dynamic selection,
    //int start,
    //int end,
    //CopyBlock block)
    //{
    //    if (end <= start)
    //        return;

    //    dynamic document = selection.Document;

    //    var totalWatch = Stopwatch.StartNew();

    //    var watch = Stopwatch.StartNew();

    //    Debug.WriteLine(
    //$"[WORD RANGE CHECK] Start={start}, End={end}");

    //    Debug.WriteLine(
    //        $"[WORD RANGE CHECK] DocumentEnd={document.Content.End}");

    //    dynamic range = document.Range(start, end);

    //    Debug.WriteLine(
    //        $"[WORD FORMAT] Create Range: {watch.ElapsedMilliseconds} ms");

    //    watch.Restart();
    //    range.ParagraphFormat.ReadingOrder = 0;
    //    Debug.WriteLine(
    //        $"[WORD FORMAT] ReadingOrder: {watch.ElapsedMilliseconds} ms");

    //    watch.Restart();
    //    range.ParagraphFormat.Alignment = 3;
    //    Debug.WriteLine(
    //        $"[WORD FORMAT] Alignment: {watch.ElapsedMilliseconds} ms");

    //    if (!string.IsNullOrWhiteSpace(block.FontFamily))
    //    {
    //        watch.Restart();
    //        range.Font.Name = block.FontFamily;
    //        Debug.WriteLine(
    //            $"[WORD FORMAT] Font.Name: {watch.ElapsedMilliseconds} ms");

    //        try
    //        {
    //            watch.Restart();
    //            range.Font.NameBi = block.FontFamily;
    //            Debug.WriteLine(
    //                $"[WORD FORMAT] Font.NameBi: {watch.ElapsedMilliseconds} ms");
    //        }
    //        catch (Exception ex)
    //        {
    //            Debug.WriteLine(
    //                $"[WORD FORMAT] Font.NameBi ERROR: {ex.Message}");
    //        }
    //    }

    //    double arabicSize =
    //        block.FontSize > 0 ? block.FontSize : 18;

    //    watch.Restart();
    //    range.Font.Size = arabicSize;
    //    Debug.WriteLine(
    //        $"[WORD FORMAT] Font.Size: {watch.ElapsedMilliseconds} ms");

    //    try
    //    {
    //        watch.Restart();
    //        range.Font.SizeBi = arabicSize;
    //        Debug.WriteLine(
    //            $"[WORD FORMAT] Font.SizeBi: {watch.ElapsedMilliseconds} ms");
    //    }
    //    catch (Exception ex)
    //    {
    //        Debug.WriteLine(
    //            $"[WORD FORMAT] Font.SizeBi ERROR: {ex.Message}");
    //    }

    //    watch.Restart();
    //    range.ParagraphFormat.SpaceBefore = 0;
    //    range.ParagraphFormat.SpaceAfter = 6;
    //    range.ParagraphFormat.LineSpacingRule = 0;

    //    // DIAGNOSTIK: ukur waktu membaca properti Word.
    //    watch.Restart();

    //    string currentFont = (string)range.Font.Name;
    //    int currentReadingOrder =
    //        (int)range.ParagraphFormat.ReadingOrder;

    //    Debug.WriteLine(
    //        $"[WORD FORMAT] Read Properties: {watch.ElapsedMilliseconds} ms");

    //    Debug.WriteLine(
    //        $"[WORD FORMAT] Current Font: {currentFont}");

    //    Debug.WriteLine(
    //        $"[WORD FORMAT] Current ReadingOrder: {currentReadingOrder}");

    //    Debug.WriteLine(
    //        $"[WORD FORMAT] Paragraph Spacing: {watch.ElapsedMilliseconds} ms");

    //    totalWatch.Stop();

    //    Debug.WriteLine(
    //        $"[WORD FORMAT] TOTAL: {totalWatch.ElapsedMilliseconds} ms");
    //}

    // yang lebih cepat mengkutip ayat

    private static void FormatArabicBlock(
        dynamic selection,
        int start,
        int end,
        CopyBlock block)
    {
        if (end <= start)
            return;

        var stopwatch = Stopwatch.StartNew();

        dynamic document = selection.Document;
        dynamic range = document.Range(start, end);

        // Pengaturan arah dan perataan tulisan Arab.
        dynamic paragraph = range.ParagraphFormat;

        paragraph.ReadingOrder = 0;
        paragraph.Alignment = 3;

        // Pengaturan font Arab.
        dynamic font = range.Font;

        if (!string.IsNullOrWhiteSpace(block.FontFamily))
        {
            font.Name = block.FontFamily;

            try
            {
                font.NameBi = block.FontFamily;
            }
            catch (Exception ex)
            {
                Debug.WriteLine(
                    "[WORD FORMAT] NameBi tidak tersedia: " + ex.Message);
            }
        }

        double arabicSize =
            block.FontSize > 0 ? block.FontSize : 18;

        font.Size = arabicSize;

        try
        {
            font.SizeBi = arabicSize;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(
                "[WORD FORMAT] SizeBi tidak tersedia: " + ex.Message);
        }

        // Pengaturan jarak paragraf.
        paragraph.SpaceBefore = 0;
        paragraph.SpaceAfter = 6;
        paragraph.LineSpacingRule = 0;

        stopwatch.Stop();

        Debug.WriteLine(
            $"[WORD FORMAT] Arabic block: {stopwatch.ElapsedMilliseconds} ms");
    }


    // ============================================================
    // FORMAT ARABIC
    // ============================================================

    private static void FormatArabicRange(
    dynamic selection,
    int start,
    int end)
    {
        if (end <= start)
            return;

        dynamic range =
            selection.Document.Range(
                start,
                end);

        // --------------------------------------------------------
        // Arabic / RTL
        // --------------------------------------------------------

        range.ParagraphFormat.ReadingOrder = 0;

        // --------------------------------------------------------
        // Justify
        // --------------------------------------------------------

        range.ParagraphFormat.Alignment = 3;

        // --------------------------------------------------------
        // Font
        // --------------------------------------------------------

        range.Font.Name = "LPMQ Isep Misbah";

        try
        {
            range.Font.NameBi = "LPMQ Isep Misbah";
        }
        catch
        {
            // Abaikan jika Word tidak menyediakan NameBi
        }

        range.Font.Size = 18;

        // --------------------------------------------------------
        // Spacing
        // --------------------------------------------------------

        range.ParagraphFormat.SpaceBefore = 0;
        range.ParagraphFormat.SpaceAfter = 6;
        range.ParagraphFormat.LineSpacingRule = 0;

        // --------------------------------------------------------
        // Hapus selection range
        // --------------------------------------------------------

        //range = null; 
    }

    // ============================================================
    // FORMAT TRANSLATION
    // ============================================================

    private static void FormatTranslationRange(
        dynamic selection,
        int start,
        int end)
    {
        if (end <= start)
            return;

        dynamic range =
            selection.Document.Range(
                start,
                end);

        // LTR
        range.ParagraphFormat.ReadingOrder = 1;

        // Left
        range.ParagraphFormat.Alignment = 0;

        range.Font.Size = 11;

        range.ParagraphFormat.SpaceBefore = 0;
        range.ParagraphFormat.SpaceAfter = 4;

        //range = null;
    }

    // BARU: font untuk Terjemahan dan Catatan Kaki. Ganti di sini
    // kalau suatu saat ingin font lain.
    private const string TranslationFontName = "Arial";

    // ============================================================
    // LEBAR KOLOM NOMOR AYAT (BARU)
    //
    // Dihitung dari nomor ayat TERPANJANG pada seluruh kutipan, supaya
    // semua teks terjemahan mulai di posisi yang sama (1 angka = 1 ... 3 angka).
    // Arial Tebal 11 pt: tiap angka kira-kira 6,3 pt, titik kira-kira 3,1 pt,
    // lalu jarak ke teks 6 pt.  Hasil: 1 angka = 15,4 pt, 2 angka = 21,7 pt,
    // 3 angka = 28 pt.
    // ============================================================

    private static double GetTranslationIndent(CopyResult result)
    {
        int maxDigits = 1;

        foreach (CopyBlock b in result.Blocks)
        {
            if (b.Type == CopyBlockType.Translation &&
                !string.IsNullOrEmpty(b.Marker) &&
                b.Marker.Length > maxDigits)
            {
                maxDigits = b.Marker.Length;
            }
        }

        return maxDigits * 6.3 + 3.1 + 6;
    }

    // ============================================================
    // FORMAT TERJEMAHAN BERNOMOR AYAT (BARU)
    //
    // Susunan: [nomor ayat][TAB][teks terjemahan]
    // Indentasi gantung 28 pt: baris kedua dan seterusnya sejajar
    // dengan teks, bukan dengan nomor.
    // ============================================================

    private static void FormatTranslationBlock(
        dynamic selection,
        int start,
        int end,
        int markerLength,
        double indent)            // BARU: lebar kolom nomor ayat (pt)
    {
        if (end <= start)
            return;

        dynamic range =
            selection.Document.Range(
                start,
                end);

        range.ParagraphFormat.ReadingOrder = 1;   // kiri ke kanan
        range.ParagraphFormat.Alignment = 3;      // 3 = rata kiri-kanan (justify)

        range.Font.Name = TranslationFontName;    // BARU: Arial
        range.Font.Size = 11;
        range.Font.Bold = 0;
        range.Font.Italic = 0;
        range.Font.Color = -16777216;             // otomatis (hitam))

        range.ParagraphFormat.SpaceBefore = 6;
        range.ParagraphFormat.SpaceAfter = 2;     // kecil: catatan kaki rapat di bawahnya

        if (markerLength > 0)
        {
            // Indentasi gantung: nomor di tepi kiri, teks mulai di "indent".
            range.ParagraphFormat.LeftIndent = indent;
            range.ParagraphFormat.FirstLineIndent = -indent;

            // Nomor ayat: huruf biasa (tidak tebal) + hitam (0 = wdColorBlack).
            dynamic number =
                selection.Document.Range(
                    start,
                    start + markerLength);

            number.Font.Bold = 0;     // BARU: dulu -1 (tebal)
            number.Font.Color = 0;
        }
    }

    // ============================================================
    // FORMAT CATATAN KAKI (BARU)
    //
    // Tiap catatan kaki satu paragraf: [nomor][TAB][isi].
    // 9 pt, abu-abu tua (#4B5563), menjorok sejajar teks terjemahan.
    // ============================================================

    private static void FormatFootnoteBlock(
        dynamic selection,
        int start,
        int end,
        string typedText,
        double translationIndent)   // BARU
    {
        if (end <= start)
            return;

        dynamic range =
            selection.Document.Range(
                start,
                end);

        range.ParagraphFormat.ReadingOrder = 1;
        range.ParagraphFormat.Alignment = 3;

        range.Font.Name = TranslationFontName;    // BARU: Arial
        range.Font.Size = 9;
        range.Font.Bold = 0;
        range.Font.Italic = 0;
        range.Font.Color = 0;               // abu-abu tua (teks)

        // Lebar kolom nomor catatan kaki: dari nomor terpanjang di blok ini.
        // Arial Tebal 9 pt: tiap angka kira-kira 5,2 pt + jarak 5 pt.
        int digits = 1;

        foreach (string line in typedText.Split('\r'))
        {
            int tab = line.IndexOf('\t');

            if (tab > digits)
                digits = tab;
        }

        double hang = digits * 5.2 + 5;

        // Nomor catatan kaki mulai sejajar dengan teks terjemahan
        // (translationIndent), isinya menjorok sebesar "hang".
        range.ParagraphFormat.LeftIndent = translationIndent + hang;
        range.ParagraphFormat.FirstLineIndent = -hang;

        range.ParagraphFormat.SpaceBefore = 0;
        range.ParagraphFormat.SpaceAfter = 2;

        // Nomor catatan kaki tiap paragraf: huruf biasa + hitam
        int offset = start;

        foreach (string line in typedText.Split('\r'))
        {
            int tab = line.IndexOf('\t');

            if (tab > 0)
            {
                dynamic number =
                    selection.Document.Range(
                        offset,
                        offset + tab);

                number.Font.Bold = 0;             // BARU: dulu -1 (tebal)
                number.Font.Color = 0;            // hitam
            }

            offset += line.Length + 1;            // +1 = tanda paragraf (\r)
        }
    }

    // "1) isi\n2) isi" -> "1<TAB>isi\r2<TAB>isi" (satu paragraf per catatan).
    private static string BuildFootnoteText(string raw)
    {
        var lines =
            raw.Replace("\r\n", "\n")
               .Replace('\r', '\n')
               .Split('\n', StringSplitOptions.RemoveEmptyEntries);

        var sb = new StringBuilder();

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();

            var match =
                Regex.Match(
                    line,
                    @"^(\d+)\)\s*(.*)$",
                    RegexOptions.Singleline);

            if (i > 0)
                sb.Append('\r');

            // Tanpa nomor di depan: tulis apa adanya.
            sb.Append(
                match.Success
                    ? match.Groups[1].Value + "\t" + match.Groups[2].Value
                    : line);
        }

        return sb.ToString();
    }

    // Mengembalikan format posisi kursor ke normal setelah blok khusus.
    private static void ResetTypingFormat(
    dynamic selection,
    string defaultFontName)
    {
        try
        {
            selection.Font.Bold = 0;
            selection.Font.Italic = 0;
            selection.Font.Color = -16777216;     // otomatis
            selection.ParagraphFormat.LeftIndent = 0;
            selection.ParagraphFormat.FirstLineIndent = 0;

            // BARU: kembalikan font bawaan (bukan Arial).
            if (!string.IsNullOrEmpty(defaultFontName))
                selection.Font.Name = defaultFontName;
        }
        catch
        {
            // Abaikan: pemformatan tidak boleh membatalkan proses copy.
        }
    }

    // ============================================================
    // FORMAT BAHASA ISYARAT (BARU)
    // Memasang font isyarat (block.FontFamily) ke teksnya. Huruf Arab
    // dibaca Word memakai font "complex script" (NameBi), jadi Name
    // dan NameBi harus sama-sama diisi, seperti FormatArabicBlock.
    // ============================================================

    private static void FormatSignLanguageRange(
        dynamic selection,
        int start,
        int end,
        CopyBlock block)
    {
        if (end <= start)
            return;

        dynamic range =
            selection.Document.Range(
                start,
                end);

        // Arah baca tetap kiri ke kanan supaya "kanan" berarti kanan secara
        // visual (pada paragraf kanan ke kiri, kiri dan kanan bisa terbalik).
        range.ParagraphFormat.ReadingOrder = 1;

        // BARU: rata KANAN (2 = wdAlignParagraphRight), sama dengan posisi
        // isyarat di kartu halaman baca. Dulu 0 (rata kiri).
        range.ParagraphFormat.Alignment = 2;

        // Font isyarat
        if (!string.IsNullOrWhiteSpace(block.FontFamily))
        {
            range.Font.Name = block.FontFamily;

            try { range.Font.NameBi = block.FontFamily; }
            catch { /* abaikan jika Word tidak menyediakan NameBi */ }
        }

        // Ukuran (Size untuk Latin, SizeBi untuk huruf Arab)
        double size = block.FontSize > 0 ? block.FontSize : 18;

        range.Font.Size = size;

        try { range.Font.SizeBi = size; }
        catch { /* abaikan */ }

        range.ParagraphFormat.SpaceBefore = 0;
        range.ParagraphFormat.SpaceAfter = 4;
    }


    // ============================================================
    // FORMAT TRANSLITERASI (BARU)
    // Sama dengan FormatTranslationRange + cetak miring supaya
    // mudah dibedakan dari terjemahan.
    // ============================================================

    private static void FormatTransliterationRange(
        dynamic selection,
        int start,
        int end)
    {
        if (end <= start)
            return;

        dynamic range =
            selection.Document.Range(
                start,
                end);

        // LTR (kiri ke kanan)
        range.ParagraphFormat.ReadingOrder = 1;

        // Rata kiri
        range.ParagraphFormat.Alignment = 0;

        range.Font.Size = 11;

        // Miring (-1 = True pada Word)
        range.Font.Italic = -1;

        range.ParagraphFormat.SpaceBefore = 0;
        range.ParagraphFormat.SpaceAfter = 4;
    }

    // ============================================================
    // FORMAT REFERENCE
    // ============================================================

    private static void FormatReferenceRange(
        dynamic selection,
        int start,
        int end)
    {
        if (end <= start)
            return;

        dynamic range =
            selection.Document.Range(
                start,
                end);

        // LTR
        range.ParagraphFormat.ReadingOrder = 1;

        // Center
        range.ParagraphFormat.Alignment = 1;

        range.Font.Size = 10;

        range.ParagraphFormat.SpaceBefore = 6;
        range.ParagraphFormat.SpaceAfter = 0;

        //range = null;
    }

    // ============================================================
    // GET CURRENT SELECTION POSITION
    // ============================================================

    private static int GetSelectionStart(
        dynamic selection)
    {
        return (int)selection.Start;
    }

    // ============================================================
    // CEK APAKAH ADA TERJEMAHAN
    // ============================================================

    private static bool ContainsTranslation(
        string[] lines)
    {
        foreach (string rawLine in lines)
        {
            string line =
                rawLine.Trim();

            if (string.IsNullOrWhiteSpace(line))
                continue;

            if (IsReferenceLine(line))
                continue;

            if (ContainsArabic(line))
                continue;

            // Teks non-Arab berarti kemungkinan
            // terjemahan / catatan.
            return true;
        }

        return false;
    }

    // ============================================================
    // CEK ARABIC
    // ============================================================

    private static bool ContainsArabic(
        string text)
    {
        foreach (char c in text)
        {
            // Arabic
            if (c >= '\u0600' && c <= '\u06FF')
                return true;

            // Arabic Supplement
            if (c >= '\u0750' && c <= '\u077F')
                return true;

            // Arabic Extended
            if (c >= '\u08A0' && c <= '\u08FF')
                return true;
        }

        return false;
    }

    // ============================================================
    // CEK REFERENCE
    // ============================================================

    private static bool IsReferenceLine(
        string line)
    {
        string value =
            line.Trim();

        if (value.Length < 5)
            return false;

        // Contoh:
        //
        // (Al-Fatihah/1: 7)
        //
        // atau
        //
        // (Al-Baqarah/2: 5)
        //

        return
            value.StartsWith("(") &&
            value.EndsWith(")") &&
            value.Contains("/") &&
            value.Contains(":");
    }

    // ============================================================
    // GET RUNNING WORD
    // ============================================================

    private static object? GetRunningWord()
    {
        try
        {
            Guid wordGuid =
                new Guid(
                    "000209FF-0000-0000-C000-000000000046");

            GetActiveObject(
                ref wordGuid,
                IntPtr.Zero,
                out object wordObject);

            return wordObject;
        }
        catch
        {
            return null;
        }
    }
}