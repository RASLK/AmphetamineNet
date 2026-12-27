using AmphetamineNet.Services;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace AmphetamineNet.Views;

internal sealed partial class SessionPanel
{
    internal DesktopPreferences? Preferences { get; init; }
    internal Action? QuickActionChanged { get; init; }

    private void SetupPreferences()
    {
        PreferencesButton.Click += (_, _) => OpenPreferences();
    }

    private void RefreshPreferencesLanguage()
    {
        var title = Localization.T("prefs.title");
        PreferencesText.Text = title;
        ToolTip.SetTip(PreferencesButton, title);
        AutomationProperties.SetName(PreferencesButton, title);
        (PreferencesHost.Content as PreferencesPage)?.Refresh();
    }

    // Reattaching the flyout or resetting compact mode would close the current settings tab.
    internal bool TryActivatePreferenceFeedback()
    {
        if (!IsVisible || !PreferencesHost.IsVisible || Preferences?.ShortcutFeedback is null)
        {
            return false;
        }
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }
        Activate();
        return true;
    }

    internal void OpenPreferences()
    {
        if (Preferences == null || PreferencesHost.IsVisible)
        {
            return;
        }
        PreferencesHost.Content ??= new PreferencesPage(_main, Preferences, () => QuickActionChanged?.Invoke(),
            BackToPanel, () => ExitApplication.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)),
            target => StartTransition(target));
        PanelBody.IsVisible = false;
        PreferencesHost.IsVisible = true;
        Surface.Offset = default;
        RefreshState();
        ((PreferencesPage)PreferencesHost.Content).Attach();
        StartTransition(PreferencesHost);
    }

    private void BackToPanel()
    {
        if (PreferencesHost.IsVisible && !_main.StartupBlocked)
        {
            ClosePreferences();
            RefreshState();
            Surface.Offset = default;
            PreferencesButton.Focus();
            StartTransition(PanelBody);
        }
    }

    private void ClosePreferences()
    {
        if (PreferencesHost.IsVisible)
        {
            ((PreferencesPage)PreferencesHost.Content!).Detach();
            PreferencesHost.IsVisible = false;
            PanelBody.IsVisible = true;
        }
    }

    private bool HandlePreferencesKey(KeyEventArgs e)
    {
        if (PreferencesHost.IsVisible && e.Key == Key.Escape)
        {
            if (PreferencesHost.Content is PreferencesPage { IsLanguagePickerOpen: true })
            {
                return true;
            }
            e.Handled = true;
            if (!_main.StartupBlocked)
            {
                BackToPanel();
            }
            else if (IsFlyout)
            {
                DismissFlyout();
            }
            return true;
        }
        return false;
    }
}
