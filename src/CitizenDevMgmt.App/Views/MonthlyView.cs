using CitizenDevMgmt.App.Controls;
using CitizenDevMgmt.App.Forms;
using CitizenDevMgmt.Core.Models;
using CitizenDevMgmt.Core.Services;

namespace CitizenDevMgmt.App.Views;

/// <summary>月別開発状況（要件③）。</summary>
public sealed class MonthlyView : WorkspaceView
{
    private readonly ComboBox _yearCombo = new();
    private readonly MonthlyBarChart _chart = new();
    private readonly MonthlyBarChart _hoursChart = new();
    private readonly DataGridView _monthGrid = new();
    private readonly DataGridView _categoryGrid = new();
    private readonly Label _noteLabel = new();

    private List<MonthlyStatusRow> _months = new();
    private List<CategorySummaryRow> _categories = new();
    private bool _initialized;

    public MonthlyView(AppServices services, MainForm host) : base(services, host)
    {
        BuildLayout();
    }

    public override string ViewTitle => "月別開発状況";

    public override string ViewDescription => "月ごとの起票・着手・完了・仕掛・工数と、目的別カテゴリの内訳を確認します。";

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = UiTheme.ContentBack,
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 44));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 56));

        // ---------------------------------------------------------------- 操作行
        var filterPanel = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.ContentBack };
        var filterFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Left,
            Width = 560,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = UiTheme.ContentBack,
        };
        filterFlow.Controls.Add(new Label { Text = "対象年", AutoSize = true, Margin = new Padding(2, 9, 6, 0), ForeColor = UiTheme.SubText });
        _yearCombo.DropDownStyle = ComboBoxStyle.DropDownList;
        _yearCombo.Width = 100;
        _yearCombo.Margin = new Padding(0, 4, 8, 0);
        _yearCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_initialized)
            {
                ReloadData();
            }
        };
        filterFlow.Controls.Add(_yearCombo);

        var csvButton = UiTheme.CreateButton("CSV出力", width: 96);
        csvButton.Margin = new Padding(8, 4, 4, 0);
        csvButton.Click += (_, _) => ExportCsv();
        filterFlow.Controls.Add(csvButton);

        _noteLabel.AutoSize = true;
        _noteLabel.Margin = new Padding(12, 10, 0, 0);
        _noteLabel.Font = UiTheme.FontSmall;
        _noteLabel.ForeColor = UiTheme.SubText;
        filterFlow.Controls.Add(_noteLabel);

        filterPanel.Controls.Add(filterFlow);
        root.Controls.Add(filterPanel, 0, 0);

        // ---------------------------------------------------------------- グラフ
        var chartRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = UiTheme.ContentBack };
        chartRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
        chartRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));

        var chartCard = UiTheme.CreateCard("月別の件数（起票・着手・完了と月末仕掛）");
        chartCard.Dock = DockStyle.Fill;
        _chart.Dock = DockStyle.Fill;
        chartCard.Controls.Add(_chart);
        _chart.BringToFront();
        chartRow.Controls.Add(chartCard, 0, 0);

        var hoursCard = UiTheme.CreateCard("月別の工数（予定は期間按分／実績は完了月に計上）");
        hoursCard.Dock = DockStyle.Fill;
        _hoursChart.Dock = DockStyle.Fill;
        _hoursChart.ValueUnit = "h";
        hoursCard.Controls.Add(_hoursChart);
        _hoursChart.BringToFront();
        chartRow.Controls.Add(hoursCard, 1, 0);

        root.Controls.Add(chartRow, 0, 1);

        // ---------------------------------------------------------------- 明細
        var gridRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = UiTheme.ContentBack };
        gridRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
        gridRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));

        var monthCard = UiTheme.CreateCard("月別集計");
        monthCard.Dock = DockStyle.Fill;
        UiTheme.ApplyGridStyle(_monthGrid);
        _monthGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "年月", Width = 84 });
        _monthGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "起票", Width = 54 });
        _monthGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "着手", Width = 54 });
        _monthGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "完了", Width = 54 });
        _monthGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "月末仕掛", Width = 70 });
        _monthGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "月末遅延", Width = 70 });
        _monthGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "予定工数", Width = 74 });
        _monthGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "実績工数", Width = 74 });
        _monthGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "リリース", Width = 66 });
        _monthGrid.CellFormatting += MonthGridOnCellFormatting;
        monthCard.Controls.Add(_monthGrid);
        _monthGrid.BringToFront();
        gridRow.Controls.Add(monthCard, 0, 0);

        var categoryCard = UiTheme.CreateCard("目的別カテゴリ × 月（予定開始月で分類）");
        categoryCard.Dock = DockStyle.Fill;
        UiTheme.ApplyGridStyle(_categoryGrid);
        _categoryGrid.CellPainting += CategoryGridOnCellPainting;
        categoryCard.Controls.Add(_categoryGrid);
        _categoryGrid.BringToFront();
        gridRow.Controls.Add(categoryCard, 1, 0);

        root.Controls.Add(gridRow, 0, 2);

        Controls.Add(root);
        LoadYears();
        _initialized = true;
    }

    private void LoadYears()
    {
        var years = Services.Reports.GetAvailableYears();
        _yearCombo.DataSource = years.Select(y => new ComboItem(y, $"{y}年")).ToList();
        _yearCombo.DisplayMember = nameof(ComboItem.Text);
        _yearCombo.ValueMember = nameof(ComboItem.Id);

        var currentYear = Services.Today.Year;
        _yearCombo.SelectedValue = years.Contains(currentYear) ? currentYear : years[^1];
    }

    private int SelectedYear => _yearCombo.SelectedValue is int year ? year : Services.Today.Year;

    protected override void LoadData()
    {
        var year = SelectedYear;
        var (months, categories, tasks) = Services.BuildMonthlyReport(year);
        _months = months;
        _categories = categories;

        var labels = months.Select(m => m.ShortLabel).ToList();
        _chart.SetData(labels, new[]
        {
            new MonthlyBarChart.Series("起票", Color.FromArgb(91, 155, 213), months.Select(m => (double)m.CreatedCount).ToArray()),
            new MonthlyBarChart.Series("着手", Color.FromArgb(237, 125, 49), months.Select(m => (double)m.StartedCount).ToArray()),
            new MonthlyBarChart.Series("完了", Color.FromArgb(84, 130, 53), months.Select(m => (double)m.CompletedCount).ToArray()),
            new MonthlyBarChart.Series("月末仕掛", Color.FromArgb(112, 48, 160), months.Select(m => (double)m.InProgressAtEnd).ToArray(),
                MonthlyBarChart.SeriesKind.Line),
        });

        _hoursChart.SetData(labels, new[]
        {
            new MonthlyBarChart.Series("予定工数(h)", Color.FromArgb(68, 114, 196), months.Select(m => (double)m.PlannedHours).ToArray()),
            new MonthlyBarChart.Series("実績工数(h)", Color.FromArgb(0, 138, 158), months.Select(m => (double)m.ActualHours).ToArray()),
            new MonthlyBarChart.Series("遅延件数", UiTheme.TodayLine, months.Select(m => (double)m.DelayedAtEnd).ToArray(),
                MonthlyBarChart.SeriesKind.Line),
        });

        // ---- 月別グリッド
        _monthGrid.Rows.Clear();
        foreach (var month in months)
        {
            var index = _monthGrid.Rows.Add(
                month.YearMonthLabel,
                month.CreatedCount,
                month.StartedCount,
                month.CompletedCount,
                month.IsFuture ? "－" : month.InProgressAtEnd,
                month.IsFuture ? "－" : month.DelayedAtEnd,
                $"{month.PlannedHours:0.#}",
                $"{month.ActualHours:0.#}",
                month.ReleasedAppCount == 0 ? string.Empty : month.ReleasedAppCount.ToString());
            _monthGrid.Rows[index].Tag = month;
        }

        var totalRow = _monthGrid.Rows.Add(
            "合計",
            months.Sum(m => m.CreatedCount),
            months.Sum(m => m.StartedCount),
            months.Sum(m => m.CompletedCount),
            string.Empty,
            string.Empty,
            $"{months.Sum(m => m.PlannedHours):0.#}",
            $"{months.Sum(m => m.ActualHours):0.#}",
            months.Sum(m => m.ReleasedAppCount));
        _monthGrid.Rows[totalRow].DefaultCellStyle.BackColor = Color.FromArgb(236, 240, 246);
        _monthGrid.Rows[totalRow].DefaultCellStyle.Font = UiTheme.FontBold;

        // ---- カテゴリ×月グリッド
        BuildCategoryGrid();

        var detailCount = MonthlyReportBuilder.DetailTasks(tasks).Count;
        _noteLabel.Text = $"集計対象 {detailCount} 件（アプリのサマリ行は除外）　／　基準日 {Services.Today:yyyy/MM/dd}"
                          + "　／　当月の「月末仕掛・月末遅延」は基準日時点、基準日より後の月は集計対象外（－）";
        Host.SetStatus($"月別開発状況: {year}年の集計を表示しました。");
    }

    private void BuildCategoryGrid()
    {
        _categoryGrid.Columns.Clear();
        _categoryGrid.Rows.Clear();

        _categoryGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "color", HeaderText = string.Empty, Width = 10, Resizable = DataGridViewTriState.False });
        _categoryGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "name", HeaderText = "カテゴリ", Width = 140 });
        for (var month = 1; month <= 12; month++)
        {
            _categoryGrid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = $"m{month}",
                HeaderText = $"{month}",
                Width = 32,
                DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleRight },
            });
        }

        _categoryGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "total", HeaderText = "合計", Width = 46 });
        _categoryGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "done", HeaderText = "完了率", Width = 58 });

        foreach (var category in _categories)
        {
            var values = new List<object> { string.Empty, category.CategoryName };
            for (var month = 1; month <= 12; month++)
            {
                values.Add(category.MonthlyCounts[month] == 0 ? string.Empty : category.MonthlyCounts[month]);
            }

            values.Add(category.TotalCount);
            values.Add($"{category.DoneRatio:0.#}%");

            var index = _categoryGrid.Rows.Add(values.ToArray());
            _categoryGrid.Rows[index].Tag = category;
        }
    }

    private void MonthGridOnCellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _monthGrid.Rows.Count)
        {
            return;
        }

        if (_monthGrid.Rows[e.RowIndex].Tag is not MonthlyStatusRow month)
        {
            return;
        }

        if (e.ColumnIndex >= 1)
        {
            e.CellStyle!.Alignment = DataGridViewContentAlignment.MiddleRight;
        }

        var isCurrentMonth = month.Year == Services.Today.Year && month.Month == Services.Today.Month;
        if (isCurrentMonth)
        {
            e.CellStyle!.BackColor = UiTheme.AccentLight;
            e.CellStyle.Font = UiTheme.FontBold;
        }

        if (_monthGrid.Columns[e.ColumnIndex].HeaderText == "月末遅延" && month.DelayedAtEnd > 0)
        {
            e.CellStyle!.ForeColor = UiTheme.DangerText;
        }
    }

    private void CategoryGridOnCellPainting(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex != 0 || _categoryGrid.Rows[e.RowIndex].Tag is not CategorySummaryRow row)
        {
            return;
        }

        e.PaintBackground(e.CellBounds, true);
        using var brush = new SolidBrush(UiTheme.ParseColor(row.ColorHex));
        e.Graphics!.FillRectangle(brush, e.CellBounds.X + 2, e.CellBounds.Y + 4, 6, e.CellBounds.Height - 9);
        e.Handled = true;
    }

    private void ExportCsv()
    {
        if (_months.Count == 0)
        {
            ShowInfo("出力対象がありません。");
            return;
        }

        using var dialog = new SaveFileDialog
        {
            Filter = "CSVファイル (*.csv)|*.csv",
            FileName = $"月別開発状況_{SelectedYear}_{DateTime.Now:yyyyMMdd_HHmm}.csv",
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        try
        {
            var csv = CsvExporter.BuildCsv(_months, CsvExporter.MonthlyColumns);
            CsvExporter.WriteFile(dialog.FileName, csv);
            Host.SetStatus($"CSVを出力しました: {dialog.FileName}");
        }
        catch (Exception ex)
        {
            ShowError(ex, "CSV出力に失敗しました");
        }
    }
}
