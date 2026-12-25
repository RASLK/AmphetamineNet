using System.Globalization;
using AmphetamineNet.Services;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace AmphetamineNet.Views;

internal sealed partial class ProfilePicker : UserControl
{
    private static readonly Geometry PlayIcon = StreamGeometry.Parse("M5,2 L18,10 L5,18 Z");
    private static readonly Geometry ScreenOnIcon = StreamGeometry.Parse("M2,2 H18 V13 H2 Z M4,4 V11 H16 V4 Z M8,14 H12 V16 H16 V18 H4 V16 H8 Z M7,8 L9,10 L13,6 L12,5 L9,8 L8,7 Z");
    private static readonly Geometry ScreenSleepIcon = StreamGeometry.Parse("M2,2 H18 V13 H14 L12,11 H16 V4 H4 V7 L2,5 Z M2,8 L4,10 V11 H5 L7,13 H2 Z M8,14 H12 V16 H16 V18 H4 V16 H8 Z M2,1 L18,17 L17,18 L1,2 Z");
    private readonly List<SessionProfile> _profiles;
    private readonly bool _supportsLid;
    private readonly Action<SessionProfile> _start;
    private readonly Action<SessionProfile[]> _save;
    private int _editingIndex = -1;

    internal ProfilePicker(IReadOnlyList<SessionProfile> profiles, bool supportsLid,
        Action<SessionProfile> start, Action<SessionProfile[]> save)
    {
        _profiles = profiles.Where(profile => profile is { IsValid: true }).ToList();
        _supportsLid = supportsLid;
        _start = start;
        _save = save;
        InitializeComponent();

        TextInputOptions.SetContentType(ProfileMinutes, TextInputContentType.Digits);
        ProfileList.SelectionChanged += (_, _) => RefreshPreview();
        AddProfile.Click += (_, _) => Edit(-1);
        EditProfile.Click += (_, _) => Edit(ProfileList.SelectedIndex);
        SaveProfile.Click += (_, _) => Save();
        CancelProfile.Click += (_, _) => CancelEdit();
        DeleteProfile.Click += (_, _) => OpenDelete();
        CancelDelete.Click += (_, _) => CancelEdit();
        ConfirmDelete.Click += (_, _) => Delete();
        ProfileName.TextChanging += (_, _) => ClearValidation(ProfileName);
        ProfileMinutes.TextChanging += (_, _) => ClearValidation(ProfileMinutes);
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Localization.LanguageChanged += OnLanguageChanged;
        RefreshLanguage();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Localization.LanguageChanged -= OnLanguageChanged;
        base.OnDetachedFromVisualTree(e);
    }

    internal bool CancelEdit()
    {
        if (DeletePane.IsVisible)
        {
            DeletePane.IsVisible = false;
            EditorPane.IsVisible = true;
            DeleteProfile.Focus();
            return true;
        }

        if (EditorPane.IsVisible)
        {
            ShowBrowse(ProfileList.SelectedIndex, _editingIndex == -1 ? AddProfile : EditProfile);
            return true;
        }

        return false;
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && CancelEdit())
        {
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && EditorPane.IsVisible && (ProfileName.IsFocused || ProfileMinutes.IsFocused))
        {
            e.Handled = true;
            Save();
        }
        else if (e.Key == Key.Enter && BrowsePane.IsVisible && ProfileList.SelectedItem is ListBoxItem row &&
            (row.IsFocused || ProfileList.IsFocused))
        {
            e.Handled = true;
            _start(_profiles[ProfileList.SelectedIndex]);
        }
    }

    private void OnLanguageChanged(object? sender, EventArgs e) => RefreshLanguage();

    private void RefreshLanguage()
    {
        AddText.Text = Localization.T("profile.add");
        EditText.Text = Localization.T("profile.edit");
        AutomationProperties.SetName(AddProfile, AddText.Text);
        AutomationProperties.SetName(EditProfile, EditText.Text);
        EmptyMessage.Text = Localization.T("profile.empty");
        NameLabel.Content = Localization.T("profile.name");
        MinutesLabel.Content = Localization.T("profile.minutes");
        MinutesHint.Text = Localization.T("profile.minutes_hint");
        KeepDisplay.Content = Localization.T("mod.display");
        KeepLid.Content = Localization.T(_supportsLid ? "mod.closed_lid" : "profile.lid_unavailable");
        OnlyOnMains.Content = Localization.T("profile.only_mains");
        SaveProfile.Content = Localization.T("profile.save");
        CancelProfile.Content = CancelDelete.Content = Localization.T("panel.cancel");
        DeleteProfile.Content = ConfirmDelete.Content = Localization.T("profile.delete");
        var index = Math.Max(0, ProfileList.SelectedIndex);
        var listHadFocus = ProfileList.IsKeyboardFocusWithin;
        RefreshRows(index);
        if (listHadFocus && ProfileList.SelectedItem is ListBoxItem row)
        {
            row.Focus();
        }
        if (DeletePane.IsVisible)
        {
            RefreshDeletePrompt();
        }
        if (ProfileName.Classes.Contains("invalid"))
        {
            SetValidation(ProfileName, "profile.invalid_name", focus: false);
        }
        if (ProfileMinutes.Classes.Contains("invalid"))
        {
            SetValidation(ProfileMinutes, "profile.invalid_minutes", focus: false);
        }
    }

    private void RefreshRows(int selectedIndex)
    {
        ProfileList.Items.Clear();
        for (var index = 0; index < _profiles.Count; index++)
        {
            ProfileList.Items.Add(CreateRow(_profiles[index], index));
        }

        ProfileList.IsVisible = _profiles.Count > 0;
        EmptyMessage.IsVisible = _profiles.Count == 0;
        ProfileList.SelectedIndex = _profiles.Count == 0 ? -1 : Math.Clamp(selectedIndex, 0, _profiles.Count - 1);
        RefreshPreview();
    }

    private ListBoxItem CreateRow(SessionProfile profile, int index)
    {
        var duration = Localization.FormatDuration(profile.Minutes);
        var name = new TextBlock
        {
            Text = profile.Name,
            TextTrimming = TextTrimming.CharacterEllipsis,
            FontWeight = FontWeight.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
        };
        name.SizeChanged += (_, _) => ToolTip.SetTip(name, name.TextLayout.TextLines.Any(line => line.HasCollapsed) ? profile.Name : null);
        var time = new TextBlock { Text = duration, VerticalAlignment = VerticalAlignment.Center };
        time.Classes.Add("profile-hint");
        var (display, lid, power) = Describe(profile);
        var screen = new PathIcon
        {
            Data = profile.Display ? ScreenOnIcon : ScreenSleepIcon,
            VerticalAlignment = VerticalAlignment.Center,
        };
        screen.Classes.Add("profile-icon");
        screen.Classes.Set("screen-awake", profile.Display);
        var play = new Button
        {
            MinHeight = 30,
            Padding = new Thickness(7, 3),
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 5,
                Children =
                {
                    new PathIcon { Data = PlayIcon, Width = 10, Height = 10, IsHitTestVisible = false },
                    new TextBlock { Text = Localization.T("menu.start"), VerticalAlignment = VerticalAlignment.Center },
                },
            },
        };
        play.Classes.Add("panel");
        play.Classes.Add("profile-run");
        var label = string.Format(CultureInfo.CurrentUICulture, Localization.T("profile.start"), profile.Name);
        AutomationProperties.SetName(play, label);
        play.Click += (_, _) =>
        {
            ProfileList.SelectedIndex = index;
            _start(profile);
        };

        var body = new Grid { ColumnDefinitions = new("16,*,Auto,Auto"), ColumnSpacing = 7, Children = { screen, name, time, play } };
        Grid.SetColumn(name, 1);
        Grid.SetColumn(time, 2);
        Grid.SetColumn(play, 3);
        var row = new ListBoxItem
        {
            Padding = new Thickness(9, 3, 4, 3),
            Margin = new Thickness(0, 0, 0, 3),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Content = body,
        };
        row.Classes.Add("profile-row");
        AutomationProperties.SetName(row, $"{profile.Name}, {duration}");
        AutomationProperties.SetHelpText(row, lid is null ? $"{display} · {power}" : $"{display} · {lid} · {power}");
        return row;
    }

    private (string Display, string? Lid, string Power) Describe(SessionProfile profile)
    {
        var display = Localization.T(profile.Display ? "mod.display" : "message.display");
        var lid = _supportsLid
            ? Localization.T(profile.Lid ? "mod.closed_lid" : "profile.lid_normal")
            : profile.Lid ? Localization.T("profile.lid_unavailable") : null;
        var power = Localization.T(profile.OnlyOnMains ? "profile.only_mains" : "profile.any_power");
        return (display, lid, power);
    }

    private void RefreshPreview()
    {
        var index = ProfileList.SelectedIndex;
        Preview.IsVisible = EditProfile.IsVisible = index >= 0 && index < _profiles.Count;
        if (Preview.IsVisible)
        {
            var (display, lid, power) = Describe(_profiles[index]);
            DisplayDetail.Text = display;
            LidDetail.Text = lid;
            LidDetailRow.IsVisible = lid is not null;
            PowerDetail.Text = power;
        }
    }

    private void Edit(int index)
    {
        _editingIndex = index;
        var profile = index >= 0 ? _profiles[index] : new SessionProfile("", 30, false, false, false);
        ProfileName.Text = profile.Name;
        ProfileMinutes.Text = profile.Minutes.ToString(CultureInfo.InvariantCulture);
        KeepDisplay.IsChecked = profile.Display;
        KeepLid.IsChecked = profile.Lid;
        KeepLid.IsVisible = _supportsLid || profile.Lid;
        KeepLid.IsEnabled = _supportsLid;
        OnlyOnMains.IsChecked = profile.OnlyOnMains;
        DeleteProfile.IsVisible = index >= 0;
        ClearValidation(ProfileName);
        ClearValidation(ProfileMinutes);
        BrowsePane.IsVisible = false;
        EditorPane.IsVisible = true;
        ProfileName.Focus();
        ProfileName.SelectAll();
    }

    private void Save()
    {
        if (!EditorPane.IsVisible)
        {
            return;
        }

        var name = ProfileName.Text?.Trim() ?? "";
        if (name.Length == 0)
        {
            SetValidation(ProfileName, "profile.invalid_name");
            return;
        }
        if (!int.TryParse(ProfileMinutes.Text?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var minutes) ||
            minutes is < 0 or > SessionProfile.MaximumMinutes)
        {
            SetValidation(ProfileMinutes, "profile.invalid_minutes");
            return;
        }

        var lid = _supportsLid ? KeepLid.IsChecked == true : _editingIndex >= 0 && _profiles[_editingIndex].Lid;
        var profile = new SessionProfile(name, minutes, KeepDisplay.IsChecked == true, lid, OnlyOnMains.IsChecked == true);
        var index = _editingIndex;
        if (index >= 0)
        {
            _profiles[index] = profile;
        }
        else
        {
            index = _profiles.Count;
            _profiles.Add(profile);
        }
        SaveSnapshot(index);
    }

    private void OpenDelete()
    {
        if (!EditorPane.IsVisible || _editingIndex < 0)
        {
            return;
        }
        RefreshDeletePrompt();
        EditorPane.IsVisible = false;
        DeletePane.IsVisible = true;
        CancelDelete.Focus();
    }

    private void RefreshDeletePrompt() => DeletePrompt.Text = string.Format(CultureInfo.CurrentUICulture,
        Localization.T("profile.confirm_delete"), _profiles[_editingIndex].Name);

    private void Delete()
    {
        if (!DeletePane.IsVisible)
        {
            return;
        }
        _profiles.RemoveAt(_editingIndex);
        SaveSnapshot(_editingIndex);
    }

    private void SaveSnapshot(int selectedIndex)
    {
        RefreshRows(selectedIndex);
        ShowBrowse(ProfileList.SelectedIndex, ProfileList.SelectedItem as ListBoxItem ?? (Control)AddProfile);
        _save(_profiles.ToArray());
    }

    private void ShowBrowse(int index, Control focus)
    {
        ProfileList.SelectedIndex = index;
        _editingIndex = -1;
        EditorPane.IsVisible = false;
        DeletePane.IsVisible = false;
        BrowsePane.IsVisible = true;
        focus.Focus();
    }

    private void SetValidation(TextBox input, string key, bool focus = true)
    {
        ClearValidation(ProfileName);
        ClearValidation(ProfileMinutes);
        var message = Localization.T(key);
        input.Classes.Add("invalid");
        AutomationProperties.SetHelpText(input, message);
        Validation.Text = message;
        Validation.IsVisible = true;
        if (focus)
        {
            input.Focus();
        }
    }

    private void ClearValidation(TextBox input)
    {
        input.Classes.Remove("invalid");
        AutomationProperties.SetHelpText(input, null);
        Validation.IsVisible = ProfileName.Classes.Contains("invalid") || ProfileMinutes.Classes.Contains("invalid");
    }
}
