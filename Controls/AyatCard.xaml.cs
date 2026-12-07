using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Linq;
using System.Text;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Text;
using Microsoft.Extensions.DependencyInjection;

using Windows.ApplicationModel.DataTransfer;
//using Windows.UI.Text;

using QuranKemenag.Models;
using QuranKemenag.Services;
using QuranKemenag.Services.Font;

using QuranKemenag.Services.Page;

using QuranKemenag.Models.Copy;     // CopyOptions, CopyTarget, ArabicCopyFont
using QuranKemenag.Services.Copy;   // QuranCopyFormatter, WordCopyService, PowerPointCopyService
         // Debug.WriteLine

//edit tambahan
using QuranKemenag.Services.Text;
using System.Net.NetworkInformation;




namespace QuranKemenag.Controls;

/// <summary>
/// Code-behind for AyatCard UserControl.
///
/// DataContext diharapkan berupa Models.Ayat.
///
/// AyatCard menangani:
/// - visibility terjemahan + footnote
/// - visibility bahasa isyarat
/// - ukuran font
/// - selected ayat / highlight
/// - font bahasa isyarat
/// </summary>
public sealed partial class AyatCard : UserControl
{
    // =========================================================
    // CACHE FONT ISYARAT
    // =========================================================
    //
    // Font Isyarat sama untuk seluruh AyatCard.
    //
    // Jangan ambil FontManager dari DI setiap ayat.
    // Kita ambil sekali lalu gunakan kembali.
    // =========================================================

    private static FontFamily? _isyaratFont;
    public event EventHandler<Ayat>? AyatSelected;
    private BookmarkService? _bookmarkService;
    public event EventHandler? LastReadingChanged;


    private readonly IFontManager _fontManager = new FontManager();
    private readonly IGlyphMeasurer _handwrittenGlyphMeasurer =
    new TextBlockGlyphMeasurer();
    public FontFamily BismillahFont =>
    _fontManager.GetUnicodeFont();

    public AyatCard()
    {
        InitializeComponent();

        DataContextChanged += AyatCard_DataContextChanged;

        _bookmarkService = App.Services?.GetService<BookmarkService>();
    }


    // =========================================================
    // DATA CONTEXT
    // =========================================================

    private void AyatCard_DataContextChanged(
    FrameworkElement sender,
    DataContextChangedEventArgs args)
    {
        if (args.NewValue is not Ayat ayat)
        {
            // When DataContext is removed or the card is recycled,
            // ensure the last-reading indicator does not retain
            // visibility from a previous DataContext.
            if (DispatcherQueue.HasThreadAccess)
            {
                PART_LastReadingIndicator.Visibility =
                    Visibility.Collapsed;
            }
            else
            {
                DispatcherQueue.TryEnqueue(() =>
                {
                    PART_LastReadingIndicator.Visibility =
                        Visibility.Collapsed;
                });
            }

            return;
        }

        _ = LoadBookmarkStatusAsync(ayat);

        IsBookmarked = ayat.IsBookmarked;

        if (IsBookmarked)
        {
            PART_BookmarkButton.Content = "🔖 Bookmarked";
            ToolTipService.SetToolTip(
                PART_BookmarkButton,
                "Hapus Bookmark");

        }
        else
        {
            PART_BookmarkButton.Content = "🔖 Bookmark";

            ToolTipService.SetToolTip(
                PART_BookmarkButton,
                "Tambah Bookmark");
        }

        if (ayat.KodeFont == 0)
        {
            // Computer Font
            PART_TextTeks.Visibility =
                Visibility.Visible;

            PART_HandwrittenCanvas.Visibility =
                Visibility.Collapsed;

            PART_HandwrittenCanvas.Children.Clear();
        }
        else
        {
            // Handwritten Manuscript
            PART_TextTeks.Visibility =
                Visibility.Collapsed;

            PART_HandwrittenCanvas.Visibility =
                Visibility.Visible;

            RenderHandwritten(ayat);
        }

        // =====================================================
        // HEADER SURAH
        // =====================================================

        PART_SurahHeader.Visibility =
            ayat.IsSurahStart
                ? Visibility.Visible
                : Visibility.Collapsed;


        // =====================================================
        // BISMILLAH
        // =====================================================
        //sebelumnya bismilahnya belum menyesuaikan font, sekarang sudah menyesuaikan font handwriten/atau unicode
        //PART_Bismillah.Visibility =
        //    ayat.ShowBismillah
        //        ? Visibility.Visible
        //        : Visibility.Collapsed;
        //sesudah edit
        // =====================================================
        // BISMILLAH
        // =====================================================
        // Computer Font (KodeFont == 0) -> TextBlock Unicode.
        // Handwritten   (KodeFont != 0) -> kanvas tulisan tangan.
        // Hanya salah satu yang tampil, dan keduanya disembunyikan
        // jika surah ini tidak memakai Bismillah (mis. At-Taubah).

        bool isHandwrittenMode = ayat.KodeFont != 0;

        PART_Bismillah.Visibility =
            ayat.ShowBismillah && !isHandwrittenMode
                ? Visibility.Visible
                : Visibility.Collapsed;

        PART_BismillahCanvas.Visibility =
            ayat.ShowBismillah && isHandwrittenMode
                ? Visibility.Visible
                : Visibility.Collapsed;

        if (ayat.ShowBismillah && isHandwrittenMode)
        {
            // Pengambilan data bersifat async, jadi dijalankan di latar.
            _ = RenderBismillahHandwrittenAsync();
        }
        else
        {
            // Bersihkan gambar lama (kartu bisa dipakai ulang untuk ayat lain).
            PART_BismillahCanvas.Children.Clear();
        }


        // =====================================================
        // KODE LAMA
        // =====================================================

        UpdateTranslationVisibility(ayat);

        UpdateHighlight();

        // Nomor ayat hanya ditampilkan untuk mode Unicode.
        //    PART_AyatNumber.Visibility =
        //ayat.KodeFont == 0
        //    ? Visibility.Visible
        //    : Visibility.Collapsed;

        //    if (ayat.KodeFont == 0)
        //    {
        //        DispatcherQueue.TryEnqueue(
        //            PositionAyatNumber);
        //    }

        // Nomor ayat ditampilkan di kedua mode (Computer Font & Handwritten).
        PART_AyatNumber.Visibility = Visibility.Visible;

        DispatcherQueue.TryEnqueue(
            PositionAyatNumber);

        // Ensure last-reading indicator is evaluated for the new DataContext
        // so recycled cards update their indicator state immediately.
        UpdateLastReadingIndicator();
    }





    // =========================================================
    // SHOW TRANSLATION
    // =========================================================
    //
    // Mengontrol:
    // 1. Terjemahan
    // 2. Catatan kaki
    //
    // Jika ShowTranslation = false:
    // terjemahan DAN footnote disembunyikan.
    // =========================================================

    public static readonly DependencyProperty ShowTranslationProperty =
        DependencyProperty.Register(
            nameof(ShowTranslation),
            typeof(bool),
            typeof(AyatCard),
            new PropertyMetadata(
                true,
                OnDisplayOptionChanged));

    // SHOW TRANSLITERASI: true = kotak transliterasi Latin ditampilkan.
    public static readonly DependencyProperty ShowTransliterationProperty =
        DependencyProperty.Register(
            nameof(ShowTransliteration),
            typeof(bool),
            typeof(AyatCard),
            new PropertyMetadata(true, OnDisplayOptionChanged));

    public bool ShowTransliteration
    {
        get => (bool)GetValue(ShowTransliterationProperty);
        set => SetValue(ShowTransliterationProperty, value);
    }


    public bool ShowTranslation
    {
        get => (bool)GetValue(ShowTranslationProperty);

        set => SetValue(
            ShowTranslationProperty,
            value);
    }

    


    // =========================================================
    // SHOW ISYARAT
    // =========================================================

    public static readonly DependencyProperty ShowIsyaratProperty =
        DependencyProperty.Register(
            nameof(ShowIsyarat),
            typeof(bool),
            typeof(AyatCard),
            new PropertyMetadata(
                true,
                OnDisplayOptionChanged));


    public bool ShowIsyarat
    {
        get => (bool)GetValue(ShowIsyaratProperty);

        set => SetValue(
            ShowIsyaratProperty,
            value);
    }


    // =========================================================
    // UKURAN FONT ARAB (DependencyProperty)
    // =========================================================
    //
    // DependencyProperty adalah jenis "properti" khusus di WinUI yang
    // bisa dipakai untuk binding XAML dan bisa memberi tahu kita
    // ketika nilainya berubah.
    //
    // Properti ini menyimpan ukuran teks Arab untuk SATU kartu ayat.
    // Nilainya diisi oleh ReaderView setiap kali user menggeser slider
    // "Ukuran Teks Arab" atau mengganti Preset Tampilan:
    //
    //   Slider / Preset -> MainViewModel.ArabicFontSize
    //                   -> ReaderView (card.ArabicFontSize = ...)
    //                   -> AyatCard (properti di bawah ini)
    // =========================================================

    public static readonly DependencyProperty ArabicFontSizeProperty =
        DependencyProperty.Register(
            nameof(ArabicFontSize),   // nama properti: "ArabicFontSize"
            typeof(double),           // tipe nilainya: angka desimal
            typeof(AyatCard),         // dimiliki oleh class AyatCard
            new PropertyMetadata(
                42.0,                    // nilai awal (default) = 42
                OnArabicFontSizeChanged  // dipanggil otomatis setiap nilainya berubah
            ));


    // Pembungkus agar properti mudah dipakai di kode seperti biasa:
    //   card.ArabicFontSize = 47;     (menulis)
    //   var size = card.ArabicFontSize; (membaca)
    // Nilai sebenarnya disimpan oleh sistem DependencyProperty di atas.
    public double ArabicFontSize
    {
        get => (double)GetValue(ArabicFontSizeProperty);

        set => SetValue(
            ArabicFontSizeProperty,
            value);
    }


    // =========================================================
    // CALLBACK: DIPANGGIL SAAT ArabicFontSize BERUBAH
    // =========================================================
    //
    // Method ini dijalankan otomatis oleh WinUI setiap kali nilai
    // ArabicFontSize berubah (misalnya dari 42 menjadi 47).
    //
    // Harus "static" karena aturan DependencyProperty. Parameter:
    //   d -> kartu mana yang berubah
    //   e -> berisi nilai lama (e.OldValue) dan nilai baru (e.NewValue)
    //
    // Di sini kita hanya meneruskan perintah ke kartu yang bersangkutan
    // supaya tulisan handwritten digambar ulang dengan ukuran baru.
    private static void OnArabicFontSizeChanged(
        DependencyObject d,
        DependencyPropertyChangedEventArgs e)
    {
        // Pastikan yang berubah memang AyatCard, lalu minta digambar ulang.
        if (d is AyatCard card)
            card.RefreshHandwritten();
    }


    /// <summary>
    /// Menggambar ulang ayat Handwritten saat ukuran Arab berubah.
    /// Mode Computer Font tidak perlu karena memakai binding FontSize.
    /// </summary>
    private void RefreshHandwritten()
    {
        // Hanya lanjut jika kartu ini sedang menampilkan ayat Handwritten.
        //   - DataContext bukan Ayat -> belum ada data, tidak ada yang digambar
        //   - KodeFont == 0          -> mode Computer Font (Unicode); TextBlock-nya
        //                               sudah ikut berubah lewat binding FontSize,
        //                               jadi tidak perlu digambar ulang
        if (DataContext is not Ayat ayat || ayat.KodeFont == 0)
            return;

        // Ditunda sebentar lewat DispatcherQueue supaya tidak menggambar
        // di tengah proses perubahan properti. Ini juga memberi kesempatan
        // pada WinUI untuk menyelesaikan update lain lebih dulu.
        DispatcherQueue.TryEnqueue(() =>
        {
            // Cek ulang karena selama menunggu, kartu ini bisa saja sudah
            // dipakai ulang untuk ayat lain (recycling pada ListView) atau
            // sudah berganti ke mode Computer Font.
            if (DataContext is Ayat current && current.KodeFont != 0)
                // Hapus gambar lama di Canvas, hitung ulang tata letak huruf
                // dengan ukuran baru, lalu gambar kembali.
                //sebelum
                //RenderHandwritten(current);
            //sesdudah edit untuk menyesuaikan bismillah juga ikut berubah font handwriten atau computer font
            {
                RenderHandwritten(current);
                //sebelum edit
                // Bismillah mengikuti ukuran Arab yang sama.
                //RefreshBismillahHandwritten();
                // Hanya ayat yang mengikuti slider.
                // Bismillah berukuran tetap, jadi tidak perlu digambar ulang.
            }
        });
    }


    // =========================================================
    // TRANSLATION FONT SIZE
    // =========================================================

    public static readonly DependencyProperty TranslationFontSizeProperty =
        DependencyProperty.Register(
            nameof(TranslationFontSize),
            typeof(double),
            typeof(AyatCard),
            new PropertyMetadata(18.0));


    public double TranslationFontSize
    {
        get => (double)GetValue(TranslationFontSizeProperty);

        set => SetValue(
            TranslationFontSizeProperty,
            value);
    }

    // =========================================================
    // TRANSLITERATION FONT SIZE (baru)
    // Ukuran teks transliterasi Latin pada satu kartu ayat.
    // Diisi oleh ReaderView dari MainViewModel.TransliterationFontSize.
    // =========================================================

    public static readonly DependencyProperty TransliterationFontSizeProperty =
        DependencyProperty.Register(
            nameof(TransliterationFontSize),
            typeof(double),
            typeof(AyatCard),
            new PropertyMetadata(18.0));   // nilai awal = 18

    public double TransliterationFontSize
    {
        get => (double)GetValue(TransliterationFontSizeProperty);
        set => SetValue(TransliterationFontSizeProperty, value);
    }


    // =========================================================
    // ISYARAT FONT SIZE
    // =========================================================

    public static readonly DependencyProperty IsyaratFontSizeProperty =
        DependencyProperty.Register(
            nameof(IsyaratFontSize),
            typeof(double),
            typeof(AyatCard),
            new PropertyMetadata(22.0));


    public double IsyaratFontSize
    {
        get => (double)GetValue(IsyaratFontSizeProperty);

        set => SetValue(
            IsyaratFontSizeProperty,
            value);
    }


    // =========================================================
    // DISPLAY OPTION CHANGED
    // =========================================================

    private static void OnDisplayOptionChanged(
        DependencyObject d,
        DependencyPropertyChangedEventArgs e)
    {
        if (d is not AyatCard card)
            return;

        if (card.DataContext is not Ayat ayat)
            return;

        card.UpdateTranslationVisibility(ayat);
    }


    // =========================================================
    // SELECTED AYAT
    // =========================================================

    /// <summary>
    /// Ayat yang sedang dipilih oleh View.
    /// Digunakan untuk menentukan highlight pada kartu ayat.
    /// </summary>

    public object? SelectedAyat
    {
        get => GetValue(SelectedAyatProperty);

        set => SetValue(
            SelectedAyatProperty,
            value);
    }


    public static readonly DependencyProperty SelectedAyatProperty =
        DependencyProperty.Register(
            nameof(SelectedAyat),
            typeof(object),
            typeof(AyatCard),
            new PropertyMetadata(
                null,
                OnSelectedAyatChanged));


    private static void OnSelectedAyatChanged(
        DependencyObject d,
        DependencyPropertyChangedEventArgs e)
    {
        if (d is AyatCard card)
        {
            card.UpdateHighlight();
        }
    }

    private void PositionAyatNumber()
    {
        if (DataContext is not Ayat ayat)
            return;

        //if (ayat.KodeFont != 0)
        //{
        //    PART_AyatNumber.Visibility =
        //        Visibility.Collapsed;

        //    return;
        //}

        PART_AyatNumber.Visibility =
            Visibility.Visible;

        // Letakkan nomor di baris paling bawah.
        double top =
            PART_AyatNumberCanvas.ActualHeight
            - PART_AyatNumber.Height
            - 6;

        if (top < 0)
            top = 0;

        Canvas.SetTop(
            PART_AyatNumber,
            top);
    }




    // =========================================================
    // UPDATE VISIBILITY
    // =========================================================

    private void UpdateTranslationVisibility(Ayat ayat)
    {

        // =====================================================
        // TRANSLITERASI (baru)
        // Tampil hanya jika saklar ON dan datanya tidak kosong.
        // =====================================================

        PART_TransliterationContainer.Visibility =
            ShowTransliteration &&
            !string.IsNullOrWhiteSpace(
                ayat.Transliterasi)
                ? Visibility.Visible
                : Visibility.Collapsed;
        // =====================================================
        // TERJEMAHAN
        // =====================================================

        PART_TranslationContainer.Visibility =
            ShowTranslation &&
            !string.IsNullOrWhiteSpace(
                ayat.Terjemahan)
                ? Visibility.Visible
                : Visibility.Collapsed;


        // =====================================================
        // CATATAN KAKI
        //
        // Footnote mengikuti terjemahan.
        //
        // Jika terjemahan OFF:
        // footnote juga OFF.
        // =====================================================

        PART_FootnoteContainer.Visibility =
            ShowTranslation &&
            !string.IsNullOrWhiteSpace(
                ayat.TextFn)
                ? Visibility.Visible
                : Visibility.Collapsed;


        // =====================================================
        // BAHASA ISYARAT
        //
        // Independen dari terjemahan.
        // =====================================================

        bool showIsyarat =
            ShowIsyarat &&
            !string.IsNullOrWhiteSpace(
                ayat.Isyarat);


        PART_IsyaratContainer.Visibility =
            showIsyarat
                ? Visibility.Visible
                : Visibility.Collapsed;


        // =====================================================
        // FONT BAHASA ISYARAT
        // =====================================================
        //
        // Hanya lakukan jika Isyarat memang ditampilkan.
        // Font disimpan dalam static cache.
        // =====================================================

        if (showIsyarat)
        {
            ApplyIsyaratFont();
        }
    }


    // =========================================================
    // APPLY ISYARAT FONT
    // =========================================================

    private void ApplyIsyaratFont()
    {
        // -----------------------------------------------------
        // Jika font sudah pernah diambil,
        // langsung gunakan.
        // -----------------------------------------------------

        if (_isyaratFont is not null)
        {
            PART_Isyarat.FontFamily =
                _isyaratFont;

            return;
        }


        // -----------------------------------------------------
        // Ambil FontManager hanya sekali.
        // -----------------------------------------------------

        var manager =
            App.Services?.GetService(
                typeof(IFontManager))
            as IFontManager;


        if (manager is null)
            return;


        // -----------------------------------------------------
        // Ambil font dari FontManager.
        // -----------------------------------------------------

        var font =
            manager.GetIsyaratFont();


        if (font is null)
            return;


        // -----------------------------------------------------
        // Simpan ke cache.
        // -----------------------------------------------------

        _isyaratFont =
            font;


        // -----------------------------------------------------
        // Terapkan ke TextBlock.
        // -----------------------------------------------------

        PART_Isyarat.FontFamily =
            _isyaratFont;
    }


    // =========================================================
    // HIGHLIGHT AYAT
    // =========================================================

    private void UpdateHighlight()
    {
        try
        {
            var currentId =
                GetAyatId(DataContext);

            var selectedId =
                GetAyatId(SelectedAyat);


            bool isSelected =
                currentId.HasValue &&
                selectedId.HasValue &&
                currentId.Value ==
                selectedId.Value;


            if (PART_Border is null)
                return;


            var resources =
                Application.Current?.Resources;


            if (isSelected)
            {
                // =================================================
                // HIGHLIGHT BACKGROUND
                // =================================================

                var bg =
                    resources?[
                        "LpmqGreenSoftBrush"]
                    as Brush
                    ??
                    new SolidColorBrush(
                        Microsoft.UI.Colors
                            .LightGoldenrodYellow);


                // =================================================
                // HIGHLIGHT BORDER
                // =================================================

                var border =
                    resources?[
                        "LpmqGreenBrush"]
                    as Brush
                    ??
                    new SolidColorBrush(
                        Microsoft.UI.Colors
                            .Goldenrod);


                // =================================================
                // HIGHLIGHT THICKNESS
                // =================================================

                var thickness =
                    resources?[
                        "HighlightBorderThickness"]
                    as Thickness?
                    ??
                    new Thickness(2);


                PART_Border.Background =
                    bg;

                PART_Border.BorderBrush =
                    border;

                PART_Border.BorderThickness =
                    thickness;
            }
            else
            {
                // =================================================
                // NORMAL BACKGROUND
                // =================================================

                var bg =
                    resources?[
                        "NeutralSurfaceBrush"]
                    as Brush
                    ??
                    new SolidColorBrush(
                        Microsoft.UI.Colors
                            .Transparent);


                // =================================================
                // NORMAL BORDER
                // =================================================

                var border =
                    resources?[
                        "NeutralBorderBrush"]
                    as Brush
                    ??
                    new SolidColorBrush(
                        Microsoft.UI.Colors
                            .Transparent);


                var thickness =
                    resources?[
                        "CardBorderStyle"] == null
                        ? new Thickness(1)
                        : new Thickness(1);


                PART_Border.Background =
                    bg;

                PART_Border.BorderBrush =
                    border;

                PART_Border.BorderThickness =
                    thickness;
            }
        }
        catch
        {
            // Jangan biarkan error highlight
            // mengganggu Reader.
        }
    }


    // =========================================================
    // AYAT ID
    // =========================================================

    private static int? GetAyatId(
        object? item)
    {
        return item switch
        {
            Ayat ayat =>
                ayat.Id,

            AyatSymbol symbol =>
                symbol.Id,

            _ => null
        };
    }

    private void PART_Border_Tapped(
    object sender,
    Microsoft.UI.Xaml.Input.TappedRoutedEventArgs e)
    {
        if (DataContext is not Ayat ayat)
            return;

        AyatSelected?.Invoke(
        this,
        ayat);
    }

    // =========================================================
    // COPY AYAT
    // =========================================================
    //
    // Prinsip:
    // 1. Sumber hanya dari satu object Ayat.
    // 2. Arab tidak pernah diambil dari visual UI.
    // 3. Nomor ayat ikut disalin.
    // 4. Terjemahan + footnote mengikuti ShowTranslation.
    // 5. Isyarat mengikuti ShowIsyarat.
    // 6. Clipboard menyediakan Plain Text + RTF.
    // 7. Word menggunakan font sesuai KodeFont.
    //
    // =========================================================


    private static string GetArabicFontName(
    Ayat ayat)
    {
        // =====================================================
        // UNICODE
        // =====================================================

        if (ayat.KodeFont == 0)
        {
            return "LPMQ Isep Misbah";
        }


        // =====================================================
        // HANDWRITTEN / SYMBOL
        // =====================================================

        return $"Lpmq_Hafs_{ayat.KodeFont:00}";
    }


    // =========================================================
    // RTF ESCAPE
    // =========================================================

    private static string EscapeRtf(
        string text)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;


        var builder =
            new StringBuilder();


        foreach (char c in text)
        {
            switch (c)
            {
                case '\\':
                    builder.Append(@"\\");
                    break;

                case '{':
                    builder.Append(@"\{");
                    break;

                case '}':
                    builder.Append(@"\}");
                    break;

                case '\r':
                    break;

                case '\n':
                    builder.Append(@"\line ");
                    break;

                default:

                    // ASCII biasa
                    if (c >= 32 && c <= 126)
                    {
                        builder.Append(c);
                    }
                    else
                    {
                        // RTF menggunakan signed 16-bit integer
                        short value =
                            unchecked((short)c);

                        builder.Append(@"\u");
                        builder.Append(value);
                        builder.Append("?");
                    }

                    break;
            }
        }


        return builder.ToString();
    }


    // =========================================================
    // PLAIN TEXT
    // =========================================================


    private static string NormalizeMushafAyatNumber(
     string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        string text =
            value.Trim();


        // -----------------------------------------------------
        // Hapus RTF control word jika data lama masih memilikinya
        // -----------------------------------------------------

        text =
            System.Text.RegularExpressions.Regex.Replace(
                text,
                @"\\f\d+\s*",
                string.Empty);


        // -----------------------------------------------------
        // Konversi \uNNNN? menjadi Unicode
        // -----------------------------------------------------

        text =
            System.Text.RegularExpressions.Regex.Replace(
                text,
                @"\\u(-?\d+)\?",
                match =>
                {
                    if (!int.TryParse(
                        match.Groups[1].Value,
                        out int code))
                    {
                        return string.Empty;
                    }

                    if (code < 0)
                        code += 65536;

                    return ((char)code).ToString();
                });


        return text.Trim();
    }

    private static string BuildPlainCopyText(
    Ayat ayat,
    bool showTranslation,
    bool showIsyarat)
    {
        var builder = new StringBuilder();

        // =====================================================
        // 1. AYAT
        // =====================================================

        if (!string.IsNullOrWhiteSpace(ayat.Teks))
        {
            builder.Append(
                ayat.Teks.Trim());
        }


        // =====================================================
        // 2. NOMOR AYAT
        // =====================================================
        //
        // HANYA Unicode.
        // Handwritten tidak memiliki nomor ayat.
        //

        if (ayat.KodeFont == 0)
        {
            string number =
                NormalizeMushafAyatNumber(
                    ayat.MushafAyatNumber);

            if (!string.IsNullOrWhiteSpace(
                number))
            {
                builder.Append(' ');

                builder.Append(
                    number);
            }
        }


        // =====================================================
        // 3. TERJEMAHAN
        // =====================================================

        if (showTranslation &&
            !string.IsNullOrWhiteSpace(
                ayat.Terjemahan))
        {
            builder.AppendLine();
            builder.AppendLine();

            builder.Append(
                ayat.Terjemahan.Trim());
        }


        // =====================================================
        // 4. FOOTNOTE
        // =====================================================

        if (showTranslation &&
            !string.IsNullOrWhiteSpace(
                ayat.TextFn))
        {
            builder.AppendLine();
            builder.AppendLine();

            builder.Append(
                $"Catatan Kaki: {ayat.TextFn.Trim()}");
        }


        // =====================================================
        // 5. BAHASA ISYARAT
        // =====================================================

        if (showIsyarat &&
            !string.IsNullOrWhiteSpace(
                ayat.Isyarat))
        {
            builder.AppendLine();
            builder.AppendLine();

            builder.Append(
                ayat.Isyarat.Trim());
        }


        return builder
            .ToString()
            .Trim();
    }


    // =========================================================
    // RTF
    // =========================================================

    private static string BuildRtf(
    Ayat ayat,
    bool showTranslation,
    bool showIsyarat)
    {
        var builder = new StringBuilder();

        // =====================================================
        // FONT
        // =====================================================

        string arabicFont =
            GetArabicFontName(ayat);


        // =====================================================
        // RTF HEADER
        // =====================================================

        builder.Append(
            @"{\rtf1\ansi\ansicpg1252\deff0\uc1");

        builder.Append(
            @"\viewkind4");


        // =====================================================
        // FONT TABLE
        // =====================================================

        builder.Append(
            @"{\fonttbl");


        // -----------------------------------------------------
        // f0 = FONT QURAN
        // -----------------------------------------------------

        builder.Append(
            $@"{{\f0\fnil\fcharset178 {EscapeRtf(arabicFont)};}}");


        // -----------------------------------------------------
        // f1 = FONT LATIN
        // -----------------------------------------------------

        builder.Append(
            @"{\f1\fnil\fcharset0 Aptos;}");


        // -----------------------------------------------------
        // f2 = FONT ISYARAT
        // -----------------------------------------------------

        builder.Append(
            @"{\f2\fnil\fcharset0 LPMQ MSI ISYARAT;}");


        builder.Append("}");


        // =====================================================
        // DEFAULT DOCUMENT
        // =====================================================

        builder.Append(
            @"\paperw11907\paperh16840");

        builder.Append(
            @"\margl1440\margr1440");

        builder.Append(
            @"\margt1440\margb1440");


        // =====================================================
        // AYAT ARAB
        // =====================================================

        builder.Append(
            @"\pard\rtlpar\qr");

        builder.Append(
            @"\rtlch\f0\af0\fs32");


        if (!string.IsNullOrWhiteSpace(
            ayat.Teks))
        {
            builder.Append(
                EscapeRtf(
                    ayat.Teks.Trim()));
        }


        // =====================================================
        // NOMOR AYAT
        // =====================================================
        //
        // HANYA Unicode.
        // Handwritten tidak mempunyai nomor ayat.
        //

        if (ayat.KodeFont == 0 &&
            !string.IsNullOrWhiteSpace(
                ayat.MushafAyatNumber))
        {
            string mushafNumber =
                NormalizeMushafAyatNumber(
                    ayat.MushafAyatNumber);

            if (!string.IsNullOrWhiteSpace(
                mushafNumber))
            {
                builder.Append(' ');

                // Nomor menggunakan font Latin
                builder.Append(
                    @"\ltrch\f1\af1\fs24 ");

                builder.Append(
                    EscapeRtf(
                        mushafNumber));
            }
        }


        builder.Append(
            @"\par");


        // =====================================================
        // TERJEMAHAN
        // =====================================================

        if (showTranslation &&
            !string.IsNullOrWhiteSpace(
                ayat.Terjemahan))
        {
            builder.Append(
                @"\pard\ltrpar\ql");

            builder.Append(
                @"\ltrch\f1\af1\fs24 ");

            builder.Append(
                EscapeRtf(
                    ayat.Terjemahan.Trim()));

            builder.Append(
                @"\par");
        }


        // =====================================================
        // FOOTNOTE
        // =====================================================

        if (showTranslation &&
            !string.IsNullOrWhiteSpace(
                ayat.TextFn))
        {
            builder.Append(
                @"\pard\ltrpar\ql");

            builder.Append(
                @"\ltrch\f1\af1\fs20 ");

            builder.Append(
                EscapeRtf(
                    $"Catatan Kaki: {ayat.TextFn.Trim()}"));

            builder.Append(
                @"\par");
        }


        // =====================================================
        // BAHASA ISYARAT
        // =====================================================

        if (showIsyarat &&
            !string.IsNullOrWhiteSpace(
                ayat.Isyarat))
        {
            builder.Append(
                @"\pard\rtlpar\qr");

            builder.Append(
                @"\rtlch\f2\af2\fs24 ");

            builder.Append(
                EscapeRtf(
                    ayat.Isyarat.Trim()));

            builder.Append(
                @"\par");
        }


        // =====================================================
        // END RTF
        // =====================================================

        builder.Append("}");

        return builder.ToString();
    }


    // =========================================================
    // COPY BUTTON
    // =========================================================

    //salinan agar berfungsi dengan baik

    //private void PART_CopyButton_Click(
    //object sender,
    //RoutedEventArgs e)
    //{
    //    if (DataContext is not Ayat ayat)
    //        return;


    // =====================================================
    // PLAIN TEXT
    // =====================================================

    //string plainText =
    //    BuildPlainCopyText(
    //        ayat,
    //        ShowTranslation,
    //        ShowIsyarat);

    //if (string.IsNullOrWhiteSpace(
    //    plainText))
    //{
    //    return;
    //}


    // =====================================================
    // RTF (use the hand-crafted RTF generator so Word
    // receives a font table that matches the app fonts)
    // =====================================================

    //string rtf =
    //    BuildRtf(
    //        ayat,
    //        ShowTranslation,
    //        ShowIsyarat);


    // =====================================================
    // CLIPBOARD
    // =====================================================

    //    var package =
    //        new DataPackage();


    //    package.SetText(
    //        plainText);


    //    package.SetRtf(
    //        rtf);


    //    Clipboard.SetContent(
    //        package);
    //}

    ////edit boleh dihapus jika tidak digunakan

    //// =========================================================
    //// SALIN SATU AYAT (Word / PowerPoint)
    //// =========================================================

    //// Inti fitur Salin: menyalin SATU ayat memakai jalur yang sama
    //// dengan tombol Copy di toolbar, supaya font Arab (Computer /
    //// Handwritten) persis sama dengan yang tampil di layar.
    ////
    //// 'target' = tujuan (Word atau PowerPoint).
    //// Mengembalikan true jika berhasil, false jika gagal.
    //private bool TryCopyAyat(
    //    Ayat ayat,
    //    CopyTarget target)
    //{
    //    try
    //    {
    //        // Siapkan opsi penyalinan sesuai kondisi layar saat ini.
    //        var options = new CopyOptions
    //        {
    //            // Teks Arab selalu ikut.
    //            IncludeArabic = true,

    //            // Terjemahan ikut jika toggle "Terjemahan" menyala.
    //            IncludeTranslation = ShowTranslation,

    //            // Isyarat ikut jika toggle "Quran Isyarat" menyala.
    //            IncludeSignLanguage = ShowIsyarat,

    //            // KodeFont 0 = Computer Font, selain 0 = Handwritten.
    //            // Dengan ini font yang disalin mengikuti mode ayat.
    //            ArabicFont = ayat.KodeFont == 0
    //                ? ArabicCopyFont.ComputerFont
    //                : ArabicCopyFont.Handwritten,

    //            // Kurung ornamen dan nomor ayat ikut tersalin
    //            // (ubah ke false jika tidak diinginkan).
    //            AddParentheses = true,
    //            AddAyahNumber = true,

    //            // Tidak menambahkan tulisan "Al-Fatihah/1: 1".
    //            AddSurahAyah = false,

    //            // Tujuan penyalinan.
    //            Target = target
    //        };

    //        // Formatter yang SAMA dengan dialog Copy di toolbar.
    //        var formatter = new QuranCopyFormatter();

    //        // Format satu ayat saja menjadi blok-blok (Arab, terjemahan, dst).
    //        var copyResult = formatter.FormatBlocks(
    //            new List<Ayat> { ayat },
    //            options,
    //            null);

    //        // Kalau hasilnya kosong, anggap gagal (pakai cadangan).
    //        if (copyResult.IsEmpty)
    //            return false;

    //        // Kirim ke aplikasi tujuan.
    //        if (target == CopyTarget.PowerPoint)
    //        {
    //            // Ke PowerPoint (PowerPoint dibuka jika belum terbuka).
    //            new PowerPointCopyService()
    //                .CopyToPowerPoint(copyResult);
    //        }
    //        else
    //        {
    //            // Ke Word (Word dibuka jika belum terbuka).
    //            new WordCopyService()
    //                .CopyToWord(copyResult);
    //        }

    //        // Berhasil.
    //        return true;
    //    }
    //    catch (Exception ex)
    //    {
    //        // Catat error di jendela Output Visual Studio.
    //        Debug.WriteLine("[SALIN AYAT] Gagal kirim:");
    //        Debug.WriteLine(ex);

    //        // Gagal: pemanggil akan memakai cadangan clipboard.
    //        return false;
    //    }
    //}

    //akhir edit boleh dihapus jika tidak digunakan

    // Dipanggil saat menu "Ke Word" diklik.
    // =========================================================
    // SALIN SATU AYAT KE CLIPBOARD (tempel di Word / PowerPoint)
    // =========================================================

    // Dipanggil saat tombol "Salin" diklik.
    // Ayat disimpan ke clipboard dulu (seperti copy-paste biasa);
    // pengguna menempelnya sendiri dengan Ctrl+V di Word atau PowerPoint.
    private void PART_CopyButton_Click(
    object sender,
    RoutedEventArgs e)
    {
        // Kartu ini harus berisi satu Ayat; kalau bukan, berhenti.
        if (DataContext is not Ayat ayat)
            return;

        // Salin ke clipboard (HTML + teks biasa).
        // Jika gagal, pakai cadangan clipboard lama.
        if (!TryCopyAyatToClipboard(ayat))
            CopyToClipboardFallback(ayat);

        // Tampilkan petunjuk singkat di dekat tombol.
        ShowCopyTip();
    }

    // Menampilkan petunjuk tempel di dekat tombol Salin.
    private void ShowCopyTip()
    {
        // Isi petunjuk: Word dan PowerPoint punya cara yang berbeda.
        //
        // Word: pengaturan SEKALI di Options, setelah itu Ctrl+V langsung
        //       menjaga font (bawaan Word terbaru adalah Merge Formatting).
        // PowerPoint: tidak punya pengaturan bawaan yang setara, jadi
        //       tombol cepat setelah menempel: Ctrl, lalu K.
        var tip = new Flyout
        {
            Content = new TextBlock
            {
                Text =
                    "Tersalin. Tempel dengan Ctrl+V.\n\n" +
                    "Word: agar font langsung ikut, atur sekali di " +
                    "File > Options > Advanced > Cut, copy, and paste > " +
                    "\"Pasting from other programs\" > Keep Source Formatting.\n\n" +
                    // Sengaja TIDAK memakai pintasan "Ctrl lalu K": Ctrl+K di
                    // Office adalah Insert Hyperlink (mudah salah tekan).
                    "PowerPoint: setelah Ctrl+V, klik ikon (Ctrl) kecil di " +
                    "dekat teks yang ditempel, lalu pilih " +
                    "Keep Source Formatting.",
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 340   // BARU: sedikit lebih lebar (dulu 260)
            }
        };

        // Tampilkan di dekat tombol Salin.
        tip.ShowAt(PART_CopyButton);

        // Tutup otomatis setelah 12 detik (dulu 4 detik, terlalu singkat
        // untuk membaca petunjuk yang lebih panjang).
        var timer = DispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromSeconds(15);
        timer.IsRepeating = false;
        timer.Tick += (_, _) => tip.Hide();
        timer.Start();
    }

    // Menyalin SATU ayat ke clipboard dengan font sesuai mode ayat.
    // Mengembalikan true jika berhasil.

    //edit 

    // Menyalin SATU ayat ke clipboard (TANPA membuka Word / PowerPoint).
    // Isinya disusun dari jalur yang sama dengan tombol Copy di toolbar,
    // sehingga teks, nomor ayat, kurung, dan nama font-nya sama persis.
    // Mengembalikan true jika berhasil.
    private bool TryCopyAyatToClipboard(
        Ayat ayat)
    {
        try
        {
            // Opsi mengikuti kondisi layar saat ini.
            var options = new CopyOptions
            {
                // Arab selalu ikut.
                IncludeArabic = true,

                // Terjemahan ikut jika toggle "Terjemahan" menyala.
                IncludeTranslation = ShowTranslation,

                // BARU: Transliterasi ikut jika toggle "Transliterasi" menyala.
                // ShowTransliteration diisi ReaderView (sama seperti
                // ShowTranslation), dan data Ayat.Transliterasi sudah
                // tersedia di kartu ini.
                IncludeTransliteration = ShowTransliteration,

                // Isyarat ikut jika toggle "Quran Isyarat" menyala.
                IncludeSignLanguage = ShowIsyarat,

                // KodeFont 0 = Computer Font, selain 0 = Handwritten.
                ArabicFont = ayat.KodeFont == 0
                    ? ArabicCopyFont.ComputerFont
                    : ArabicCopyFont.Handwritten,

                // Kurung ornamen dan nomor ayat ikut tersalin.
                AddParentheses = true,
                AddAyahNumber = true,

                // Tidak menambahkan tulisan "Al-Fatihah/1: 1".
                AddSurahAyah = false,

                // Hanya menentukan aturan format teks.
                Target = CopyTarget.Word
            };

            // Formatter yang SAMA dengan Copy toolbar.
            var formatter = new QuranCopyFormatter();

            // Satu ayat menjadi blok-blok (Arab, terjemahan, dst).
            var copyResult = formatter.FormatBlocks(
                new List<Ayat> { ayat },
                options,
                null);

            // Kalau hasilnya kosong, anggap gagal.
            if (copyResult.IsEmpty)
                return false;

            // Susun HTML (font tertulis di setiap blok).
            string html = BuildClipboardHtml(copyResult);

            // Versi teks biasa untuk aplikasi yang tidak mengerti HTML.
            string plain = string.Join(
                Environment.NewLine,
                copyResult.Blocks
                    .Where(b => b.Type != CopyBlockType.Separator &&
                                !string.IsNullOrWhiteSpace(b.Text))
                    .Select(b => b.Text.Trim()));

            // Isi clipboard: HTML + teks biasa. RTF sengaja TIDAK
            // dikirim supaya Word tidak memilih format yang salah.
            var package = new DataPackage();

            package.SetText(plain);
            package.SetHtmlFormat(
                HtmlFormatHelper.CreateHtmlFormat(html));

            Clipboard.SetContent(package);

            return true;
        }
        catch (Exception ex)
        {
            // Catat error di jendela Output Visual Studio.
            Debug.WriteLine("[SALIN AYAT] Gagal ke clipboard:");
            Debug.WriteLine(ex);

            return false;
        }
    }

    // Menyusun HTML dari blok-blok hasil formatter.
    // Tiap blok ditulis dengan font-nya, dan nama font diulang untuk
    // semua "slot" font Word (ascii, hansi, bidi, fareast) supaya
    // karakter khusus tulisan tangan tidak jadi kotak.
    private static string BuildClipboardHtml(
        CopyResult result)
    {
        var html = new StringBuilder();

        html.Append("<html><body>");

        foreach (CopyBlock block in result.Blocks)
        {
            // Lewati pemisah dan blok kosong.
            if (block.Type == CopyBlockType.Separator ||
                string.IsNullOrWhiteSpace(block.Text))
                continue;

            // Nama font blok ini (cadangan: Aptos).
            string font = string.IsNullOrWhiteSpace(block.FontFamily)
                ? "Aptos"
                : block.FontFamily;

            string text = block.Text.Trim();

            // Tulisan tangan: kurung ornamen perlu ditukar karena
            // paragraf dibaca kanan-ke-kiri (sama seperti di PowerPoint).
            // Blok Arab (Computer Font maupun Handwritten).
            bool isArabic =
                block.Type == CopyBlockType.Arabic;

            // Blok Arab bertulisan tangan (font Hafs).
            bool handwritten =
                isArabic &&
                font.StartsWith(
                    "Lpmq_Hafs_",
                    StringComparison.OrdinalIgnoreCase);

            // Tulisan tangan: spasi tak terputus (U+00A0) hanya ada di
            // Al-Fatihah ayat 1. Ubah ke spasi biasa seperti ayat lain,
            // supaya arah tatanya sama.
            if (handwritten)
                text = text.Replace('\u00A0', ' ');

            // Semua blok Arab: Word membalik arah kurung ornamen pada
            // paragraf kanan-ke-kiri, jadi tukar kurungnya agar menghadap
            // ke dalam (Computer Font dan Handwritten sama-sama perlu).
            if (handwritten)
                text = SwapOrnateBrackets(text);

            

            // Arab dan Isyarat dibaca kanan-ke-kiri; lainnya kiri-ke-kanan.
            bool rtl =
                block.IsRightToLeft ||
                block.Type == CopyBlockType.Arabic ||
                block.Type == CopyBlockType.SignLanguage;

            string dir = rtl ? "rtl" : "ltr";
            string align = rtl ? "right" : "left";

            // Ukuran font dalam pt.
            string size =
                (block.FontSize > 0 ? block.FontSize : 12)
                .ToString(
                    "0.##",
                    System.Globalization.CultureInfo.InvariantCulture);

            // Paragraf + font untuk semua slot.
            html.Append(
                $"<p dir=\"{dir}\" style=\"text-align:{align}; " +
                "margin:0 0 6pt 0;\">");

            // BARU: transliterasi dicetak miring, blok lain tetap tegak.
            string italic =
                block.Type == CopyBlockType.Transliteration
                    ? "font-style:italic; "
                    : string.Empty;

            html.Append(
                $"<span style=\"font-family:'{EscapeHtml(font)}'; " +
                $"mso-ascii-font-family:'{EscapeHtml(font)}'; " +
                $"mso-hansi-font-family:'{EscapeHtml(font)}'; " +
                $"mso-bidi-font-family:'{EscapeHtml(font)}'; " +
                $"mso-fareast-font-family:'{EscapeHtml(font)}'; " +
                italic +
                $"font-size:{size}pt; mso-bidi-font-size:{size}pt;\">");

            html.Append(EscapeHtml(text));

            html.Append("</span></p>");
        }

        html.Append("</body></html>");

        return html.ToString();
    }

    // Menukar kurung ornamen ﴾ dan ﴿.
    private static string SwapOrnateBrackets(
        string text)
    {
        char[] chars = text.ToCharArray();

        for (int i = 0; i < chars.Length; i++)
        {
            if (chars[i] == '\uFD3E')
                chars[i] = '\uFD3F';
            else if (chars[i] == '\uFD3F')
                chars[i] = '\uFD3E';
        }

        return new string(chars);
    }

    //akhir edit 


    // Cadangan: dipakai hanya jika Word / PowerPoint tidak tersedia
    // atau terjadi error. Ini kode lama (teks biasa + RTF) yang
    // dipindahkan ke method sendiri.
    private void CopyToClipboardFallback(
        Ayat ayat)
    {
        // Versi teks biasa.
        string plainText =
            BuildPlainCopyText(
                ayat,
                ShowTranslation,
                ShowIsyarat);

        // Kalau tidak ada isi, tidak perlu menyalin.
        if (string.IsNullOrWhiteSpace(plainText))
            return;

        // Versi RTF (dengan tabel font).
        string rtf =
            BuildRtf(
                ayat,
                ShowTranslation,
                ShowIsyarat);

        // Masukkan keduanya ke clipboard.
        var package = new DataPackage();

        package.SetText(plainText);
        package.SetRtf(rtf);

        Clipboard.SetContent(package);
    }

    //akhir edit

    // =========================================================
    // BOOKMARK - TAHAP 1
    // =========================================================

    public static readonly DependencyProperty IsBookmarkedProperty =
        DependencyProperty.Register(
            nameof(IsBookmarked),
            typeof(bool),
            typeof(AyatCard),
            new PropertyMetadata(false));

    public bool IsBookmarked
    {
        get => (bool)GetValue(IsBookmarkedProperty);

        set => SetValue(
            IsBookmarkedProperty,
            value);
    }


    private async void PART_BookmarkButton_Click(
    object sender,
    RoutedEventArgs e)
    {
        if (DataContext is not Ayat ayat)
            return;

        if (_bookmarkService is null)
            return;

        // ============================================================
        // JIKA SUDAH BOOKMARK → HAPUS LANGSUNG
        // ============================================================

        if (ayat.IsBookmarked)
        {
            var existing = await _bookmarkService.GetAsync(
                ayat.Surah,
                ayat.AyatNumber);

            if (existing is not null)
            {
                await _bookmarkService.DeleteAsync(existing.Id);
            }

            ayat.IsBookmarked = false;
            IsBookmarked = false;

            PART_BookmarkButton.Content = "🔖 Bookmark";

            ToolTipService.SetToolTip(
                PART_BookmarkButton,
                "Tambah Bookmark");

            return;
        }

        // ============================================================
        // JIKA BELUM BOOKMARK → TAMPILKAN DIALOG CATATAN
        // ============================================================

        if (XamlRoot is null)
            return;

        var noteTextBox = new TextBox
        {
            PlaceholderText = "Tulis catatan...",
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            MinHeight = 100
        };

        var contentPanel = new StackPanel
        {
            Spacing = 8
        };

        contentPanel.Children.Add(
            new TextBlock
            {
                Text = $"Surah {ayat.Surah} • Ayat {ayat.AyatNumber}",
                FontSize = 14
            });

        contentPanel.Children.Add(
            new TextBlock
            {
                Text = "Catatan",
                FontSize = 13
            });

        contentPanel.Children.Add(noteTextBox);

        var dialog = new ContentDialog
        {
            Title = "Tambah Bookmark",
            Content = contentPanel,

            PrimaryButtonText = "Simpan",
            CloseButtonText = "Batal",

            DefaultButton = ContentDialogButton.Primary,

            XamlRoot = XamlRoot
        };

        var result = await dialog.ShowAsync();

        if (result != ContentDialogResult.Primary)
            return;

        // ============================================================
        // SIMPAN BOOKMARK
        // ============================================================

        string? note = noteTextBox.Text?.Trim();

        await _bookmarkService.AddAsync(
            ayat.Surah,
            ayat.AyatNumber,
            note);

        ayat.IsBookmarked = true;
        IsBookmarked = true;

        PART_BookmarkButton.Content = "🔖 Bookmarked";

        ToolTipService.SetToolTip(
            PART_BookmarkButton,
            "Hapus Bookmark");
    }




    private static string EscapeHtml(string text)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;

        return System.Net.WebUtility.HtmlEncode(text);
    }

    private static string BuildHtml(
    Ayat ayat,
    bool showTranslation,
    bool showIsyarat)
    {
        var builder = new StringBuilder();

        string arabicFont =
            GetArabicFontName(ayat);

        // =====================================================
        // HTML
        // =====================================================

        builder.Append("""
<!DOCTYPE html>
<html>
<head>
<meta charset="utf-8">
<style>
body {
    margin: 0;
    padding: 0;
}

.quran {
    direction: rtl;
    text-align: right;
    font-size: 32pt;
    line-height: 1.8;
}

.translation {
    direction: ltr;
    text-align: left;
    font-family: Aptos, Arial, sans-serif;
    font-size: 12pt;
    line-height: 1.5;
    margin-top: 12pt;
}

.footnote {
    direction: ltr;
    text-align: left;
    font-family: Aptos, Arial, sans-serif;
    font-size: 10pt;
    margin-top: 8pt;
}

.isyarat {
    direction: rtl;
    text-align: right;
    font-family: 'LPMQ MSI ISYARAT';
    font-size: 18pt;
    margin-top: 12pt;
}
</style>
</head>
<body>
""");


        // =====================================================
        // AYAT
        // =====================================================

        builder.Append(
            $"""
<div class="quran"
     style="font-family:'{EscapeHtml(arabicFont)}';">
""");


        if (!string.IsNullOrWhiteSpace(
            ayat.Teks))
        {
            builder.Append(
                EscapeHtml(
                    ayat.Teks.Trim()));
        }


        // =====================================================
        // NOMOR AYAT
        // =====================================================

        // Hanya Unicode
        if (ayat.KodeFont == 0 &&
    !string.IsNullOrWhiteSpace(
        ayat.MushafAyatNumber))
        {
            string mushafNumber =
                NormalizeMushafAyatNumber(
                    ayat.MushafAyatNumber);

            builder.Append(" ");

            builder.Append(
                $"""
<span style="
    font-family:Aptos,Arial,sans-serif;
">
{EscapeHtml(mushafNumber)}
</span>
""");
        }


        builder.Append("</div>");


        // =====================================================
        // TERJEMAHAN
        // =====================================================

        if (showTranslation &&
            !string.IsNullOrWhiteSpace(
                ayat.Terjemahan))
        {
            builder.Append(
                $"""
<div class="translation">
{EscapeHtml(ayat.Terjemahan.Trim())}
</div>
""");
        }


        // =====================================================
        // FOOTNOTE
        // =====================================================

        if (showTranslation &&
            !string.IsNullOrWhiteSpace(
                ayat.TextFn))
        {
            builder.Append(
                $"""
<div class="footnote">
Catatan Kaki: {EscapeHtml(ayat.TextFn.Trim())}
</div>
""");
        }


        // =====================================================
        // ISYARAT
        // =====================================================

        if (showIsyarat &&
            !string.IsNullOrWhiteSpace(
                ayat.Isyarat))
        {
            builder.Append(
                $"""
<div class="isyarat">
{EscapeHtml(ayat.Isyarat.Trim())}
</div>
""");
        }


        builder.Append("""
</body>
</html>
""");

        return builder.ToString();
    }

    private static string BuildWordRtf(
    Ayat ayat,
    bool showTranslation,
    bool showIsyarat)
    {
        // =====================================================
        // RichEditBox
        // =====================================================

        var editor =
            new RichEditBox();

        editor.Visibility =
            Visibility.Collapsed;

        var document =
            editor.Document;


        // =====================================================
        // PLAIN CONTENT
        // =====================================================

        var parts =
            new List<string>();


        // =====================================================
        // AYAT
        // =====================================================

        string arabicText =
            ayat.Teks?.Trim()
            ?? string.Empty;

        if (!string.IsNullOrWhiteSpace(
            arabicText))
        {
            parts.Add(
                arabicText);
        }


        // =====================================================
        // NOMOR AYAT
        // =====================================================

        //
        // HANYA UNICODE
        //
        // Handwritten tidak mempunyai nomor.
        //

        if (ayat.KodeFont == 0)
        {
            string number =
                NormalizeMushafAyatNumber(
                    ayat.MushafAyatNumber);

            if (!string.IsNullOrWhiteSpace(
                number))
            {
                parts.Add(
                    number);
            }
        }


        // =====================================================
        // TERJEMAHAN
        // =====================================================

        if (showTranslation &&
            !string.IsNullOrWhiteSpace(
                ayat.Terjemahan))
        {
            parts.Add(
                ayat.Terjemahan.Trim());
        }


        // =====================================================
        // FOOTNOTE
        // =====================================================

        if (showTranslation &&
            !string.IsNullOrWhiteSpace(
                ayat.TextFn))
        {
            parts.Add(
                $"Catatan Kaki: {ayat.TextFn.Trim()}");
        }


        // =====================================================
        // ISYARAT
        // =====================================================

        if (showIsyarat &&
            !string.IsNullOrWhiteSpace(
                ayat.Isyarat))
        {
            parts.Add(
                ayat.Isyarat.Trim());
        }


        // =====================================================
        // SATUKAN TEKS
        // =====================================================

        string fullText =
            string.Join(
                "\r\n\r\n",
                parts);


        document.SetText(
    Microsoft.UI.Text.TextSetOptions.None,
    fullText);


        // =====================================================
        // FONT AYAT
        // =====================================================

        int arabicLength =
            arabicText.Length;

        if (arabicLength > 0)
        {
            var arabicRange =
                document.GetRange(
                    0,
                    arabicLength);

            arabicRange.CharacterFormat.Name =
                GetArabicFontName(ayat);

            arabicRange.CharacterFormat.Size =
                16;
        }


        // =====================================================
        // NOMOR AYAT
        // =====================================================

        int currentPosition =
            arabicLength;


        if (ayat.KodeFont == 0)
        {
            string number =
                NormalizeMushafAyatNumber(
                    ayat.MushafAyatNumber);

            if (!string.IsNullOrWhiteSpace(
                number))
            {
                currentPosition += 2;

                var numberRange =
                    document.GetRange(
                        currentPosition,
                        currentPosition +
                        number.Length);

                numberRange.CharacterFormat.Name =
                    "Aptos";

                numberRange.CharacterFormat.Size =
                    12;

                currentPosition +=
                    number.Length;
            }
        }


        // =====================================================
        // TERJEMAHAN
        // =====================================================

        if (showTranslation &&
            !string.IsNullOrWhiteSpace(
                ayat.Terjemahan))
        {
            currentPosition += 2;

            int start =
                currentPosition;

            int length =
                ayat.Terjemahan.Trim().Length;

            var translationRange =
                document.GetRange(
                    start,
                    start + length);

            translationRange.CharacterFormat.Name =
                "Aptos";

            translationRange.CharacterFormat.Size =
                12;

            currentPosition +=
                length;
        }


        // =====================================================
        // FOOTNOTE
        // =====================================================

        if (showTranslation &&
            !string.IsNullOrWhiteSpace(
                ayat.TextFn))
        {
            string footnote =
                $"Catatan Kaki: {ayat.TextFn.Trim()}";

            currentPosition += 2;

            int start =
                currentPosition;

            var footnoteRange =
                document.GetRange(
                    start,
                    start + footnote.Length);

            footnoteRange.CharacterFormat.Name =
                "Aptos";

            footnoteRange.CharacterFormat.Size =
                10;

            currentPosition +=
                footnote.Length;
        }


        // =====================================================
        // ISYARAT
        // =====================================================

        if (showIsyarat &&
            !string.IsNullOrWhiteSpace(
                ayat.Isyarat))
        {
            currentPosition += 2;

            int start =
                currentPosition;

            int length =
                ayat.Isyarat.Trim().Length;

            var isyaratRange =
                document.GetRange(
                    start,
                    start + length);

            isyaratRange.CharacterFormat.Name =
                "LPMQ MSI ISYARAT";

            isyaratRange.CharacterFormat.Size =
                14;
        }


        // =====================================================
        // AMBIL RTF
        // =====================================================

        document.GetText(
            TextGetOptions.FormatRtf,
            out string rtf);

        return rtf;
    }

    private void PART_AyatNumberCanvas_SizeChanged(
    object sender,
    SizeChangedEventArgs e)
    {
        //if (DataContext is Ayat ayat &&
        //    ayat.KodeFont == 0)
        //{
        //    PositionAyatNumber();
        //}


        PositionAyatNumber();
    }

    private void RenderHandwritten(Ayat ayat)
    {
        if (PART_HandwrittenCanvas is null)
            return;
        // Compute available width from the actual area allocated for the ayat text.
        // Do not use PART_HandwrittenCanvas.ActualWidth because the canvas may
        // have retained a previously larger width. Use PART_AyatArea (the
        // containing element) and subtract the ayat number column width to get
        // the true text area width.
        double areaWidth = PART_AyatArea?.ActualWidth ?? 0;
        double numberColWidth = PART_AyatNumberCanvas?.ActualWidth ?? 0;

        double availableWidth = Math.Max(0, areaWidth - numberColWidth);

        Debug.WriteLine($"[HANDWRITTEN RESPONSIVE] PART_AyatArea.ActualWidth={PART_AyatArea?.ActualWidth:F1}, PART_TextTeks.ActualWidth={PART_TextTeks?.ActualWidth:F1}, PART_HandwrittenCanvas.ActualWidth={PART_HandwrittenCanvas?.ActualWidth:F1}, availableWidth={availableWidth:F1}, numberColWidth={PART_AyatNumberCanvas?.ActualWidth:F1}");

        if (availableWidth <= 0)
            return;

        //PART_HandwrittenCanvas.Children.Clear();

        //var layout =
        //    HandwrittenLayoutEngine.BuildLayout(
        //        new[] { ayat },
        //        kodeFont =>
        //            _fontManager.GetSymbolFont(kodeFont),
        //        ArabicFontSize,
        //        availableWidth,
        //        _handwrittenGlyphMeasurer);

        // Kanvas belum siap: tidak ada yang digambar.
        if (PART_HandwrittenCanvas is null)
            return;

        PART_HandwrittenCanvas.Children.Clear();

        // Buang glyph lingkaran nomor ayat bawaan font (token pertama
        // di Teks). Nomor ditampilkan lewat bingkai PART_AyatNumber
        // seperti Computer Font.
        var layoutAyat = ayat;

        string rawTeks = ayat.Teks?.Trim() ?? string.Empty;
        int firstSpace = rawTeks.IndexOfAny(new[] { ' ', '\u00A0' });

        if (firstSpace == 1)
        {
            layoutAyat = new Ayat
            {
                KodeFont = ayat.KodeFont,
                Teks = rawTeks.Substring(firstSpace + 1).TrimStart()
            };
        }

        var layout =
            HandwrittenLayoutEngine.BuildLayout(
                new[] { layoutAyat },
                kodeFont =>
                    _fontManager.GetSymbolFont(kodeFont),
                ArabicFontSize,
                availableWidth,
                _handwrittenGlyphMeasurer);



        // Ensure the canvas width matches the computed available text width so it
        // no longer retains a stale larger width and pushes glyphs outside the
        // visible region.
        PART_HandwrittenCanvas.Width = availableWidth;

        PART_HandwrittenCanvas.Height =
            layout.TotalHeight;

        foreach (var line in layout.Lines)
        {
            foreach (var positioned in line.Glyphs)
            {
                var glyphVisual =
                    new TextBlock
                    {
                        Text =
                            positioned.Glyph.Character.ToString(),

                        FontFamily =
                            positioned.Glyph.Font,

                        FontSize =
                            ArabicFontSize,

                        IsHitTestVisible =
                            false
                    };

                Canvas.SetLeft(
                    glyphVisual,
                    positioned.X);

                Canvas.SetTop(
                    glyphVisual,
                    positioned.Y);

                PART_HandwrittenCanvas.Children.Add(
                    glyphVisual);
            }
        }

        // Diagnostic: report layout extents
        try
        {
            double rightmost = 0;
            foreach (var line in layout.Lines)
            {
                if (line.Glyphs.Count == 0)
                    continue;

                var last = line.Glyphs[line.Glyphs.Count - 1];
                var extent = last.X + last.Glyph.Width;
                rightmost = Math.Max(rightmost, extent);
            }

            Debug.WriteLine($"[HANDWRITTEN RESPONSIVE] layout.TotalHeight={layout.TotalHeight:F1}, lines={layout.Lines.Count}, rightmostExtent={rightmost:F1}");
        }
        catch (Exception ex)
        {
            Debug.WriteLine("[HANDWRITTEN RESPONSIVE] diagnostic error: " + ex.ToString());
        }
    }

    //edit tambahan untuk bismillah sesuai font tampil handwritten atau computer font
    // =====================================================
    // BISMILLAH HANDWRITTEN
    // =====================================================

    // Ukuran TETAP Bismillah tulisan tangan.
    // Sengaja tidak memakai ArabicFontSize (slider "Ukuran Teks Arab"),
    // supaya perilakunya sama dengan Bismillah pada mode Computer Font
    // yang juga berukuran tetap. Ubah angka ini jika ingin Bismillah
    // lebih besar atau lebih kecil.
    private const double BismillahHandwrittenFontSize = 42;

    // Nomor versi render. Dinaikkan setiap render baru dimulai.
    // Pengambilan data bersifat async; jika selama menunggu kartu ini
    // sudah dipakai ulang untuk ayat lain atau berganti mode, hasil
    // lama dibuang agar tidak digambar di kartu yang salah.
    private int _bismillahRenderVersion;

    /// <summary>
    /// Menggambar ulang Bismillah tulisan tangan jika kartu sedang
    /// memakainya. Dipanggil saat ukuran area atau ukuran font berubah.
    /// </summary>
    private void RefreshBismillahHandwritten()
    {
        if (DataContext is Ayat ayat &&
            ayat.ShowBismillah &&
            ayat.KodeFont != 0)
        {
            _ = RenderBismillahHandwrittenAsync();
        }
    }

    /// <summary>
    /// Menggambar Bismillah tulisan tangan di PART_BismillahCanvas,
    /// memakai mesin tata letak yang sama dengan ayat (HandwrittenLayoutEngine)
    /// sehingga gaya huruf dan jarak antar glyph konsisten.
    /// </summary>
    private async Task RenderBismillahHandwrittenAsync()
    {
        int version = ++_bismillahRenderVersion;

        try
        {
            // Diambil dari database sekali, lalu dipakai ulang (cache).
            Ayat? bismillah =
                await HandwrittenBismillahProvider.GetAsync();

            // Sudah ada render yang lebih baru, atau kartu berganti
            // ayat/mode selama menunggu: hasil ini kedaluwarsa.
            if (version != _bismillahRenderVersion)
                return;

            if (DataContext is not Ayat current ||
                !current.ShowBismillah ||
                current.KodeFont == 0)
            {
                return;
            }

            // Data tidak tersedia: tampilkan teks Unicode sebagai cadangan
            // agar banner tidak kosong.
            if (bismillah is null)
            {
                PART_BismillahCanvas.Visibility = Visibility.Collapsed;
                PART_Bismillah.Visibility = Visibility.Visible;
                return;
            }

            // Lebar yang tersedia = lebar panel pembungkus (StackPanel
            // header) dikurangi sedikit ruang kiri-kanan.
            double availableWidth =
                ((PART_BismillahCanvas.Parent as FrameworkElement)
                    ?.ActualWidth ?? 0) - 32;

            // Layout belum selesai: render ulang saat ukuran berubah
            // (lihat PART_AyatArea_SizeChanged).
            if (availableWidth <= 0)
                return;

            var layout =
                HandwrittenLayoutEngine.BuildLayout(
                    new[] { bismillah },
                    kodeFont => _fontManager.GetSymbolFont(kodeFont),
                    //sebelum: BismillahHandwrittenFontSize, // ukuran tetap
                    //ArabicFontSize,   // ikut slider "Ukuran Teks Arab"
                    //sesudah edit : ikut slider "Ukuran Teks Arab" agar Bismillah proporsional dengan ayat
                    BismillahHandwrittenFontSize,   // ukuran tetap, tidak ikut slider
                    availableWidth,
                    _handwrittenGlyphMeasurer);

            if (layout.Lines.Count == 0)
                return;

            // Mesin layout menaruh glyph rata kanan pada lebar yang tersedia.
            // Agar Bismillah TEPAT DI TENGAH, kita ukur ujung kiri dan kanan
            // seluruh glyph, lalu kanvas dibuat selebar isi itu saja
            // (kanvas sendiri sudah HorizontalAlignment="Center").
            double minLeft = double.MaxValue;
            double maxRight = 0;

            foreach (var line in layout.Lines)
            {
                foreach (var positioned in line.Glyphs)
                {
                    minLeft = Math.Min(minLeft, positioned.X);

                    maxRight = Math.Max(
                        maxRight,
                        positioned.X + positioned.Glyph.Width);
                }
            }

            PART_BismillahCanvas.Children.Clear();
            PART_BismillahCanvas.Width = maxRight - minLeft;
            PART_BismillahCanvas.Height = layout.TotalHeight;

            foreach (var line in layout.Lines)
            {
                foreach (var positioned in line.Glyphs)
                {
                    var glyphVisual =
                        new TextBlock
                        {
                            Text =
                                positioned.Glyph.Character.ToString(),

                            FontFamily =
                                positioned.Glyph.Font,
                            //sebelum: BismillahHandwrittenFontSize, // ukuran tetap
                            //FontSize = ArabicFontSize,
                            //sesudah edit : ikut slider "Ukuran Teks Arab" agar Bismillah proporsional dengan ayat
                            // Harus sama dengan ukuran yang dipakai BuildLayout,
                            // kalau tidak jarak antar glyph tidak pas.
                            FontSize = BismillahHandwrittenFontSize,

                            IsHitTestVisible =
                                false
                        };

                    // Geser sebesar minLeft agar glyph paling kiri
                    // berada di x = 0 pada kanvas.
                    Canvas.SetLeft(
                        glyphVisual,
                        positioned.X - minLeft);

                    Canvas.SetTop(
                        glyphVisual,
                        positioned.Y);

                    PART_BismillahCanvas.Children.Add(glyphVisual);
                }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine("[BISMILLAH HANDWRITTEN] Render gagal:");
            Debug.WriteLine(ex);
        }
    }

    private void PART_AyatArea_SizeChanged(
    object sender,
    SizeChangedEventArgs e)
    {
        if (DataContext is not Ayat ayat)
            return;

        if (ayat.KodeFont == 0)
            return;

        if (e.NewSize.Width <= 0)
            return;

        Debug.WriteLine($"[HANDWRITTEN RESPONSIVE] PART_AyatArea_SizeChanged NewWidth={e.NewSize.Width:F1} OldWidth={e.PreviousSize.Width:F1}");

        DispatcherQueue.TryEnqueue(() =>
        {
            if (DataContext is not Ayat currentAyat)
                return;

            if (currentAyat.KodeFont == 0)
                return;

            RenderHandwritten(currentAyat);

            // Bismillah juga digambar ulang karena lebar area berubah.
            // Ini juga yang menyelesaikan render awal bila layout
            // belum siap saat kartu pertama kali tampil.
            RefreshBismillahHandwritten();
        });
    }

    private async Task LoadBookmarkStatusAsync(Ayat ayat)
    {
        if (_bookmarkService is null)
            return;

        try
        {
            var bookmark = await _bookmarkService.GetAsync(
                ayat.Surah,
                ayat.AyatNumber);

            ayat.IsBookmarked = bookmark is not null;
            IsBookmarked = ayat.IsBookmarked;

            if (IsBookmarked)
            {
                PART_BookmarkButton.Content = "🔖 Bookmarked";
                ToolTipService.SetToolTip(
                    PART_BookmarkButton,
                    "Hapus Bookmark");
            }
            else
            {
                PART_BookmarkButton.Content = "🔖 Bookmark";
                ToolTipService.SetToolTip(
                    PART_BookmarkButton,
                    "Tambah Bookmark");
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine(
                $"[BOOKMARK] Gagal memuat status Surah={ayat.Surah}, Ayat={ayat.AyatNumber}: {ex}");
        }
    }

    public void UpdateLastReadingIndicator()
    {
        if (DataContext is not Ayat ayat)
            return;

        try
        {
            using var key =
                Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                    @"Software\QuranKemenag");

            if (key is null)
            {
                PART_LastReadingIndicator.Visibility =
                    Visibility.Collapsed;
                return;
            }

            var surahValue =
                key.GetValue("LastReadingSurah");

            var ayatValue =
                key.GetValue("LastReadingAyat");

            if (surahValue is null || ayatValue is null)
            {
                PART_LastReadingIndicator.Visibility =
                    Visibility.Collapsed;
                return;
            }

            int lastSurah =
                Convert.ToInt32(surahValue);

            int lastAyat =
                Convert.ToInt32(ayatValue);

            UpdateLastReadingIndicator(lastSurah, lastAyat);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(
                "[LAST READING INDICATOR ERROR]");

            Debug.WriteLine(ex);

            PART_LastReadingIndicator.Visibility =
                Visibility.Collapsed;
        }
    }

    public void UpdateLastReadingIndicator(int lastSurah, int lastAyat)
    {
        if (DataContext is not Ayat ayat)
            return;

        bool isLastReading =
            ayat.Surah == lastSurah &&
            ayat.AyatNumber == lastAyat;

        if (DispatcherQueue.HasThreadAccess)
        {
            PART_LastReadingIndicator.Visibility =
                isLastReading
                    ? Visibility.Visible
                    : Visibility.Collapsed;

            return;
        }

        DispatcherQueue.TryEnqueue(() =>
        {
            PART_LastReadingIndicator.Visibility =
                isLastReading
                    ? Visibility.Visible
                    : Visibility.Collapsed;
        });
    }
    private void PART_LastReadingButton_Click(
    object sender,
    RoutedEventArgs e)
    {
        if (DataContext is not Ayat ayat)
            return;

        try
        {
            using var key =
                Microsoft.Win32.Registry.CurrentUser.CreateSubKey(
                    @"Software\QuranKemenag");

            if (key is null)
                return;

            key.SetValue(
                "LastReadingMode",
                "Ayat");

            key.SetValue(
                "LastReadingSurah",
                ayat.Surah);

            key.SetValue(
                "LastReadingAyat",
                ayat.AyatNumber);

            UpdateLastReadingIndicator();

            Debug.WriteLine(
    $"[LAST READING CHANGED] Surah={ayat.Surah}, Ayat={ayat.AyatNumber}");

            LastReadingChanged?.Invoke(this, EventArgs.Empty);

            Debug.WriteLine(
                $"[LAST READING MARK] " +
                $"Surah={ayat.Surah}, " +
                $"Ayat={ayat.AyatNumber}");
        }
        catch (Exception ex)
        {
            Debug.WriteLine(
                "[LAST READING MARK ERROR]");

            Debug.WriteLine(ex);
        }
    }

}