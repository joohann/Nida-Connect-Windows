using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using NidaConnect.Core.Domain;
using NidaConnect.Core.Localization;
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
}
