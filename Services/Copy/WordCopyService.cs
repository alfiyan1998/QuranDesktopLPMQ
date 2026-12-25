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
        bool originalPagination = true;
        bool paginationChanged = false;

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

            // 4. Matikan pembaruan tampilan dan pagination latar belakang sementara
            // agar Word tidak macet saat memformat rentang besar Arab/Unicode.
            originalScreenUpdating = (bool)app.ScreenUpdating;
            app.ScreenUpdating = false;
            screenUpdatingChanged = true;

            try
            {
                originalPagination = (bool)app.Options.Pagination;
                app.Options.Pagination = false;
                paginationChanged = true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine(
                    "[WORD COPY] Gagal menonaktifkan Pagination: " + ex.Message);
            }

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
            // 8. Kembalikan pagination dan pembaruan tampilan Word.
            if (paginationChanged && wordApp != null)
            {
                try
                {
                    dynamic app = wordApp;
                    app.Options.Pagination = originalPagination;
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(
                        "[WORD COPY] Gagal mengembalikan Pagination: "
                        + ex.Message);
                }
            }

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

    //Export diword dan powerpoint kanan kiri 
    private static bool IsHandwrittenFont(string? fontFamily)
    {
        return !string.IsNullOrEmpty(fontFamily) &&
               fontFamily.StartsWith(
                   "Lpmq_Hafs_",
                   StringComparison.OrdinalIgnoreCase);
    }

    // Glyph Handwritten (PUA U+E000-F8FF) tetap ditata Word kiri-ke-kanan
    // walaupun paragraf memakai <w:bidi/> dan run memakai <w:rtl/>; akibatnya
    // urutan ayat dan titik potong baris ikut terbalik. Menyisipkan RLM
    // (U+200F) setelah tiap glyph membuat Word menatanya kanan-ke-kiri
    // seperti teks Arab biasa.
    //
    // block.Text sudah dalam urutan visual (SymbolTextProcessor membaliknya
    // supaya cocok dengan Canvas WinUI), jadi dibalik dulu agar kembali ke
    // urutan baca dari database.
    private static string ToHandwrittenRtlText(string text)
    {
        char[] chars = text.Trim().ToCharArray();

        Array.Reverse(chars);

        var sb = new StringBuilder(chars.Length * 2 + 1);

        foreach (char c in chars)
        {
            sb.Append(c);

            // Hanya glyph PUA yang perlu penanda arah; spasi/NBSP dibiarkan.
            if (c >= '\uE000' && c <= '\uF8FF')
                sb.Append('\u200F');
        }

        sb.Append('\u200F');

        return sb.ToString();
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

        double translationIndent = GetTranslationIndent(result);

        var buildStopwatch = Stopwatch.StartNew();
        string flatOpcXml = BuildFlatOpcXml(result, translationIndent);
        buildStopwatch.Stop();

        if (string.IsNullOrEmpty(flatOpcXml))
            return;

        progress?.Report(30);

        // Satu panggilan COM InsertXML menggantikan TypeText + ribuan panggilan
        // Range/Font/ParagraphFormat, dan menghindari bug hang BiDi Word akibat
        // karakter kontrol RLO (\u202E...\u202C) pada font glyph Handwritten.
        var insertStopwatch = Stopwatch.StartNew();
        selection.InsertXML(flatOpcXml);
        insertStopwatch.Stop();

        Debug.WriteLine(
            $"[WORD COPY] Build XML: {buildStopwatch.ElapsedMilliseconds} ms, " +
            $"InsertXML: {insertStopwatch.ElapsedMilliseconds} ms, " +
            $"XmlLength: {flatOpcXml.Length}");

        progress?.Report(95);
    }

    private static string BuildFlatOpcXml(
        CopyResult result,
        double translationIndent)
    {
        var body = new StringBuilder(result.Blocks.Count * 180);
        bool hasContent = false;
        bool inArabicParagraph = false;

        foreach (CopyBlock block in result.Blocks)
        {
            if (block.Type == CopyBlockType.Separator ||
                string.IsNullOrWhiteSpace(block.Text))
            {
                if (inArabicParagraph && !block.JoinWithNext)
                {
                    body.Append("</w:p>");
                    inArabicParagraph = false;
                }
                continue;
            }

            hasContent = true;

            if (block.Type == CopyBlockType.Arabic)
            {
                if (!inArabicParagraph)
                {
                    // Di dalam <w:bidi/> Word membalik arti fisik jc: "left"
                    // menghasilkan flush KANAN, sedangkan "right" menghasilkan
                    // flush KIRI. "both" juga flush kanan tetapi meregangkan
                    // spasi pemisah antar glyph sehingga jaraknya tidak rata,
                    // jadi "left" yang dipakai agar rata kanan tanpa regangan.
                    body.Append(
                        "<w:p><w:pPr><w:bidi/><w:jc w:val=\"left\"/>" +
                        "<w:spacing w:before=\"0\" w:after=\"120\" w:line=\"240\" w:lineRule=\"auto\"/>" +
                        "</w:pPr>");
                    inArabicParagraph = true;
                }

                // Glyph Handwritten ditata Word kiri-ke-kanan walaupun paragraf
                // memakai <w:bidi/> dan run memakai <w:rtl/>, sehingga urutan ayat
                // dan titik potong baris ikut terbalik. ToHandwrittenRtlText
                // menyisipkan RLM agar Word menatanya kanan-ke-kiri.
                string text = IsHandwrittenFont(block.FontFamily)
                    ? ToHandwrittenRtlText(block.Text)
                    : block.Text;

                if (block.JoinWithNext)
                    text += " ";

                double sizePt = block.FontSize > 0 ? block.FontSize : 18;
                int halfPoints = (int)Math.Round(sizePt * 2);

                body.Append("<w:r><w:rPr>");
                AppendFontXml(body, block.FontFamily);
                body.Append($"<w:sz w:val=\"{halfPoints}\"/><w:szCs w:val=\"{halfPoints}\"/><w:rtl/>");
                body.Append("</w:rPr><w:t xml:space=\"preserve\">");
                AppendEscapedXmlText(body, text);
                body.Append("</w:t></w:r>");

                if (!block.JoinWithNext)
                {
                    body.Append("</w:p>");
                    inArabicParagraph = false;
                }
                continue;
            }

            if (inArabicParagraph)
            {
                body.Append("</w:p>");
                inArabicParagraph = false;
            }

            switch (block.Type)
            {
                case CopyBlockType.SignLanguage:
                    {
                        double sizePt = block.FontSize > 0 ? block.FontSize : 18;
                        int halfPoints = (int)Math.Round(sizePt * 2);

                        body.Append(
                            "<w:p><w:pPr><w:jc w:val=\"right\"/>" +
                            "<w:spacing w:before=\"0\" w:after=\"80\"/></w:pPr>" +
                            "<w:r><w:rPr>");
                        AppendFontXml(body, block.FontFamily);
                        body.Append($"<w:sz w:val=\"{halfPoints}\"/><w:szCs w:val=\"{halfPoints}\"/></w:rPr>");
                        body.Append("<w:t xml:space=\"preserve\">");
                        AppendEscapedXmlText(body, block.Text);
                        body.Append("</w:t></w:r></w:p>");
                        break;
                    }

                case CopyBlockType.Transliteration:
                    {
                        body.Append(
                            "<w:p><w:pPr><w:jc w:val=\"left\"/>" +
                            "<w:spacing w:before=\"0\" w:after=\"80\"/></w:pPr>" +
                            "<w:r><w:rPr><w:sz w:val=\"22\"/><w:szCs w:val=\"22\"/><w:i/><w:iCs/></w:rPr>" +
                            "<w:t xml:space=\"preserve\">");
                        AppendEscapedXmlText(body, block.Text);
                        body.Append("</w:t></w:r></w:p>");
                        break;
                    }

                case CopyBlockType.Translation:
                    {
                        bool hasMarker = !string.IsNullOrEmpty(block.Marker);
                        int indentTwips = (int)Math.Round(translationIndent * 20);

                        body.Append("<w:p><w:pPr><w:jc w:val=\"both\"/>");
                        if (hasMarker)
                            body.Append($"<w:ind w:left=\"{indentTwips}\" w:hanging=\"{indentTwips}\"/>");
                        body.Append("<w:spacing w:before=\"120\" w:after=\"40\"/></w:pPr>");

                        if (hasMarker)
                        {
                            body.Append("<w:r><w:rPr>");
                            AppendFontXml(body, TranslationFontName);
                            body.Append("<w:sz w:val=\"22\"/><w:szCs w:val=\"22\"/><w:color w:val=\"000000\"/></w:rPr>" +
                                        "<w:t xml:space=\"preserve\">");
                            AppendEscapedXmlText(body, block.Marker + ".");
                            body.Append("</w:t><w:tab/></w:r>");
                        }

                        body.Append("<w:r><w:rPr>");
                        AppendFontXml(body, TranslationFontName);
                        body.Append("<w:sz w:val=\"22\"/><w:szCs w:val=\"22\"/><w:color w:val=\"000000\"/></w:rPr>" +
                                    "<w:t xml:space=\"preserve\">");
                        AppendEscapedXmlText(body, block.Text);
                        body.Append("</w:t></w:r></w:p>");
                        break;
                    }

                case CopyBlockType.Footnote:
                    {
                        string footnoteText = BuildFootnoteText(block.Text);
                        string[] lines = footnoteText.Split('\r');

                        int digits = 1;
                        foreach (string line in lines)
                        {
                            int tab = line.IndexOf('\t');
                            if (tab > digits)
                                digits = tab;
                        }

                        double hangPt = digits * 5.2 + 5;
                        int leftTwips = (int)Math.Round((translationIndent + hangPt) * 20);
                        int hangTwips = (int)Math.Round(hangPt * 20);

                        foreach (string line in lines)
                        {
                            if (string.IsNullOrWhiteSpace(line))
                                continue;

                            body.Append(
                                "<w:p><w:pPr><w:jc w:val=\"both\"/>" +
                                $"<w:ind w:left=\"{leftTwips}\" w:hanging=\"{hangTwips}\"/>" +
                                "<w:spacing w:before=\"0\" w:after=\"40\"/></w:pPr>");

                            int tab = line.IndexOf('\t');
                            if (tab > 0)
                            {
                                body.Append("<w:r><w:rPr>");
                                AppendFontXml(body, TranslationFontName);
                                body.Append("<w:sz w:val=\"18\"/><w:szCs w:val=\"18\"/><w:color w:val=\"000000\"/></w:rPr>" +
                                            "<w:t xml:space=\"preserve\">");
                                AppendEscapedXmlText(body, line.Substring(0, tab));
                                body.Append("</w:t><w:tab/></w:r>");

                                body.Append("<w:r><w:rPr>");
                                AppendFontXml(body, TranslationFontName);
                                body.Append("<w:sz w:val=\"18\"/><w:szCs w:val=\"18\"/><w:color w:val=\"000000\"/></w:rPr>" +
                                            "<w:t xml:space=\"preserve\">");
                                AppendEscapedXmlText(body, line.Substring(tab + 1));
                                body.Append("</w:t></w:r>");
                            }
                            else
                            {
                                body.Append("<w:r><w:rPr>");
                                AppendFontXml(body, TranslationFontName);
                                body.Append("<w:sz w:val=\"18\"/><w:szCs w:val=\"18\"/><w:color w:val=\"000000\"/></w:rPr>" +
                                            "<w:t xml:space=\"preserve\">");
                                AppendEscapedXmlText(body, line);
                                body.Append("</w:t></w:r>");
                            }

                            body.Append("</w:p>");
                        }
                        break;
                    }

                case CopyBlockType.SurahInfo:
                    {
                        body.Append(
                            "<w:p><w:pPr><w:jc w:val=\"center\"/>" +
                            "<w:spacing w:before=\"120\" w:after=\"0\"/></w:pPr>" +
                            "<w:r><w:rPr><w:sz w:val=\"20\"/><w:szCs w:val=\"20\"/></w:rPr>" +
                            "<w:t xml:space=\"preserve\">");
                        AppendEscapedXmlText(body, block.Text);
                        body.Append("</w:t></w:r></w:p>");
                        break;
                    }
            }
        }

        if (inArabicParagraph)
            body.Append("</w:p>");

        if (!hasContent)
            return string.Empty;

        var pkg = new StringBuilder(body.Length + 700);
        pkg.Append(
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
            "<pkg:package xmlns:pkg=\"http://schemas.microsoft.com/office/2006/xmlPackage\">" +
            "<pkg:part pkg:name=\"/_rels/.rels\" pkg:contentType=\"application/vnd.openxmlformats-package.relationships+xml\">" +
            "<pkg:xmlData><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
            "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"word/document.xml\"/>" +
            "</Relationships></pkg:xmlData></pkg:part>" +
            "<pkg:part pkg:name=\"/word/document.xml\" pkg:contentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\">" +
            "<pkg:xmlData><w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\">" +
            "<w:body>");
        pkg.Append(body);
        pkg.Append("</w:body></w:document></pkg:xmlData></pkg:part></pkg:package>");
        return pkg.ToString();
    }

    private static void AppendFontXml(StringBuilder sb, string? fontFamily)
    {
        if (string.IsNullOrWhiteSpace(fontFamily))
            return;

        sb.Append("<w:rFonts w:ascii=\"");
        AppendEscapedXmlText(sb, fontFamily);
        sb.Append("\" w:hAnsi=\"");
        AppendEscapedXmlText(sb, fontFamily);
        sb.Append("\" w:cs=\"");
        AppendEscapedXmlText(sb, fontFamily);
        sb.Append("\"/>");
    }

    private static void AppendEscapedXmlText(StringBuilder sb, string text)
    {
        foreach (char c in text)
        {
            if (c < 0x20 && c != '\t' && c != '\n' && c != '\r')
                continue;

            switch (c)
            {
                case '&': sb.Append("&amp;"); break;
                case '<': sb.Append("&lt;"); break;
                case '>': sb.Append("&gt;"); break;
                case '"': sb.Append("&quot;"); break;
                default: sb.Append(c); break;
            }
        }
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