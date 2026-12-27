using System.Globalization;
using AmphetamineNet.Services;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Path = Avalonia.Controls.Shapes.Path;

namespace AmphetamineNet.Views;

internal sealed partial class SessionPanel
{
    private enum GallerySection { Themes, Favorites, Options }

    private static readonly Geometry FavoriteStar = Geometry.Parse("M8 1 L10 5.5 L15 6 L11.3 9.5 L12.4 14.5 L8 12 L3.6 14.5 L4.7 9.5 L1 6 L6 5.5 Z");
    private ChoiceButton[] _galleryTabs = [];
    private ChoiceButton[] _intensityButtons = [];
    private (TextBlock Time, TextBlock Theme)[] _scheduleEntries = [];
    private string[] _favoriteThemeKeys = [];
    private GallerySection _gallerySection;
    private int _appliedIntensity;
    private TextBlock _intensityLabel = null!;
    private Border _emptyGallery = null!;
    private TextBlock _automaticLabel = null!;
    private TextBlock _scheduleHeading = null!;
    private TextBlock _manualOverride = null!;
    private ToggleSwitch? _automaticTheme;
    private StackPanel? _themeOptions;

    private bool PersonalizationChanged =>
        _appliedIntensity != _main.ThemeIntensity ||
        (_automaticTheme is not null && (_automaticTheme.IsChecked == true) != _main.AutomaticTheme) ||
        (_galleryTabs.Length > 0 && !_favoriteThemeKeys.SequenceEqual(_main.FavoriteThemes));

    private void InitializePersonalization()
    {
        _galleryTabs =
        [
            PersonalizationButton("ThemeGalleryTab", () => ShowGallerySection(GallerySection.Themes)),
            PersonalizationButton("FavoriteThemesTab", () => ShowGallerySection(GallerySection.Favorites)),
            PersonalizationButton("ThemeSettingsTab", () => ShowGallerySection(GallerySection.Options)),
        ];
        PersonalizationNavigation.Content = ButtonRow(_galleryTabs);

        _emptyGallery = new Border
        {
            MinHeight = 159,
            Child = new TextBlock
            {
                Classes = { "hint" },
                TextAlignment = TextAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
    }

    private void InitializeThemeOptions()
    {
        _intensityLabel = new TextBlock { FontWeight = FontWeight.Medium };
        _intensityButtons =
        [
            PersonalizationButton("CalmThemeIntensity", () => _main.ThemeIntensity = 0),
            PersonalizationButton("StandardThemeIntensity", () => _main.ThemeIntensity = 1),
            PersonalizationButton("VividThemeIntensity", () => _main.ThemeIntensity = 2),
        ];
        _automaticLabel = new TextBlock { FontWeight = FontWeight.Medium, TextWrapping = TextWrapping.Wrap };
        _automaticTheme = new ToggleSwitch { Name = "AutomaticThemeSwitch", OnContent = "", OffContent = "" };
        _automaticTheme.IsCheckedChanged += (_, _) =>
        {
            if ((_automaticTheme.IsChecked == true) != _main.AutomaticTheme)
            {
                _main.AutomaticTheme = _automaticTheme.IsChecked == true;
            }
        };
        var automaticRow = new Grid
        {
            Classes = { "option" },
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            ColumnSpacing = 12,
            Children =
            {
                new Label { Target = _automaticTheme, Content = _automaticLabel, Padding = default, VerticalAlignment = VerticalAlignment.Center },
                _automaticTheme,
            },
        };
        Grid.SetColumn(_automaticTheme, 1);
        EnableRowTap(automaticRow, _automaticTheme);

        _scheduleHeading = new TextBlock { Classes = { "hint" }, FontWeight = FontWeight.SemiBold };
        _manualOverride = new TextBlock { Classes = { "hint" } };
        var schedule = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            ColumnSpacing = 8,
            RowSpacing = 3,
        };
        _scheduleEntries = new (TextBlock, TextBlock)[Appearance.Schedule.Length];
        for (var index = 0; index < _scheduleEntries.Length; index++)
        {
            if (index % 2 == 0)
            {
                schedule.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            }
            var time = new TextBlock { Classes = { "hint" }, FlowDirection = FlowDirection.LeftToRight };
            var theme = new TextBlock { Classes = { "hint" } };
            var entry = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*"),
                ColumnSpacing = 6,
                Children = { time, theme },
            };
            Grid.SetColumn(theme, 1);
            Grid.SetRow(entry, index / 2);
            Grid.SetColumn(entry, index % 2);
            schedule.Children.Add(entry);
            _scheduleEntries[index] = (time, theme);
        }
        _themeOptions = new StackPanel
        {
            Spacing = 5,
            Children =
            {
                _intensityLabel, ButtonRow(_intensityButtons), automaticRow,
                _scheduleHeading, schedule, _manualOverride,
            },
        };
        _automaticTheme.IsChecked = _main.AutomaticTheme;
        TranslateThemeOptions();
    }

    private static ChoiceButton PersonalizationButton(string name, Action activate)
    {
        var text = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var mark = new Border
        {
            Width = 12,
            Height = 2,
            CornerRadius = new CornerRadius(1),
            IsVisible = false,
        };
        mark.Bind(BackgroundProperty, new DynamicResourceExtension("PanelOnAccent"));
        Grid.SetRow(mark, 1);
        var button = new ChoiceButton
        {
            Name = name,
            Classes = { "panel", "quiet" },
            Padding = new Thickness(3, 5),
            MinHeight = 36,
            FontSize = 12,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            Content = new Grid { RowDefinitions = new RowDefinitions("*,3"), Children = { text, mark } },
        };
        button.Click += (_, _) => activate();
        return button;
    }

    private static Grid ButtonRow(Button[] buttons)
    {
        var row = new Grid { ColumnSpacing = 4 };
        for (var index = 0; index < buttons.Length; index++)
        {
            row.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            Grid.SetColumn(buttons[index], index);
            row.Children.Add(buttons[index]);
        }
        return row;
    }

    private void ShowGallerySection(GallerySection section)
    {
        CancelGalleryPreview();
        if (section == GallerySection.Options && _themeOptions is null)
        {
            InitializeThemeOptions();
        }
        var direction = section.CompareTo(_gallerySection);
        if (direction != 0)
        {
            _gallerySection = section;
            _themePage = -1;
        }

        UpdateGallerySectionVisibility();
        if (section != GallerySection.Options)
        {
            var page = Math.Max(0, Array.IndexOf(GalleryKeys, _main.Theme)) / ThemesPerPage;
            PopulateThemePage(page);
        }
        Surface.Offset = default;
        UpdatePersonalizationSelection();
        if (direction != 0)
        {
            StartTransition(ThemeGallery.IsVisible ? ThemeGallery : PersonalizationOptions,
                FlowDirection == FlowDirection.RightToLeft ? -direction : direction);
        }
    }

    private void UpdateGallerySectionVisibility()
    {
        var options = _gallerySection == GallerySection.Options;
        var empty = _gallerySection == GallerySection.Favorites && _favoriteThemeKeys.Length == 0;
        UpdateGalleryToolbar();
        ThemeGallery.IsVisible = !options && !empty;
        PersonalizationOptions.Content = options ? _themeOptions : empty ? _emptyGallery : null;
        PersonalizationOptions.IsVisible = options || empty;
    }

    private void UpdateGalleryToolbar()
    {
        SystemTheme.IsVisible = _gallerySection == GallerySection.Themes;
        ThemePager.IsVisible = ThemePageCount > 1;
        ThemeToolbar.IsVisible = SystemTheme.IsVisible || ThemePager.IsVisible;
    }

    private void RefreshPersonalization()
    {
        if (_galleryTabs.Length == 0)
        {
            return;
        }
        if (!_favoriteThemeKeys.SequenceEqual(_main.FavoriteThemes))
        {
            _favoriteThemeKeys = _main.FavoriteThemes.ToArray();
            if (_gallerySection == GallerySection.Favorites)
            {
                UpdateGallerySectionVisibility();
                var page = Math.Clamp(_themePage, 0, ThemePageCount - 1);
                _themePage = -1;
                PopulateThemePage(page);
            }
        }
        if (_automaticTheme is not null)
        {
            _automaticTheme.IsChecked = _main.AutomaticTheme;
        }
        UpdatePersonalizationSelection();
    }

    private void UpdatePersonalizationSelection()
    {
        Select(_galleryTabs, (int)_gallerySection);
        Select(_intensityButtons, _main.ThemeIntensity);

        static void Select(ChoiceButton[] buttons, int index)
        {
            for (var i = 0; i < buttons.Length; i++)
            {
                buttons[i].Classes.Set("primary", i == index);
                buttons[i].Classes.Set("quiet", i != index);
                ((Grid)buttons[i].Content!).Children[1].IsVisible = i == index;
                buttons[i].SetSelection(i == index);
            }
        }
    }

    private void TranslatePersonalization()
    {
        if (_galleryTabs.Length == 0)
        {
            return;
        }
        LabelButtons(_galleryTabs, ["appearance.gallery", "appearance.favorites", "appearance.options"]);
        ((TextBlock)_emptyGallery.Child!).Text = Localization.T("appearance.no_favorites");
        TranslateThemeOptions();
        UpdatePersonalizationSelection();
    }

    private void TranslateThemeOptions()
    {
        if (_automaticTheme is null)
        {
            return;
        }
        LabelButtons(_intensityButtons, ["appearance.calm", "appearance.standard", "appearance.vivid"]);
        _intensityLabel.Text = Localization.T("appearance.intensity");
        _automaticLabel.Text = Localization.T("appearance.automatic");
        _scheduleHeading.Text = Localization.T("appearance.schedule");
        _manualOverride.Text = Localization.T("appearance.manual_override");
        AutomationProperties.SetName(_automaticTheme, _automaticLabel.Text);
        AutomationProperties.SetHelpText(_automaticTheme, _manualOverride.Text);
        for (var index = 0; index < _scheduleEntries.Length; index++)
        {
            var (hour, key) = Appearance.Schedule[index];
            var nextHour = Appearance.Schedule[(index + 1) % _scheduleEntries.Length].Hour;
            var (time, theme) = _scheduleEntries[index];
            time.Text = string.Create(CultureInfo.InvariantCulture, $"{hour:00}:00–{nextHour:00}:00");
            theme.Text = Localization.T("theme." + key);
        }
    }

    private static void LabelButtons(Button[] buttons, string[] keys)
    {
        for (var index = 0; index < buttons.Length; index++)
        {
            var label = Localization.T(keys[index]);
            ((TextBlock)((Grid)buttons[index].Content!).Children[0]).Text = label;
            AutomationProperties.SetName(buttons[index], label);
        }
    }

    private Button CreateFavoriteButton(Button tile)
    {
        var star = new Path
        {
            Data = FavoriteStar,
            Width = 14,
            Height = 14,
            Stretch = Stretch.Uniform,
            StrokeThickness = 1.25,
            IsHitTestVisible = false,
        };
        star.Bind(Path.StrokeProperty, new DynamicResourceExtension("PanelAccent"));
        var chip = new Border
        {
            Width = 22,
            Height = 22,
            CornerRadius = new CornerRadius(11),
            IsHitTestVisible = false,
            Child = star,
        };
        chip.Bind(BackgroundProperty, new DynamicResourceExtension("PanelPaper"));
        var button = new Button
        {
            Classes = { "panel", "quiet", "theme-favorite" },
            Background = Brushes.Transparent,
            Padding = default,
            Width = 34,
            Height = 42,
            MinHeight = 0,
            CornerRadius = new CornerRadius(8),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Content = chip,
        };
        button.Click += (_, e) =>
        {
            e.Handled = true;
            ToggleGalleryFavorite(tile);
        };
        AutomationProperties.SetAcceleratorKey(tile, "F");
        tile.KeyDown += (_, e) =>
        {
            if (e.Key == Key.F && e.KeyModifiers == KeyModifiers.None)
            {
                e.Handled = true;
                ToggleGalleryFavorite(tile);
            }
        };
        return button;
    }

    private void ToggleGalleryFavorite(Button tile)
    {
        if (tile.Tag is string theme)
        {
            if (_gallerySection == GallerySection.Favorites && tile.IsKeyboardFocusWithin)
            {
                _galleryTabs[(int)GallerySection.Favorites].Focus(NavigationMethod.Directional);
            }
            _main.ToggleFavoriteTheme(theme);
        }
    }

    private static void UpdateFavoriteButton(Button tile, Button button, string theme, bool favorite)
    {
        var star = (Path)((Border)button.Content!).Child!;
        if (favorite != button.Classes.Contains("favorited"))
        {
            button.Classes.Set("favorited", favorite);
            if (favorite)
            {
                star.Bind(Path.FillProperty, new DynamicResourceExtension("PanelAccent"));
            }
            else
            {
                star.ClearValue(Path.FillProperty);
            }
        }
        var label = string.Format(Localization.T(favorite ? "appearance.remove_favorite" : "appearance.add_favorite"), theme);
        AutomationProperties.SetName(button, label);
        AutomationProperties.SetHelpText(tile, label);
        ToolTip.SetTip(button, label);
    }
}
