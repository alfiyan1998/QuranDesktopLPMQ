using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using QuranKemenag.Models;

namespace QuranKemenag.Views;

public sealed partial class SurahView : UserControl
{
    private List<Surah> _allSurahs = new();

    public SurahView()
    {
        App.WriteStartupLog("SurahView: InitializeComponent START");

        InitializeComponent();

        App.WriteStartupLog("SurahView: InitializeComponent SUCCESS");
    }

    /// <summary>
    /// Event ketika user memilih salah satu surah.
    /// </summary>
    public event EventHandler<Surah>? SurahSelected;

    public event EventHandler? JuzRequested;

    /// <summary>
    /// Mengisi daftar surah ke dalam tampilan.
    /// </summary>
    public void SetSurahs(IEnumerable<Surah> surahs)
    {
        _allSurahs = surahs.ToList();

        // SetSurahs()
        SurahGrid.ItemsSource = _allSurahs;
    }

    private void TxtCari_TextChanged(
    object sender,
    TextChangedEventArgs e)
    {
        var keyword = TxtCari.Text.Trim();

        if (string.IsNullOrWhiteSpace(keyword))
        {
            // TxtCari_TextChanged() - saat kata kunci kosong
            SurahGrid.ItemsSource = _allSurahs;
            return;
        }

        var hasil = _allSurahs
                .Where(s =>
                    (!string.IsNullOrWhiteSpace(s.LatinName) &&
                     s.LatinName.Contains(
                         keyword,
                         StringComparison.OrdinalIgnoreCase))

                    ||

                    (!string.IsNullOrWhiteSpace(s.Translation) &&
                     s.Translation.Contains(
                         keyword,
                         StringComparison.OrdinalIgnoreCase))

                    ||

                    (!string.IsNullOrWhiteSpace(s.ArabicName) &&
                     s.ArabicName.Contains(keyword))

                    ||

                    s.Id.ToString().Contains(keyword))
                .ToList();

        // TxtCari_TextChanged() - hasil pencarian
        SurahGrid.ItemsSource = hasil;
    }

    private void JuzTab_Click(
    object sender,
    RoutedEventArgs e)
    {
        JuzRequested?.Invoke(
            this,
            EventArgs.Empty);
    }

    /// <summary>
    /// Menangani klik pada kartu surah.
    ///
    /// REVISI: dulu memakai Button.Click + Tag (SurahCard_Click).
    /// Sekarang daftar memakai GridView seperti JuzView, sehingga
    /// klik ditangkap lewat ItemClick dan data Surah diambil dari
    /// e.ClickedItem. Event SurahSelected tidak berubah, jadi
    /// MainWindow (SurahView_SurahSelected) tidak perlu diubah.
    /// </summary>
    private void SurahGrid_ItemClick(
        object sender,
        ItemClickEventArgs e)
    {
        if (e.ClickedItem is not Surah surah)
            return;

        SurahSelected?.Invoke(this, surah);
    }

    private void SurahCard_PointerEntered(
    object sender,
    Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
    {
        if (sender is Border border)
        {
            border.Opacity = 0.75;
        }
    }


    private void SurahCard_PointerExited(
    object sender,
    Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
    {
        if (sender is Border border)
        {
            border.Opacity = 1.0;
        }
    }

}