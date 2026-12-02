using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using SettingsSensei.Core.Dojo;

namespace SettingsSensei.App;

/// <summary>The Setting Dojo: explains one graphics setting with a low and a high picture.</summary>
public partial class DojoDialog : Window
{
    private DojoDialog() => InitializeComponent();

    public static void Show(Window owner, string setting, DojoEntry lesson) => Create(owner, setting, lesson).ShowDialog();

    /// <summary>Builds the card (the screenshot check shows it without waiting for a click).</summary>
    public static DojoDialog Create(Window owner, string setting, DojoEntry lesson)
    {
        var dialog = new DojoDialog { Owner = owner };
        dialog.HeadingText.Text = setting;
        dialog.WhatText.Text = lesson.What;
        dialog.LowText.Text = lesson.Low;
        dialog.HighText.Text = lesson.High;
        dialog.TipText.Text = lesson.Tip;
        dialog.CostText.Text = "FPS cost: " + lesson.Cost;
        dialog.CostTag.ToolTip = "How much FPS this setting can take when you set it high, from Very low to Very high. " +
                                 "It is a typical value. Each game is different.";
        var (bg, fg) = lesson.Cost switch
        {
            "Very high" or "High" => ("RedTagBrush", "RedBrush"),
            "Medium" => ("GoldTagBrush", "GoldBrush"),
            _ => ("GreenTagBrush", "GreenBrush"),
        };
        dialog.CostTag.SetResourceReference(System.Windows.Controls.Border.BackgroundProperty, bg);
        dialog.CostText.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty, fg);

        var low = Picture(lesson.Scene, "low");
        var high = Picture(lesson.Scene, "high");
        if (low is not null && high is not null)
        {
            dialog.LowImage.Source = low;
            dialog.HighImage.Source = high;
            dialog.LowImage.Visibility = dialog.HighImage.Visibility = dialog.PictureNote.Visibility = Visibility.Visible;
        }
        return dialog;
    }

    /// <summary>A built-in Dojo picture (Assets/Dojo/&lt;scene&gt;-low.png), or null when there is none.</summary>
    private static BitmapImage? Picture(string scene, string side)
    {
        try
        {
            var uri = new Uri($"pack://application:,,,/Assets/Dojo/{scene}-{side}.png");
            var info = Application.GetResourceStream(uri);
            if (info is null) return null;
            var image = new BitmapImage();
            image.BeginInit();
            image.StreamSource = info.Stream;
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (System.IO.IOException) { return null; }
    }

    private void OnClose(object sender, RoutedEventArgs e) => Close();

    private void OnDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) Close();
    }
}
