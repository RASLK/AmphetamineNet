using AmphetamineNet.Services;

namespace AmphetamineNet.Views;

internal sealed partial class SessionPanel
{
    private void AttachShortcutFeedback()
    {
        if (Preferences is { } preferences)
        {
            preferences.ShortcutFeedbackChanged += RefreshShortcutFeedback;
        }
        RefreshShortcutFeedback();
    }

    private void DetachShortcutFeedback()
    {
        if (Preferences is { } preferences)
        {
            preferences.ShortcutFeedbackChanged -= RefreshShortcutFeedback;
        }
    }

    private void RefreshShortcutFeedback()
    {
        var feedback = Preferences?.ShortcutFeedback;
        ShortcutFeedbackText.IsVisible = feedback is not null;
        ShortcutFeedbackText.Text = feedback is null ? null : Localization.T(feedback);
    }
}
