using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using NidaConnect.Core.Domain;
using NidaConnect.Core.Localization;
using NidaConnect.Core.Sounds;
using NidaConnect.Core.State;

namespace NidaConnect.App.Settings;

/// <summary>
/// The settings for running without Home Assistant, where Nida does not provide them: the calculation method and
/// the pre-adhan (first, second and per prayer). Shared by the settings and the setup, like on the Mac.
/// </summary>
internal static class StandaloneCards
{
    /// <summary>The minutes to pick from; 0 switches the reminder off.</summary>
    private static readonly int[] Choices = [0, 5, 10, 15, 20, 25, 30, 35, 40, 45, 50, 55, 60];

    /// <param name="changed">Called after the method changed, so the caller can fetch the times again.</param>
    public static Border Method(ILocalizer l, IPreferencesStore preferences, Action changed)
    {
        ArgumentNullException.ThrowIfNull(l);
        ArgumentNullException.ThrowIfNull(preferences);
        var method = new ComboBox { MaxWidth = 280 };
        foreach (var id in CalculationMethods.Ids)
        {
            method.Items.Add(l.T(CalculationMethods.Key(id)));
        }
        method.SelectedIndex = Math.Max(0, CalculationMethods.Ids.ToList().IndexOf(preferences.Standalone.Method));
        method.SelectionChanged += (_, _) =>
        {
            preferences.Standalone = preferences.Standalone with { Method = CalculationMethods.Ids[method.SelectedIndex] };
            changed();
        };
        return SettingsCard.Create("\uE8EF", l.T("settings.method"), null, method);
    }

    /// <param name="changed">Called after every change, so the caller can update texts that show the minutes.</param>
    public static IEnumerable<FrameworkElement> PreAdhan(ILocalizer l, IPreferencesStore preferences, Action? changed = null)
    {
        var s = preferences.Standalone;
        yield return SettingsCard.Create("", l.T("settings.preAdhan1"), null,
            Minutes(l, s.FirstMinutes, minutes =>
            {
                preferences.Standalone = preferences.Standalone with { FirstMinutes = minutes };
                changed?.Invoke();
            }));
        yield return SettingsCard.Create("", l.T("settings.preAdhan2"), null,
            Minutes(l, s.SecondEnabled ? s.SecondMinutes : 0, minutes =>
        {
            preferences.Standalone = minutes == 0
                ? preferences.Standalone with { SecondEnabled = false }
                : preferences.Standalone with { SecondEnabled = true, SecondMinutes = minutes };
            changed?.Invoke();
        }));

        var prayers = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Margin = new Thickness(0, 8, 0, 0) };
        foreach (var prayer in PrayerExtensions.All)
        {
            var toggle = new ToggleButton
            {
                Content = l.T(prayer.LocalizationKey()),
                IsChecked = !s.PreAdhanDisabled.Contains(prayer),
                Padding = new Thickness(10, 4, 10, 4),
            };
            toggle.Click += (_, _) =>
            {
                var disabled = preferences.Standalone.PreAdhanDisabled;
                preferences.Standalone = preferences.Standalone with
                {
                    PreAdhanDisabled = toggle.IsChecked == true ? disabled.Remove(prayer) : disabled.Add(prayer),
                };
                changed?.Invoke();
            };
            prayers.Children.Add(toggle);
        }
        // The five switches sit under the title: next to it they would not fit.
        yield return SettingsCard.Below("\uE787", l.T("settings.preAdhanPerPrayer"), prayers);
    }

    private static ComboBox Minutes(ILocalizer l, int selected, Action<int> chosen)
    {
        var combo = new ComboBox { MinWidth = 110 };
        foreach (var minutes in Choices)
        {
            combo.Items.Add(minutes == 0 ? l.T("state.off") : l.T("settings.minutes", minutes));
        }
        combo.SelectedIndex = Math.Max(0, Array.IndexOf(Choices, selected));
        combo.SelectionChanged += (_, _) => chosen(Choices[combo.SelectedIndex]);
        return combo;
    }

    /// <summary>
    /// The sounds from the Nida library, one card per sound with its choice and volume, and a line about the library
    /// with a retry when it cannot be reached. Built from what the library has loaded; build again when it changes.
    /// </summary>
    public static IEnumerable<FrameworkElement> Sounds(ILocalizer l, StandaloneSoundLibrary library, SoundPreview preview)
    {
        ArgumentNullException.ThrowIfNull(l);
        ArgumentNullException.ThrowIfNull(library);
        // In the order they sound: the pre-adhan first, then the Fajr adhan, then the adhan of the other prayers.
        foreach (var category in new[] { SoundCategory.PreAdhanJingle, SoundCategory.FajrAdhan, SoundCategory.Adhan })
        {
            var sounds = library.SoundsFor(category);
            var choices = new List<(string Id, string Label)>();
            if (category == SoundCategory.PreAdhanJingle)
            {
                choices.Add((StandaloneSettings.LanguageJingle, l.T("sound.languageJingle")));
            }
            choices.AddRange(sounds.Select(sound => (sound.Id, sound.Label)));
            var chosen = library.Chosen(category);
            if (chosen is not null && choices.All(c => c.Id != chosen))
            {
                // Before the library loaded, or a sound it no longer has: still show what is chosen.
                choices.Insert(0, (chosen, library.Label(category)));
            }
            var combo = new ComboBox { Width = 240 };
            foreach (var (_, label) in choices)
            {
                combo.Items.Add(label);
            }
            combo.SelectedIndex = choices.FindIndex(c => c.Id == chosen);
            combo.SelectionChanged += (_, _) =>
            {
                if (combo.SelectedIndex >= 0 && choices[combo.SelectedIndex].Id != library.Chosen(category))
                {
                    library.Choose(category, choices[combo.SelectedIndex].Id);
                }
            };
            var controls = new List<FrameworkElement>();
            if (library.Failed.Contains(category))
            {
                var warning = new FontIcon
                {
                    Glyph = "\uE7BA",
                    FontSize = 16,
                    Foreground = (Brush)Application.Current.Resources["SystemFillColorCautionBrush"],
                };
                ToolTipService.SetToolTip(warning, l.T("library.downloadFailed"));
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(warning, l.T("library.downloadFailed"));
                controls.Add(warning);
            }
            controls.Add(Play(l, category, preview));
            controls.Add(combo);
            controls.Add(Volume(l, category, library));
            // The choice and its volume sit under the title: next to it they would squeeze the title.
            var row = SettingsCard.Row([.. controls]);
            row.Margin = new Thickness(0, 6, 0, 0);
            yield return SettingsCard.Below(category == SoundCategory.PreAdhanJingle ? "\uEA8F" : "\uE767",
                l.T($"sound.{category.Id()}"), row);
        }

        var help = new StackPanel { Spacing = 6 };
        help.Children.Add(new TextBlock
        {
            Text = l.T("library.help"),
            TextWrapping = TextWrapping.Wrap,
            Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
            Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
        });
        if (library.CatalogFailed)
        {
            var retry = new Button { Content = l.T("action.retry") };
            retry.Click += (_, _) => _ = library.LoadAsync();
            help.Children.Add(SettingsCard.Row(
                new TextBlock
                {
                    Text = l.T("library.failed"),
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = (Brush)Application.Current.Resources["SystemFillColorCautionBrush"],
                },
                retry));
        }
        yield return new Border { Child = help, Padding = new Thickness(16, 4, 16, 12) };
    }

    /// <summary>The voice of the adhan with its volume, for the setup; the Fajr adhan follows the voice.</summary>
    public static Border Voice(ILocalizer l, StandaloneSoundLibrary library, SoundPreview preview)
    {
        ArgumentNullException.ThrowIfNull(l);
        ArgumentNullException.ThrowIfNull(library);
        var voices = library.SoundsFor(SoundCategory.Adhan);
        var chosen = library.Chosen(SoundCategory.Adhan);
        var combo = new ComboBox { Width = 240, IsEnabled = voices.Count > 0 };
        foreach (var voice in voices)
        {
            combo.Items.Add(voice.Label);
        }
        if (voices.Count == 0)
        {
            combo.Items.Add(library.Label(SoundCategory.Adhan));
            combo.SelectedIndex = 0;
        }
        else
        {
            combo.SelectedIndex = voices.ToList().FindIndex(v => v.Id == chosen);
        }
        combo.SelectionChanged += (_, _) =>
        {
            if (voices.Count > 0 && combo.SelectedIndex >= 0 && voices[combo.SelectedIndex].Id != library.Chosen(SoundCategory.Adhan))
            {
                library.ChooseVoice(voices[combo.SelectedIndex]);
            }
        };
        // The voice, its volume and the help sit under the title: next to it they would squeeze the title.
        var below = new StackPanel { Spacing = 6, Margin = new Thickness(0, 6, 0, 0) };
        below.Children.Add(SettingsCard.Row(Play(l, SoundCategory.Adhan, preview), combo, Volume(l, SoundCategory.Adhan, library)));
        below.Children.Add(new TextBlock
        {
            Text = l.T("sound.voiceHelp"),
            TextWrapping = TextWrapping.Wrap,
            Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
            Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
        });
        return SettingsCard.Below("\uE767", l.T("sound.voice"), below);
    }

    /// <summary>A round play button that turns into stop while its sound plays.</summary>
    private static Button Play(ILocalizer l, SoundCategory category, SoundPreview preview)
    {
        var icon = new FontIcon { FontSize = 14 };
        var button = new Button { Content = icon, Style = (Style)Application.Current.Resources["IconButton"] };
        void Show()
        {
            var playing = preview.IsPlaying(category);
            icon.Glyph = playing ? "\uE71A" : "\uE768";
            var name = l.T(playing ? "action.stop" : "action.play");
            ToolTipService.SetToolTip(button, name);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, $"{name}: {l.T($"sound.{category.Id()}")}");
        }
        Show();
        button.Click += (_, _) => preview.Toggle(category);
        preview.Changed += Show;
        button.Unloaded += (_, _) => preview.Changed -= Show;
        return button;
    }

    private static StackPanel Volume(ILocalizer l, SoundCategory category, StandaloneSoundLibrary library)
    {
        var value = new TextBlock { MinWidth = 36, TextAlignment = TextAlignment.Right };
        var slider = new Slider { Minimum = 0, Maximum = 100, StepFrequency = 1, Width = 110, Value = library.Volume(category) };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(slider, l.T("sound.volume", l.T($"sound.{category.Id()}")));
        value.Text = $"{(int)slider.Value}%";
        slider.ValueChanged += (_, e) =>
        {
            value.Text = $"{(int)e.NewValue}%";
            library.SetVolume(category, (int)e.NewValue);
        };
        return SettingsCard.Row(slider, value);
    }
}
