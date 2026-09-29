using System.Drawing.Drawing2D;

namespace CitizenDevMgmt.App.Controls;

/// <summary>横棒グラフ（目的別カテゴリの件数などを表示する）。</summary>
public sealed class CategoryBarChart : Control
{
    private readonly List<BarItem> _items = new();

    public CategoryBarChart()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                 | ControlStyles.ResizeRedraw, true);
        BackColor = UiTheme.CardBack;
        Padding = new Padding(4);
    }

    /// <summary>棒1本分のデータ。</summary>
    public sealed record BarItem(string Label, double Value, Color Color, string? ValueText = null);

    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int LabelWidth { get; set; } = 140;

    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int BarHeight { get; set; } = 18;

    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int BarGap { get; set; } = 10;

    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string EmptyText { get; set; } = "データがありません";

    public void SetData(IEnumerable<BarItem> items)
    {
        _items.Clear();
        _items.AddRange(items);
        Invalidate();
    }

    /// <summary>内容に必要な高さ。</summary>
    public int PreferredContentHeight => Math.Max(40, _items.Count * (BarHeight + BarGap) + 12);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);

        if (_items.Count == 0)
        {
            TextRenderer.DrawText(g, EmptyText, UiTheme.FontNormal, ClientRectangle, UiTheme.SubText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }

        var max = _items.Max(i => i.Value);
        if (max <= 0)
        {
            max = 1;
        }

        var barAreaLeft = LabelWidth + 8;
        var barAreaWidth = Math.Max(30, Width - barAreaLeft - 54);
        var y = 6;

        g.SmoothingMode = SmoothingMode.AntiAlias;
        foreach (var item in _items)
        {
            var labelRect = new Rectangle(4, y - 2, LabelWidth, BarHeight + 4);
            TextRenderer.DrawText(g, item.Label, UiTheme.FontSmall, labelRect, Color.FromArgb(48, 58, 74),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            var trackRect = new RectangleF(barAreaLeft, y, barAreaWidth, BarHeight);
            UiTheme.FillRounded(g, trackRect, 3, Color.FromArgb(240, 243, 248));

            var ratio = item.Value / max;
            var width = (float)Math.Max(item.Value > 0 ? 4 : 0, barAreaWidth * ratio);
            if (width > 0)
            {
                var barRect = new RectangleF(barAreaLeft, y, width, BarHeight);
                using var brush = new LinearGradientBrush(
                    new RectangleF(barRect.X, barRect.Y, barRect.Width, barRect.Height + 1),
                    UiTheme.Lighten(item.Color, 0.18), item.Color, LinearGradientMode.Horizontal);
                using var path = UiTheme.RoundedRect(barRect, 3);
                g.FillPath(brush, path);
            }

            var valueText = item.ValueText ?? item.Value.ToString("0.#");
            TextRenderer.DrawText(g, valueText, UiTheme.FontSmall,
                new Rectangle(barAreaLeft + (int)barAreaWidth + 4, y - 1, 48, BarHeight + 2),
                Color.FromArgb(60, 70, 86), TextFormatFlags.Right | TextFormatFlags.VerticalCenter);

            y += BarHeight + BarGap;
        }

        g.SmoothingMode = SmoothingMode.Default;
    }
}
