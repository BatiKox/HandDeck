using System.Windows;
using System.Windows.Media;

namespace HandDeck.App.Views;

public sealed class Sparkline : FrameworkElement
{
    public static readonly DependencyProperty SamplesProperty = DependencyProperty.Register(
        nameof(Samples), typeof(double[]), typeof(Sparkline), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    public double[]? Samples { get => (double[]?)GetValue(SamplesProperty); set => SetValue(SamplesProperty, value); }

    public static readonly DependencyProperty ColorProperty = DependencyProperty.Register(
        nameof(Color), typeof(Color), typeof(Sparkline), new FrameworkPropertyMetadata(Colors.Teal, FrameworkPropertyMetadataOptions.AffectsRender));
    public Color Color { get => (Color)GetValue(ColorProperty); set => SetValue(ColorProperty, value); }

    protected override void OnRender(DrawingContext dc)
    {
        if (Samples is not { Length: > 1 } values) return;
        var line = new StreamGeometry();
        using (var ctx = line.Open())
        {
            ctx.BeginFigure(new Point(0, ActualHeight), true, false);
            for (var i = 0; i < values.Length; i++)
            {
                double x = ActualWidth * i / Math.Max(1, values.Length - 1);
                double y = 2 + (ActualHeight - 4) * (1 - values[i] / 100);
                ctx.LineTo(new Point(x, y), i != 0, true);
            }
            ctx.LineTo(new Point(ActualWidth, ActualHeight), false, false);
        }
        var fade = new LinearGradientBrush(Color, Color with { A = 10 }, 90) { Opacity = .52 };
        dc.DrawGeometry(fade, new Pen(new SolidColorBrush(Color), 2), line);
    }
}
