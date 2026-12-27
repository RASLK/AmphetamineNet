using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace AmphetamineNet.Views;

internal sealed partial class SessionPanel
{
    private OptionMotion[] _optionArt = [];

    private string SceneTheme => DisplayTheme == "system" ? TrayAnimator.SystemTheme : DisplayTheme;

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
        Surround.IsVisible = Rim.IsVisible = !_compact;
        Air.IsVisible = !_compact && _main.ThemeIntensity != 0;
        Surround.SetTheme(theme, AppearancePage.IsVisible && _main.ThemeIntensity != 2);
        Air.SetTheme(theme);
        Rim.SetTheme(theme);
        foreach (var art in _optionArt)
        {
            art.Draw(theme);
        }
    }

    private void ApplyIntensity()
    {
        _appliedIntensity = _main.ThemeIntensity;
        var calm = _appliedIntensity == 0;
        var vivid = _appliedIntensity == 2;
        HeaderArt.Opacity = calm ? .56 : 1;
        Surround.Opacity = calm ? .28 : 1;
        Rim.Opacity = calm ? .42 : 1;
        Rim.Height = vivid ? 40 : 26;
        Air.Opacity = vivid ? 1 : .72;
    }

    private void ResetOptions()
    {
        var theme = SceneTheme;
        foreach (var art in _optionArt)
        {
            art.Reset(theme);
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
        string? theme = null;
        var moving = false;
        foreach (var art in _optionArt)
        {
            if (art.Moving)
            {
                art.Animate(theme ??= SceneTheme, seconds);
                moving |= art.Moving;
            }
        }
        if (theme is not null && !moving)
        {
            UpdateClock();
        }
    }

    internal sealed class OptionMotion
    {
        private readonly OptionKind _kind;
        private readonly OptionArt _art;
        private readonly ToggleSwitch _toggle;
        private readonly OptionArt.SwitchMark _mark = new();
        private string? _theme;
        private int _themeIndex;
        private bool _inside;
        private MotionTrack _hover;
        private MotionTrack _phase;
        private MotionTrack _power;
        private double _lastTick;

        internal OptionMotion(OptionKind kind, OptionArt art, ToggleSwitch toggle)
        {
            _kind = kind;
            _art = art;
            _toggle = toggle;
            _power = new MotionTrack(PowerTarget);
            toggle.TemplateApplied += InstallSwitchMark;
        }

        private double PowerTarget => Target(_toggle.IsChecked == true);
        internal bool Moving => _hover.Moving || _phase.Moving || _power.Moving;

        private void InstallSwitchMark(object? sender, TemplateAppliedEventArgs e)
        {
            if (_mark.Parent is Grid previous)
            {
                previous.Children.Remove(_mark);
            }

            // Avalonia Fluent draws its two state backgrounds before the draggable thumb.
            // Paint within that same cell so the native thumb and focus outline stay legible.
            if (e.NameScope.Find<Border>("SwitchKnobBounds") is not { } track ||
                e.NameScope.Find<Canvas>("PART_SwitchKnob") is not { } knob ||
                e.NameScope.Find<Panel>("PART_MovingKnobs") is not { } movingKnobs ||
                e.NameScope.Find<Control>("SwitchKnobOn") is not { } thumb ||
                track.GetVisualParent() is not Grid grid || knob.GetVisualParent() != grid)
            {
                _mark.SetThumb(null, null);
                return;
            }

            // Fluent top-aligns the track group, even when the switch has a taller tap target.
            grid.VerticalAlignment = VerticalAlignment.Center;
            _mark.SetThumb(movingKnobs, thumb);
            Grid.SetRow(_mark, Grid.GetRow(track));
            Grid.SetColumn(_mark, Grid.GetColumn(track));
            grid.Children.Insert(grid.Children.IndexOf(knob), _mark);
        }

        internal void Aim(bool inside, double seconds)
        {
            if (_inside == inside)
            {
                return;
            }

            _inside = inside;
            _hover.Aim(Target(inside), inside ? 0.20 : 0.27);
            _phase.Aim(Target(inside), inside ? 0.86 : 0.34);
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
            _power.Aim(PowerTarget, 0.20);
            Draw(theme);
        }

        internal void Draw(string theme)
        {
            if (_theme != theme)
            {
                _themeIndex = OptionArt.ThemeIndex(theme);
                _theme = theme;
            }

            _art.Update(_themeIndex, _kind, _toggle.IsChecked == true, _hover.Value, _phase.Value, _power.Value);
            _mark.Update(_themeIndex, _hover.Value, _phase.Value, _power.Value);
        }

        internal void Animate(string theme, double seconds)
        {
            if (!Moving)
            {
                return;
            }
            if (!_art.IsEffectivelyVisible)
            {
                Reset(theme);
                return;
            }

            // A busy UI may miss frames. Resume the transition without skipping over its pose.
            var delta = Math.Clamp(seconds - _lastTick, 0, 0.05);
            _lastTick = seconds;
            _hover.Advance(delta);
            _phase.Advance(delta);
            _power.Advance(delta);
            Draw(theme);
        }

        internal void Reset(string theme)
        {
            _inside = false;
            _hover = _phase = default;
            _power = new MotionTrack(PowerTarget);
            Draw(theme);
        }

        private static double Target(bool active) => active ? 1 : 0;

        private struct MotionTrack(double value)
        {
            private double _from = value;
            private double _target = value;
            private double _elapsed;
            private double _duration;

            internal double Value { get; private set; } = value;
            internal bool Moving => Value != _target;

            internal void Aim(double target, double duration)
            {
                if (_target == target)
                {
                    return;
                }

                // Retarget from the last drawn pose, with a soft start in the new direction.
                _from = Value;
                _target = target;
                _elapsed = 0;
                _duration = duration * (0.55 + 0.45 * Math.Abs(target - _from));
            }

            internal void Advance(double delta)
            {
                if (!Moving || delta == 0)
                {
                    return;
                }

                _elapsed += delta;
                if (_elapsed >= _duration)
                {
                    Value = _target;
                    return;
                }

                var progress = _elapsed / _duration;
                var eased = progress * progress * (3 - 2 * progress);
                Value = _from + (_target - _from) * eased;
            }
        }
    }
}
