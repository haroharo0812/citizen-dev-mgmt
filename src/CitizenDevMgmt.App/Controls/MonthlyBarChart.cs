using System.Drawing.Drawing2D;

namespace CitizenDevMgmt.App.Controls;

/// <summary>月別の縦棒＋折れ線グラフ（月別開発状況で使用）。</summary>
public sealed class MonthlyBarChart : Control
{
    private string[] _categories = Array.Empty<string>();
    private readonly List<Series> _series = new();

    public MonthlyBarChart()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                 | ControlStyles.ResizeRedraw, true);
        BackColor = UiTheme.CardBack;
    }

    public enum SeriesKind
    {
        Bar,
        Line,
    }

    public sealed record Series(string Name, Color Color, double[] Values, SeriesKind Kind = SeriesKind.Bar);

    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string ValueUnit { get; set; } = "件";

    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string EmptyText { get; set; } = "データがありません";

    public void SetData(IEnumerable<string> categories, IEnumerable<Series> series)
    {
        _categories = categories.ToArray();
        _series.Clear();
        _series.AddRange(series);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);

        if (_categories.Length == 0 || _series.Count == 0)
        {
            TextRenderer.DrawText(g, EmptyText, UiTheme.FontNormal, ClientRectangle, UiTheme.SubText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }

        const int legendHeight = 24;
        const int axisLabelHeight = 22;
        var plotLeft = 44;
        var plotTop = legendHeight + 8;
        var plotRight = Width - 12;
        var plotBottom = Height - axisLabelHeight - 6;
        if (plotRight - plotLeft < 60 || plotBottom - plotTop < 40)
        {
            return;
        }

        var maxValue = _series.SelectMany(s => s.Values).DefaultIfEmpty(0).Max();
        var axisMax = CalculateAxisMax(maxValue);

        // ---- 凡例
        var legendX = plotLeft;
        foreach (var series in _series)
        {
            var markerRect = new Rectangle(legendX, 6, 11, 11);
            using (var brush = new SolidBrush(series.Color))
            {
                if (series.Kind == SeriesKind.Bar)
                {
                    g.FillRectangle(brush, markerRect);
                }
                else
                {
                    using var pen = new Pen(series.Color, 2.5f);
                    g.DrawLine(pen, markerRect.Left, markerRect.Top + 6, markerRect.Right, markerRect.Top + 6);
                    g.FillEllipse(brush, markerRect.Left + 3, markerRect.Top + 3, 6, 6);
                }
            }

            var size = TextRenderer.MeasureText(g, series.Name, UiTheme.FontSmall);
            TextRenderer.DrawText(g, series.Name, UiTheme.FontSmall, new Point(legendX + 15, 4), Color.FromArgb(60, 70, 86));
            legendX += 15 + size.Width + 14;
        }

        // ---- 目盛り線
        const int gridCount = 4;
        using (var gridPen = new Pen(Color.FromArgb(232, 236, 243)))
        {
            for (var i = 0; i <= gridCount; i++)
            {
                var value = axisMax * i / gridCount;
                var y = plotBottom - (float)(plotBottom - plotTop) * i / gridCount;
                g.DrawLine(gridPen, plotLeft, y, plotRight, y);
                TextRenderer.DrawText(g, value.ToString("0.#"), UiTheme.FontSmall,
                    new Rectangle(0, (int)y - 9, plotLeft - 6, 18), UiTheme.SubText,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            }
        }

        using (var axisPen = new Pen(Color.FromArgb(200, 208, 220)))
        {
            g.DrawLine(axisPen, plotLeft, plotBottom, plotRight, plotBottom);
        }

        // ---- 棒
        var slotWidth = (float)(plotRight - plotLeft) / _categories.Length;
        var barSeries = _series.Where(s => s.Kind == SeriesKind.Bar).ToList();
        var barWidth = Math.Max(4f, Math.Min(18f, (slotWidth - 10) / Math.Max(1, barSeries.Count)));

        for (var i = 0; i < _categories.Length; i++)
        {
            var slotCenter = plotLeft + slotWidth * (i + 0.5f);
            var groupWidth = barWidth * barSeries.Count;
            var x = slotCenter - groupWidth / 2;

            foreach (var series in barSeries)
            {
                var value = i < series.Values.Length ? series.Values[i] : 0;
                var height = axisMax <= 0 ? 0 : (float)((plotBottom - plotTop) * value / axisMax);
                if (height > 0)
                {
                    var rect = new RectangleF(x, plotBottom - height, barWidth - 2, height);
                    using var brush = new LinearGradientBrush(
                        new RectangleF(rect.X, rect.Y, rect.Width, rect.Height + 1),
                        UiTheme.Lighten(series.Color, 0.2), series.Color, LinearGradientMode.Vertical);
                    g.FillRectangle(brush, rect);
                }

                x += barWidth;
            }

            TextRenderer.DrawText(g, _categories[i], UiTheme.FontSmall,
                new Rectangle((int)(slotCenter - slotWidth / 2), plotBottom + 3, (int)slotWidth, axisLabelHeight),
                UiTheme.SubText, TextFormatFlags.HorizontalCenter | TextFormatFlags.Top);
        }

        // ---- 折れ線
        g.SmoothingMode = SmoothingMode.AntiAlias;
        foreach (var series in _series.Where(s => s.Kind == SeriesKind.Line))
        {
            var points = new List<PointF>();
            for (var i = 0; i < _categories.Length; i++)
            {
                var value = i < series.Values.Length ? series.Values[i] : 0;
                var x = plotLeft + slotWidth * (i + 0.5f);
                var y = plotBottom - (float)(axisMax <= 0 ? 0 : (plotBottom - plotTop) * value / axisMax);
                points.Add(new PointF(x, y));
            }

            if (points.Count > 1)
            {
                using var pen = new Pen(series.Color, 2f);
                g.DrawLines(pen, points.ToArray());
            }

            using var dotBrush = new SolidBrush(series.Color);
            using var dotPen = new Pen(Color.White, 1.5f);
            foreach (var point in points)
            {
                g.FillEllipse(dotBrush, point.X - 3.5f, point.Y - 3.5f, 7, 7);
                g.DrawEllipse(dotPen, point.X - 3.5f, point.Y - 3.5f, 7, 7);
            }
        }

        g.SmoothingMode = SmoothingMode.Default;
    }

    private static double CalculateAxisMax(double maxValue)
    {
        if (maxValue <= 0)
        {
            return 4;
        }

        var magnitude = Math.Pow(10, Math.Floor(Math.Log10(maxValue)));
        foreach (var step in new[] { 1.0, 1.25, 1.5, 2.0, 2.5, 4.0, 5.0, 8.0, 10.0 })
        {
            var candidate = magnitude * step;
            if (candidate >= maxValue)
            {
                return candidate;
            }
        }

        return magnitude * 10;
    }
}
