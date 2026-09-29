using System.Drawing.Drawing2D;

namespace CitizenDevMgmt.App.Controls;

/// <summary>ダッシュボードの指標タイル。</summary>
public sealed class KpiTile : Control
{
    public KpiTile()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                 | ControlStyles.ResizeRedraw, true);
        Size = new Size(190, 92);
        Margin = new Padding(0, 0, 10, 10);
        BackColor = UiTheme.CardBack;
    }

    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string Caption { get; set; } = string.Empty;

    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string Value { get; set; } = "0";

    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string Unit { get; set; } = "件";

    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string Note { get; set; } = string.Empty;

    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Color AccentColor { get; set; } = UiTheme.Accent;

    /// <summary>注意喚起が必要な値のときに true にすると、警告色で表示する。</summary>
    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool IsAlert { get; set; }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(UiTheme.ContentBack);

        var bounds = new RectangleF(0, 0, Width - 1, Height - 1);
        UiTheme.FillRounded(g, bounds, 6, IsAlert ? UiTheme.DangerBack : UiTheme.CardBack);
        UiTheme.DrawRounded(g, bounds, 6, IsAlert ? Color.FromArgb(232, 190, 190) : UiTheme.CardBorder);

        using (var accentBrush = new SolidBrush(IsAlert ? UiTheme.DangerText : AccentColor))
        using (var path = UiTheme.RoundedRect(new RectangleF(0, 0, 5, Height - 1), 2.5f))
        {
            g.FillPath(accentBrush, path);
        }

        g.SmoothingMode = SmoothingMode.Default;

        TextRenderer.DrawText(g, Caption, UiTheme.FontSmall, new Rectangle(16, 12, Width - 24, 18),
            UiTheme.SubText, TextFormatFlags.Left | TextFormatFlags.EndEllipsis);

        var valueColor = IsAlert ? UiTheme.DangerText : Color.FromArgb(28, 38, 56);
        var valueSize = TextRenderer.MeasureText(g, Value, UiTheme.FontKpiValue);
        TextRenderer.DrawText(g, Value, UiTheme.FontKpiValue, new Point(13, 30), valueColor);
        TextRenderer.DrawText(g, Unit, UiTheme.FontNormal, new Point(16 + valueSize.Width - 4, 30 + valueSize.Height - 20),
            UiTheme.SubText);

        if (!string.IsNullOrEmpty(Note))
        {
            TextRenderer.DrawText(g, Note, UiTheme.FontSmall, new Rectangle(16, Height - 22, Width - 24, 18),
                IsAlert ? UiTheme.DangerText : UiTheme.SubText, TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        }
    }
}
