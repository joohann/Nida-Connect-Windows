using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace NidaConnect.App.Settings;

/// <summary>Builds the Windows 11 settings look: rounded cards with an icon, a title, a description and a control.</summary>
internal static class SettingsCard
{
    public static TextBlock Header(string text) => new()
    {
        Text = text,
        Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"],
        Margin = new Thickness(2, 16, 0, 4),
    };

    /// <param name="glyph">A Segoe Fluent Icons glyph.</param>
    public static Border Create(string glyph, string title, string? description, FrameworkElement? control, out TextBlock descriptionBlock) =>
        Create(glyph, title, description, control, below: null, out descriptionBlock);

    public static Border Create(string glyph, string title, string? description, FrameworkElement? control) =>
        Create(glyph, title, description, control, below: null, out _);

    /// <summary>A card with its control under the title instead of on the right, for controls that need the width.</summary>
    public static Border Below(string glyph, string title, FrameworkElement control) =>
        Create(glyph, title, null, null, control, out _);

    /// <summary>A card with a control on the right and more below the title, such as a panel that opens.</summary>
    public static Border Create(string glyph, string title, string? description, FrameworkElement? control, FrameworkElement? below,
        out TextBlock descriptionBlock)
    {
        var grid = new Grid { ColumnSpacing = 16 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        grid.Children.Add(new FontIcon { Glyph = glyph, FontSize = 18, VerticalAlignment = VerticalAlignment.Center });
        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        texts.Children.Add(new TextBlock { Text = title, TextWrapping = TextWrapping.Wrap });
        descriptionBlock = new TextBlock
        {
            Text = description ?? string.Empty,
            TextWrapping = TextWrapping.Wrap,
            Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
            Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
            Visibility = string.IsNullOrEmpty(description) ? Visibility.Collapsed : Visibility.Visible,
        };
        texts.Children.Add(descriptionBlock);
        Grid.SetColumn(texts, 1);
        grid.Children.Add(texts);
        if (control is not null)
        {
            control.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(control, 2);
            grid.Children.Add(control);
        }
        if (below is not null)
        {
            // Below the title row and across the full width, so the icon, title and control stay on one line.
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(below, 1);
            Grid.SetColumn(below, 1);
            Grid.SetColumnSpan(below, 2);
            grid.Children.Add(below);
        }
        return new Border
        {
            Child = grid,
            Padding = new Thickness(16, 12, 16, 12),
            Margin = new Thickness(0, 0, 0, 4),
            CornerRadius = new CornerRadius(6),
            Background = (Brush)Application.Current.Resources["CardBackgroundFillColorDefaultBrush"],
            BorderBrush = (Brush)Application.Current.Resources["CardStrokeColorDefaultBrush"],
            BorderThickness = new Thickness(1),
        };
    }

    /// <summary>Several controls side by side, all centred on one line so they align.</summary>
    public static StackPanel Row(params FrameworkElement[] controls)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        foreach (var control in controls)
        {
            control.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(control);
        }
        return row;
    }

    public static ToggleSwitch Switch(bool on, Action<bool> changed)
    {
        var toggle = new ToggleSwitch { IsOn = on, OnContent = string.Empty, OffContent = string.Empty, MinWidth = 0 };
        toggle.Toggled += (_, _) => changed(toggle.IsOn);
        return toggle;
    }
}
