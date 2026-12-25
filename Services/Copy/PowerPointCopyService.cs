
//sebelum edit untuk menyalin hasil Copy ke Microsoft PowerPoint dengan format lengkap (font, ukuran, arah baca, perataan) seperti pada Word\

//using System;
//using System.Diagnostics;
//using System.Runtime.InteropServices;

//namespace QuranKemenag.Services.Copy;

//public sealed class PowerPointCopyService
//{
//    // ============================================================
//    // WINDOWS COM API
//    // ============================================================

//    [DllImport(
//        "oleaut32.dll",
//        CharSet = CharSet.Unicode,
//        PreserveSig = false)]
//    private static extern void GetActiveObject(
//        ref Guid rclsid,
//        IntPtr reserved,
//        [MarshalAs(UnmanagedType.Interface)]
//        out object ppunk);


//    // ============================================================
//    // COPY TO POWERPOINT
//    // ============================================================

//    public void CopyToPowerPoint(string text)
//    {
//        if (string.IsNullOrWhiteSpace(text))
//        {
//            Debug.WriteLine(
//                "[PPT COPY] Text kosong.");

//            return;
//        }

//        object? powerPointApp = null;
//        object? presentation = null;

//        try
//        {
//            // ====================================================
//            // 1. CARI POWERPOINT YANG SUDAH TERBUKA
//            // ====================================================

//            powerPointApp =
//                GetRunningPowerPoint();


//            // ====================================================
//            // 2. POWERPOINT BELUM TERBUKA
//            // ====================================================

//            if (powerPointApp == null)
//            {
//                Debug.WriteLine(
//                    "[PPT COPY] PowerPoint belum terbuka.");

//                Type? powerPointType =
//                    Type.GetTypeFromProgID(
//                        "PowerPoint.Application");

//                if (powerPointType == null)
//                {
//                    throw new InvalidOperationException(
//                        "Microsoft PowerPoint tidak ditemukan.");
//                }

//                powerPointApp =
//                    Activator.CreateInstance(
//                        powerPointType);

//                Debug.WriteLine(
//                    "[PPT COPY] Membuka PowerPoint baru.");
//            }
//            else
//            {
//                Debug.WriteLine(
//                    "[PPT COPY] PowerPoint sedang terbuka.");
//            }


//            // ====================================================
//            // 3. VISIBLE
//            // ====================================================

//            dynamic app =
//                powerPointApp;

//            app.Visible = true;


//            // ====================================================
//            // 4. CEK PRESENTATION
//            // ====================================================

//            dynamic presentations =
//                app.Presentations;


//            if (presentations.Count > 0)
//            {
//                // -----------------------------------------------
//                // Sudah ada presentation
//                // -----------------------------------------------

//                presentation =
//                    app.ActivePresentation;

//                Debug.WriteLine(
//                    "[PPT COPY] Menggunakan presentation aktif.");
//            }
//            else
//            {
//                // -----------------------------------------------
//                // Belum ada presentation
//                // -----------------------------------------------

//                presentation =
//                    presentations.Add();

//                Debug.WriteLine(
//                    "[PPT COPY] Membuat presentation baru.");
//            }


//            dynamic activePresentation =
//                presentation;


//            // ====================================================
//            // 5. AMBIL SLIDE AKTIF
//            // ====================================================

//            dynamic? slide = null;


//            try
//            {
//                // ------------------------------------------------
//                // Jika ada window aktif dan slide aktif,
//                // gunakan slide tersebut.
//                // ------------------------------------------------

//                if (app.Windows.Count > 0)
//                {
//                    dynamic window =
//                        app.ActiveWindow;

//                    if (window != null)
//                    {
//                        try
//                        {
//                            slide =
//                                window.View.Slide;
//                        }
//                        catch
//                        {
//                            slide = null;
//                        }
//                    }
//                }
//            }
//            catch
//            {
//                slide = null;
//            }


//            // ====================================================
//            // 6. JIKA TIDAK ADA SLIDE AKTIF
//            // ====================================================

//            if (slide == null)
//            {
//                dynamic slides =
//                    activePresentation.Slides;


//                if (slides.Count == 0)
//                {
//                    // --------------------------------------------
//                    // Presentation benar-benar kosong.
//                    // Buat slide pertama.
//                    // --------------------------------------------

//                    slide =
//                        slides.Add(
//                            1,
//                            12);

//                    Debug.WriteLine(
//                        "[PPT COPY] Membuat slide pertama.");
//                }
//                else
//                {
//                    // --------------------------------------------
//                    // Presentation punya slide,
//                    // tetapi tidak ada slide aktif.
//                    //
//                    // Gunakan slide pertama.
//                    // --------------------------------------------

//                    slide =
//                        slides[1];

//                    Debug.WriteLine(
//                        "[PPT COPY] Menggunakan slide pertama.");
//                }
//            }
//            else
//            {
//                Debug.WriteLine(
//                    "[PPT COPY] Menggunakan slide yang sedang aktif.");
//            }


//            // ====================================================
//            // 7. CEK SHAPE YANG SEDANG DIPILIH
//            // ====================================================

//            dynamic? selectedShape = null;

//            try
//            {
//                if (app.ActiveWindow != null)
//                {
//                    dynamic selection =
//                        app.ActiveWindow.Selection;

//                    if (selection != null)
//                    {
//                        try
//                        {
//                            if (selection.Type == 14 &&
//                                selection.ShapeRange.Count > 0)
//                            {
//                                selectedShape =
//                                    selection.ShapeRange[1];
//                            }
//                        }
//                        catch
//                        {
//                            selectedShape = null;
//                        }
//                    }
//                }
//            }
//            catch
//            {
//                selectedShape = null;
//            }


//            // ====================================================
//            // 8. JIKA ADA TEXTBOX YANG DIPILIH
//            // ====================================================

//            if (selectedShape != null)
//            {
//                try
//                {
//                    dynamic textFrame =
//                        selectedShape.TextFrame;

//                    if (textFrame.HasTextFrame == -1)
//                    {
//                        textFrame.TextRange.Text =
//                            text;

//                        textFrame.TextRange.Font.Size =
//                            24;

//                        Debug.WriteLine(
//                            "[PPT COPY] Teks dimasukkan ke shape yang dipilih.");

//                        return;
//                    }
//                }
//                catch
//                {
//                    // Shape bukan textbox.
//                    // Lanjut membuat textbox pada slide aktif.
//                }
//            }


//            // ====================================================
//            // 9. BUAT TEXTBOX PADA SLIDE AKTIF
//            // ====================================================

//            dynamic shapes =
//                slide.Shapes;


//            dynamic textBox =
//                shapes.AddTextbox(
//                    1,
//                    30,
//                    30,
//                    650,
//                    450);


//            // ====================================================
//            // 10. MASUKKAN TEXT
//            // ====================================================

//            dynamic textFrameNew =
//                textBox.TextFrame;


//            textFrameNew.TextRange.Text =
//                text;


//            textFrameNew.TextRange.Font.Size =
//                24;


//            // ====================================================
//            // 11. DEBUG
//            // ====================================================

//            Debug.WriteLine(
//                "[PPT COPY] Text berhasil dimasukkan ke slide aktif.");
//        }
//        catch (Exception ex)
//        {
//            Debug.WriteLine(
//                "[PPT COPY] ERROR:");

//            Debug.WriteLine(ex);
//        }
//        finally
//        {
//            powerPointApp = null;
//            presentation = null;
//        }
//    }


//    // ============================================================
//    // GET RUNNING POWERPOINT
//    // ============================================================

//    private static object? GetRunningPowerPoint()
//    {
//        try
//        {
//            Guid powerPointGuid =
//                new Guid(
//                    "91493441-5A91-11CF-8700-00AA0060263B");

//            GetActiveObject(
//                ref powerPointGuid,
//                IntPtr.Zero,
//                out object powerPointObject);

//            return powerPointObject;
//        }
//        catch
//        {
//            return null;
//        }
//    }
//}


//sesudah edit untuk menyalin hasil Copy ke Microsoft PowerPoint dengan format lengkap (font, ukuran, arah baca, perataan) seperti pada Word
using System;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;                          // BARU: StringBuilder
using System.Text.RegularExpressions;       // BARU: membaca "N)" di catatan kaki
using QuranKemenag.Models.Copy;

namespace QuranKemenag.Services.Copy;

/// <summary>
/// Mengirim hasil Copy ke Microsoft PowerPoint.
///
/// ALUR (disamakan dengan WordCopyService):
///   1. Cari PowerPoint yang sedang terbuka (atau buka yang baru).
///   2. Tentukan slide tujuan (lihat PrepareTargetSlide).
///   3. Buat satu kotak teks selebar slide.
///   4. Isi kotak teks per BLOK (Arab, terjemahan, isyarat, dst.),
///      dan setiap blok diberi font, ukuran, arah baca, dan rata
///      paragraf sendiri-sendiri.
///
/// CATATAN PENTING:
///   Font tulisan tangan (Lpmq_Hafs_XX) dan font isyarat harus
///   terpasang di komputer, sama seperti saat memakai Word.
///   PowerPoint hanya memakai nama font; ia tidak membawa file font.
/// </summary>
public sealed class PowerPointCopyService
{
    // ============================================================
    // KONSTANTA
    // ============================================================

    /// <summary>
    /// Ukuran font di CopyBlock dibuat untuk dokumen Word (Arab 18,
    /// terjemahan 11). Di slide huruf harus jauh lebih besar agar
    /// terbaca dari jauh, jadi semua ukuran dikalikan angka ini.
    /// Contoh: Arab 18 -> 32, terjemahan 11 -> 20.
    /// </summary>
    private const double SlideFontScale = 1.8;

    /// <summary>Jarak kotak teks dari tepi slide (satuan point).</summary>
    private const float SlideMargin = 40f;

    /// <summary>
    /// Formatter menukar kurung ornamen untuk tulisan tangan agar benar
    /// di Word (﴾ teks ﴿). PowerPoint menata kurung di ujung paragraf
    /// dengan cara berbeda, sehingga hasilnya terbalik. Jika true,
    /// kurung ditukar kembali khusus untuk PowerPoint.
    /// Ubah ke false bila di PowerPoint Anda kurungnya justru jadi salah.
    /// </summary>
    private static readonly bool FlipBracketsForHandwritten = false;

    // Nilai konstanta bawaan PowerPoint (enum COM), ditulis sebagai angka
    // karena kita memakai "dynamic" tanpa referensi Interop.
    private const int PpLayoutBlank = 12;          // layout slide kosong
    private const int PpDirectionLeftToRight = 1;  // arah baca kiri -> kanan
    private const int PpDirectionRightToLeft = 2;  // arah baca kanan -> kiri
    private const int PpAlignLeft = 1;
    private const int PpAlignCenter = 2;
    private const int PpAlignRight = 3;
    private const int MsoTrue = -1;
    private const int MsoFalse = 0;
    private const int MsoAutoSizeNone = 0;            // BARU: kotak tidak berubah ukuran
    private const int MsoAutoSizeTextToFitShape = 2; // teks mengecil otomatis

    // ============================================================
    // TATA LETAK EMPAT KOTAK (BARU)
    //
    // Slide diisi empat kotak teks terpisah, dari atas ke bawah
    // (sesuai sketsa): Ayat, Isyarat, Transliterasi, Terjemahan+catatan kaki.
    // Angka di bawah = BOBOT tinggi tiap kotak (dibagi dari tinggi slide
    // yang tersedia). Kotak yang tidak ada isinya tidak dibuat dan
    // bobotnya dibagi ulang ke kotak lain.
    // Kalau satu kotak terasa terlalu sempit, naikkan bobotnya.
    // ============================================================
    // Kotak Ayat dinaikkan dari 0,22 ke 0,30: teks Arab 32 pt (18 x 1,8)
    // dengan harakat + lingkaran nomor ayat butuh ruang lebih tinggi,
    // sehingga baris tidak terpotong paksa menjadi dua baris yang dempet.
    private const double BoxWeightAyat = 0.30;
    private const double BoxWeightIsyarat = 0.28;
    private const double BoxWeightTransliterasi = 0.12;
    private const double BoxWeightTerjemahan = 0.30;

    /// <summary>Jarak antar kotak (point).</summary>
    private const float BoxGap = 8f;
    private const int MsoShapeTypeSelection = 14;    // Selection.Type = shape

    // BARU: konstanta untuk terjemahan bernomor ayat dan catatan kaki.
    private const int PpAlignJustify = 4;            // rata kiri-kanan
    private const int PpThemeText1 = 13;             // warna teks bawaan tema

    // Font untuk Terjemahan dan Catatan Kaki (sama dengan Word).
    private const string TranslationFontName = "Arial";

    // BARU: jarak antar baris Bahasa Isyarat (kelipatan tinggi baris).
    // Gambar tangan + panah di atas/bawahnya lebih tinggi dari satu baris,
    // jadi jaraknya harus lebih besar agar baris tidak saling menimpa.
    // Cara menyetel: terlalu rapat / bertumpuk -> naikkan (2,0 ...);
    //                terlalu renggang          -> turunkan (1,6 ...).
    private const double SignLanguageLineSpacing = 1.8;

    // BARU: jarak di atas paragraf isyarat (point), supaya tidak menempel
    // ke baris Arab di atasnya.
    private const double SignLanguageSpaceBefore = 14;

    // BARU: jarak antar baris Ayat Arab (kelipatan tinggi baris).
    // Satu paragraf Arab bisa terpotong menjadi beberapa baris di dalam
    // kotak. Font tulisan tangan (Lpmq_Hafs_XX) menaruh harakat dan
    // lingkaran nomor ayat jauh di atas/bawah glyph, jadi jarak baris
    // 1,0 membuat baris saling menempel/bertumpuk.
    // Cara menyetel: masih dempet -> naikkan (1,4 ...);
    //                terlalu renggang -> turunkan (1,1 ...).
    private const double ArabicLineSpacing = 1.45;

    // Jarak di atas paragraf Arab (point), supaya baris pertama tidak
    // menempel ke tepi atas kotak.
    private const double ArabicSpaceBefore = 4;

    // ============================================================
    // WINDOWS COM API
    // ============================================================

    /// <summary>
    /// Mengambil objek PowerPoint yang SUDAH berjalan.
    /// </summary>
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
    // COPY TO POWERPOINT (DATA TERSTRUKTUR)  <-- DIPAKAI DIALOG COPY
    // ============================================================

    /// <summary>
    /// Memasukkan hasil Copy ke PowerPoint dengan format lengkap
    /// (font, ukuran, arah baca, perataan) seperti pada Word.
    /// </summary>
    public CopyOutputResult CopyToPowerPoint(CopyResult result)
    {
        if (result == null || result.IsEmpty)
        {
            Debug.WriteLine("[PPT COPY] CopyResult kosong.");

            return CopyOutputResult.Fail(
                "Tidak ada isi yang dapat dikirim ke PowerPoint.");
        }

        var stopwatch = Stopwatch.StartNew();

        try
        {
            // 1. Ambil / buka PowerPoint.
            dynamic app = GetOrCreatePowerPoint();

            // 2. Ambil / buat presentation.
            dynamic presentation = GetOrCreatePresentation(app);

            // 3. (DIHAPUS) Dulu: jika ada kotak teks terpilih, semua isi
            //    dimasukkan ke kotak itu. Sekarang hasil selalu berupa
            //    kotak-kotak terpisah, jadi langkah ini tidak dipakai.

            // 4. Slide tujuan = slide yang sedang aktif (lihat 2c).
            //    Jika PowerPoint baru dibuka, dibuat satu slide kosong.
            dynamic slide = PrepareTargetSlide(app, presentation);

            // 5-7. (BARU) Buat empat kotak terpisah dan isi masing-masing.
            AddLayoutBoxes(presentation, slide, result);

            Debug.WriteLine(
                "[PPT COPY] CopyResult berhasil dimasukkan ke slide.");

            return CopyOutputResult.Ok(stopwatch.Elapsed);
        }
        catch (Exception ex)
        {
            Debug.WriteLine("[PPT COPY] ERROR:");
            Debug.WriteLine(ex);

            return CopyOutputResult.Fail(
                "Gagal mengirim ke PowerPoint: " + ex.Message,
                stopwatch.Elapsed);
        }
    }


    // ============================================================
    // COPY TO POWERPOINT (TEKS BIASA)  <-- VERSI LAMA, DIPERTAHANKAN
    // ============================================================

    /// <summary>
    /// Versi lama: hanya menempel teks mentah tanpa format font.
    /// Tidak dipakai lagi oleh dialog Copy karena tulisan tangan
    /// akan tampil berantakan. Gunakan overload CopyResult.
    /// </summary>
    public CopyOutputResult CopyToPowerPoint(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return CopyOutputResult.Fail("Teks kosong.");

        // Dibungkus menjadi satu blok Terjemahan (teks Latin biasa)
        // lalu memakai jalur yang sama dengan versi terstruktur.
        var result = new CopyResult();

        result.Blocks.Add(
            new CopyBlock
            {
                Text = text,
                Type = CopyBlockType.Translation,
                FontSize = 11,
                IsRightToLeft = false
            });

        return CopyToPowerPoint(result);
    }


    // ============================================================
    // 1. POWERPOINT APPLICATION
    // ============================================================

    /// <summary>
    /// Mengembalikan PowerPoint yang sedang terbuka. Jika belum ada,
    /// PowerPoint baru dibuka. Lalu dipastikan terlihat di layar.
    /// </summary>
    private static dynamic GetOrCreatePowerPoint()
    {
        object? powerPointApp = GetRunningPowerPoint();

        if (powerPointApp == null)
        {
            Type? powerPointType =
                Type.GetTypeFromProgID("PowerPoint.Application");

            if (powerPointType == null)
            {
                throw new InvalidOperationException(
                    "Microsoft PowerPoint tidak ditemukan.");
            }

            powerPointApp = Activator.CreateInstance(powerPointType);

            Debug.WriteLine("[PPT COPY] Membuka PowerPoint baru.");
        }
        else
        {
            Debug.WriteLine("[PPT COPY] PowerPoint sedang terbuka.");
        }

        dynamic app = powerPointApp!;

        app.Visible = true;

        return app;
    }

    /// <summary>
    /// Mengambil objek PowerPoint yang sudah berjalan,
    /// atau null jika PowerPoint belum dibuka.
    /// </summary>
    private static object? GetRunningPowerPoint()
    {
        try
        {
            Guid powerPointGuid =
                new Guid("91493441-5A91-11CF-8700-00AA0060263B");

            GetActiveObject(
                ref powerPointGuid,
                IntPtr.Zero,
                out object powerPointObject);

            return powerPointObject;
        }
        catch
        {
            return null;
        }
    }


    // ============================================================
    // 2. PRESENTATION
    // ============================================================

    /// <summary>
    /// Memakai presentation yang sedang aktif,
    /// atau membuat yang baru jika belum ada.
    /// </summary>
    private static dynamic GetOrCreatePresentation(dynamic app)
    {
        dynamic presentations = app.Presentations;

        if (presentations.Count > 0)
            return app.ActivePresentation;

        return presentations.Add();
    }


    // ============================================================
    // 3. SHAPE YANG SEDANG DIPILIH USER
    // ============================================================

    /// <summary>
    /// Jika user sedang memilih sebuah kotak teks di slide,
    /// kembalikan shape itu. Jika tidak, kembalikan null.
    /// </summary>
    private static dynamic? GetSelectedTextShape(dynamic app)
    {
        try
        {
            if (app.Windows.Count == 0)
                return null;

            dynamic selection = app.ActiveWindow.Selection;

            if (selection.Type != MsoShapeTypeSelection)
                return null;

            if (selection.ShapeRange.Count == 0)
                return null;

            dynamic shape = selection.ShapeRange[1];

            // HasTextFrame = true berarti shape ini bisa berisi teks.
            return shape.HasTextFrame == MsoTrue ? shape : null;
        }
        catch
        {
            return null;
        }
    }


    // ============================================================
    // 4. SLIDE TUJUAN
    // ============================================================

    /// <summary>
    /// Menentukan slide tempat teks ditaruh.
    ///
    /// ATURAN (menghindari teks bertumpuk):
    ///   - Slide aktif KOSONG        -> dipakai langsung.
    ///   - Slide aktif SUDAH ADA isi -> dibuat slide kosong baru
    ///                                  tepat setelahnya.
    ///
    /// Aturan lama selalu menaruh kotak teks di posisi yang sama
    /// (30, 30), jadi Copy kedua kali menumpuk di atas yang pertama.
    /// Itulah yang membuat tulisan terlihat berantakan.
    /// </summary>
    private static dynamic PrepareTargetSlide(
        dynamic app,
        dynamic presentation)
    {
        dynamic slides = presentation.Slides;

        // -------- Cari slide yang sedang aktif --------
        dynamic? current = null;

        try
        {
            if (app.Windows.Count > 0)
                current = app.ActiveWindow.View.Slide;
        }
        catch
        {
            current = null;
        }

        // -------- Presentation belum punya slide --------
        if (current == null)
        {
            if (slides.Count == 0)
                return slides.Add(1, PpLayoutBlank);

            current = slides[1];
        }


        // BARU: slide aktif DIPAKAI APA ADANYA, walaupun sudah ada isinya.
        // Kutipan ditumpuk di atasnya. Pengguna yang menyiapkan slide
        // kosongnya sendiri. (Slide kosong dibuat otomatis hanya jika
        // PowerPoint baru dibuka atau belum punya slide; lihat di atas.)
        return current;

        // ---- KODE LAMA (tidak dipakai lagi): slide baru jika sudah ada isi ----
        // if (current.Shapes.Count == 0)
        //     return current;
        // int newIndex = (int)current.SlideIndex + 1;
        // dynamic newSlide = slides.Add(newIndex, PpLayoutBlank);
        // try { app.ActiveWindow.View.GotoSlide(newIndex); } catch { }
        // return newSlide;

        //// -------- Slide aktif masih kosong: pakai langsung --------
        //if (current.Shapes.Count == 0)
        //    return current;

        //// -------- Slide sudah ada isi: buat slide baru --------
        //int newIndex = (int)current.SlideIndex + 1;

        //dynamic newSlide = slides.Add(newIndex, PpLayoutBlank);

        //// Pindahkan tampilan ke slide baru agar user langsung melihatnya.
        //try
        //{
        //    app.ActiveWindow.View.GotoSlide(newIndex);
        //}
        //catch
        //{
        //    // Tidak ada window aktif: abaikan.
        //}

        //return newSlide;
    }


    // ============================================================
    // 5. KOTAK TEKS
    // ============================================================

    /// <summary>
    /// Membuat kotak teks selebar slide (dikurangi margin).
    /// Aturan lama memakai lebar tetap 650 point sehingga teks Arab
    /// (yang rata kanan) tidak memanfaatkan lebar slide.
    /// </summary>
    private static dynamic AddFullWidthTextBox(
        dynamic presentation,
        dynamic slide)
    {
        float slideWidth =
            (float)presentation.PageSetup.SlideWidth;

        float slideHeight =
            (float)presentation.PageSetup.SlideHeight;

        // Orientation 1 = horizontal.
        dynamic textBox =
            slide.Shapes.AddTextbox(
                1,
                SlideMargin,
                SlideMargin,
                slideWidth - (SlideMargin * 2),
                slideHeight - (SlideMargin * 2));

        // Teks otomatis turun ke baris baru di tepi kotak.
        textBox.TextFrame.WordWrap = MsoTrue;

        return textBox;
    }

    /// <summary>
    /// Jika teks lebih panjang dari tinggi kotak, PowerPoint
    /// mengecilkan hurufnya otomatis (Shrink text on overflow).
    /// </summary>
    private static void EnableShrinkOnOverflow(dynamic textBox)
    {
        try
        {
            textBox.TextFrame2.AutoSize = MsoAutoSizeTextToFitShape;
        }
        catch
        {
            // Versi PowerPoint lama tidak mendukung: abaikan.
        }
    }

    // ============================================================
    // EMPAT KOTAK TERPISAH (BARU)
    // ============================================================

    /// <summary>
    /// Memisahkan blok per jenis lalu membuat kotak teks terpisah:
    ///   1) Ayat (Arab)  2) Isyarat  3) Transliterasi
    ///   4) Terjemahan + catatan kaki (satu kotak).
    /// Tiap kotak diisi dengan FillTextFrame yang sudah ada, jadi
    /// font Unicode / Handwritten, nomor ayat, dan indentasi gantung
    /// tetap berlaku. Label rujukan (SurahInfo) tidak dipakai.
    /// </summary>
    private static void AddLayoutBoxes(
        dynamic presentation,
        dynamic slide,
        CopyResult result)
    {
        // ---------- 1. Pisahkan blok per kotak ----------
        var ayat = new CopyResult();
        var isyarat = new CopyResult();
        var transliterasi = new CopyResult();
        var terjemahan = new CopyResult();

        foreach (CopyBlock block in result.Blocks)
        {
            switch (block.Type)
            {
                case CopyBlockType.Arabic:
                    ayat.Blocks.Add(block);
                    break;

                case CopyBlockType.SignLanguage:
                    isyarat.Blocks.Add(block);
                    break;

                case CopyBlockType.Transliteration:
                    transliterasi.Blocks.Add(block);
                    break;

                // Terjemahan dan catatan kaki dalam SATU kotak.
                case CopyBlockType.Translation:
                case CopyBlockType.Footnote:
                    terjemahan.Blocks.Add(block);
                    break;

                    // SurahInfo (label) dan Separator tidak dipakai.
            }
        }

        // ---------- 2. Kotak yang ada isinya, urut dari atas ----------
        var boxes = new List<(string Name, CopyResult Content, double Weight)>();

        if (ayat.Blocks.Count > 0)
            boxes.Add(("Kutip - Ayat", ayat, BoxWeightAyat));

        if (isyarat.Blocks.Count > 0)
            boxes.Add(("Kutip - Isyarat", isyarat, BoxWeightIsyarat));

        if (transliterasi.Blocks.Count > 0)
            boxes.Add(("Kutip - Transliterasi", transliterasi, BoxWeightTransliterasi));

        if (terjemahan.Blocks.Count > 0)
            boxes.Add(("Kutip - Terjemahan", terjemahan, BoxWeightTerjemahan));

        if (boxes.Count == 0)
            return;

        // ---------- 3. Hitung ukuran ----------
        float slideWidth = (float)presentation.PageSetup.SlideWidth;
        float slideHeight = (float)presentation.PageSetup.SlideHeight;

        float boxWidth = slideWidth - (SlideMargin * 2);

        // Tinggi yang tersedia dibagi sesuai bobot kotak yang ada.
        float available =
            slideHeight - (SlideMargin * 2) - (BoxGap * (boxes.Count - 1));

        double totalWeight = 0;

        foreach (var box in boxes)
            totalWeight += box.Weight;

        // ---------- 4. Buat dan isi kotak dari atas ke bawah ----------
        float top = SlideMargin;

        foreach (var box in boxes)
        {
            float height = (float)(available * box.Weight / totalWeight);

            dynamic textBox =
                slide.Shapes.AddTextbox(
                    1,                 // 1 = horizontal
                    SlideMargin,
                    top,
                    boxWidth,
                    height);

            // Nama kotak muncul di Selection Pane (Home > Arrange > Selection Pane).
            textBox.Name = box.Name;

            textBox.TextFrame.WordWrap = MsoTrue;

            // PENTING: kotak baru dari AddTextbox otomatis MEMBESAR mengikuti
            // teks, sehingga tinggi yang kita tentukan hilang dan teks
            // meluber keluar slide. Matikan dulu, baru isi.
            try { textBox.TextFrame2.AutoSize = MsoAutoSizeNone; }
            catch { /* abaikan */ }

            textBox.Height = height;

            FillTextFrame(textBox.TextFrame, box.Content);

            // Setelah terisi: jika teks lebih tinggi dari kotak, PowerPoint
            // mengecilkan hurufnya agar muat dalam tinggi kotak.
            EnableShrinkOnOverflow(textBox);

            // Pastikan ukuran dan posisi kotak tidak bergeser.
            textBox.Height = height;
            textBox.Top = top;

            top += height + BoxGap;
        }
    }



    // ============================================================
    // 6. ISI TEKS PER BLOK
    // ============================================================

    /// <summary>
    /// Mengisi kotak teks dengan seluruh blok pada CopyResult.
    /// Setiap blok ditambahkan sebagai paragraf baru, lalu diformat
    /// sesuai jenisnya (Arab, terjemahan, isyarat, footnote, dst.).
    /// </summary>
    private static void FillTextFrame(
        dynamic textFrame,
        CopyResult result)
    {
        // Kosongkan isi lama (penting jika kita mengisi shape terpilih).
        textFrame.TextRange.Text = string.Empty;

        // BARU: lebar kolom nomor ayat (dihitung sekali) dan TextFrame2,
        // dipakai untuk indentasi gantung per paragraf.
        double translationIndent =
            GetTranslationIndent(result) * SlideFontScale;

        // TextFrame2 dipakai untuk indentasi gantung per paragraf. Null jika
        // shape tidak mendukung TextFrame2 (mis. placeholder aneh) -- semua
        // pemakaiannya sudah dibungkus try/catch.
        dynamic? textFrame2 = null;

        try { textFrame2 = textFrame.Parent.TextFrame2; }
        catch { /* abaikan: indentasi gantung dilewati */ }

        bool lastWasSeparator = true;   // true: separator awal diabaikan

        foreach (CopyBlock block in result.Blocks)
        {
            // ---------------- SEPARATOR ----------------
            // Jarak antar ayat/surah berupa satu baris kosong kecil.
            // Separator beruntun digabung agar jaraknya tidak terlalu lebar.

            if (block.Type == CopyBlockType.Separator)
            {
                if (!lastWasSeparator)
                {
                    InsertBlankParagraph(textFrame);
                    lastWasSeparator = true;
                }

                continue;
            }

            if (string.IsNullOrWhiteSpace(block.Text))
                continue;

            // ---------------- BLOK BERISI TEKS ----------------

            // PowerPoint memakai "\r" sebagai pemisah paragraf.
            string text =
            block.Text
                .Replace("\r\n", "\r")
                .Replace("\n", "\r")
                .TrimEnd('\r');

            // BARU: nomor ayat + titik + TAB di depan terjemahan, dan
            // catatan kaki "1) isi" -> "1<TAB>isi".
            if (block.Type == CopyBlockType.Translation &&
                !string.IsNullOrEmpty(block.Marker))
            {
                text = block.Marker + ".\t" + text;
            }
            else if (block.Type == CopyBlockType.Footnote)
            {
                text = BuildFootnoteText(block.Text);
            }

            // Tulisan tangan: kurung ornamen ditukar kembali      // <-- BARU
            // (khusus PowerPoint, lihat FlipBracketsForHandwritten).

            //untuk merapihkan export font handwriten agar dari kanan ke kiri

            //if (FlipBracketsForHandwritten &&
            //    block.Type == CopyBlockType.Arabic &&
            //    IsHandwrittenFont(block.FontFamily))
            //{
            //    text = FlipOrnateBrackets(text);
            //}

            //Edit awal
            // Tulisan tangan: balik ke urutan logis + paksa kanan-ke-kiri,
            // supaya saat terpotong jadi 2 baris, awal ayat ada di atas.
            if (block.Type == CopyBlockType.Arabic &&
                IsHandwrittenFont(block.FontFamily))
            {
                text = ToLogicalRtlText(text);

                // Hanya jika kurung ornamen salah arah (lihat konstanta).
                if (FlipBracketsForHandwritten)
                {
                    text = FlipOrnateBrackets(text);
                }
            }
            //Edit akhir

            

            // REVISI: blok yang disambung (JoinWithNext) diakhiri spasi,
            // bukan "\r" (paragraf baru), agar ayat Arab satu paragraf.
            string ending =
                block.JoinWithNext
                    ? " "
                    : "\r";

            dynamic range =
    textFrame.TextRange.InsertAfter(text + ending);

            FormatBlock(range, block);

            // BARU: warna, Arial, rata kiri-kanan, jarak, dan indentasi
            // gantung (juga membersihkan sisa format dari blok sebelumnya).
            ApplyTranslationLayout(
                textFrame2,
                range,
                block,
                translationIndent);

            lastWasSeparator = false;
        }

        RemoveTrailingParagraph(textFrame);
    }

    /// <summary>
    /// Menambah satu paragraf kosong berukuran kecil sebagai jarak.
    /// </summary>
    private static void InsertBlankParagraph(dynamic textFrame)
    {
        dynamic blank = textFrame.TextRange.InsertAfter("\r");

        try
        {
            blank.Font.Size = 10;
        }
        catch
        {
            // Abaikan.
        }
    }

    /// <summary>
    /// Setiap blok memasukkan "\r" di akhir, sehingga paragraf terakhir
    /// kosong. Hapus agar tidak ada baris kosong di bawah kotak teks.
    /// </summary>
    private static void RemoveTrailingParagraph(dynamic textFrame)
    {
        try
        {
            dynamic all = textFrame.TextRange;

            string text = (string)all.Text;

            if (text.EndsWith("\r"))
                all.Characters(text.Length, 1).Delete();
        }
        catch
        {
            // Tidak fatal: hanya ada satu baris kosong tambahan.
        }
    }

    /// <summary>
    /// True jika font blok adalah font tulisan tangan (Lpmq_Hafs_XX).
    /// Aturan yang sama dipakai QuranCopyFormatter.GetArabicFontFamily.
    /// </summary>
    private static bool IsHandwrittenFont(string? fontFamily)
    {
        return !string.IsNullOrWhiteSpace(fontFamily) &&
               fontFamily.StartsWith(
                   "Lpmq_Hafs_",
                   StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Menukar dua kurung ornamen:
    ///   U+FD3F ﴿  <->  U+FD3E ﴾
    /// Karakter lain tidak diubah.
    /// </summary>
    private static string FlipOrnateBrackets(string text)
    {
        char[] chars = text.ToCharArray();

        for (int i = 0; i < chars.Length; i++)
        {
            if (chars[i] == '\uFD3F')
                chars[i] = '\uFD3E';
            else if (chars[i] == '\uFD3E')
                chars[i] = '\uFD3F';
        }

        return new string(chars);
    }

    //Powerpoint dari kanan ke kiri
    // Mengubah teks tulisan tangan dari urutan "visual" (kiri-ke-kanan)
    // menjadi urutan "logis" (kata pertama dulu), lalu memaksa tiap
    // glyph dibaca kanan-ke-kiri tanpa karakter yang tampil sebagai kotak.
    private static string ToLogicalRtlText(string text)
    {
        // Ambil karakter satu per satu, buang spasi di awal dan akhir.
        char[] chars = text.Trim().ToCharArray();

        // Balik urutannya: dari visual (kiri-ke-kanan)
        // menjadi logis (kata pertama di awal).
        Array.Reverse(chars);

        // Penampung hasil (lebih cepat daripada menyambung string).
        var result = new System.Text.StringBuilder(chars.Length * 2);

        foreach (char c in chars)
        {
            // Tulis karakter apa adanya.
            result.Append(c);

            // Glyph kata tulisan tangan ada di area "Private Use"
            // (U+E000 sampai U+F8FF). Setelah tiap glyph, tambahkan
            // tanda kanan-ke-kiri U+200F (tidak terlihat) agar PowerPoint
            // menata glyph ini dari kanan ke kiri.
            if (c >= '\uE000' && c <= '\uF8FF')
            {
                result.Append('\u200F');
            }
        }

        // Kembalikan teks yang sudah diatur.
        return result.ToString();
    }

    // ============================================================
    // 7. FORMAT PER JENIS BLOK
    // ============================================================

    /// <summary>
    /// Mengatur font, ukuran, arah baca, dan perataan satu blok.
    /// </summary>
    private static void FormatBlock(dynamic range, CopyBlock block)
    {
        // ---------- Ukuran ----------
        double baseSize = block.FontSize > 0 ? block.FontSize : 11;

        range.Font.Size = (float)Math.Round(baseSize * SlideFontScale);

        // ---------- Font ----------
        // Hanya diisi bila blok menentukan font (Arab dan isyarat).
        // Terjemahan memakai font bawaan template.
        if (!string.IsNullOrWhiteSpace(block.FontFamily))
            ApplyFont(range, block.FontFamily!);
        else
            ApplyThemeBodyFont(range);

        // ---------- Cetak miring (BARU) ----------
        // Hanya transliterasi yang miring. Nilainya DISET EKSPLISIT untuk
        // SEMUA blok (miring atau tidak) supaya miring tidak "menular" ke
        // blok berikutnya: teks yang disisipkan di PowerPoint mewarisi
        // format teks sebelumnya.
        try
        {
            range.Font.Italic =
                block.Type == CopyBlockType.Transliteration
                    ? MsoTrue     // -1 = ya
                    : MsoFalse;   //  0 = tidak
        }
        catch
        {
            // Abaikan: pemformatan tidak boleh membatalkan proses copy.
        }

        // ---------- Arah baca & perataan ----------
        switch (block.Type)
        {
            case CopyBlockType.Arabic:
                // Arab: kanan ke kiri, rata kanan.
                SetParagraph(
                    range,
                    PpDirectionRightToLeft,
                    PpAlignRight);
                break;

            case CopyBlockType.SurahInfo:
                // Referensi "(Al-Fatihah/1: 1)": di tengah.
                SetParagraph(
                    range,
                    PpDirectionLeftToRight,
                    PpAlignCenter);
                break;

            // BARU: Bahasa Isyarat rata KANAN, seperti di halaman baca.
            // Arah baca tetap kiri ke kanan agar "rata kanan" berarti
            // kanan secara visual.
            case CopyBlockType.SignLanguage:
                SetParagraph(
                    range,
                    PpDirectionLeftToRight,
                    PpAlignRight);
                break;

            default:
                // Terjemahan, transliterasi, footnote: kiri ke kanan, rata kiri.
                SetParagraph(
                    range,
                    PpDirectionLeftToRight,
                    PpAlignLeft);
                break;
        }

        // ---------- Jarak antar paragraf ----------
        try
        {
            range.ParagraphFormat.LineRuleAfter = MsoFalse; // satuan point
            range.ParagraphFormat.SpaceAfter = 6;
            range.ParagraphFormat.SpaceBefore = 0;

            // Jarak BARIS (bukan jarak antar paragraf). Blok Arab dipisah
            // ke beberapa baris di dalam kotak, jadi dipakai kelipatan
            // baris; blok lain diset 1,0 supaya tidak mewarisi jarak blok
            // sebelumnya. Nilai detail untuk Arab/Isyarat diatur ulang
            // di ApplyTranslationLayout.
            range.ParagraphFormat.LineRuleWithin = MsoTrue; // satuan "baris"
            range.ParagraphFormat.SpaceWithin =
                block.Type == CopyBlockType.Arabic
                    ? ArabicLineSpacing
                    : 1.0;
        }
        catch
        {
            // Abaikan.
        }
    }

    // Mengembalikan teks ke font isi bawaan tema PowerPoint ("+mn-lt" =
    // Minor Latin, font isi tema yang sedang dipakai).
    private static void ApplyThemeBodyFont(dynamic range)
    {
        const string themeBodyFont = "+mn-lt";

        try { range.Font.Name = themeBodyFont; } catch { }
        try { range.Font.NameAscii = themeBodyFont; } catch { }
        try { range.Font.NameOther = themeBodyFont; } catch { }
    }

    /// <summary>
    /// Menerapkan nama font ke semua jenis huruf yang dikenal PowerPoint.
    /// Ini padanan dari Font.Name + Font.NameBi pada Word.
    ///
    /// PowerPoint menyimpan nama font terpisah untuk:
    ///   - Name / NameAscii / NameOther : huruf Latin
    ///   - NameComplexScript            : huruf Arab, Ibrani, dst.
    /// Jika NameComplexScript tidak diisi, huruf Arab memakai font
    /// bawaan sehingga tulisan tangan tampil sebagai simbol aneh.
    /// </summary>
    private static void ApplyFont(dynamic range, string fontFamily)
    {
        try { range.Font.Name = fontFamily; } catch { }
        try { range.Font.NameAscii = fontFamily; } catch { }
        try { range.Font.NameOther = fontFamily; } catch { }
        try { range.Font.NameComplexScript = fontFamily; } catch { }
    }

    /// <summary>
    /// Mengatur arah baca dan perataan paragraf.
    /// Dibungkus try/catch agar satu pengaturan yang gagal
    /// tidak membatalkan seluruh proses Copy.
    /// </summary>
    private static void SetParagraph(
        dynamic range,
        int direction,
        int alignment)
    {
        try { range.ParagraphFormat.TextDirection = direction; } catch { }
        try { range.ParagraphFormat.Alignment = alignment; } catch { }
    }

    // ============================================================
    // TERJEMAHAN BERNOMOR AYAT DAN CATATAN KAKI (BARU)
    //
    // Disamakan dengan hasil Word. Semua ukuran Word dikalikan
    // SlideFontScale karena huruf di slide lebih besar.
    // ============================================================

    // Lebar kolom nomor ayat (pt, ukuran Word) dari nomor ayat TERPANJANG
    // pada seluruh kutipan: 1 angka = 15,4 ; 2 angka = 21,7 ; 3 angka = 28.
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

    // "1) isi\n2) isi" -> "1<TAB>isi\r2<TAB>isi"
    // (PowerPoint memakai \r sebagai pemisah paragraf.)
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

    // Dipanggil untuk SETIAP blok, sesudah FormatBlock.
    // Mengatur warna, font, jarak, rata kiri-kanan, dan indentasi gantung
    // untuk Terjemahan dan Catatan Kaki, dan MEMBERSIHKAN sisa format di
    // blok lain (PowerPoint meneruskan format teks sebelumnya ke teks
    // yang disisipkan sesudahnya).
    private static void ApplyTranslationLayout(
        dynamic? textFrame2,
        dynamic range,
        CopyBlock block,
        double translationIndent)
    {
        bool isTranslation = block.Type == CopyBlockType.Translation;
        bool isFootnote = block.Type == CopyBlockType.Footnote;

        // ---------- Warna ----------
        // Catatan kaki abu-abu tua (#4B5563 = 6509899); blok lain kembali
        // ke warna teks bawaan tema supaya abu-abu tidak "menular".
        try
        {
            if (isFootnote)
                range.Font.Color.RGB = 6509899;
            else
                range.Font.Color.ObjectThemeColor = PpThemeText1;
        }
        catch
        {
            // Abaikan.
        }

        // ---------- Jarak baris (BARU) ----------
        //
        // Isyarat berupa gambar tangan yang TINGGI (ada panah di atas dan
        // bawah). Dengan jarak baris tunggal dan pengecilan otomatis, baris
        // isyarat saling menimpa dan menabrak ayat di atasnya, jadi:
        //   - jarak baris isyarat diperlebar (1,8 kali tinggi baris),
        //   - diberi jarak atas supaya tidak menempel ke Arab.
        // Ayat Arab juga memakai jarak baris lebih dari 1,0 karena satu
        // paragraf bisa terpotong menjadi beberapa baris dan glyph
        // tulisan tangan tinggi (harakat + nomor ayat).
        // Blok lain DIKEMBALIKAN ke jarak baris tunggal (1,0): paragraf yang
        // disisipkan sesudahnya mewarisi format paragraf sebelumnya.
        try
        {
            range.ParagraphFormat.LineRuleWithin = MsoTrue;    // satuan "baris"

            if (block.Type == CopyBlockType.SignLanguage)
            {
                // Angka diatur di konstanta SignLanguageLineSpacing.
                range.ParagraphFormat.SpaceWithin = SignLanguageLineSpacing;

                range.ParagraphFormat.LineRuleBefore = MsoFalse;  // satuan point
                range.ParagraphFormat.SpaceBefore = SignLanguageSpaceBefore;
            }
            else if (block.Type == CopyBlockType.Arabic)
            {
                // Angka diatur di konstanta ArabicLineSpacing.
                range.ParagraphFormat.SpaceWithin = ArabicLineSpacing;

                range.ParagraphFormat.LineRuleBefore = MsoFalse;  // satuan point
                range.ParagraphFormat.SpaceBefore = ArabicSpaceBefore;
            }
            else
            {
                range.ParagraphFormat.SpaceWithin = 1.0;
            }
        }
        catch
        {
            // Abaikan: pengaturan jarak tidak boleh membatalkan proses copy.
        }

        // ---------- Font, ukuran, rata kiri-kanan, jarak ----------
        if (isTranslation || isFootnote)
        {
            ApplyFont(range, TranslationFontName);

            if (isFootnote)
            {
                // Catatan kaki 9 pt (ukuran Word) x SlideFontScale.
                try { range.Font.Size = (float)Math.Round(9 * SlideFontScale); }
                catch { }
            }

            try { range.ParagraphFormat.Alignment = PpAlignJustify; }
            catch { }

            try
            {
                range.ParagraphFormat.LineRuleBefore = MsoFalse;  // satuan point
                range.ParagraphFormat.LineRuleAfter = MsoFalse;
                range.ParagraphFormat.SpaceBefore = isTranslation ? 8 : 0;
                range.ParagraphFormat.SpaceAfter = 2;   // kecil: catatan kaki rapat di bawah ayat
            }
            catch
            {
                // Abaikan.
            }
        }

        // ---------- Indentasi gantung ----------
        double left = 0;
        double first = 0;

        if (isTranslation && !string.IsNullOrEmpty(block.Marker))
        {
            // Nomor ayat di tepi kiri, teks mulai di "translationIndent".
            left = translationIndent;
            first = -translationIndent;
        }
        else if (isFootnote)
        {
            // Lebar kolom nomor catatan kaki dari nomor terpanjang di blok.
            int digits = 1;

            foreach (string line in block.Text.Replace("\r\n", "\n").Split('\n'))
            {
                var m = Regex.Match(line.Trim(), @"^(\d+)\)");

                if (m.Success && m.Groups[1].Length > digits)
                    digits = m.Groups[1].Length;
            }

            double hang = (digits * 5.2 + 5) * SlideFontScale;

            // Nomor catatan kaki mulai sejajar dengan teks terjemahan,
            // isinya menjorok sebesar "hang".
            left = translationIndent + hang;
            first = -hang;
        }

        // Diset untuk SEMUA blok (nol untuk blok lain) agar indentasi
        // tidak diwarisi dari paragraf sebelumnya.
        if (textFrame2 is null)
            return;   // shape tanpa TextFrame2: tanpa indentasi gantung.

        try
        {
            dynamic para =
                textFrame2.TextRange.Characters(
                    range.Start,
                    range.Length);

            para.ParagraphFormat.LeftIndent = (float)left;
            para.ParagraphFormat.FirstLineIndent = (float)first;

            // TAB setelah nomor berhenti tepat di kolom teks.
            if (left > 0)
            {
                try { para.ParagraphFormat.TabStops.Add(1, (float)left); }  // 1 = rata kiri
                catch { }
            }
        }
        catch
        {
            // Abaikan: tanpa indentasi gantung, hasil tetap terbaca.
        }
    }
}