using CitizenDevMgmt.App.Forms;
using CitizenDevMgmt.Core.Models;
using CitizenDevMgmt.Core.Services;

namespace CitizenDevMgmt.App.Views;

/// <summary>タスク一覧（要件①）。目的別カテゴリなどで絞り込み、詳細画面を開く。</summary>
public sealed class TaskListView : WorkspaceView
{
    private readonly TextBox _keywordBox = new();
    private readonly ComboBox _categoryCombo = new();
    private readonly ComboBox _statusCombo = new();
    private readonly ComboBox _assigneeCombo = new();
    private readonly ComboBox _appCombo = new();
    private readonly ComboBox _priorityCombo = new();
    private readonly CheckBox _excludeClosedCheck = new();
    private readonly CheckBox _onlyDelayedCheck = new();
    private readonly CheckBox _onlyMineCheck = new();
    private readonly DataGridView _grid = new();
    private readonly Label _countLabel = new();
    private readonly Label _categoryLegend = new();

    private List<TaskItem> _tasks = new();

    public TaskListView(AppServices services, MainForm host) : base(services, host)
    {
        BuildLayout();
    }

    public override string ViewTitle => "タスク一覧・詳細";

    public override string ViewDescription => "目的別カテゴリ・状態・担当者で絞り込み、行をダブルクリックすると詳細とチャットを開きます。";

    private void BuildLayout()
    {
        var card = UiTheme.CreateCard();
        card.Dock = DockStyle.Fill;
        card.Padding = new Padding(10);

        // ---------------------------------------------------------------- 絞り込み
        var filterPanel = new Panel { Dock = DockStyle.Top, Height = 84, BackColor = UiTheme.CardBack };

        var line1 = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 40,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(0, 4, 0, 0),
        };
        _keywordBox.Width = 200;
        _keywordBox.PlaceholderText = "キーワード（件名・コード・担当）";
        _keywordBox.Margin = new Padding(0, 4, 8, 0);
        _keywordBox.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                ReloadData();
            }
        };

        line1.Controls.Add(CreateLabel("キーワード"));
        line1.Controls.Add(_keywordBox);
        line1.Controls.Add(CreateLabel("カテゴリ"));
        line1.Controls.Add(ConfigureCombo(_categoryCombo, 170));
        line1.Controls.Add(CreateLabel("状態"));
        line1.Controls.Add(ConfigureCombo(_statusCombo, 120));
        line1.Controls.Add(CreateLabel("担当者"));
        line1.Controls.Add(ConfigureCombo(_assigneeCombo, 150));
        line1.Controls.Add(CreateLabel("優先度"));
        line1.Controls.Add(ConfigureCombo(_priorityCombo, 80));

        var line2 = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 40,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
        };
        line2.Controls.Add(CreateLabel("対象アプリ"));
        line2.Controls.Add(ConfigureCombo(_appCombo, 260));

        _excludeClosedCheck.Text = "完了・中止を除く";
        _excludeClosedCheck.AutoSize = true;
        _excludeClosedCheck.Margin = new Padding(12, 9, 6, 0);
        _excludeClosedCheck.CheckedChanged += (_, _) => ReloadData();

        _onlyDelayedCheck.Text = "遅延のみ";
        _onlyDelayedCheck.AutoSize = true;
        _onlyDelayedCheck.Margin = new Padding(8, 9, 6, 0);
        _onlyDelayedCheck.CheckedChanged += (_, _) => ReloadData();

        _onlyMineCheck.Text = "自分の担当のみ";
        _onlyMineCheck.AutoSize = true;
        _onlyMineCheck.Margin = new Padding(8, 9, 6, 0);
        _onlyMineCheck.CheckedChanged += (_, _) => ReloadData();

        line2.Controls.Add(_excludeClosedCheck);
        line2.Controls.Add(_onlyDelayedCheck);
        line2.Controls.Add(_onlyMineCheck);

        var searchButton = UiTheme.CreateButton("検索", primary: true, width: 80);
        searchButton.Margin = new Padding(14, 4, 4, 0);
        searchButton.Click += (_, _) => ReloadData();
        var clearButton = UiTheme.CreateButton("条件クリア", width: 96);
        clearButton.Margin = new Padding(4, 4, 4, 0);
        clearButton.Click += (_, _) => ClearFilters();

        line2.Controls.Add(searchButton);
        line2.Controls.Add(clearButton);

        filterPanel.Controls.Add(line2);
        filterPanel.Controls.Add(line1);

        // ---------------------------------------------------------------- 操作ボタン
        var commandPanel = new Panel { Dock = DockStyle.Top, Height = 42, BackColor = UiTheme.CardBack };
        var newButton = UiTheme.CreateButton("新規登録", primary: true, width: 100);
        newButton.Dock = DockStyle.Left;
        newButton.Click += (_, _) => OpenTask(0);
        var editButton = UiTheme.CreateButton("詳細・編集", width: 100);
        editButton.Dock = DockStyle.Left;
        editButton.Click += (_, _) => OpenSelected();
        var deleteButton = UiTheme.CreateButton("削除", width: 80);
        deleteButton.Dock = DockStyle.Left;
        deleteButton.Click += (_, _) => DeleteSelected();
        var csvButton = UiTheme.CreateButton("CSV出力", width: 96);
        csvButton.Dock = DockStyle.Right;
        csvButton.Click += (_, _) => ExportCsv();

        _countLabel.Dock = DockStyle.Fill;
        _countLabel.TextAlign = ContentAlignment.MiddleRight;
        _countLabel.Font = UiTheme.FontNormal;
        _countLabel.ForeColor = UiTheme.SubText;
        _countLabel.Padding = new Padding(0, 0, 12, 0);

        commandPanel.Controls.Add(_countLabel);
        commandPanel.Controls.Add(csvButton);
        commandPanel.Controls.Add(deleteButton);
        commandPanel.Controls.Add(editButton);
        commandPanel.Controls.Add(newButton);

        // ---------------------------------------------------------------- 一覧
        UiTheme.ApplyGridStyle(_grid);
        _grid.RowTemplate.Height = 28;
        _grid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0)
            {
                OpenSelected();
            }
        };
        _grid.CellPainting += GridOnCellPainting;
        _grid.CellFormatting += GridOnCellFormatting;
        BuildColumns();

        _categoryLegend.Dock = DockStyle.Bottom;
        _categoryLegend.Height = 22;
        _categoryLegend.Font = UiTheme.FontSmall;
        _categoryLegend.ForeColor = UiTheme.SubText;
        _categoryLegend.TextAlign = ContentAlignment.MiddleLeft;
        _categoryLegend.Text = "行の左端の色は目的別カテゴリ、● は未読チャットがあることを示します。";

        card.Controls.Add(_grid);
        card.Controls.Add(_categoryLegend);
        card.Controls.Add(commandPanel);
        card.Controls.Add(filterPanel);

        Controls.Add(card);

        LoadFilterMasters();
    }

    private static Label CreateLabel(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Margin = new Padding(10, 9, 4, 0),
        ForeColor = UiTheme.SubText,
    };

    private static ComboBox ConfigureCombo(ComboBox combo, int width)
    {
        combo.DropDownStyle = ComboBoxStyle.DropDownList;
        combo.Width = width;
        combo.Margin = new Padding(0, 4, 4, 0);
        combo.Font = UiTheme.FontNormal;
        return combo;
    }

    private void BuildColumns()
    {
        _grid.Columns.Clear();
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "category", HeaderText = string.Empty, Width = 8, Resizable = DataGridViewTriState.False });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "code", HeaderText = "コード", Width = 100 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "title", HeaderText = "件名", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, FillWeight = 190 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "categoryName", HeaderText = "目的別カテゴリ", Width = 150 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "app", HeaderText = "対象アプリ", Width = 150 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "status", HeaderText = "状態", Width = 96 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "priority", HeaderText = "優先", Width = 48 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "assignee", HeaderText = "担当者", Width = 92 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "plan", HeaderText = "予定期間", Width = 150 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "progress", HeaderText = "進捗", Width = 70 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "hours", HeaderText = "工数(予/実)", Width = 96 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "delay", HeaderText = "遅延", Width = 58 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "chat", HeaderText = "チャット", Width = 82 });
    }

    private void LoadFilterMasters()
    {
        var categories = new List<ComboItem> { new(0, "（すべて）") };
        categories.AddRange(Services.Categories.Select(c => new ComboItem(c.CategoryId, c.CategoryName)));
        BindCombo(_categoryCombo, categories);

        var statuses = new List<ComboItem> { new(0, "（すべて）") };
        statuses.AddRange(Services.Statuses.Select(s => new ComboItem(s.StatusId, s.StatusName)));
        BindCombo(_statusCombo, statuses);

        var users = new List<ComboItem> { new(0, "（すべて）") };
        users.AddRange(Services.Users.Select(u => new ComboItem(u.UserId, u.UserName)));
        BindCombo(_assigneeCombo, users);

        var apps = new List<ComboItem> { new(0, "（すべて）") };
        apps.AddRange(Services.Apps.GetAll().Select(a => new ComboItem(a.AppId, $"{a.AppCode}　{a.AppName}")));
        BindCombo(_appCombo, apps);

        BindCombo(_priorityCombo, new List<ComboItem> { new(0, "（すべて）"), new(1, "高"), new(2, "中"), new(3, "低") });

        foreach (var combo in new[] { _categoryCombo, _statusCombo, _assigneeCombo, _appCombo, _priorityCombo })
        {
            combo.SelectedIndexChanged += (_, _) => ReloadData();
        }
    }

    private static void BindCombo(ComboBox combo, List<ComboItem> items)
    {
        combo.DataSource = items;
        combo.DisplayMember = nameof(ComboItem.Text);
        combo.ValueMember = nameof(ComboItem.Id);
        combo.SelectedIndex = 0;
    }

    private void ClearFilters()
    {
        _keywordBox.Clear();
        foreach (var combo in new[] { _categoryCombo, _statusCombo, _assigneeCombo, _appCombo, _priorityCombo })
        {
            combo.SelectedIndex = 0;
        }

        _excludeClosedCheck.Checked = false;
        _onlyDelayedCheck.Checked = false;
        _onlyMineCheck.Checked = false;
        ReloadData();
    }

    private TaskSearchCondition BuildCondition() => new()
    {
        Keyword = string.IsNullOrWhiteSpace(_keywordBox.Text) ? null : _keywordBox.Text.Trim(),
        CategoryId = SelectedId(_categoryCombo),
        StatusId = SelectedId(_statusCombo),
        AssigneeUserId = _onlyMineCheck.Checked ? Services.CurrentUserId : SelectedId(_assigneeCombo),
        AppId = SelectedId(_appCombo),
        Priority = SelectedId(_priorityCombo),
        ExcludeClosed = _excludeClosedCheck.Checked,
        OnlyDelayed = _onlyDelayedCheck.Checked,
    };

    private static int? SelectedId(ComboBox combo)
    {
        var value = combo.SelectedValue is int id ? id : 0;
        return value == 0 ? null : value;
    }

    protected override void LoadData()
    {
        _tasks = Services.Tasks.Search(BuildCondition(), Services.CurrentUserId);

        _grid.SuspendLayout();
        _grid.Rows.Clear();

        foreach (var task in _tasks)
        {
            var plan = task.PlannedStartDate.HasValue && task.PlannedEndDate.HasValue
                ? $"{task.PlannedStartDate:yyyy/MM/dd} ～ {task.PlannedEndDate:MM/dd}"
                : "－";
            var chat = task.CommentCount == 0
                ? "－"
                : task.UnreadCommentCount > 0 ? $"● {task.CommentCount}（未読{task.UnreadCommentCount}）" : $"{task.CommentCount}";

            var index = _grid.Rows.Add(
                string.Empty,
                task.TaskCode,
                task.DisplayTitle,
                task.CategoryName,
                string.IsNullOrEmpty(task.AppCode) ? "（アプリ横断）" : task.AppName,
                task.StatusName,
                task.PriorityName,
                task.AssigneeName,
                plan,
                $"{task.ProgressRate}%",
                $"{task.EstimateHours:0.#} / {task.ActualHours:0.#}",
                task.DelayDays > 0 ? $"{task.DelayDays}日" : string.Empty,
                chat);
            _grid.Rows[index].Tag = task;
        }

        _grid.ResumeLayout();

        var delayed = _tasks.Count(t => t.DelayDays > 0);
        var unread = _tasks.Sum(t => t.UnreadCommentCount);
        _countLabel.Text = $"該当 {_tasks.Count} 件　／　遅延 {delayed} 件　／　未読チャット {unread} 件";
        Host.SetStatus($"タスク一覧: {_tasks.Count}件を表示しました。");
    }

    private void GridOnCellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || _grid.Rows[e.RowIndex].Tag is not TaskItem task)
        {
            return;
        }

        var columnName = _grid.Columns[e.ColumnIndex].Name;
        switch (columnName)
        {
            case "delay" when task.DelayDays > 0:
                e.CellStyle!.ForeColor = UiTheme.DangerText;
                e.CellStyle.Font = UiTheme.FontBold;
                break;
            case "title" when task.IsParent:
                e.CellStyle!.Font = UiTheme.FontBold;
                break;
            case "chat" when task.UnreadCommentCount > 0:
                e.CellStyle!.ForeColor = UiTheme.DangerText;
                break;
            case "progress":
                e.CellStyle!.Alignment = DataGridViewContentAlignment.MiddleRight;
                break;
        }

        if (task.Kind == StatusKind.Canceled)
        {
            e.CellStyle!.ForeColor = UiTheme.SubText;
        }
    }

    private void GridOnCellPainting(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0)
        {
            return;
        }

        var columnName = _grid.Columns[e.ColumnIndex].Name;
        if (_grid.Rows[e.RowIndex].Tag is not TaskItem task)
        {
            return;
        }

        if (columnName == "category")
        {
            e.PaintBackground(e.CellBounds, true);
            using var brush = new SolidBrush(UiTheme.ParseColor(task.CategoryColor));
            e.Graphics!.FillRectangle(brush, e.CellBounds.X + 1, e.CellBounds.Y + 3, 5, e.CellBounds.Height - 7);
            e.Handled = true;
        }
        else if (columnName == "status")
        {
            e.PaintBackground(e.CellBounds, true);
            UiTheme.DrawBadge(e.Graphics!, e.CellBounds, task.StatusName, UiTheme.ParseColor(task.StatusColor));
            e.Handled = true;
        }
    }

    private void OpenSelected()
    {
        if (_grid.CurrentRow?.Tag is TaskItem task)
        {
            OpenTask(task.TaskId);
        }
    }

    private void OpenTask(int taskId)
    {
        var defaultAppId = SelectedId(_appCombo);
        using var form = new TaskEditForm(Services, taskId, taskId == 0 ? defaultAppId : null);
        form.ShowDialog(this);
        if (form.DataChanged)
        {
            NotifyDataChanged();
            ReloadData();
        }
    }

    private void DeleteSelected()
    {
        if (_grid.CurrentRow?.Tag is not TaskItem task)
        {
            return;
        }

        if (!Confirm($"タスク「{task.Title}」を削除します。よろしいですか？"))
        {
            return;
        }

        var result = Services.Tasks.Delete(task.TaskId, Services.RequireUser());
        if (!result.Success)
        {
            ShowInfo(result.Message, "削除できません");
            return;
        }

        NotifyDataChanged();
        ReloadData();
        Host.SetStatus(result.Message);
    }

    private void ExportCsv()
    {
        if (_tasks.Count == 0)
        {
            ShowInfo("出力対象がありません。");
            return;
        }

        using var dialog = new SaveFileDialog
        {
            Filter = "CSVファイル (*.csv)|*.csv",
            FileName = $"タスク一覧_{DateTime.Now:yyyyMMdd_HHmm}.csv",
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        try
        {
            CsvExporter.WriteFile(dialog.FileName, CsvExporter.BuildCsv(_tasks, CsvExporter.TaskColumns));
            Host.SetStatus($"CSVを出力しました: {dialog.FileName}");
        }
        catch (Exception ex)
        {
            ShowError(ex, "CSV出力に失敗しました");
        }
    }
}
