using CitizenDevMgmt.App.Controls;
using CitizenDevMgmt.App.Forms;
using CitizenDevMgmt.Core.Models;
using CitizenDevMgmt.Core.Services;

namespace CitizenDevMgmt.App.Views;

/// <summary>ガントチャート画面（要件②）。</summary>
public sealed class GanttView : WorkspaceView
{
    private readonly GanttChartControl _chart = new();
    private readonly ComboBox _appCombo = new();
    private readonly ComboBox _categoryCombo = new();
    private readonly ComboBox _assigneeCombo = new();
    private readonly CheckBox _excludeClosedCheck = new();
    private readonly RadioButton _dayRadio = new() { Text = "日", AutoSize = true };
    private readonly RadioButton _weekRadio = new() { Text = "週", AutoSize = true, Checked = true };
    private readonly RadioButton _monthRadio = new() { Text = "月", AutoSize = true };
    private readonly Label _summaryLabel = new();
    private readonly Label _issueLabel = new();

    private bool _initialized;

    public GanttView(AppServices services, MainForm host) : base(services, host)
    {
        BuildLayout();
    }

    public override string ViewTitle => "ガントチャート";

    public override string ViewDescription => "予定期間・進捗・依存関係を時系列で表示します。行をダブルクリックすると詳細を開きます。";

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

        filterPanel.Controls.Add(CreateLabel("対象アプリ"));
        filterPanel.Controls.Add(Configure(_appCombo, 240));
        filterPanel.Controls.Add(CreateLabel("カテゴリ"));
        filterPanel.Controls.Add(Configure(_categoryCombo, 160));
        filterPanel.Controls.Add(CreateLabel("担当者"));
        filterPanel.Controls.Add(Configure(_assigneeCombo, 130));

        _excludeClosedCheck.Text = "完了・中止を除く";
        _excludeClosedCheck.AutoSize = true;
        _excludeClosedCheck.Checked = true;
        _excludeClosedCheck.Margin = new Padding(12, 9, 8, 0);
        _excludeClosedCheck.CheckedChanged += (_, _) => ReloadIfReady();
        filterPanel.Controls.Add(_excludeClosedCheck);

        var scalePanel = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = new Padding(16, 6, 0, 0),
        };
        scalePanel.Controls.Add(new Label { Text = "表示単位", AutoSize = true, Margin = new Padding(0, 4, 6, 0), ForeColor = UiTheme.SubText });
        foreach (var radio in new[] { _dayRadio, _weekRadio, _monthRadio })
        {
            radio.Margin = new Padding(4, 3, 6, 0);
            radio.CheckedChanged += (_, _) =>
            {
                if (((RadioButton)radio).Checked)
                {
                    ReloadIfReady();
                }
            };
            scalePanel.Controls.Add(radio);
        }

        filterPanel.Controls.Add(scalePanel);

        var todayButton = UiTheme.CreateButton("本日へ移動", width: 110);
        todayButton.Margin = new Padding(16, 4, 4, 0);
        todayButton.Click += (_, _) => _chart.ScrollToToday();
        filterPanel.Controls.Add(todayButton);

        var openButton = UiTheme.CreateButton("詳細を開く", width: 104);
        openButton.Margin = new Padding(4, 4, 4, 0);
        openButton.Click += (_, _) =>
        {
            if (_chart.SelectedTask is { } task)
            {
                OpenTask(task);
            }
        };
        filterPanel.Controls.Add(openButton);

        // ---------------------------------------------------------------- 凡例・サマリ
        var footer = new Panel { Dock = DockStyle.Bottom, Height = 46, BackColor = UiTheme.CardBack };
        _summaryLabel.Dock = DockStyle.Top;
        _summaryLabel.Height = 22;
        _summaryLabel.Font = UiTheme.FontNormal;
        _summaryLabel.ForeColor = Color.FromArgb(50, 60, 76);
        _summaryLabel.TextAlign = ContentAlignment.MiddleLeft;

        _issueLabel.Dock = DockStyle.Top;
        _issueLabel.Height = 22;
        _issueLabel.Font = UiTheme.FontSmall;
        _issueLabel.ForeColor = UiTheme.SubText;
        _issueLabel.TextAlign = ContentAlignment.MiddleLeft;
        _issueLabel.Text = "バーの色は目的別カテゴリ、濃い部分が進捗、下の細い線が実績期間、赤枠は遅延、◆はマイルストーンです。";

        footer.Controls.Add(_issueLabel);
        footer.Controls.Add(_summaryLabel);

        _chart.Dock = DockStyle.Fill;
        _chart.TaskActivated += (_, task) => OpenTask(task);
        _chart.TaskSelected += (_, task) => Host.SetStatus($"{task.TaskCode} {task.Title}（{task.StatusName} / 進捗 {task.ProgressRate}%）");

        card.Controls.Add(_chart);
        card.Controls.Add(footer);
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
        combo.Font = UiTheme.FontNormal;
        return combo;
    }

    private void LoadFilterMasters()
    {
        var apps = new List<ComboItem> { new(0, "（すべて）") };
        apps.AddRange(Services.Apps.GetAll().Select(a => new ComboItem(a.AppId, $"{a.AppCode}　{a.AppName}")));
        Bind(_appCombo, apps);

        var categories = new List<ComboItem> { new(0, "（すべて）") };
        categories.AddRange(Services.Categories.Select(c => new ComboItem(c.CategoryId, c.CategoryName)));
        Bind(_categoryCombo, categories);

        var users = new List<ComboItem> { new(0, "（すべて）") };
        users.AddRange(Services.Users.Select(u => new ComboItem(u.UserId, u.UserName)));
        Bind(_assigneeCombo, users);

        foreach (var combo in new[] { _appCombo, _categoryCombo, _assigneeCombo })
        {
            combo.SelectedIndexChanged += (_, _) => ReloadIfReady();
        }
    }

    private static void Bind(ComboBox combo, List<ComboItem> items)
    {
        combo.DataSource = items;
        combo.DisplayMember = nameof(ComboItem.Text);
        combo.ValueMember = nameof(ComboItem.Id);
        combo.SelectedIndex = 0;
    }

    private void ReloadIfReady()
    {
        if (_initialized)
        {
            ReloadData();
        }
    }

    private GanttScale CurrentScale => _dayRadio.Checked ? GanttScale.Day : _monthRadio.Checked ? GanttScale.Month : GanttScale.Week;

    protected override void LoadData()
    {
        var condition = new TaskSearchCondition
        {
            AppId = SelectedId(_appCombo),
            CategoryId = SelectedId(_categoryCombo),
            AssigneeUserId = SelectedId(_assigneeCombo),
            ExcludeClosed = _excludeClosedCheck.Checked,
        };

        var tasks = Services.Tasks.Search(condition, Services.CurrentUserId);
        var dependencies = Services.Tasks.GetAllDependencies();

        // 表示対象に含まれるタスク同士の依存だけを描画する
        var visibleIds = tasks.Select(t => t.TaskId).ToHashSet();
        dependencies = dependencies
            .Where(d => visibleIds.Contains(d.PredecessorTaskId) && visibleIds.Contains(d.SuccessorTaskId))
            .ToList();

        _chart.SetData(tasks, dependencies, CurrentScale, Services.Today);
        _chart.ScrollToToday();

        var delayed = tasks.Count(t => t.DelayDays > 0);
        var milestones = tasks.Count(t => t.IsMilestone);
        var issues = ScheduleAnalyzer.FindDependencyIssues(tasks, dependencies)
            .Where(i => i.Level == ScheduleIssueLevel.Error)
            .ToList();

        _summaryLabel.Text = $"表示 {tasks.Count} 行　／　遅延 {delayed} 件　／　マイルストーン {milestones} 件　／　依存関係 {dependencies.Count} 件"
                             + (issues.Count > 0 ? $"　／　日程の矛盾 {issues.Count} 件" : string.Empty);
        _summaryLabel.ForeColor = issues.Count > 0 ? UiTheme.DangerText : Color.FromArgb(50, 60, 76);

        Host.SetStatus($"ガントチャート: {tasks.Count}行を表示しました。");
    }

    private static int? SelectedId(ComboBox combo)
    {
        var value = combo.SelectedValue is int id ? id : 0;
        return value == 0 ? null : value;
    }

    private void OpenTask(TaskItem task)
    {
        using var form = new TaskEditForm(Services, task.TaskId);
        form.ShowDialog(this);
        if (form.DataChanged)
        {
            NotifyDataChanged();
            ReloadData();
            _chart.SelectTask(task.TaskId);
        }
    }
}
