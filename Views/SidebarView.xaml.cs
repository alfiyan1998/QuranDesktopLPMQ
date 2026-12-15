using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace QuranKemenag.Views;

/// <summary>
/// Sidebar navigasi aplikasi. Menyediakan event sederhana yang di-wire oleh MainWindow.
/// </summary>
public sealed partial class SidebarView : UserControl
{
    public event EventHandler? HomeClicked;
    public event EventHandler? SurahClicked;
    public event EventHandler? JuzClicked;
    public event EventHandler? PageClicked;
    public event EventHandler? BookmarkClicked;
    public event EventHandler? SettingsClicked;

    // Dipicu saat tombol "Tentang Aplikasi" ditekan.
    // MainWindow yang menangkap event ini dan membuka dialog.
    public event EventHandler? AboutClicked;

    public event RoutedEventHandler? SidebarToggleRequested;

    public SidebarView()
    {
        App.WriteStartupLog("SidebarView constructor START");

        this.InitializeComponent();

        App.WriteStartupLog("SidebarView InitializeComponent SUCCESS");
    }

    //TENTANG APLIKASI 
    public void SetAboutSelected(bool isSelected)
    {
        if (isSelected)
        {
            var selectedBackground =
                (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["LpmqGreenSoftBrush"];

            var selectedForeground =
                (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["LpmqGreenDarkBrush"];

            ExpandedAboutItem.Background = selectedBackground;
            CompactAboutItem.Background = selectedBackground;

            ExpandedAboutItem.Foreground = selectedForeground;
            CompactAboutItem.Foreground = selectedForeground;
        }
        else
        {
            // Hapus nilai yang kita atur, supaya kembali ke warna bawaan tema.
            ExpandedAboutItem.Background =
                new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent);
            CompactAboutItem.Background =
                new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent);

            ExpandedAboutItem.ClearValue(Control.ForegroundProperty);
            CompactAboutItem.ClearValue(Control.ForegroundProperty);
        }
    }


    public void SetPaneOpen(bool isOpen)
    {
        ExpandedPanel.Visibility =
        isOpen
            ? Visibility.Visible
            : Visibility.Collapsed;

        CompactPanel.Visibility =
            isOpen
                ? Visibility.Collapsed
                : Visibility.Visible;
    }



    private void SidebarToggleButton_Click(
        object sender,
        RoutedEventArgs e)
    {
        SidebarToggleRequested?.Invoke(this, e);
    }

    private void HomeButton_Click(object sender, RoutedEventArgs e)
    {
        HomeClicked?.Invoke(this, EventArgs.Empty);
    }
    // CATATAN REVISI:
    // Tombol sidebar "Al-Qur'an" memakai handler ini.
    // Dulu ada dua tombol terpisah ("Per Surah" -> SurahButton_Click,
    // "Per Juz" -> JuzButton_Click). Sekarang hanya satu tombol, dan
    // pemilihan Surah/Juz dilakukan lewat tab di dalam SurahView/JuzView.
    private void SurahButton_Click(object sender, RoutedEventArgs e)
    {
        SurahClicked?.Invoke(this, EventArgs.Empty);
    }
    // CATATAN: tidak lagi dipakai oleh XAML sidebar setelah revisi.
    // Dibiarkan agar tidak merusak wiring di MainWindow.
    // Boleh dihapus bersama event JuzClicked jika ingin bersih-bersih.
    private void JuzButton_Click(object sender, RoutedEventArgs e)
    {
        JuzClicked?.Invoke(this, EventArgs.Empty);
    }

    private void PageButton_Click(object sender, RoutedEventArgs e)
    {
        PageClicked?.Invoke(this, EventArgs.Empty);
    }

    private void BookmarkButton_Click(object sender, RoutedEventArgs e)
    {
        BookmarkClicked?.Invoke(this, EventArgs.Empty);
    }

    private void SettingsButton_Click(object sender, RoutedEventArgs e)
    {
        SettingsClicked?.Invoke(this, EventArgs.Empty);
    }

    // Dipanggil oleh tombol "Tentang Aplikasi" (sidebar lebar dan ringkas).
    // Hanya meneruskan klik sebagai event; MainWindow yang membuka dialog.
    private void AboutButton_Click(object sender, RoutedEventArgs e)
    {
        AboutClicked?.Invoke(this, EventArgs.Empty);
    }

}
