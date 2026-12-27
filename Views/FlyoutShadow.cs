using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace AmphetamineNet.Views;

/// <summary>Render the blur once. Only the straight edges stretch as the flyout changes height.</summary>
internal sealed class FlyoutShadow : Control, IDisposable
{
    private const int Side = 96;
    private const int Corner = 40;
    private const int Scale = 2;
    private readonly RenderTargetBitmap _tile = new(new PixelSize(Side * Scale, Side * Scale), new Vector(96 * Scale, 96 * Scale));

    internal FlyoutShadow(int inset, double radius)
    {
        IsHitTestVisible = false;
        using var paint = _tile.CreateDrawingContext();
        var outline = new Rect(0, 0, Side, Side).Deflate(inset);
        paint.DrawRectangle(Brushes.Transparent, null, outline, radius, radius, BoxShadows.Parse("0 3 11 0 #44071526"));
    }

    public void Dispose() => _tile.Dispose();

    public override void Render(DrawingContext context)
    {
        var width = Bounds.Width;
        var height = Bounds.Height;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        var edge = Math.Min(Corner, Math.Min(width, height) / 2);
        ReadOnlySpan<double> source = [0, Corner * Scale, (Side - Corner) * Scale, Side * Scale];
        ReadOnlySpan<double> x = [0, edge, width - edge, width];
        ReadOnlySpan<double> y = [0, edge, height - edge, height];
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                if ((row == 1 && column == 1) || x[column] == x[column + 1] || y[row] == y[row + 1])
                {
                    continue;
                }
                var from = new Rect(source[column], source[row],
                    source[column + 1] - source[column], source[row + 1] - source[row]);
                var to = new Rect(x[column], y[row], x[column + 1] - x[column], y[row + 1] - y[row]);
                context.DrawImage(_tile, from, to);
            }
        }
    }
}
