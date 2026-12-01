using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using InvestManage.Wpf.ViewModels;

namespace InvestManage.Wpf.Views;

public sealed class ChartPlot : FrameworkElement
{
    private static readonly Brush[] Palette =
    [
        new SolidColorBrush(Color.FromRgb(18, 108, 119)),
        new SolidColorBrush(Color.FromRgb(66, 91, 171)),
        new SolidColorBrush(Color.FromRgb(218, 126, 46)),
        new SolidColorBrush(Color.FromRgb(151, 85, 155)),
        new SolidColorBrush(Color.FromRgb(43, 139, 103)),
        new SolidColorBrush(Color.FromRgb(186, 80, 93)),
        new SolidColorBrush(Color.FromRgb(75, 138, 178)),
        new SolidColorBrush(Color.FromRgb(153, 129, 53)),
        new SolidColorBrush(Color.FromRgb(107, 102, 160)),
        new SolidColorBrush(Color.FromRgb(102, 116, 128))
    ];

    public static readonly DependencyProperty LinesProperty = DependencyProperty.Register(
        nameof(Lines), typeof(IReadOnlyList<ChartLine>), typeof(ChartPlot),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty ModeProperty = DependencyProperty.Register(
        nameof(Mode), typeof(ChartMode), typeof(ChartPlot),
        new FrameworkPropertyMetadata(ChartMode.MarketValue, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty CompactCurrencyAxisProperty = DependencyProperty.Register(
        nameof(CompactCurrencyAxis), typeof(bool), typeof(ChartPlot),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public IReadOnlyList<ChartLine>? Lines
    {
        get => (IReadOnlyList<ChartLine>?)GetValue(LinesProperty);
        set => SetValue(LinesProperty, value);
    }

    public ChartMode Mode
    {
        get => (ChartMode)GetValue(ModeProperty);
        set => SetValue(ModeProperty, value);
    }

    public bool CompactCurrencyAxis
    {
        get => (bool)GetValue(CompactCurrencyAxisProperty);
        set => SetValue(CompactCurrencyAxisProperty, value);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        var plot = PlotBounds();
        if (plot.Width < 20 || plot.Height < 20 || Lines is null || Lines.Count == 0) return;
        for (var index = 0; index < Lines.Count; index++)
        {
            var x = plot.Left + index % 5 * plot.Width / 5;
            var y = 10 + index / 5 * 20;
            var brush = Palette[index % Palette.Length];
            drawingContext.DrawLine(new Pen(brush, 3), new Point(x, y + 6), new Point(x + 16, y + 6));
            var name = Lines[index].Name;
            DrawText(drawingContext, name.Length > 17 ? name[..14] + "…" : name,
                new Point(x + 22, y), brush);
        }
        var values = Lines.SelectMany(line => line.Points).Where(point => point.Value.HasValue)
            .Select(point => point.Value!.Value).ToArray();
        if (values.Length == 0) return;
        var min = values.Min();
        var max = values.Max();
        var padding = max == min ? Math.Max(Math.Abs(max) * .05m, 1m) : (max - min) * .06m;
        min -= padding;
        max += padding;
        var first = Lines.SelectMany(line => line.Points).Min(point => point.Date.DayNumber);
        var actualLast = Lines.SelectMany(line => line.Points).Max(point => point.Date.DayNumber);
        var last = actualLast;
        if (first == last) last++;

        var gridPen = new Pen(Brushes.LightGray, 1);
        for (var tick = 0; tick <= 4; tick++)
        {
            var y = plot.Top + tick * plot.Height / 4;
            drawingContext.DrawLine(gridPen, new Point(plot.Left, y), new Point(plot.Right, y));
            var label = min + (max - min) * (4 - tick) / 4;
            var axisText = CompactCurrencyAxis
                ? FormatCurrencyAxisLabel(label, (max - min) / 4, Lines[0].CurrencyCode,
                    Math.Max(Math.Abs(min), Math.Abs(max)))
                : Format(label);
            DrawText(drawingContext, axisText, new Point(4, y - 9), Brushes.DimGray);
        }
        DrawText(drawingContext, DateOnly.FromDayNumber(first).ToString("yyyy-MM-dd"),
            new Point(plot.Left, plot.Bottom + 6), Brushes.DimGray);
        DrawText(drawingContext, DateOnly.FromDayNumber(actualLast).ToString("yyyy-MM-dd"),
            new Point(Math.Max(plot.Left, plot.Right - 85), plot.Bottom + 6), Brushes.DimGray);

        for (var lineIndex = 0; lineIndex < Lines.Count; lineIndex++)
        {
            var pen = new Pen(Palette[lineIndex % Palette.Length], 2);
            var sampled = ChartLineSampler.Reduce(Lines[lineIndex].Points);
            var segment = new List<Point>();
            foreach (var point in sampled)
            {
                if (point.Value.HasValue)
                {
                    var x = plot.Left + (point.Date.DayNumber - first) * plot.Width / (last - first);
                    var y = plot.Bottom - (double)((point.Value.Value - min) / (max - min)) * plot.Height;
                    segment.Add(new Point(x, y));
                }
                else
                {
                    DrawSegment(drawingContext, segment, pen);
                    segment.Clear();
                }
            }
            DrawSegment(drawingContext, segment, pen);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var plot = PlotBounds();
        if (Lines is null || Lines.Count == 0 || plot.Width <= 0 || Lines[0].Points.Count == 0) return;
        var points = Lines[0].Points;
        var fraction = Math.Clamp((e.GetPosition(this).X - plot.Left) / plot.Width, 0, 1);
        var index = (int)Math.Round(fraction * (points.Count - 1));
        var date = points[index].Date;
        var details = Lines.Select(line =>
        {
            var daily = line.Points.FirstOrDefault(point => point.Date == date);
            return daily is null ? $"{line.Name}: unavailable" :
                $"{line.Name}: {Format(daily.Value)} | Value: {Format(daily.MarketValue)} {line.CurrencyCode} | Contributions: {daily.NetContributions:N2}";
        });
        ToolTip = $"{date:yyyy-MM-dd}\n{string.Join("\n", details)}";
    }

    private Rect PlotBounds() => new(68, 56, Math.Max(0, ActualWidth - 88), Math.Max(0, ActualHeight - 93));

    private void DrawSegment(DrawingContext drawingContext, IReadOnlyList<Point> segment, Pen pen)
    {
        if (segment.Count == 0) return;
        if (segment.Count == 1)
        {
            drawingContext.DrawEllipse(pen.Brush, null, segment[0], 2.5, 2.5);
            return;
        }
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(segment[0], false, false);
            for (var index = 1; index < segment.Count; index++)
            {
                var previous = segment[index - 1];
                var current = segment[index];
                var third = (current.X - previous.X) / 3;
                context.BezierTo(new Point(previous.X + third, previous.Y),
                    new Point(current.X - third, current.Y), current, true, false);
            }
        }
        geometry.Freeze();
        drawingContext.DrawGeometry(null, pen, geometry);
    }

    private string Format(decimal? value) => value.HasValue
        ? Mode == ChartMode.MarketValue ? value.Value.ToString("N2", CultureInfo.CurrentCulture)
            : value.Value.ToString("N2", CultureInfo.CurrentCulture) + (Mode == ChartMode.ReturnPercent ? "%" : "")
        : "unavailable";

    public static string FormatCurrencyAxisLabel(decimal value, decimal tickStep, string currencyCode,
        decimal axisMagnitude)
    {
        var symbol = currencyCode.ToUpperInvariant() switch
        {
            "CAD" or "USD" => "$",
            "EUR" => "€",
            "GBP" => "£",
            _ => currencyCode + " "
        };
        var magnitude = Math.Abs(value);
        var (divisor, suffix) = axisMagnitude switch
        {
            >= 1_000_000m => (1_000_000m, "M"),
            >= 10_000m => (1_000m, "K"),
            _ => (1m, "")
        };
        var scaledStep = Math.Abs(tickStep) / divisor;
        var decimals = scaledStep >= 1m ? 0 : scaledStep >= .1m ? 1
            : scaledStep >= .01m ? 2 : 3;
        return (value < 0 ? "-" : "") + symbol
            + (magnitude / divisor).ToString($"N{decimals}", CultureInfo.CurrentCulture) + suffix;
    }

    private void DrawText(DrawingContext context, string text, Point origin, Brush brush)
    {
        var formatted = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface("Segoe UI"), 11, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        context.DrawText(formatted, origin);
    }
}
