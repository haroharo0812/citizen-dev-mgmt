using CitizenDevMgmt.App.Controls;
using CitizenDevMgmt.App.Forms;
using CitizenDevMgmt.Core.Models;
using CitizenDevMgmt.Core.Services;

namespace CitizenDevMgmt.App.Views;

/// <summary>ダッシュボード（全体の概況）。</summary>
public sealed class DashboardView : WorkspaceView
{
    private readonly FlowLayoutPanel _kpiPanel = new();
    private readonly CategoryBarChart _categoryChart = new();
    private readonly CategoryBarChart _statusChart = new();
    private readonly DataGridView _attentionGrid = new();
    private readonly FlowLayoutPanel _chatList = new();
    private readonly CategoryBarChart _lifecycleChart = new();
    private readonly Label _updatedLabel = new();

    private readonly KpiTile _tileTotal = new() { Caption = "全タスク", AccentColor = UiTheme.Accent };
    private readonly KpiTile _tileInProgress = new() { Caption = "進行中", AccentColor = Color.FromArgb(68, 114, 196) };
    private readonly KpiTile _tileDelayed = new() { Caption = "遅延", AccentColor = UiTheme.DangerText };
    private readonly KpiTile _tileDue = new() { Caption = "7日以内が期限", AccentColor = Color.FromArgb(237, 125, 49) };
    private readonly KpiTile _tileCompleted = new() { Caption = "今月の完了", AccentColor = Color.FromArgb(84, 130, 53) };
    private readonly KpiTile _tileMyTask = new() { Caption = "自分の担当（未完了）", AccentColor = Color.FromArgb(112, 48, 160) };
    private readonly KpiTile _tileUnread = new() { Caption = "未読チャット", AccentColor = Color.FromArgb(0, 138, 158) };
    private readonly KpiTile _tileApps = new() { Caption = "登録アプリ", AccentColor = Color.FromArgb(70, 86, 110) };

    public DashboardView(AppServices services, MainForm host) : base(services, host)
    {
        BuildLayout();
    }

    public override string ViewTitle => "ダッシュボード";

    public override string ViewDescription => "タスク・アプリの全体状況と、対応が必要なものを確認します。";

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = UiTheme.ContentBack,
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 108));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _kpiPanel.Dock = DockStyle.Fill;
        _kpiPanel.FlowDirection = FlowDirection.LeftToRight;
        _kpiPanel.WrapContents = false;
        _kpiPanel.BackColor = UiTheme.ContentBack;
        _kpiPanel.Controls.AddRange(_tileTotal, _tileInProgress, _tileDelayed, _tileDue,
            _tileCompleted, _tileMyTask, _tileUnread, _tileApps);
        root.Controls.Add(_kpiPanel, 0, 0);

        var columns = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = UiTheme.ContentBack,
        };
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34));
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36));
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));
        root.Controls.Add(columns, 0, 1);

        // ---- 左列：カテゴリ別・状態別
        var leftColumn = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = UiTheme.ContentBack };
        leftColumn.RowStyles.Add(new RowStyle(SizeType.Percent, 58));
        leftColumn.RowStyles.Add(new RowStyle(SizeType.Percent, 42));

        var categoryCard = UiTheme.CreateCard("目的別カテゴリ別のタスク件数");
        categoryCard.Dock = DockStyle.Fill;
        _categoryChart.Dock = DockStyle.Fill;
        _categoryChart.LabelWidth = 150;
        categoryCard.Controls.Add(_categoryChart);
        _categoryChart.BringToFront();
        leftColumn.Controls.Add(categoryCard, 0, 0);

        var statusCard = UiTheme.CreateCard("状態別のタスク件数");
        statusCard.Dock = DockStyle.Fill;
        _statusChart.Dock = DockStyle.Fill;
        _statusChart.LabelWidth = 110;
        statusCard.Controls.Add(_statusChart);
        _statusChart.BringToFront();
        leftColumn.Controls.Add(statusCard, 0, 1);

        columns.Controls.Add(leftColumn, 0, 0);

        // ---- 中央列：要対応タスク
        var attentionCard = UiTheme.CreateCard("対応が必要なタスク（遅延・7日以内が期限）");
        attentionCard.Dock = DockStyle.Fill;
        UiTheme.ApplyGridStyle(_attentionGrid);
        _attentionGrid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0 && _attentionGrid.Rows[e.RowIndex].Tag is TaskItem task)
            {
                OpenTask(task);
            }
        };
        _attentionGrid.CellFormatting += AttentionGridOnCellFormatting;
        attentionCard.Controls.Add(_attentionGrid);
        _attentionGrid.BringToFront();
        columns.Controls.Add(attentionCard, 1, 0);

        // ---- 右列：チャットとアプリ状況
        var rightColumn = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = UiTheme.ContentBack };
        rightColumn.RowStyles.Add(new RowStyle(SizeType.Percent, 62));
        rightColumn.RowStyles.Add(new RowStyle(SizeType.Percent, 38));

        var chatCard = UiTheme.CreateCard("直近のチャット");
        chatCard.Dock = DockStyle.Fill;
        _chatList.Dock = DockStyle.Fill;
        _chatList.FlowDirection = FlowDirection.TopDown;
        _chatList.WrapContents = false;
        _chatList.AutoScroll = true;
        _chatList.BackColor = UiTheme.CardBack;
        chatCard.Controls.Add(_chatList);
        _chatList.BringToFront();
        rightColumn.Controls.Add(chatCard, 0, 0);

        var appCard = UiTheme.CreateCard("アプリの稼働状況");
        appCard.Dock = DockStyle.Fill;
        _lifecycleChart.Dock = DockStyle.Fill;
        _lifecycleChart.LabelWidth = 90;
        appCard.Controls.Add(_lifecycleChart);
        _lifecycleChart.BringToFront();
        rightColumn.Controls.Add(appCard, 0, 1);

        columns.Controls.Add(rightColumn, 2, 0);

        _updatedLabel.Dock = DockStyle.Bottom;
        _updatedLabel.Height = 18;
        _updatedLabel.Font = UiTheme.FontSmall;
        _updatedLabel.ForeColor = UiTheme.SubText;
        _updatedLabel.TextAlign = ContentAlignment.MiddleRight;

        Controls.Add(root);
        Controls.Add(_updatedLabel);
    }

    protected override void LoadData()
    {
        var today = Services.Today;
        var summary = Services.Reports.GetDashboardSummary(Services.CurrentUserId, today);

        _tileTotal.Value = summary.TotalTaskCount.ToString();
        _tileTotal.Note = $"完了 {summary.DoneCount}件（{summary.DoneRatio:0.#}%）";

        _tileInProgress.Value = summary.InProgressCount.ToString();
        _tileInProgress.Note = $"未着手 {summary.NotStartedCount}件 / 保留 {summary.SuspendedCount}件";

        _tileDelayed.Value = summary.DelayedCount.ToString();
        _tileDelayed.IsAlert = summary.DelayedCount > 0;
        _tileDelayed.Note = summary.DelayedCount > 0 ? "予定終了日を超過しています" : "遅延はありません";

        _tileDue.Value = summary.DueWithin7DaysCount.ToString();
        _tileDue.Note = $"本日 {today:yyyy/MM/dd} 基準";

        _tileCompleted.Value = summary.CompletedThisMonthCount.ToString();
        _tileCompleted.Note = $"今月の起票 {summary.CreatedThisMonthCount}件";

        _tileMyTask.Value = summary.MyTaskCount.ToString();
        _tileMyTask.Note = Services.RequireUser().UserName;

        _tileUnread.Value = summary.MyUnreadCommentCount.ToString();
        _tileUnread.Unit = "件";
        _tileUnread.IsAlert = summary.MyUnreadCommentCount > 0;
        _tileUnread.Note = summary.MyUnreadCommentCount > 0 ? "未読の投稿があります" : "すべて既読です";

        _tileApps.Value = summary.AppTotalCount.ToString();
        _tileApps.Note = $"本番 {summary.AppInProductionCount} / 高リスク {summary.AppHighRiskCount}";

        foreach (Control control in _kpiPanel.Controls)
        {
            control.Invalidate();
        }

        // ---- カテゴリ別
        var categories = Services.Reports.GetCategorySummary(null);
        _categoryChart.SetData(categories.Select(c => new CategoryBarChart.BarItem(
            c.CategoryName,
            c.TotalCount,
            UiTheme.ParseColor(c.ColorHex),
            $"{c.TotalCount}件")));

        // ---- 状態別
        var statusItems = new List<CategoryBarChart.BarItem>
        {
            new("未着手", summary.NotStartedCount, Color.FromArgb(158, 158, 158), $"{summary.NotStartedCount}件"),
            new("進行中", summary.InProgressCount, Color.FromArgb(68, 114, 196), $"{summary.InProgressCount}件"),
            new("完了", summary.DoneCount, Color.FromArgb(84, 130, 53), $"{summary.DoneCount}件"),
            new("保留", summary.SuspendedCount, Color.FromArgb(166, 166, 0), $"{summary.SuspendedCount}件"),
            new("中止", summary.CanceledCount, Color.FromArgb(127, 127, 127), $"{summary.CanceledCount}件"),
        };
        _statusChart.SetData(statusItems);

        // ---- 要対応タスク
        LoadAttentionTasks(today);

        // ---- 直近チャット
        LoadRecentChats();

        // ---- アプリ稼働状況
        var lifecycle = Services.Apps.GetLifecycleCounts();
        var lifecycleOrder = new[] { "PLAN", "DEV", "PILOT", "PROD", "SUSPENDED", "RETIRED" };
        var lifecycleColors = new Dictionary<string, Color>
        {
            ["PLAN"] = Color.FromArgb(158, 158, 158),
            ["DEV"] = Color.FromArgb(68, 114, 196),
            ["PILOT"] = Color.FromArgb(237, 125, 49),
            ["PROD"] = Color.FromArgb(84, 130, 53),
            ["SUSPENDED"] = Color.FromArgb(166, 166, 0),
            ["RETIRED"] = Color.FromArgb(127, 127, 127),
        };
        _lifecycleChart.SetData(lifecycleOrder.Select(code =>
        {
            var count = lifecycle.FirstOrDefault(l => l.LifecycleStatus == code)?.Count ?? 0;
            return new CategoryBarChart.BarItem(EnumMap.ToLifecycleName(code), count,
                lifecycleColors[code], $"{count}件");
        }));

        _updatedLabel.Text = $"最終更新 {DateTime.Now:yyyy/MM/dd HH:mm:ss}　／　基準日 {today:yyyy/MM/dd}";
    }

    private void LoadAttentionTasks(DateTime today)
    {
        var condition = new TaskSearchCondition
        {
            ExcludeClosed = true,
            PlannedTo = today.AddDays(7),
            ExcludeParents = true,
        };
        var tasks = Services.Tasks.Search(condition, Services.CurrentUserId)
            .Where(t => t.PlannedEndDate.HasValue && t.PlannedEndDate.Value.Date <= today.AddDays(7))
            .OrderByDescending(t => t.DelayDays)
            .ThenBy(t => t.PlannedEndDate)
            .Take(60)
            .ToList();

        _attentionGrid.SuspendLayout();
        _attentionGrid.Rows.Clear();
        if (_attentionGrid.Columns.Count == 0)
        {
            _attentionGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "code", HeaderText = "コード", Width = 96 });
            _attentionGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "title", HeaderText = "件名", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
            _attentionGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "assignee", HeaderText = "担当", Width = 80 });
            _attentionGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "due", HeaderText = "予定終了", Width = 86 });
            _attentionGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "state", HeaderText = "状況", Width = 96 });
        }

        foreach (var task in tasks)
        {
            var state = task.DelayDays > 0 ? $"{task.DelayDays}日遅延" : $"あと{(task.PlannedEndDate!.Value.Date - today).Days}日";
            var index = _attentionGrid.Rows.Add(task.TaskCode, task.Title, task.AssigneeName,
                task.PlannedEndDate?.ToString("MM/dd") ?? string.Empty, state);
            _attentionGrid.Rows[index].Tag = task;
        }

        _attentionGrid.ResumeLayout();

        if (tasks.Count == 0)
        {
            _attentionGrid.Rows.Add("－", "対応が必要なタスクはありません。", string.Empty, string.Empty, string.Empty);
        }
    }

    private void AttentionGridOnCellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || _attentionGrid.Rows[e.RowIndex].Tag is not TaskItem task)
        {
            return;
        }

        if (task.DelayDays > 0)
        {
            e.CellStyle!.ForeColor = UiTheme.DangerText;
            if (_attentionGrid.Columns[e.ColumnIndex].Name == "state")
            {
                e.CellStyle.Font = UiTheme.FontBold;
            }
        }
    }

    private void LoadRecentChats()
    {
        _chatList.SuspendLayout();
        _chatList.Controls.Clear();

        var recent = Services.Comments.GetRecent(12);
        if (recent.Count == 0)
        {
            _chatList.Controls.Add(new Label
            {
                Text = "投稿はまだありません。",
                AutoSize = true,
                ForeColor = UiTheme.SubText,
                Margin = new Padding(4, 8, 4, 4),
            });
        }

        foreach (var (comment, taskCode, taskTitle) in recent)
        {
            var panel = new Panel
            {
                Width = Math.Max(200, _chatList.ClientSize.Width - 26),
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(2, 2, 2, 6),
                Padding = new Padding(8, 5, 8, 7),
                BackColor = comment.IsSystem ? Color.FromArgb(252, 248, 232) : Color.FromArgb(247, 249, 252),
                Cursor = Cursors.Hand,
            };

            var head = new Label
            {
                Text = $"{taskCode}　{taskTitle}",
                Font = UiTheme.FontSmall,
                ForeColor = UiTheme.Accent,
                AutoSize = true,
                MaximumSize = new Size(panel.Width - 20, 0),
                Location = new Point(8, 5),
            };
            var body = new Label
            {
                Text = $"{comment.UserName}： {Shorten(comment.Body, 70)}",
                Font = UiTheme.FontSmall,
                ForeColor = Color.FromArgb(50, 60, 76),
                AutoSize = true,
                MaximumSize = new Size(panel.Width - 20, 0),
                Location = new Point(8, 22),
            };
            var time = new Label
            {
                Text = comment.PostedAt.ToString("MM/dd HH:mm"),
                Font = UiTheme.FontSmall,
                ForeColor = UiTheme.SubText,
                AutoSize = true,
                Location = new Point(8, 40),
            };

            panel.Controls.AddRange(head, body, time);

            var capturedTaskId = comment.TaskId;
            void OpenHandler(object? sender, EventArgs args) => OpenTaskById(capturedTaskId);
            panel.Click += OpenHandler;
            foreach (Control child in panel.Controls)
            {
                child.Click += OpenHandler;
                child.Cursor = Cursors.Hand;
            }

            _chatList.Controls.Add(panel);
        }

        _chatList.ResumeLayout();
    }

    private static string Shorten(string text, int maxLength)
    {
        var single = text.Replace("\r", string.Empty).Replace("\n", " ");
        return single.Length <= maxLength ? single : single[..maxLength] + "…";
    }

    private void OpenTaskById(int taskId)
    {
        var task = Services.Tasks.GetById(taskId, Services.CurrentUserId);
        if (task is not null)
        {
            OpenTask(task);
        }
    }

    private void OpenTask(TaskItem task)
    {
        using var form = new TaskEditForm(Services, task.TaskId);
        if (form.ShowDialog(this) == DialogResult.OK || form.DataChanged)
        {
            NotifyDataChanged();
            ReloadData();
        }
    }
}
