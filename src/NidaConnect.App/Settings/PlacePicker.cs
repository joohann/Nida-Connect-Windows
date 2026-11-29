using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using NidaConnect.App.Common;
using NidaConnect.Core.Diagnostics;
using NidaConnect.Core.Domain;
using NidaConnect.Core.Localization;
using NidaConnect.Core.Standalone;
using NidaConnect.Core.State;
using Windows.System;

namespace NidaConnect.App.Settings;

/// <summary>
/// The location card without Home Assistant, like the Mac's: the PC's location ("Automatic") or a place chosen by
/// name, with the state of the times below it and a way to the Windows location setting when it is off. Shared by
/// the settings and the setup; the host calls <see cref="Refresh"/> as the times arrive.
/// </summary>
internal sealed class PlacePicker
{
    private readonly ILocalizer _l;
    private readonly IPreferencesStore _preferences;
    private readonly PrayerCoordinator _state;
    private readonly StatusText _status;
    private readonly IPlaceSearch _search;
    private readonly Action _changed;
    private readonly ILog _log;
    private readonly ComboBox _choice = new() { MinWidth = 160, MaxWidth = 240 };
    private readonly Button _openLocation;
    private readonly TextBlock _description;
    private readonly StackPanel _picker = new() { Spacing = 6, Margin = new Thickness(0, 8, 0, 0), Visibility = Visibility.Collapsed };
    private readonly TextBox _query;
    private readonly TextBlock _message;
    private readonly ListView _results = new() { SelectionMode = ListViewSelectionMode.None, IsItemClickEnabled = true, MaxHeight = 240 };
    private bool _filling;

    /// <param name="changed">Called after the place changed, so the times are fetched again.</param>
    public PlacePicker(ILocalizer l, IPreferencesStore preferences, PrayerCoordinator state, StatusText status, IPlaceSearch search,
        Action changed, ILog log)
    {
        _l = l;
        _preferences = preferences;
        _state = state;
        _status = status;
        _search = search;
        _changed = changed;
        _log = log;

        _openLocation = new Button { Content = l.T("action.openLocationSettings") };
        _openLocation.Click += async (_, _) => await Launcher.LaunchUriAsync(new Uri("ms-settings:privacy-location"));

        _query = new TextBox { PlaceholderText = l.T("place.searchPlaceholder"), Width = 240 };
        _query.KeyDown += (_, e) =>
        {
            if (e.Key == Windows.System.VirtualKey.Enter)
            {
                e.Handled = true;
                _ = SearchAsync();
            }
        };
        var searchButton = new Button { Content = l.T("place.search") };
        searchButton.Click += (_, _) => _ = SearchAsync();
        _message = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
            Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
            Visibility = Visibility.Collapsed,
        };
        _results.ItemClick += (_, e) =>
        {
            if (e.ClickedItem is FrameworkElement { Tag: FoundPlace found })
            {
                Choose(found.Place);
            }
        };
        _picker.Children.Add(SettingsCard.Row(_query, searchButton));
        _picker.Children.Add(_message);
        _picker.Children.Add(_results);

        _choice.SelectionChanged += (_, _) => OnChoice();
        var below = new StackPanel { Spacing = 6 };
        below.Children.Add(_openLocation);
        below.Children.Add(_picker);
        View = SettingsCard.Create("", l.T("settings.location"), null, _choice, below, out _description);
        Fill();
        Refresh();
    }

    public Border View { get; }

    /// <summary>The state of the times, and the link to the Windows setting when the location is needed but off.</summary>
    public void Refresh()
    {
        var text = _status.Current();
        _description.Text = text;
        _description.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        _openLocation.Visibility = _preferences.Standalone.ManualPlace is null
            && _state.Status is StandaloneStatus.LocationDenied or StandaloneStatus.NoLocation
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    /// <summary>Automatic, the chosen place when there is one, and "Choose a place…".</summary>
    private void Fill()
    {
        _filling = true;
        _choice.Items.Clear();
        _choice.Items.Add(_l.T("place.automatic"));
        if (_preferences.Standalone.ManualPlace is { } place)
        {
            _choice.Items.Add(place.Name);
        }
        _choice.Items.Add(_l.T("place.choose"));
        _choice.SelectedIndex = _preferences.Standalone.ManualPlace is null ? 0 : 1;
        _filling = false;
    }

    private void OnChoice()
    {
        if (_filling || _choice.SelectedIndex < 0)
        {
            return;
        }
        if (_choice.SelectedIndex == _choice.Items.Count - 1)
        {
            // "Choose a place…" opens the search; the list keeps showing what is in use until a place is picked.
            _picker.Visibility = Visibility.Visible;
            Fill();
            _query.Focus(FocusState.Programmatic);
        }
        else if (_choice.SelectedIndex == 0 && _preferences.Standalone.ManualPlace is not null)
        {
            _preferences.Standalone = _preferences.Standalone with { ManualPlace = null };
            _picker.Visibility = Visibility.Collapsed;
            Fill();
            _changed();
            Refresh();
        }
    }

    private void Choose(NamedPlace place)
    {
        _preferences.Standalone = _preferences.Standalone with { ManualPlace = place };
        _picker.Visibility = Visibility.Collapsed;
        _results.Items.Clear();
        _query.Text = string.Empty;
        _message.Visibility = Visibility.Collapsed;
        Fill();
        _changed();
        Refresh();
    }

    private async Task SearchAsync()
    {
        var query = _query.Text.Trim();
        if (query.Length < 2)
        {
            return;
        }
        _results.Items.Clear();
        IReadOnlyList<FoundPlace> found;
        try
        {
            found = await _search.SearchAsync(query, _l.Culture.TwoLetterISOLanguageName, CancellationToken.None).ConfigureAwait(true);
        }
#pragma warning disable CA1031 // Any failure of the search shows as "cannot be reached"; the user can try again.
        catch (Exception e)
#pragma warning restore CA1031
        {
            _log.Info($"place: search failed ({e.GetType().Name})");
            ShowMessage(_l.T("place.searchFailed"));
            return;
        }
        if (found.Count == 0)
        {
            ShowMessage(_l.T("place.noResults"));
            return;
        }
        _message.Visibility = Visibility.Collapsed;
        foreach (var place in found)
        {
            var item = new StackPanel { Tag = place, Padding = new Thickness(0, 4, 0, 4) };
            item.Children.Add(new TextBlock { Text = place.Place.Name });
            if (place.Detail.Length > 0)
            {
                item.Children.Add(new TextBlock
                {
                    Text = place.Detail,
                    Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
                    Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
                });
            }
            _results.Items.Add(item);
        }
    }

    private void ShowMessage(string text)
    {
        _message.Text = text;
        _message.Visibility = Visibility.Visible;
    }
}
