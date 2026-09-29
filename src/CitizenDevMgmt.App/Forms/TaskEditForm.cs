using CitizenDevMgmt.App.Controls;
using CitizenDevMgmt.Core.Models;
using CitizenDevMgmt.Core.Repositories;
using CitizenDevMgmt.Core.Services;

namespace CitizenDevMgmt.App.Forms;

/// <summary>コンボボックス用の項目（Id = 0 は「なし」）。</summary>
public sealed record ComboItem(int Id, string Text)
{
    public override string ToString() => Text;
}

/// <summary>タスク詳細（要件①の詳細画面 ＋ 要件④のチャット）。</summary>
public sealed class TaskEditForm : Form
{
    private readonly AppServices _services;
    private readonly int _taskId;

    private readonly TextBox _codeBox = new();
    private readonly TextBox _titleBox = new();
    private readonly ComboBox _appCombo = new();
    private readonly ComboBox _parentCombo = new();
    private readonly ComboBox _categoryCombo = new();
    private readonly ComboBox _statusCombo = new();
    private readonly ComboBox _priorityCombo = new();
    private readonly ComboBox _assigneeCombo = new();
    private readonly ComboBox _requesterCombo = new();
    private readonly DateTimePicker _planStart = CreateDatePicker(false);
    private readonly DateTimePicker _planEnd = CreateDatePicker(false);
    private readonly DateTimePicker _actualStart = CreateDatePicker(true);
    private readonly DateTimePicker _actualEnd = CreateDatePicker(true);
    private readonly NumericUpDown _progressNumeric = new();
    private readonly TrackBar _progressTrack = new();
    private readonly NumericUpDown _estimateNumeric = new();
    private readonly NumericUpDown _actualNumeric = new();
    private readonly CheckBox _milestoneCheck = new();
    private readonly TextBox _descriptionBox = new();
    private readonly Label _messageLabel = new();
    private readonly Label _metaLabel = new();
    private readonly TabControl _sideTabs = new();
    private readonly ChatPanel _chatPanel;
    private readonly DataGridView _dependencyGrid = new();
    private readonly DataGridView _historyGrid = new();
    private readonly Button _saveButton;
    private readonly Button _deleteButton;

    private TaskItem _task = new();
    private bool _suppressProgressSync;

    public TaskEditForm(AppServices services, int taskId, int? defaultAppId = null, int? defaultParentTaskId = null)
    {
        _services = services;
        _taskId = taskId;
        _chatPanel = new ChatPanel(services);
        _saveButton = UiTheme.CreateButton("保存 (Ctrl+S)", primary: true, width: 128);
        _deleteButton = UiTheme.CreateButton("削除", width: 88);

        BuildLayout();
        LoadMasters();
        LoadTask(defaultAppId, defaultParentTaskId);
    }

    /// <summary>保存・削除などデータを変更したかどうか。</summary>
    public bool DataChanged { get; private set; }

    public int CurrentTaskId => _task.TaskId;

    private static DateTimePicker CreateDatePicker(bool nullable) => new()
    {
        Format = DateTimePickerFormat.Custom,
        CustomFormat = "yyyy/MM/dd",
        ShowCheckBox = nullable,
        Width = 128,
        Font = UiTheme.FontNormal,
    };

    private void BuildLayout()
    {
        Text = _taskId == 0 ? "タスクの新規登録" : "タスクの詳細";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(1180, 760);
        MinimumSize = new Size(1000, 640);
        BackColor = UiTheme.ContentBack;
        Font = UiTheme.FontNormal;
        KeyPreview = true;
        ShowInTaskbar = false;

        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            SplitterDistance = 640,
            FixedPanel = FixedPanel.None,
            BorderStyle = BorderStyle.None,
            SplitterWidth = 8,
            BackColor = UiTheme.ContentBack,
        };
        Controls.Add(split);

        // ---------------------------------------------------------------- 左：入力項目
        var leftCard = UiTheme.CreateCard();
        leftCard.Dock = DockStyle.Fill;
        leftCard.Padding = new Padding(14, 12, 14, 12);
        split.Panel1.Padding = new Padding(10, 10, 4, 6);
        split.Panel1.Controls.Add(leftCard);

        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        leftCard.Controls.Add(scroll);

        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            ColumnCount = 4,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(0, 0, 6, 0),
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 104));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 104));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        scroll.Controls.Add(table);

        _codeBox.Width = 150;
        _titleBox.Dock = DockStyle.Fill;
        foreach (var combo in new[] { _appCombo, _parentCombo, _categoryCombo, _statusCombo, _priorityCombo, _assigneeCombo, _requesterCombo })
        {
            combo.DropDownStyle = ComboBoxStyle.DropDownList;
            combo.Dock = DockStyle.Fill;
            combo.Font = UiTheme.FontNormal;
        }

        _progressNumeric.Minimum = 0;
        _progressNumeric.Maximum = 100;
        _progressNumeric.Increment = 5;
        _progressNumeric.Width = 64;
        _progressTrack.Minimum = 0;
        _progressTrack.Maximum = 100;
        _progressTrack.TickFrequency = 10;
        _progressTrack.SmallChange = 5;
        _progressTrack.LargeChange = 10;
        _progressTrack.Width = 210;
        _progressTrack.Height = 32;
        _progressNumeric.ValueChanged += (_, _) =>
        {
            if (_suppressProgressSync)
            {
                return;
            }

            _suppressProgressSync = true;
            _progressTrack.Value = (int)_progressNumeric.Value;
            _suppressProgressSync = false;
        };
        _progressTrack.ValueChanged += (_, _) =>
        {
            if (_suppressProgressSync)
            {
                return;
            }

            _suppressProgressSync = true;
            _progressNumeric.Value = _progressTrack.Value;
            _suppressProgressSync = false;
        };

        foreach (var numeric in new[] { _estimateNumeric, _actualNumeric })
        {
            numeric.Minimum = 0;
            numeric.Maximum = 9999;
            numeric.DecimalPlaces = 1;
            numeric.Increment = 0.5M;
            numeric.Width = 88;
        }

        _milestoneCheck.Text = "マイルストーン";
        _milestoneCheck.AutoSize = true;
        _milestoneCheck.CheckedChanged += (_, _) =>
        {
            if (_milestoneCheck.Checked)
            {
                _planEnd.Value = _planStart.Value;
            }
        };

        _descriptionBox.Multiline = true;
        _descriptionBox.ScrollBars = ScrollBars.Vertical;
        _descriptionBox.Height = 132;
        _descriptionBox.Dock = DockStyle.Fill;
        _descriptionBox.Font = UiTheme.FontNormal;

        var row = 0;
        AddRow("タスクコード", Wrap(_codeBox), "優先度", _priorityCombo);
        AddFullRow("件名", _titleBox);
        AddRow("対象アプリ", _appCombo, "親タスク", _parentCombo);
        AddRow("目的別カテゴリ", _categoryCombo, "状態", _statusCombo);
        AddRow("担当者", _assigneeCombo, "依頼者", _requesterCombo);
        AddRow("予定開始日", Wrap(_planStart), "予定終了日", Wrap(_planEnd));
        AddRow("実績開始日", Wrap(_actualStart), "実績終了日", Wrap(_actualEnd));

        var progressPanel = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = new Padding(0) };
        progressPanel.Controls.Add(_progressNumeric);
        progressPanel.Controls.Add(new Label { Text = "%", AutoSize = true, Margin = new Padding(2, 8, 8, 0), ForeColor = UiTheme.SubText });
        progressPanel.Controls.Add(_progressTrack);
        AddRow("進捗率", progressPanel, "予定工数(h)", Wrap(_estimateNumeric));

        AddRow("実績工数(h)", Wrap(_actualNumeric), string.Empty, Wrap(_milestoneCheck));
        AddFullRow("内容・メモ", _descriptionBox);

        _metaLabel.Font = UiTheme.FontSmall;
        _metaLabel.ForeColor = UiTheme.SubText;
        _metaLabel.AutoSize = true;
        _metaLabel.Margin = new Padding(3, 6, 3, 3);
        table.Controls.Add(_metaLabel, 0, row);
        table.SetColumnSpan(_metaLabel, 4);
        row++;

        void AddRow(string label1, Control control1, string label2, Control control2)
        {
            table.Controls.Add(UiTheme.CreateFieldLabel(label1), 0, row);
            control1.Margin = new Padding(3, 3, 12, 6);
            table.Controls.Add(control1, 1, row);
            if (!string.IsNullOrEmpty(label2))
            {
                table.Controls.Add(UiTheme.CreateFieldLabel(label2), 2, row);
            }

            control2.Margin = new Padding(3, 3, 3, 6);
            table.Controls.Add(control2, 3, row);
            row++;
        }

        void AddFullRow(string label, Control control)
        {
            table.Controls.Add(UiTheme.CreateFieldLabel(label), 0, row);
            control.Margin = new Padding(3, 3, 3, 6);
            table.Controls.Add(control, 1, row);
            table.SetColumnSpan(control, 3);
            row++;
        }

        static Control Wrap(Control inner)
        {
            var panel = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Margin = new Padding(0),
            };
            inner.Margin = new Padding(0, 3, 0, 0);
            panel.Controls.Add(inner);
            return panel;
        }

        // ---------------------------------------------------------------- 右：チャット・依存・履歴
        split.Panel2.Padding = new Padding(4, 10, 10, 6);
        _sideTabs.Dock = DockStyle.Fill;
        _sideTabs.Font = UiTheme.FontNormal;
        split.Panel2.Controls.Add(_sideTabs);

        var chatTab = new TabPage("チャット") { BackColor = UiTheme.CardBack };
        _chatPanel.Dock = DockStyle.Fill;
        _chatPanel.CommentPosted += (_, _) => DataChanged = true;
        chatTab.Controls.Add(_chatPanel);
        _sideTabs.TabPages.Add(chatTab);

        var dependencyTab = new TabPage("依存関係") { BackColor = UiTheme.CardBack, Padding = new Padding(8) };
        UiTheme.ApplyGridStyle(_dependencyGrid);
        _dependencyGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "区分", Name = "kind", Width = 60 });
        _dependencyGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "相手のタスク", Name = "task", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        _dependencyGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "種別", Name = "type", Width = 120 });
        _dependencyGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "ラグ", Name = "lag", Width = 52 });

        var dependencyButtons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40, FlowDirection = FlowDirection.RightToLeft };
        var addDependency = UiTheme.CreateButton("先行タスクを追加", width: 140);
        addDependency.Click += (_, _) => AddDependency();
        var removeDependency = UiTheme.CreateButton("削除", width: 80);
        removeDependency.Click += (_, _) => RemoveDependency();
        dependencyButtons.Controls.Add(addDependency);
        dependencyButtons.Controls.Add(removeDependency);

        dependencyTab.Controls.Add(_dependencyGrid);
        dependencyTab.Controls.Add(dependencyButtons);
        _sideTabs.TabPages.Add(dependencyTab);

        var historyTab = new TabPage("変更履歴") { BackColor = UiTheme.CardBack, Padding = new Padding(8) };
        UiTheme.ApplyGridStyle(_historyGrid);
        _historyGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "日時", Name = "at", Width = 120 });
        _historyGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "操作", Name = "op", Width = 52 });
        _historyGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "項目", Name = "field", Width = 94 });
        _historyGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "変更前", Name = "old", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        _historyGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "変更後", Name = "new", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        _historyGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "実施者", Name = "by", Width = 90 });
        historyTab.Controls.Add(_historyGrid);
        _sideTabs.TabPages.Add(historyTab);

        // ---------------------------------------------------------------- 下部ボタン
        var footer = new Panel { Dock = DockStyle.Bottom, Height = 52, BackColor = UiTheme.ContentBack, Padding = new Padding(12, 10, 12, 10) };
        _saveButton.Dock = DockStyle.Right;
        _saveButton.Click += (_, _) => Save();
        var closeButton = UiTheme.CreateButton("閉じる", width: 96);
        closeButton.Dock = DockStyle.Right;
        closeButton.Click += (_, _) => Close();
        _deleteButton.Dock = DockStyle.Left;
        _deleteButton.ForeColor = UiTheme.DangerText;
        _deleteButton.Click += (_, _) => DeleteTask();

        _messageLabel.Dock = DockStyle.Fill;
        _messageLabel.Font = UiTheme.FontSmall;
        _messageLabel.ForeColor = UiTheme.WarnText;
        _messageLabel.TextAlign = ContentAlignment.MiddleLeft;
        _messageLabel.Padding = new Padding(12, 0, 12, 0);

        footer.Controls.Add(_messageLabel);
        footer.Controls.Add(_saveButton);
        footer.Controls.Add(closeButton);
        footer.Controls.Add(_deleteButton);
        Controls.Add(footer);
        footer.BringToFront();

        KeyDown += (_, e) =>
        {
            if (e.Control && e.KeyCode == Keys.S)
            {
                e.SuppressKeyPress = true;
                Save();
            }
        };

        split.SplitterDistance = 640;
    }

    private void LoadMasters()
    {
        var categories = _services.Categories;
        _categoryCombo.DataSource = categories.Select(c => new ComboItem(c.CategoryId, c.CategoryName)).ToList();
        _categoryCombo.DisplayMember = nameof(ComboItem.Text);
        _categoryCombo.ValueMember = nameof(ComboItem.Id);

        _statusCombo.DataSource = _services.Statuses.Select(s => new ComboItem(s.StatusId, s.StatusName)).ToList();
        _statusCombo.DisplayMember = nameof(ComboItem.Text);
        _statusCombo.ValueMember = nameof(ComboItem.Id);

        _priorityCombo.DataSource = new List<ComboItem>
        {
            new(1, "高"),
            new(2, "中"),
            new(3, "低"),
        };
        _priorityCombo.DisplayMember = nameof(ComboItem.Text);
        _priorityCombo.ValueMember = nameof(ComboItem.Id);

        var users = new List<ComboItem> { new(0, "（未割当）") };
        users.AddRange(_services.Users.Select(u => new ComboItem(u.UserId, $"{u.UserName}（{u.DepartmentName}）")));
        _assigneeCombo.DataSource = users.ToList();
        _assigneeCombo.DisplayMember = nameof(ComboItem.Text);
        _assigneeCombo.ValueMember = nameof(ComboItem.Id);
        _requesterCombo.DataSource = users.ToList();
        _requesterCombo.DisplayMember = nameof(ComboItem.Text);
        _requesterCombo.ValueMember = nameof(ComboItem.Id);

        var apps = new List<ComboItem> { new(0, "（アプリ横断のタスク）") };
        apps.AddRange(_services.Apps.GetAll().Select(a => new ComboItem(a.AppId, $"{a.AppCode}　{a.AppName}")));
        _appCombo.DataSource = apps;
        _appCombo.DisplayMember = nameof(ComboItem.Text);
        _appCombo.ValueMember = nameof(ComboItem.Id);

        ReloadParentCandidates();
        _appCombo.SelectedIndexChanged += (_, _) => ReloadParentCandidates();
    }

    private void ReloadParentCandidates()
    {
        var selectedParent = _parentCombo.SelectedValue is int id ? id : _task.ParentTaskId ?? 0;
        var appId = _appCombo.SelectedValue is int value ? value : 0;

        var candidates = new List<ComboItem> { new(0, "（親タスクなし）") };
        candidates.AddRange(_services.TasksRepository
            .GetParentCandidates(_task.TaskId, _services.CurrentUserId)
            .Where(t => appId == 0 || t.AppId == appId || t.AppId is null)
            .Select(t => new ComboItem(t.TaskId, $"{t.TaskCode}　{t.Title}")));

        _parentCombo.DataSource = candidates;
        _parentCombo.DisplayMember = nameof(ComboItem.Text);
        _parentCombo.ValueMember = nameof(ComboItem.Id);
        if (candidates.Any(c => c.Id == selectedParent))
        {
            _parentCombo.SelectedValue = selectedParent;
        }
    }

    private void LoadTask(int? defaultAppId, int? defaultParentTaskId)
    {
        if (_taskId == 0)
        {
            _task = new TaskItem
            {
                TaskCode = _services.Tasks.GenerateTaskCode(),
                CategoryId = _services.Categories.FirstOrDefault()?.CategoryId ?? 0,
                StatusId = _services.Statuses.FirstOrDefault()?.StatusId ?? 0,
                Priority = 2,
                PlannedStartDate = _services.Today,
                PlannedEndDate = _services.Today.AddDays(7),
                AppId = defaultAppId,
                ParentTaskId = defaultParentTaskId,
                RequesterUserId = _services.CurrentUserId,
                AssigneeUserId = _services.CurrentUserId,
            };
            _deleteButton.Enabled = false;
        }
        else
        {
            var loaded = _services.Tasks.GetById(_taskId, _services.CurrentUserId);
            if (loaded is null)
            {
                MessageBox.Show(this, "タスクが見つかりません。既に削除された可能性があります。", "確認",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                BeginInvoke(Close);
                return;
            }

            _task = loaded;
        }

        BindTaskToControls();
        _chatPanel.SetTask(_task.TaskId);
        LoadDependencies();
        LoadHistory();

        var canEdit = _services.RequireUser().CanEdit;
        _saveButton.Enabled = canEdit;
        _deleteButton.Enabled = canEdit && _task.TaskId != 0;
    }

    private void BindTaskToControls()
    {
        _codeBox.Text = _task.TaskCode;
        _titleBox.Text = _task.Title;
        SetComboValue(_appCombo, _task.AppId ?? 0);
        ReloadParentCandidates();
        SetComboValue(_parentCombo, _task.ParentTaskId ?? 0);
        SetComboValue(_categoryCombo, _task.CategoryId);
        SetComboValue(_statusCombo, _task.StatusId);
        SetComboValue(_priorityCombo, _task.Priority);
        SetComboValue(_assigneeCombo, _task.AssigneeUserId ?? 0);
        SetComboValue(_requesterCombo, _task.RequesterUserId ?? 0);

        _planStart.Value = _task.PlannedStartDate ?? _services.Today;
        _planEnd.Value = _task.PlannedEndDate ?? _services.Today.AddDays(7);
        SetNullableDate(_actualStart, _task.ActualStartDate);
        SetNullableDate(_actualEnd, _task.ActualEndDate);

        _suppressProgressSync = true;
        _progressNumeric.Value = Math.Clamp(_task.ProgressRate, 0, 100);
        _progressTrack.Value = Math.Clamp(_task.ProgressRate, 0, 100);
        _suppressProgressSync = false;

        _estimateNumeric.Value = Math.Clamp(_task.EstimateHours, 0, 9999);
        _actualNumeric.Value = Math.Clamp(_task.ActualHours, 0, 9999);
        _milestoneCheck.Checked = _task.IsMilestone;
        _descriptionBox.Text = _task.Description ?? string.Empty;

        _metaLabel.Text = _task.TaskId == 0
            ? "新規タスク（保存するとチャットと履歴が利用できます）"
            : $"登録 {_task.CreatedAt:yyyy/MM/dd HH:mm}　／　最終更新 {_task.UpdatedAt:yyyy/MM/dd HH:mm}　／　チャット {_task.CommentCount}件"
              + (_task.DelayDays > 0 ? $"　／　遅延 {_task.DelayDays}日" : string.Empty);
        _metaLabel.ForeColor = _task.DelayDays > 0 ? UiTheme.DangerText : UiTheme.SubText;
    }

    private static void SetComboValue(ComboBox combo, int value)
    {
        if (combo.DataSource is List<ComboItem> items && items.Any(i => i.Id == value))
        {
            combo.SelectedValue = value;
        }
        else if (combo.Items.Count > 0)
        {
            combo.SelectedIndex = 0;
        }
    }

    private static void SetNullableDate(DateTimePicker picker, DateTime? value)
    {
        if (value.HasValue)
        {
            picker.Value = value.Value;
            picker.Checked = true;
        }
        else
        {
            picker.Value = DateTime.Today;
            picker.Checked = false;
        }
    }

    private static DateTime? GetNullableDate(DateTimePicker picker)
        => picker.Checked ? picker.Value.Date : null;

    private void ApplyControlsToTask()
    {
        _task.TaskCode = _codeBox.Text.Trim();
        _task.Title = _titleBox.Text.Trim();
        _task.AppId = ToNullableId(_appCombo);
        _task.ParentTaskId = ToNullableId(_parentCombo);
        _task.CategoryId = _categoryCombo.SelectedValue is int categoryId ? categoryId : 0;
        _task.StatusId = _statusCombo.SelectedValue is int statusId ? statusId : 0;
        _task.Priority = _priorityCombo.SelectedValue is int priority ? priority : 2;
        _task.AssigneeUserId = ToNullableId(_assigneeCombo);
        _task.RequesterUserId = ToNullableId(_requesterCombo);
        _task.PlannedStartDate = _planStart.Value.Date;
        _task.PlannedEndDate = _planEnd.Value.Date;
        _task.ActualStartDate = GetNullableDate(_actualStart);
        _task.ActualEndDate = GetNullableDate(_actualEnd);
        _task.ProgressRate = (int)_progressNumeric.Value;
        _task.EstimateHours = _estimateNumeric.Value;
        _task.ActualHours = _actualNumeric.Value;
        _task.IsMilestone = _milestoneCheck.Checked;
        _task.Description = string.IsNullOrWhiteSpace(_descriptionBox.Text) ? null : _descriptionBox.Text;

        // 履歴に表示名を残すため、選択中の名称も設定する
        _task.CategoryName = (_categoryCombo.SelectedItem as ComboItem)?.Text ?? _task.CategoryName;
        _task.StatusName = (_statusCombo.SelectedItem as ComboItem)?.Text ?? _task.StatusName;
        _task.AssigneeName = _task.AssigneeUserId is null ? string.Empty : (_assigneeCombo.SelectedItem as ComboItem)?.Text ?? string.Empty;
        _task.RequesterName = _task.RequesterUserId is null ? string.Empty : (_requesterCombo.SelectedItem as ComboItem)?.Text ?? string.Empty;
        _task.AppName = _task.AppId is null ? string.Empty : (_appCombo.SelectedItem as ComboItem)?.Text ?? string.Empty;
        _task.ParentTitle = _task.ParentTaskId is null ? string.Empty : (_parentCombo.SelectedItem as ComboItem)?.Text ?? string.Empty;

        static int? ToNullableId(ComboBox combo)
        {
            var value = combo.SelectedValue is int id ? id : 0;
            return value == 0 ? null : value;
        }
    }

    private void Save()
    {
        ApplyControlsToTask();

        try
        {
            var result = _services.Tasks.Save(_task, _services.RequireUser(), _services.Today);
            if (!result.Success)
            {
                _messageLabel.ForeColor = UiTheme.DangerText;
                _messageLabel.Text = result.Message.Replace(Environment.NewLine, "　");
                MessageBox.Show(this, result.Message, "入力内容を確認してください", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            DataChanged = true;

            var reloaded = _services.Tasks.GetById(result.TaskId, _services.CurrentUserId);
            if (reloaded is not null)
            {
                _task = reloaded;
                BindTaskToControls();
                _chatPanel.SetTask(_task.TaskId);
                LoadDependencies();
                LoadHistory();
                _deleteButton.Enabled = _services.RequireUser().CanEdit;
            }

            _messageLabel.ForeColor = UiTheme.OkText;
            _messageLabel.Text = result.Message
                                 + (result.Validation.Warnings.Count > 0
                                     ? "　【注意】" + string.Join(" / ", result.Validation.Warnings)
                                     : string.Empty);
        }
        catch (ConcurrencyConflictException ex)
        {
            MessageBox.Show(this, ex.Message, "更新の競合", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "保存に失敗しました", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void DeleteTask()
    {
        if (_task.TaskId == 0)
        {
            return;
        }

        if (MessageBox.Show(this, $"タスク「{_task.Title}」を削除します。よろしいですか？", "確認",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
        {
            return;
        }

        var result = _services.Tasks.Delete(_task.TaskId, _services.RequireUser());
        if (!result.Success)
        {
            MessageBox.Show(this, result.Message, "削除できません", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        DataChanged = true;
        DialogResult = DialogResult.OK;
        Close();
    }

    private void LoadDependencies()
    {
        _dependencyGrid.Rows.Clear();
        if (_task.TaskId == 0)
        {
            return;
        }

        foreach (var dependency in _services.Tasks.GetDependenciesOf(_task.TaskId))
        {
            var isPredecessor = dependency.SuccessorTaskId == _task.TaskId;
            var kind = isPredecessor ? "先行" : "後続";
            var partner = isPredecessor
                ? $"{dependency.PredecessorCode}　{dependency.PredecessorTitle}"
                : $"{dependency.SuccessorCode}　{dependency.SuccessorTitle}";
            var index = _dependencyGrid.Rows.Add(kind, partner, dependency.DependencyTypeName, $"{dependency.LagDays}日");
            _dependencyGrid.Rows[index].Tag = dependency;
        }
    }

    private void AddDependency()
    {
        if (_task.TaskId == 0)
        {
            MessageBox.Show(this, "先にタスクを保存してください。", "確認", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var candidates = _services.Tasks
            .Search(new TaskSearchCondition(), _services.CurrentUserId)
            .Where(t => t.TaskId != _task.TaskId)
            .ToList();

        using var dialog = new SelectTaskDialog("先行タスクの選択", candidates);
        if (dialog.ShowDialog(this) != DialogResult.OK || dialog.SelectedTask is null)
        {
            return;
        }

        var result = _services.Tasks.AddDependency(dialog.SelectedTask.TaskId, _task.TaskId, "FS", 0, _services.RequireUser());
        if (!result.Success)
        {
            MessageBox.Show(this, result.Message, "追加できません", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        DataChanged = true;
        LoadDependencies();
    }

    private void RemoveDependency()
    {
        if (_dependencyGrid.CurrentRow?.Tag is not TaskDependency dependency)
        {
            return;
        }

        if (MessageBox.Show(this, "選択した依存関係を削除します。よろしいですか？", "確認",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
        {
            return;
        }

        _services.Tasks.RemoveDependency(dependency.DependencyId);
        DataChanged = true;
        LoadDependencies();
    }

    private void LoadHistory()
    {
        _historyGrid.Rows.Clear();
        if (_task.TaskId == 0)
        {
            return;
        }

        foreach (var history in _services.Tasks.GetHistory(_task.TaskId))
        {
            _historyGrid.Rows.Add(
                history.ChangedAt.ToString("yyyy/MM/dd HH:mm"),
                history.OperationName,
                history.FieldLabel ?? string.Empty,
                history.OldValue ?? string.Empty,
                history.NewValue ?? string.Empty,
                history.ChangedByName);
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _chatPanel.StopAutoRefresh();
        base.OnFormClosing(e);
    }
}

/// <summary>タスクを1件選ぶダイアログ（依存関係の追加で使用）。</summary>
public sealed class SelectTaskDialog : Form
{
    private readonly DataGridView _grid = new();
    private readonly TextBox _filterBox = new();
    private readonly List<TaskItem> _tasks;

    public SelectTaskDialog(string title, List<TaskItem> tasks)
    {
        _tasks = tasks;
        Text = title;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(720, 460);
        BackColor = Color.White;
        Font = UiTheme.FontNormal;
        ShowInTaskbar = false;

        var filterPanel = new Panel { Dock = DockStyle.Top, Height = 40, Padding = new Padding(8, 6, 8, 6) };
        _filterBox.Dock = DockStyle.Fill;
        _filterBox.PlaceholderText = "キーワードで絞り込み";
        _filterBox.TextChanged += (_, _) => Bind();
        filterPanel.Controls.Add(_filterBox);

        UiTheme.ApplyGridStyle(_grid);
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "コード", Width = 100 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "件名", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "状態", Width = 90 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "予定終了", Width = 90 });
        _grid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0)
            {
                Accept();
            }
        };

        var buttonPanel = new Panel { Dock = DockStyle.Bottom, Height = 46, Padding = new Padding(8) };
        var okButton = UiTheme.CreateButton("選択", primary: true, width: 110);
        okButton.Dock = DockStyle.Right;
        okButton.Click += (_, _) => Accept();
        var cancelButton = UiTheme.CreateButton("キャンセル", width: 110);
        cancelButton.Dock = DockStyle.Right;
        cancelButton.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };
        buttonPanel.Controls.Add(okButton);
        buttonPanel.Controls.Add(cancelButton);

        Controls.Add(_grid);
        Controls.Add(filterPanel);
        Controls.Add(buttonPanel);
        CancelButton = cancelButton;

        Bind();
    }

    public TaskItem? SelectedTask { get; private set; }

    private void Bind()
    {
        var keyword = _filterBox.Text.Trim();
        _grid.Rows.Clear();
        foreach (var task in _tasks.Where(t => keyword.Length == 0
                                               || t.Title.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                                               || t.TaskCode.Contains(keyword, StringComparison.OrdinalIgnoreCase)))
        {
            var index = _grid.Rows.Add(task.TaskCode, task.Title, task.StatusName,
                task.PlannedEndDate?.ToString("yyyy/MM/dd") ?? string.Empty);
            _grid.Rows[index].Tag = task;
        }
    }

    private void Accept()
    {
        SelectedTask = _grid.CurrentRow?.Tag as TaskItem;
        if (SelectedTask is null)
        {
            return;
        }

        DialogResult = DialogResult.OK;
        Close();
    }
}
