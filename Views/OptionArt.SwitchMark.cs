using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;

namespace AmphetamineNet.Views;

internal sealed partial class OptionArt
{
    private readonly record struct SwitchMotif(string Path, double Slide, double Rise, double Turn);

    private static readonly SwitchMotif[] SwitchMotifs =
    [
        /* Mill blades */   new("M-3.5,-1.7 L3.5,1.7 M1.7,-3.5 L-1.7,3.5 M-3.5,-1.7 L-3.5,0 M3.5,1.7 V0", 0, 0, 1.65),
        /* Crescent */      new("M1.1,-3.6 C-2.1,-4 -4.1,-1.2 -3.2,1.1 C-2.25,4.2 1.6,4.5 3.2,1.2 C0.2,2 -1.4,-1.3 1.1,-3.6 Z", 0.6, -1.4, -0.15),
        /* Snowflake */     new("M0,-3.9 V3.9 M-3.4,-2 L3.4,2 M-3.4,2 L3.4,-2 M-1.1,-3 L0,-2 L1.1,-3 M-1.1,3 L0,2 L1.1,3", 0.2, -0.7, 0.72),
        /* Leaf */          new("M-3.4,3.3 Q-2.6,-2.5 3.3,-3.2 Q4,2 -1.8,2.2 M-3.4,3.3 L0.8,-0.5", 0.85, -0.8, -0.35),
        /* Sun setting */   new("M-4,2.9 H4 M-2.55,0 Q-2.2,-4.7 1.15,-3 Q2.65,-2.25 2.85,0 M-4,0 H4", 0, 1.35, 0),
        /* Prism */         new("M0,-3.8 L3.8,0.2 L0,3.4 L-3.8,0.2 Z M-3.8,0.2 H3.8 M-1.15,0.2 L0,-3.8 L1.15,0.2", 0.55, 0, 0.28),
        /* Aurora */        new("M-4,0.8 Q-1.8,1.35 -0.85,-1.2 T3.9,-2.75 M-3.8,3 Q-1.3,3.65 0.3,0.55 T4,-0.6", -0.55, -0.75, -0.25),
        /* Wave */          new("M-4,2 Q-2.2,2.6 -1.1,0.1 Q0.65,-3.8 3.75,-1.55 Q1.15,-1.5 1.85,0.45 Q2.45,2.1 4,1.45", 1.05, 0.6, 0.16),
        /* Blossom */      new("M0,-1.6 C-2.3,-5 2.3,-5 0,-1.6 C4.8,-3.6 5,0.9 1.55,0.7 C4.5,3.75 0.35,5 0,1.45 C-0.35,5 -4.5,3.75 -1.55,0.7 C-5,0.9 -4.8,-3.6 0,-1.6 Z", 0.85, 0.95, 0.28),
        /* Dune ridges */  new("M-4,0.4 Q-1.1,-3.7 0.5,-1.6 T4,-0.3 M-4,3.3 Q-1.6,0.45 0.5,1.45 T4,2.35", 0.9, 0.15, 0.13),
        /* Saturn */       new("M-2.15,0 A2.15,2.15 0 1 1 2.15,0 A2.15,2.15 0 1 1 -2.15,0 M-1.6,-0.7 C-6,0.4 -4,2.2 -0.9,1.7 C3.6,1 5.55,-1.75 1.65,-1.15", 0.35, -0.65, -0.38),
        /* Skyline */      new("M-4,3 H4 M-3,3 V-0.7 H-1.25 M-1.25,3 V-3 H1.45 V3 M1.45,-1.4 H3.1 V3", 0, -0.9, 0),
        /* Rain */         new("M0.7,-4 L-1.7,-0.6 C-3.5,2 0.4,3.3 1.3,1.15 C2,0.05 1.25,-1.9 0.7,-4 Z M-3.6,3.1 Q0,4.7 3.6,3.1", -0.35, 1.05, 0.12),
        /* Koi */          new("M-1.9,0 Q0.55,-4 3.65,0 Q0.55,3.5 -1.9,0 L-3.65,-1.65 V1.65 Z M1.8,-0.25 L1.9,-0.25", 1.05, -0.4, 0.32),
        /* Record */       new("M-3.2,0 A3.2,3.2 0 1 1 3.2,0 A3.2,3.2 0 1 1 -3.2,0 M-1.7,0 A1.7,1.7 0 0 1 0,-1.7 M1,1.95 L2.15,0.75", 0, 0, 2.15),
        /* Rail */         new("M-3,-2.7 L-1.7,3.1 M3,-2.7 L1.7,3.1 M-3.45,-2 H3.45 M-2.85,0.25 H2.85 M-2.4,2.3 H2.4", 0.6, 0.7, -0.15),
        /* Balloon */      new("M-2.7,-1.1 C-2.7,-4.55 2.7,-4.55 2.7,-1.1 Q2.7,0.2 0.9,1.75 H-0.9 Q-2.7,0.2 -2.7,-1.1 Z M-0.85,3.4 H0.85", 0.55, -1.55, -0.15),
        /* Ink brush */    new("M-3.65,3 C-4,0.9 -2.65,-0.65 -1.3,0.05 L2.95,-3.4 L3.65,-2.5 L-0.45,1.35 Q-1.1,3.35 -3.65,3 Z", 0.9, -0.65, -0.29),
    ];

    private static readonly StreamGeometry?[] SwitchGeometries = new StreamGeometry?[SwitchMotifs.Length];

    private static StreamGeometry SwitchGeometry(int theme) =>
        SwitchGeometries[theme] ??= StreamGeometry.Parse(SwitchMotifs[theme].Path);

    /// <summary>A paint layer between the Fluent switch track and its thumb.</summary>
    internal sealed class SwitchMark : Control
    {
        private const double StrokeWidth = 1.05;
        private const double ThumbGap = 0.5;
        private static readonly Rect?[] InkBounds = new Rect?[SwitchMotifs.Length];

        private static readonly StyledProperty<ISolidColorBrush?> RestInkProperty =
            AvaloniaProperty.Register<SwitchMark, ISolidColorBrush?>("RestInk");
        private static readonly StyledProperty<ISolidColorBrush?> ActiveInkProperty =
            AvaloniaProperty.Register<SwitchMark, ISolidColorBrush?>("ActiveInk");

        private IPen? _restInk;
        private IPen? _activeInk;
        private Panel? _movingKnobs;
        private Control? _thumb;
        private int _theme;
        private double _hover;
        private double _travel;
        private double _power;

        internal SwitchMark()
        {
            IsHitTestVisible = false;
            this.Bind(RestInkProperty, new DynamicResourceExtension("PanelMuted"));
            this.Bind(ActiveInkProperty, new DynamicResourceExtension("PanelOnAccent"));
        }

        protected override Size MeasureOverride(Size availableSize) => default;

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);
            if (change.Property == RestInkProperty)
            {
                _restInk = ReadInk(RestInkProperty);
                InvalidateVisual();
            }
            else if (change.Property == ActiveInkProperty)
            {
                _activeInk = ReadInk(ActiveInkProperty);
                InvalidateVisual();
            }
            else if (change.Property == IsEffectivelyEnabledProperty)
            {
                Opacity = IsEffectivelyEnabled ? 1 : 0;
            }
        }

        private IPen? ReadInk(StyledProperty<ISolidColorBrush?> property) =>
            GetValue(property) is { } brush ? Stroke(brush.Color.ToUInt32(), StrokeWidth) : null;

        internal void SetThumb(Panel? movingKnobs, Control? thumb)
        {
            if (_movingKnobs is not null)
            {
                _movingKnobs.PropertyChanged -= OnMovingKnobChanged;
            }

            _movingKnobs = movingKnobs;
            _thumb = thumb;
            if (_movingKnobs is not null)
            {
                _movingKnobs.PropertyChanged += OnMovingKnobChanged;
            }
        }

        private void OnMovingKnobChanged(object? sender, AvaloniaPropertyChangedEventArgs change)
        {
            if (change.Property == BoundsProperty)
            {
                InvalidateVisual();
            }
        }

        internal void Update(int theme, double hover, double phase, double power)
        {
            var travel = hover * phase;
            if (_theme == theme && _hover == hover && _travel == travel && _power == power)
            {
                return;
            }

            _theme = theme;
            _hover = hover;
            _travel = travel;
            _power = power;
            InvalidateVisual();
        }

        public override void Render(DrawingContext context)
        {
            var pen = _restInk ?? _activeInk;
            if (Bounds.Width < 30 || Bounds.Height < 16 || _movingKnobs is null || _thumb is null ||
                pen is null ||
                _thumb.TranslatePoint(new Point(_thumb.Bounds.Width / 2, _thumb.Bounds.Height / 2), this) is not { } thumbCenter)
            {
                return;
            }

            var motif = SwitchMotifs[_theme];
            var geometry = SwitchGeometry(_theme);
            var rotation = Matrix.CreateRotation(_travel * motif.Turn);
            // Stroked bounds include the horizontal lines of motifs such as the sunset.
            var inkBounds = InkBounds[_theme] ??= geometry.GetRenderBounds(pen);
            var inkWidth = inkBounds.TransformToAABB(rotation).Width;
            // The moving grid spans one half of the track. Use the clear space between the two parked thumb positions.
            var corridor = Bounds.Width - _movingKnobs.Bounds.Width - _thumb.Bounds.Width - 2 * ThumbGap;
            if (corridor <= 0)
            {
                return;
            }

            var size = Math.Min(0.92 + 0.12 * _hover + 0.08 * _power, corridor / inkWidth);
            var center = new Point(Bounds.Width / 2, Bounds.Height / 2);
            var gap = Math.Abs(center.X - thumbCenter.X) - (_thumb.Bounds.Width + size * inkWidth) / 2;
            var opacity = (0.46 + 0.37 * _hover) * Math.Clamp(gap / ThumbGap, 0, 1);
            var origin = inkBounds.Center;
            using var pose = context.PushTransform(Matrix.CreateTranslation(-origin.X, -origin.Y) * rotation *
                Matrix.CreateScale(size, size) * Matrix.CreateTranslation(center.X, center.Y));
            Paint(_restInk, (1 - _power) * opacity);
            Paint(_activeInk, _power * opacity);

            void Paint(IPen? ink, double strength)
            {
                if (ink is not null && strength > 0)
                {
                    using var tint = context.PushOpacity(strength);
                    context.DrawGeometry(null, ink, geometry);
                }
            }
        }
    }
}
