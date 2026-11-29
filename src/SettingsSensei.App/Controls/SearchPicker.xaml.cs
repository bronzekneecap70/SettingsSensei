using System.Collections;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using SettingsSensei.Core.Support;

namespace SettingsSensei.App.Controls;

/// <summary>
/// A text box with a wildcard pick list (see <see cref="OptionSearch"/>). The list opens while the user types.
/// A pick from the list, Enter, or leaving the box sets <see cref="Text"/>.
/// </summary>
public partial class SearchPicker : UserControl
{
    public static readonly DependencyProperty OptionsProperty = DependencyProperty.Register(
        nameof(Options), typeof(IEnumerable), typeof(SearchPicker), new PropertyMetadata(null));

    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(SearchPicker),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnTextChanged));

    public static readonly DependencyProperty PlaceholderProperty = DependencyProperty.Register(
        nameof(Placeholder), typeof(string), typeof(SearchPicker), new PropertyMetadata("", (d, e) => ((SearchPicker)d).Box.Tag = e.NewValue));

    public IEnumerable? Options { get => (IEnumerable?)GetValue(OptionsProperty); set => SetValue(OptionsProperty, value); }
    public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }
    public string Placeholder { get => (string)GetValue(PlaceholderProperty); set => SetValue(PlaceholderProperty, value); }

    private bool _quiet;
    private bool _picking;

    public SearchPicker() => InitializeComponent();

    private static void OnTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var picker = (SearchPicker)d;
        var text = e.NewValue as string ?? "";
        if (picker.Box.Text == text) return;
        picker._quiet = true;
        picker.Box.Text = text;
        picker._quiet = false;
    }

    private IEnumerable<string> All => Options?.Cast<object>().Select(o => o?.ToString() ?? "") ?? Enumerable.Empty<string>();

    private void Show(string text)
    {
        var hits = OptionSearch.Filter(All, text, 40);
        List.ItemsSource = hits;
        DropList.IsOpen = hits.Count > 0 && Box.IsKeyboardFocused;
    }

    private void Box_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_quiet) return;
        Show(Box.Text);
    }

    private void Box_GotFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (_picking) return;
        Box.SelectAll();
        Show("");
    }

    private void Box_LostFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (e.NewFocus is DependencyObject d && (d == List || List.IsAncestorOf(d))) return;
        DropList.IsOpen = false;
        Commit(Box.Text);
    }

    private void Box_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Down when DropList.IsOpen && List.Items.Count > 0:
                List.SelectedIndex = 0;
                (List.ItemContainerGenerator.ContainerFromIndex(0) as ListBoxItem)?.Focus();
                e.Handled = true;
                break;
            case Key.Enter:
                // Enter takes the best match, so "1080" + Enter picks the GTX 1080.
                Commit(List.Items.Count > 0 && DropList.IsOpen ? (string)List.Items[0] : Box.Text);
                DropList.IsOpen = false;
                e.Handled = true;
                break;
            case Key.Escape:
                DropList.IsOpen = false;
                e.Handled = true;
                break;
        }
    }

    private void List_Click(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject d && ItemsControl.ContainerFromElement(List, d) is ListBoxItem item)
            Pick((string)item.DataContext);
    }

    private void List_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && List.SelectedItem is string pick) { Pick(pick); e.Handled = true; }
        else if (e.Key == Key.Escape) { DropList.IsOpen = false; Box.Focus(); }
    }

    private void Pick(string value)
    {
        DropList.IsOpen = false;
        Commit(value);
        _picking = true;
        Box.Focus();
        Box.CaretIndex = Box.Text.Length;
        _picking = false;
    }

    private void Commit(string value)
    {
        _quiet = true;
        Box.Text = value;
        _quiet = false;
        Text = value.Trim();
    }
}
