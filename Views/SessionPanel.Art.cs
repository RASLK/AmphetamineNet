using Avalonia.Controls;

namespace AmphetamineNet.Views;

internal sealed partial class SessionPanel
{
    private OptionMotion[] _optionArt = [];

    private string SceneTheme => _main.Theme == "system" ? TrayAnimator.SystemTheme : _main.Theme;

    private void InitializeOptionArt()
    {
        _optionArt =
        [
            new(OptionKind.Display, DisplayArt, DisplaySwitch),
            new(OptionKind.Lid, LidArt, LidSwitch),
            new(OptionKind.Power, PowerArt, PowerSwitch),
        ];
        Connect(DisplayRow, _optionArt[0], DisplaySwitch);
        Connect(LidRow, _optionArt[1], LidSwitch);
        Connect(PowerRow, _optionArt[2], PowerSwitch);

        void Connect(Grid row, OptionMotion art, ToggleSwitch toggle)
        {
            row.PointerEntered += (_, _) => Aim(true);
            row.PointerExited += (_, _) => Aim(false);
            toggle.IsCheckedChanged += (_, _) =>
            {
                var animate = _main.MotionEnabled && IsVisible && row.IsEffectivelyVisible;
                art.ChangePower(SceneTheme, animate, _sceneTime.Elapsed.TotalSeconds);
                if (animate)
                {
                    UpdateClock();
                }
            };

            void Aim(bool over)
            {
                if (_main.MotionEnabled && IsVisible && (!over || row.IsEffectivelyVisible))
                {
                    art.Aim(over, _sceneTime.Elapsed.TotalSeconds);
                    UpdateClock();
                }
            }
        }
    }

    private void UpdateSurround()
    {
        var theme = SceneTheme;
        Surround.IsVisible = Air.IsVisible = Rim.IsVisible = !_compact;
        Surround.SetTheme(theme, AppearancePage.IsVisible);
        Air.SetTheme(theme);
        Rim.SetTheme(theme);
        foreach (var art in _optionArt)
        {
            art.Draw(theme);
        }
    }

    private void ResetOptions()
    {
        foreach (var art in _optionArt)
        {
            art.Reset(SceneTheme);
        }
    }

    private bool OptionsMoving
    {
        get
        {
            if (Options.IsVisible)
            {
                foreach (var art in _optionArt)
                {
                    if (art.Moving)
                    {
                        return true;
                    }
                }
            }
            return false;
        }
    }

    private void AnimateOptions(double seconds)
    {
        var moving = OptionsMoving;
        foreach (var art in _optionArt)
        {
            art.Animate(SceneTheme, seconds);
        }
        if (moving && !OptionsMoving)
        {
            UpdateClock();
        }
    }

    // Both directions use the same poses. The finite motion stops at either end,
    // and only the artwork moves so its row remains a fixed hit target.
    internal sealed class OptionMotion(OptionKind kind, OptionArt art, ToggleSwitch toggle)
    {
        private bool _inside;
        private double _hover;
        private double _phase;
        private double _power = Target(toggle.IsChecked == true);
        private double _lastTick;

        private double HoverTarget => Target(_inside);
        private double PowerTarget => Target(toggle.IsChecked == true);
        internal bool Moving => _hover != HoverTarget || _phase != HoverTarget || _power != PowerTarget;

        internal void Aim(bool inside, double seconds)
        {
            if (_inside == inside)
            {
                return;
            }

            _inside = inside;
            _lastTick = seconds;
        }

        internal void ChangePower(string theme, bool animate, double seconds)
        {
            if (!animate)
            {
                Reset(theme);
                return;
            }

            _lastTick = seconds;
            Draw(theme);
        }

        internal void Draw(string theme) =>
            art.Update(theme, kind, toggle.IsChecked == true, Ease(_hover), Ease(_phase), Ease(_power));

        internal void Animate(string theme, double seconds)
        {
            if (!Moving)
            {
                return;
            }
            if (!art.IsEffectivelyVisible)
            {
                Reset(theme);
                return;
            }

            // A busy UI may miss frames. Resume the transition without skipping over its pose.
            var delta = Math.Clamp(seconds - _lastTick, 0, 0.05);
            _lastTick = seconds;
            _hover = Approach(_hover, HoverTarget, delta * (_inside ? 5 : 3.8));
            _phase = Approach(_phase, HoverTarget, delta * (_inside ? 1.15 : 3.8));
            _power = Approach(_power, PowerTarget, delta * 6);
            Draw(theme);
        }

        internal void Reset(string theme)
        {
            _inside = false;
            _hover = _phase = 0;
            _power = PowerTarget;
            Draw(theme);
        }

        private static double Target(bool active) => active ? 1 : 0;

        private static double Ease(double amount) => amount * amount * (3 - 2 * amount);

        private static double Approach(double current, double target, double delta) =>
            current < target ? Math.Min(target, current + delta) : Math.Max(target, current - delta);
    }
}
