using CitizenDevMgmt.App.Forms;
using CitizenDevMgmt.Core.Models;
using CitizenDevMgmt.Core.Services;

namespace CitizenDevMgmt.App.Views;

/// <summary>市民開発アプリの台帳。</summary>
public sealed class AppLedgerView : WorkspaceView
{
    private readonly TextBox _keywordBox = new();
    private readonly ComboBox _departmentCombo = new();
    private readonly ComboBox _categoryCombo = new();
    private readonly ComboBox _lifecycleCombo = new();
    private readonly CheckBox _includeInactiveCheck = new();
    private readonly DataGridView _grid = new();
    private readonly Label _countLabel = new();

    private List<AppItem> _apps = new();
    private bool _initialized;

    public AppLedgerView(AppServices services, MainForm host) : base(services, host)
    {
        BuildLayout();
    }

    public override string ViewTitle => "アプリ台帳";

    public override string ViewDescription => "現場で作られた市民開発アプリの一覧です。棚卸期限や高リスクのアプリを把握します。";

    private void BuildLayout()
    {
        var card = UiTheme.CreateCard();
        card.Dock = DockStyle.Fill;
        card.Padding = new Padding(10);

        var filterPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 42,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = UiTheme.CardBack,
        };

        _keywordBox.Width = 200;
        _keywordBox.PlaceholderText = "アプリ名・コード・説明";
        _keywordBox.Margin = new Padding(0, 4, 8, 0);
        _keywordBox.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                ReloadData();
            }
        };

        filterPanel.Controls.Add(CreateLabel("キーワード"));
        filterPanel.Controls.Add(_keywordBox);
        filterPanel.Controls.Add(CreateLabel("所管部署"));
        filterPanel.Controls.Add(Configure(_departmentCombo, 150));
        filterPanel.Controls.Add(CreateLabel("カテゴリ"));
        filterPanel.Controls.Add(Configure(_categoryCombo, 160));
        filterPanel.Controls.Add(CreateLabel("稼働状態"));
        filterPanel.Controls.Add(Configure(_lifecycleCombo, 110));

        _includeInactiveCheck.Text = "無効なアプリも表示";
        _includeInactiveCheck.AutoSize = true;
        _includeInactiveCheck.Margin = new Padding(12, 9, 4, 0);
        _includeInactiveCheck.CheckedChanged += (_, _) =>
        {
            if (_initialized)
            {
                ReloadData();
            }
        };
        filterPanel.Controls.Add(_includeInactiveCheck);

        var searchButton = UiTheme.CreateButton("検索", primary: true, width: 80);
        searchButton.Margin = new Padding(12, 4, 4, 0);
        searchButton.Click += (_, _) => ReloadData();
        filterPanel.Controls.Add(searchButton);

        var commandPanel = new Panel { Dock = DockStyle.Top, Height = 42, BackColor = UiTheme.CardBack };
        var newButton = UiTheme.CreateButton("新規登録", primary: true, width: 100);
        newButton.Dock = DockStyle.Left;
        newButton.Click += (_, _) => OpenApp(0);
        var editButton = UiTheme.CreateButton("編集", width: 84);
        editButton.Dock = DockStyle.Left;
        editButton.Click += (_, _) => OpenSelected();
        var taskButton = UiTheme.CreateButton("タスクを追加", width: 112);
        taskButton.Dock = DockStyle.Left;
        taskButton.Click += (_, _) => AddTaskForSelected();
        var csvButton = UiTheme.CreateButton("CSV出力", width: 96);
        csvButton.Dock = DockStyle.Right;
        csvButton.Click += (_, _) => ExportCsv();

        _countLabel.Dock = DockStyle.Fill;
        _countLabel.TextAlign = ContentAlignment.MiddleRight;
        _countLabel.ForeColor = UiTheme.SubText;
        _countLabel.Padding = new Padding(0, 0, 12, 0);

        commandPanel.Controls.Add(_countLabel);
        commandPanel.Controls.Add(csvButton);
        commandPanel.Controls.Add(taskButton);
        commandPanel.Controls.Add(editButton);
        commandPanel.Controls.Add(newButton);

        UiTheme.ApplyGridStyle(_grid);
        _grid.RowTemplate.Height = 28;
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "code", HeaderText = "コード", Width = 84 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "name", HeaderText = "アプリ名", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, FillWeight = 160 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "department", HeaderText = "所管部署", Width = 120 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "platform", HeaderText = "プラットフォーム", Width = 180 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "category", HeaderText = "目的別カテゴリ", Width = 140 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "lifecycle", HeaderText = "稼働状態", Width = 78 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "risk", HeaderText = "リスク", Width = 56 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "users", HeaderText = "利用者", Width = 60 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "owner", HeaderText = "業務オーナー", Width = 96 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "developer", HeaderText = "開発担当", Width = 96 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "tasks", HeaderText = "タスク", Width = 74 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "review", HeaderText = "次回棚卸", Width = 86 });
        _grid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0)
            {
                OpenSelected();
            }
        };
        _grid.CellFormatting += GridOnCellFormatting;

        card.Controls.Add(_grid);
        card.Controls.Add(commandPanel);
        card.Controls.Add(filterPanel);
        Controls.Add(card);

        LoadFilterMasters();
        _initialized = true;
    }

    private static Label CreateLabel(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Margin = new Padding(8, 9, 4, 0),
        ForeColor = UiTheme.SubText,
    };

    private static ComboBox Configure(ComboBox combo, int width)
    {
        combo.DropDownStyle = ComboBoxStyle.DropDownList;
        combo.Width = width;
        combo.Margin = new Padding(0, 4, 4, 0);
        return combo;
    }

    private void LoadFilterMasters()
    {
        var departments = new List<ComboItem> { new(0, "（すべて）") };
        departments.AddRange(Services.Departments.Select(d => new ComboItem(d.DepartmentId, d.DepartmentName)));
        Bind(_departmentCombo, departments);

        var categories = new List<ComboItem> { new(0, "（すべて）") };
        categories.AddRange(Services.Categories.Select(c => new ComboItem(c.CategoryId, c.CategoryName)));
        Bind(_categoryCombo, categories);

        var lifecycles = new List<ComboItem> { new(0, "（すべて）") };
        var codes = new[] { "PLAN", "DEV", "PILOT", "PROD", "SUSPENDED", "RETIRED" };
        for (var i = 0; i < codes.Length; i++)
        {
            lifecycles.Add(new ComboItem(i + 1, EnumMap.ToLifecycleName(codes[i])));
        }

        Bind(_lifecycleCombo, lifecycles);

        foreach (var combo in new[] { _departmentCombo, _categoryCombo, _lifecycleCombo })
        {
            combo.SelectedIndexChanged += (_, _) =>
            {
                if (_initialized)
                {
                    ReloadData();
                }
            };
        }
    }

    private static void Bind(ComboBox combo, List<ComboItem> items)
    {
        combo.DataSource = items;
        combo.DisplayMember = nameof(ComboItem.Text);
        combo.ValueMember = nameof(ComboItem.Id);
        combo.SelectedIndex = 0;
    }

    protected override void LoadData()
    {
        var lifecycleIndex = _lifecycleCombo.SelectedValue is int value ? value : 0;
        var lifecycleCode = lifecycleIndex == 0
            ? null
            : new[] { "PLAN", "DEV", "PILOT", "PROD", "SUSPENDED", "RETIRED" }[lifecycleIndex - 1];

        _apps = Services.Apps.Search(
            _keywordBox.Text,
            SelectedId(_departmentCombo),
            SelectedId(_categoryCombo),
            lifecycleCode,
            _includeInactiveCheck.Checked);

        _grid.Rows.Clear();
        foreach (var app in _apps)
        {
            var index = _grid.Rows.Add(
                app.AppCode,
                app.AppName,
                app.DepartmentName,
                app.PlatformName,
                app.CategoryName,
                app.LifecycleName,
                app.RiskName,
                app.UserCount == 0 ? string.Empty : $"{app.UserCount}名",
                app.OwnerName,
                app.DeveloperName,
                $"{app.DoneTaskCount}/{app.TaskCount}",
                app.NextReviewOn?.ToString("yyyy/MM/dd") ?? string.Empty);
            _grid.Rows[index].Tag = app;
        }

        var overdue = _apps.Count(a => a.IsReviewOverdue(Services.Today));
        var highRisk = _apps.Count(a => a.RiskLevel == "HIGH");
        _countLabel.Text = $"該当 {_apps.Count} 件　／　棚卸期限超過 {overdue} 件　／　高リスク {highRisk} 件";
        Host.SetStatus($"アプリ台帳: {_apps.Count}件を表示しました。");
    }

    private void GridOnCellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || _grid.Rows[e.RowIndex].Tag is not AppItem app)
        {
            return;
        }

        var columnName = _grid.Columns[e.ColumnIndex].Name;
        if (columnName == "risk" && app.RiskLevel == "HIGH")
        {
            e.CellStyle!.ForeColor = UiTheme.DangerText;
            e.CellStyle.Font = UiTheme.FontBold;
        }

        if (columnName == "review" && app.IsReviewOverdue(Services.Today))
        {
            e.CellStyle!.ForeColor = UiTheme.DangerText;
        }

        if (!app.IsActive)
        {
            e.CellStyle!.ForeColor = UiTheme.SubText;
        }
    }

    private static int? SelectedId(ComboBox combo)
    {
        var value = combo.SelectedValue is int id ? id : 0;
        return value == 0 ? null : value;
    }

    private void OpenSelected()
    {
        if (_grid.CurrentRow?.Tag is AppItem app)
        {
            OpenApp(app.AppId);
        }
    }

    private void OpenApp(int appId)
    {
        using var form = new AppEditForm(Services, appId);
        if (form.ShowDialog(this) == DialogResult.OK)
        {
            NotifyDataChanged();
            ReloadData();
        }
    }

    private void AddTaskForSelected()
    {
        if (_grid.CurrentRow?.Tag is not AppItem app)
        {
            ShowInfo("アプリを選択してください。");
            return;
        }

        using var form = new TaskEditForm(Services, 0, app.AppId);
        form.ShowDialog(this);
        if (form.DataChanged)
        {
            NotifyDataChanged();
            ReloadData();
        }
    }

    private void ExportCsv()
    {
        if (_apps.Count == 0)
        {
            ShowInfo("出力対象がありません。");
            return;
        }

        using var dialog = new SaveFileDialog
        {
            Filter = "CSVファイル (*.csv)|*.csv",
            FileName = $"アプリ台帳_{DateTime.Now:yyyyMMdd_HHmm}.csv",
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        try
        {
            CsvExporter.WriteFile(dialog.FileName, CsvExporter.BuildCsv(_apps, CsvExporter.AppColumns));
            Host.SetStatus($"CSVを出力しました: {dialog.FileName}");
        }
        catch (Exception ex)
        {
            ShowError(ex, "CSV出力に失敗しました");
        }
    }
}
