using System.Text.Json;
using AmphetamineNet.Services;
using AmphetamineNet.Views;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace AmphetamineNet.Tests;

[Collection(PanelTestSession.CollectionName)]
public sealed class ProfilePickerTests
{
    [Theory]
    [InlineData("en", "Presentation", "Work", "Download", "Overnight render")]
    [InlineData("ru", "Презентация", "Работа", "Загрузка", "Ночной рендер")]
    public Task LocalizedDefaultsHaveValidDurationsAndDoNotRequestLidProtection(
        string language, string presentation, string work, string download, string overnight) => PanelTestSession.RunAsync(() =>
    {
        Localization.SetLanguage(language);
        var profiles = SessionProfile.Defaults();
        Assert.Equal(new[] { presentation, work, download, overnight }, profiles.Select(profile => profile.Name));
        Assert.All(profiles, profile => Assert.True(profile.IsValid && !profile.Lid));
        Assert.True(profiles[0].Display);
        Assert.True(profiles[3].OnlyOnMains);
        Assert.False((profiles[0] with { Name = " " }).IsValid);
        Assert.False((profiles[0] with { Minutes = -1 }).IsValid);
        Assert.False((profiles[0] with { Minutes = 1441 }).IsValid);
    });

    [Fact]
    public void MissingDurationKeepsTheProfileInvalidAndExplicitZeroIsIndefinite()
    {
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        var profiles = JsonSerializer.Deserialize<SessionProfile[]>("""
            [{ "name": "Damaged profile" }, { "name": "Indefinite", "minutes": 0 }]
            """, options);
        Assert.NotNull(profiles);
        Assert.False(profiles[0].IsValid);
        Assert.Equal(new SessionProfile("Indefinite", 0, false, false, false), profiles[1]);
        Assert.True(profiles[1].IsValid);
    }

    [Fact]
    public Task ChoosingShowsTheOptionsAndAnyProfileStartsWithOneClick() => PanelTestSession.RunAsync(() =>
    {
        Localization.SetLanguage("ru");
        var profiles = SessionProfile.Defaults();
        var starts = new List<SessionProfile>();
        var picker = new ProfilePicker(profiles, true, starts.Add, _ => throw new InvalidOperationException());
        WithHost(picker, window =>
        {
            var list = Find<ListBox>(picker, "ProfileList");
            var rows = list.Items.OfType<ListBoxItem>().ToArray();
            Assert.Equal(4, rows.Length);
            Assert.Equal(0, list.SelectedIndex);
            var awakeScreen = Assert.Single(rows[0].GetVisualDescendants().OfType<PathIcon>(), icon => icon.Classes.Contains("profile-icon"));
            var sleepingScreen = Assert.Single(rows[1].GetVisualDescendants().OfType<PathIcon>(), icon => icon.Classes.Contains("profile-icon"));
            Assert.NotSame(awakeScreen.Data, sleepingScreen.Data);
            Assert.Contains("screen-awake", awakeScreen.Classes);
            Assert.DoesNotContain("screen-awake", sleepingScreen.Classes);
            Click(window, rows[1], 40);
            Assert.Equal(1, list.SelectedIndex);
            Assert.Equal(Localization.T("message.display"), Find<TextBlock>(picker, "DisplayDetail").Text);
            Assert.Equal(Localization.T("profile.lid_normal"), Find<TextBlock>(picker, "LidDetail").Text);
            Assert.Equal(Localization.T("profile.any_power"), Find<TextBlock>(picker, "PowerDetail").Text);
            Assert.Empty(starts);

            rows[1].Focus();
            Press(window, PhysicalKey.ArrowDown);
            Assert.Equal(2, list.SelectedIndex);
            Press(window, PhysicalKey.Enter);
            Assert.Same(profiles[2], Assert.Single(starts));

            var start = Assert.Single(rows[3].GetVisualDescendants().OfType<Button>());
            Assert.Contains(start.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == Localization.T("menu.start"));
            Click(window, start, start.Bounds.Width / 2);
            Assert.Equal(3, list.SelectedIndex);
            Assert.Equal(new[] { profiles[2], profiles[3] }, starts);
            Assert.Equal(Localization.T("profile.only_mains"), Find<TextBlock>(picker, "PowerDetail").Text);
            Assert.Equal(string.Format(Localization.T("profile.start"), profiles[3].Name), AutomationProperties.GetName(start));
            Assert.True(start.Focus(NavigationMethod.Tab));
            Press(window, PhysicalKey.Enter);
            Assert.Equal(new[] { profiles[2], profiles[3], profiles[3] }, starts);
        });
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task MovingBetweenAProfileAndItsStartActionKeepsOneStableHighlight(bool motion) => PanelTestSession.RunAsync(() =>
    {
        var picker = new ProfilePicker(SessionProfile.Defaults(), true, _ => throw new InvalidOperationException(), _ => { });
        WithHost(picker, window =>
        {
            var list = Find<ListBox>(picker, "ProfileList");
            var selected = Assert.IsType<ListBoxItem>(list.SelectedItem);
            var row = Assert.IsType<ListBoxItem>(list.Items[1]);
            var start = Assert.Single(row.GetVisualDescendants().OfType<Button>());
            var selectedPaint = Presenter(selected);
            var rowPaint = Presenter(row);
            var startPaint = Presenter(start);

            foreach (var theme in new[] { "light", "dark", "sunset", "forest", "newyear" })
            {
                PanelTheme.Apply(window, theme, motion);
                Dispatcher.UIThread.RunJobs();
                var selectionColor = Paint(selectedPaint.Background);
                var selectionOutline = Paint(selectedPaint.BorderBrush);
                var idleBorder = Paint(startPaint.BorderBrush);
                Assert.Equal(Colors.Transparent, Paint(rowPaint.Background));
                Assert.Equal(Colors.Transparent, Paint(startPaint.Background));
                Assert.Null(rowPaint.Transitions);
                Assert.Null(startPaint.Transitions);
                var bounds = row.Bounds;

                Move(window, row, new Point(36, bounds.Height / 2));
                Assert.True(row.IsPointerOver);
                Assert.False(start.IsPointerOver);
                var hover = Paint(rowPaint.Background);
                Assert.NotEqual(Colors.Transparent, hover);
                Assert.NotEqual(selectionColor, hover);

                Move(window, start, new Point(start.Bounds.Width / 2, start.Bounds.Height / 2));
                Assert.True(row.IsPointerOver);
                Assert.True(start.IsPointerOver);
                Assert.Equal(hover, Paint(rowPaint.Background));
                Assert.Equal(Colors.Transparent, Paint(startPaint.Background));
                Assert.NotEqual(idleBorder, Paint(startPaint.BorderBrush));

                Move(window, row, new Point(36, bounds.Height / 2));
                Assert.True(row.IsPointerOver);
                Assert.False(start.IsPointerOver);
                Assert.Equal(hover, Paint(rowPaint.Background));
                Assert.Equal(idleBorder, Paint(startPaint.BorderBrush));

                Move(window, window, new Point(3, 410));
                Assert.False(row.IsPointerOver);
                Assert.Equal(Colors.Transparent, Paint(rowPaint.Background));
                Assert.Equal(bounds, row.Bounds);
                Assert.Equal(selectionColor, Paint(selectedPaint.Background));
                Assert.Same(selected, list.SelectedItem);

                Move(window, selected, new Point(36, selected.Bounds.Height / 2));
                Assert.True(selected.IsPointerOver);
                Assert.Equal(selectionColor, Paint(selectedPaint.Background));
                Assert.Equal(selectionOutline, Paint(selectedPaint.BorderBrush));
                Move(window, window, new Point(3, 410));
            }
        });
    });

    [Fact]
    public Task EditingValidatesBoundariesAndSavesSnapshotsAfterConfirmation() => PanelTestSession.RunAsync(() =>
    {
        Localization.SetLanguage("en");
        var original = new SessionProfile("Original", 15, false, false, false);
        var profiles = new[] { original };
        var snapshots = new List<SessionProfile[]>();
        var picker = new ProfilePicker(profiles, true, _ => throw new InvalidOperationException(), snapshots.Add);
        WithHost(picker, window =>
        {
            Activate(picker, "AddProfile");
            var name = Find<TextBox>(picker, "ProfileName");
            var duration = Find<TextBox>(picker, "ProfileMinutes");
            Assert.True(name.IsFocused);
            Press(window, PhysicalKey.Enter);
            Assert.Equal(Localization.T("profile.invalid_name"), AutomationProperties.GetHelpText(name));
            name.Text = " Render job ";
            foreach (var invalid in new[] { "", "-1", "1441", "1.5", "text", "9999999999999" })
            {
                duration.Text = invalid;
                Activate(picker, "SaveProfile");
                Assert.Empty(snapshots);
                Assert.Equal(Localization.T("profile.invalid_minutes"), AutomationProperties.GetHelpText(duration));
                Assert.True(duration.IsFocused);
            }
            Assert.Equal(AutomationLiveSetting.Assertive, AutomationProperties.GetLiveSetting(Find<TextBlock>(picker, "Validation")));
            Localization.SetLanguage("ru");
            Assert.Equal(" Render job ", name.Text);
            Assert.Equal(Localization.T("profile.invalid_minutes"), AutomationProperties.GetHelpText(duration));
            duration.Text = "0";
            Dispatcher.UIThread.RunJobs();
            Assert.Null(AutomationProperties.GetHelpText(duration));
            Find<CheckBox>(picker, "KeepDisplay").IsChecked = true;
            Find<CheckBox>(picker, "KeepLid").IsChecked = true;
            Find<CheckBox>(picker, "OnlyOnMains").IsChecked = true;
            Press(window, PhysicalKey.Enter);
            var added = new SessionProfile("Render job", 0, true, true, true);
            Assert.Equal(new[] { original, added }, Assert.Single(snapshots));

            Activate(picker, "EditProfile");
            Assert.Equal(added.Name, name.Text);
            duration.Text = "1440";
            Activate(picker, "SaveProfile");
            Assert.Equal(1440, snapshots[1][1].Minutes);
            Assert.Equal(0, snapshots[0][1].Minutes);

            Activate(picker, "EditProfile");
            name.Text = "Unsaved draft";
            Activate(picker, "DeleteProfile");
            Assert.True(Find<Button>(picker, "CancelDelete").IsFocused);
            Assert.Contains(added.Name, Find<TextBlock>(picker, "DeletePrompt").Text);
            Assert.Equal(2, snapshots.Count);
            Press(window, PhysicalKey.Escape);
            Assert.Equal("Unsaved draft", name.Text);
            Activate(picker, "DeleteProfile");
            Activate(picker, "ConfirmDelete");
            Assert.Equal(new[] { original }, snapshots[2]);
            Assert.Same(original, Assert.Single(profiles));
            Assert.True(Find<Border>(picker, "BrowsePane").IsVisible);

            Activate(picker, "EditProfile");
            Activate(picker, "DeleteProfile");
            Activate(picker, "ConfirmDelete");
            Assert.Empty(snapshots[3]);
            Assert.True(Find<TextBlock>(picker, "EmptyMessage").IsEffectivelyVisible);
        });
    });

    [Fact]
    public Task AllPalettesFitTheTrayAndUnsupportedLidRemainsSaved() => PanelTestSession.RunAsync(() =>
    {
        Localization.SetLanguage("ru");
        var profiles = SessionProfile.Defaults();
        profiles[0] = profiles[0] with { Lid = true };
        var snapshots = new List<SessionProfile[]>();
        var picker = new ProfilePicker(profiles, false, _ => throw new InvalidOperationException(), snapshots.Add);
        WithHost(picker, window =>
        {
            var firstRow = Assert.IsType<ListBoxItem>(Find<ListBox>(picker, "ProfileList").SelectedItem);
            var presenter = Assert.Single(firstRow.GetVisualDescendants().OfType<ContentPresenter>(),
                control => ReferenceEquals(control.TemplatedParent, firstRow));
            var colors = new HashSet<Color>();
            foreach (var theme in new[] { "light", "dark", "sunset", "forest", "newyear" })
            {
                PanelTheme.Apply(window, theme, false);
                Dispatcher.UIThread.RunJobs();
                Assert.True(colors.Add(Assert.IsAssignableFrom<ISolidColorBrush>(presenter.Background).Color));
                Assert.InRange(picker.Bounds.Height, 200, 340);
            }
            Assert.Equal(Localization.T("profile.lid_unavailable"), Find<TextBlock>(picker, "LidDetail").Text);
            Assert.Null(presenter.Transitions);
            PanelTheme.Apply(window, "newyear", true);
            Dispatcher.UIThread.RunJobs();
            Assert.Null(presenter.Transitions);

            Activate(picker, "AddProfile");
            Assert.False(Find<CheckBox>(picker, "KeepLid").IsEffectivelyVisible);
            Assert.True(picker.CancelEdit());
            Activate(picker, "EditProfile");
            var lid = Find<CheckBox>(picker, "KeepLid");
            Assert.True(lid.IsEffectivelyVisible);
            Assert.False(lid.IsEnabled);
            Assert.InRange(picker.Bounds.Height, 150, 340);
            Activate(picker, "SaveProfile");
            Assert.True(Assert.Single(snapshots)[0].Lid);
        });
    });

    private static void WithHost(ProfilePicker picker, Action<Window> test)
    {
        var host = new Window
        {
            Width = 368,
            Height = 470,
            Content = new ScrollViewer { Content = new StackPanel { Children = { picker } } },
        };
        var styles = new Uri("avares://AmphetamineNet/Views/SessionPanelStyles.axaml");
        host.Styles.Add(new StyleInclude(styles) { Source = styles });
        host.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            test(host);
        }
        finally
        {
            host.Close();
        }
    }

    private static T Find<T>(Control parent, string name) where T : Control =>
        Assert.Single(parent.GetVisualDescendants().OfType<T>(), control => control.Name == name);

    private static void Activate(ProfilePicker picker, string name)
    {
        var button = Find<Button>(picker, name);
        Assert.True(button.IsEffectivelyVisible);
        button.RaiseEvent(new(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    private static void Press(Window window, PhysicalKey key)
    {
        window.KeyPressQwerty(key, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
    }

    private static ContentPresenter Presenter(ContentControl control) =>
        Assert.Single(control.GetVisualDescendants().OfType<ContentPresenter>(), child => ReferenceEquals(child.TemplatedParent, control));

    private static Color Paint(IBrush? brush) => Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color;

    private static void Move(Window window, Control control, Point point)
    {
        var position = control.TranslatePoint(point, window);
        Assert.NotNull(position);
        window.MouseMove(position.Value);
        Dispatcher.UIThread.RunJobs();
    }

    private static void Click(Window window, Control control, double x)
    {
        var position = control.TranslatePoint(new Point(x, control.Bounds.Height / 2), window);
        Assert.NotNull(position);
        window.MouseDown(position.Value, MouseButton.Left);
        window.MouseUp(position.Value, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }
}
