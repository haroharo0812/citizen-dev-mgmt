using System.Drawing.Drawing2D;

namespace CitizenDevMgmt.App;

/// <summary>画面全体で共通に使う色・フォント・描画ヘルパー。</summary>
public static class UiTheme
{
    public static readonly Color HeaderBack = Color.FromArgb(31, 56, 100);
    public static readonly Color HeaderText = Color.White;
    public static readonly Color NavBack = Color.FromArgb(242, 244, 248);
    public static readonly Color NavSelected = Color.FromArgb(31, 56, 100);
    public static readonly Color NavSelectedText = Color.White;
    public static readonly Color NavText = Color.FromArgb(48, 56, 72);
    public static readonly Color ContentBack = Color.FromArgb(250, 251, 253);
    public static readonly Color CardBack = Color.White;
    public static readonly Color CardBorder = Color.FromArgb(214, 220, 229);
    public static readonly Color Accent = Color.FromArgb(0, 103, 184);
    public static readonly Color AccentLight = Color.FromArgb(226, 239, 250);
    public static readonly Color DangerBack = Color.FromArgb(253, 235, 235);
    public static readonly Color DangerText = Color.FromArgb(176, 42, 42);
    public static readonly Color WarnBack = Color.FromArgb(255, 248, 227);
    public static readonly Color WarnText = Color.FromArgb(150, 100, 0);
    public static readonly Color OkText = Color.FromArgb(56, 118, 29);
    public static readonly Color GridAlternate = Color.FromArgb(247, 249, 252);
    public static readonly Color SubText = Color.FromArgb(105, 115, 130);
    public static readonly Color GridLine = Color.FromArgb(226, 231, 238);
    public static readonly Color TodayLine = Color.FromArgb(220, 80, 60);
    public static readonly Color WeekendBack = Color.FromArgb(246, 247, 250);
    public static readonly Color HolidayBack = Color.FromArgb(253, 244, 244);

    public const string FontFamilyName = "Yu Gothic UI";

    public static readonly Font FontNormal = new(FontFamilyName, 9F);
    public static readonly Font FontSmall = new(FontFamilyName, 8.25F);
    public static readonly Font FontBold = new(FontFamilyName, 9F, FontStyle.Bold);
    public static readonly Font FontTitle = new(FontFamilyName, 14F, FontStyle.Bold);
    public static readonly Font FontSectionTitle = new(FontFamilyName, 10.5F, FontStyle.Bold);
    public static readonly Font FontKpiValue = new(FontFamilyName, 22F, FontStyle.Bold);

    /// <summary>"#RRGGBB" を Color に変換する。不正な値は既定色。</summary>
    public static Color ParseColor(string? hex, Color? fallback = null)
    {
        var defaultColor = fallback ?? Accent;
        if (string.IsNullOrWhiteSpace(hex))
        {
            return defaultColor;
        }

        var text = hex.Trim();
        if (!text.StartsWith('#') || text.Length != 7)
        {
            return defaultColor;
        }

        try
        {
            return ColorTranslator.FromHtml(text);
        }
        catch (Exception)
        {
            return defaultColor;
        }
    }

    /// <summary>背景色に対して読みやすい文字色（白 or 黒）を返す。</summary>
    public static Color ForegroundFor(Color background)
    {
        var luminance = (0.299 * background.R + 0.587 * background.G + 0.114 * background.B) / 255.0;
        return luminance > 0.6 ? Color.FromArgb(32, 32, 32) : Color.White;
    }

    public static Color Lighten(Color color, double ratio)
    {
        ratio = Math.Clamp(ratio, 0, 1);
        return Color.FromArgb(
            color.A,
            (int)(color.R + (255 - color.R) * ratio),
            (int)(color.G + (255 - color.G) * ratio),
            (int)(color.B + (255 - color.B) * ratio));
    }

    public static Color Darken(Color color, double ratio)
    {
        ratio = Math.Clamp(ratio, 0, 1);
        return Color.FromArgb(color.A, (int)(color.R * (1 - ratio)), (int)(color.G * (1 - ratio)), (int)(color.B * (1 - ratio)));
    }

    /// <summary>カード風のパネルを作る。</summary>
    public static Panel CreateCard(string? title = null)
    {
        var panel = new Panel
        {
            BackColor = CardBack,
            Padding = new Padding(12, title is null ? 12 : 8, 12, 12),
            Margin = new Padding(6),
        };
        panel.Paint += (_, e) =>
        {
            using var pen = new Pen(CardBorder);
            e.Graphics.DrawRectangle(pen, 0, 0, panel.Width - 1, panel.Height - 1);
        };

        if (title is not null)
        {
            var label = new Label
            {
                Text = title,
                Font = FontSectionTitle,
                ForeColor = HeaderBack,
                Dock = DockStyle.Top,
                Height = 26,
                TextAlign = ContentAlignment.MiddleLeft,
            };
            panel.Controls.Add(label);
        }

        return panel;
    }

    /// <summary>標準的なボタンを作る。</summary>
    public static Button CreateButton(string text, bool primary = false, int width = 96)
    {
        var button = new Button
        {
            Text = text,
            Width = width,
            Height = 30,
            FlatStyle = FlatStyle.Flat,
            Font = FontNormal,
            UseVisualStyleBackColor = false,
            BackColor = primary ? Accent : Color.White,
            ForeColor = primary ? Color.White : Color.FromArgb(40, 48, 60),
            Margin = new Padding(3, 3, 3, 3),
            Cursor = Cursors.Hand,
        };
        button.FlatAppearance.BorderColor = primary ? Darken(Accent, 0.15) : CardBorder;
        button.FlatAppearance.MouseOverBackColor = primary ? Darken(Accent, 0.1) : AccentLight;
        return button;
    }

    public static Label CreateFieldLabel(string text) => new()
    {
        Text = text,
        AutoSize = false,
        Width = 110,
        Height = 26,
        TextAlign = ContentAlignment.MiddleLeft,
        Font = FontNormal,
        ForeColor = Color.FromArgb(70, 78, 92),
        Margin = new Padding(3, 5, 3, 3),
    };

    /// <summary>DataGridView に共通の見た目を適用する。</summary>
    public static void ApplyGridStyle(DataGridView grid)
    {
        grid.BackgroundColor = Color.White;
        grid.BorderStyle = BorderStyle.None;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(236, 240, 246);
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(40, 52, 70);
        grid.ColumnHeadersDefaultCellStyle.Font = FontBold;
        grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        grid.ColumnHeadersHeight = 30;
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        grid.RowHeadersVisible = false;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.AllowUserToResizeRows = false;
        grid.ReadOnly = true;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.MultiSelect = false;
        grid.AlternatingRowsDefaultCellStyle.BackColor = GridAlternate;
        grid.DefaultCellStyle.SelectionBackColor = AccentLight;
        grid.DefaultCellStyle.SelectionForeColor = Color.FromArgb(20, 30, 45);
        grid.DefaultCellStyle.Font = FontNormal;
        grid.RowTemplate.Height = 26;
        grid.GridColor = GridLine;
        grid.Dock = DockStyle.Fill;
    }

    /// <summary>角丸の矩形パスを作る。</summary>
    public static GraphicsPath RoundedRect(RectangleF bounds, float radius)
    {
        var path = new GraphicsPath();
        if (radius <= 0 || bounds.Width <= 0 || bounds.Height <= 0)
        {
            path.AddRectangle(bounds);
            return path;
        }

        radius = Math.Min(radius, Math.Min(bounds.Width, bounds.Height) / 2f);
        var diameter = radius * 2;
        path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void FillRounded(Graphics g, RectangleF bounds, float radius, Color color)
    {
        using var path = RoundedRect(bounds, radius);
        using var brush = new SolidBrush(color);
        g.FillPath(brush, path);
    }

    public static void DrawRounded(Graphics g, RectangleF bounds, float radius, Color color, float width = 1f)
    {
        using var path = RoundedRect(bounds, radius);
        using var pen = new Pen(color, width);
        g.DrawPath(pen, path);
    }

    /// <summary>状態バッジ（一覧の状態列などで使用）を描く。</summary>
    public static void DrawBadge(Graphics g, Rectangle cell, string text, Color color)
    {
        var textSize = TextRenderer.MeasureText(g, text, FontSmall);
        var width = Math.Min(cell.Width - 6, textSize.Width + 16);
        var height = Math.Min(cell.Height - 8, 19);
        var rect = new RectangleF(cell.X + 3, cell.Y + (cell.Height - height) / 2f, width, height);

        g.SmoothingMode = SmoothingMode.AntiAlias;
        FillRounded(g, rect, height / 2f, color);
        g.SmoothingMode = SmoothingMode.Default;

        TextRenderer.DrawText(g, text, FontSmall, Rectangle.Round(rect), ForegroundFor(color),
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
}
