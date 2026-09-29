using CitizenDevMgmt.Core.Models;
using CitizenDevMgmt.Core.Services;

namespace CitizenDevMgmt.App.Forms;

/// <summary>市民開発アプリの登録・編集。</summary>
public sealed class AppEditForm : Form
{
    private readonly AppServices _services;
    private readonly int _appId;

    private readonly TextBox _codeBox = new();
    private readonly TextBox _nameBox = new();
    private readonly TextBox _descriptionBox = new();
    private readonly ComboBox _departmentCombo = new();
    private readonly ComboBox _ownerCombo = new();
    private readonly ComboBox _developerCombo = new();
    private readonly ComboBox _platformCombo = new();
    private readonly ComboBox _categoryCombo = new();
    private readonly ComboBox _lifecycleCombo = new();
    private readonly ComboBox _riskCombo = new();
    private readonly NumericUpDown _userCountNumeric = new();
    private readonly DateTimePicker _releasedPicker = CreateDatePicker();
    private readonly DateTimePicker _lastReviewPicker = CreateDatePicker();
    private readonly DateTimePicker _nextReviewPicker = CreateDatePicker();
    private readonly CheckBox _activeCheck = new();
    private readonly Label _statsLabel = new();

    private AppItem _app = new();

    private static readonly string[] LifecycleCodes = { "PLAN", "DEV", "PILOT", "PROD", "SUSPENDED", "RETIRED" };
    private static readonly string[] RiskCodes = { "LOW", "MID", "HIGH" };

    public AppEditForm(AppServices services, int appId)
    {
        _services = services;
        _appId = appId;
        BuildLayout();
        LoadMasters();
        LoadApp();
    }

    private static DateTimePicker CreateDatePicker() => new()
    {
        Format = DateTimePickerFormat.Custom,
        CustomFormat = "yyyy/MM/dd",
        ShowCheckBox = true,
        Width = 128,
    };

    private void BuildLayout()
    {
        Text = _appId == 0 ? "アプリの新規登録" : "アプリの編集";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(720, 560);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = UiTheme.ContentBack;
        Font = UiTheme.FontNormal;
        ShowInTaskbar = false;

        var card = UiTheme.CreateCard();
        card.Dock = DockStyle.Fill;
        card.Padding = new Padding(16, 14, 16, 14);

        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            ColumnCount = 4,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 108));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 108));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));

        foreach (var combo in new[] { _departmentCombo, _ownerCombo, _developerCombo, _platformCombo, _categoryCombo, _lifecycleCombo, _riskCombo })
        {
            combo.DropDownStyle = ComboBoxStyle.DropDownList;
            combo.Dock = DockStyle.Fill;
        }

        _codeBox.Width = 140;
        _nameBox.Dock = DockStyle.Fill;
        _descriptionBox.Multiline = true;
        _descriptionBox.ScrollBars = ScrollBars.Vertical;
        _descriptionBox.Height = 110;
        _descriptionBox.Dock = DockStyle.Fill;
        _userCountNumeric.Maximum = 100000;
        _userCountNumeric.Width = 90;
        _activeCheck.Text = "有効（台帳に表示する）";
        _activeCheck.AutoSize = true;
        _activeCheck.Checked = true;

        var row = 0;
        AddRow("アプリコード", Wrap(_codeBox), "稼働状態", _lifecycleCombo);
        AddFullRow("アプリ名", _nameBox);
        AddRow("所管部署", _departmentCombo, "プラットフォーム", _platformCombo);
        AddRow("目的別カテゴリ", _categoryCombo, "リスク区分", _riskCombo);
        AddRow("業務オーナー", _ownerCombo, "開発担当", _developerCombo);
        AddRow("利用者数", Wrap(_userCountNumeric), "リリース日", Wrap(_releasedPicker));
        AddRow("前回棚卸日", Wrap(_lastReviewPicker), "次回棚卸日", Wrap(_nextReviewPicker));
        AddFullRow("概要", _descriptionBox);
        AddFullRow(string.Empty, Wrap(_activeCheck));

        _statsLabel.Font = UiTheme.FontSmall;
        _statsLabel.ForeColor = UiTheme.SubText;
        _statsLabel.AutoSize = true;
        table.Controls.Add(_statsLabel, 0, row);
        table.SetColumnSpan(_statsLabel, 4);

        card.Controls.Add(table);

        var footer = new Panel { Dock = DockStyle.Bottom, Height = 52, Padding = new Padding(12, 10, 12, 10), BackColor = UiTheme.ContentBack };
        var saveButton = UiTheme.CreateButton("保存", primary: true, width: 110);
        saveButton.Dock = DockStyle.Right;
        saveButton.Click += (_, _) => Save();
        var cancelButton = UiTheme.CreateButton("キャンセル", width: 110);
        cancelButton.Dock = DockStyle.Right;
        cancelButton.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };
        footer.Controls.Add(saveButton);
        footer.Controls.Add(cancelButton);

        Controls.Add(card);
        Controls.Add(footer);
        CancelButton = cancelButton;

        void AddRow(string label1, Control control1, string label2, Control control2)
        {
            table.Controls.Add(UiTheme.CreateFieldLabel(label1), 0, row);
            control1.Margin = new Padding(3, 3, 12, 6);
            table.Controls.Add(control1, 1, row);
            table.Controls.Add(UiTheme.CreateFieldLabel(label2), 2, row);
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
    }

    private void LoadMasters()
    {
        var departments = new List<ComboItem> { new(0, "（未設定）") };
        departments.AddRange(_services.Departments.Select(d => new ComboItem(d.DepartmentId, d.DepartmentName)));
        Bind(_departmentCombo, departments);

        var users = new List<ComboItem> { new(0, "（未設定）") };
        users.AddRange(_services.Users.Select(u => new ComboItem(u.UserId, $"{u.UserName}（{u.DepartmentName}）")));
        Bind(_ownerCombo, users.ToList());
        Bind(_developerCombo, users.ToList());

        var platforms = new List<ComboItem> { new(0, "（未設定）") };
        platforms.AddRange(_services.Platforms.Select(p => new ComboItem(p.PlatformId, p.PlatformName)));
        Bind(_platformCombo, platforms);

        var categories = new List<ComboItem> { new(0, "（未設定）") };
        categories.AddRange(_services.Categories.Select(c => new ComboItem(c.CategoryId, c.CategoryName)));
        Bind(_categoryCombo, categories);

        Bind(_lifecycleCombo, LifecycleCodes.Select((code, index) => new ComboItem(index + 1, EnumMap.ToLifecycleName(code))).ToList());
        Bind(_riskCombo, RiskCodes.Select((code, index) => new ComboItem(index + 1, EnumMap.ToRiskName(code))).ToList());
    }

    private static void Bind(ComboBox combo, List<ComboItem> items)
    {
        combo.DataSource = items;
        combo.DisplayMember = nameof(ComboItem.Text);
        combo.ValueMember = nameof(ComboItem.Id);
        combo.SelectedIndex = 0;
    }

    private void LoadApp()
    {
        if (_appId == 0)
        {
            _app = new AppItem
            {
                AppCode = _services.Apps.GenerateAppCode(),
                LifecycleStatus = "PLAN",
                RiskLevel = "LOW",
                IsActive = true,
            };
        }
        else
        {
            _app = _services.Apps.GetById(_appId) ?? new AppItem();
        }

        _codeBox.Text = _app.AppCode;
        _nameBox.Text = _app.AppName;
        _descriptionBox.Text = _app.Description ?? string.Empty;
        SetCombo(_departmentCombo, _app.DepartmentId ?? 0);
        SetCombo(_ownerCombo, _app.OwnerUserId ?? 0);
        SetCombo(_developerCombo, _app.DeveloperUserId ?? 0);
        SetCombo(_platformCombo, _app.PlatformId ?? 0);
        SetCombo(_categoryCombo, _app.CategoryId ?? 0);
        SetCombo(_lifecycleCombo, Array.IndexOf(LifecycleCodes, _app.LifecycleStatus) + 1);
        SetCombo(_riskCombo, Array.IndexOf(RiskCodes, _app.RiskLevel) + 1);
        _userCountNumeric.Value = Math.Clamp(_app.UserCount, 0, 100000);
        SetDate(_releasedPicker, _app.ReleasedOn);
        SetDate(_lastReviewPicker, _app.LastReviewOn);
        SetDate(_nextReviewPicker, _app.NextReviewOn);
        _activeCheck.Checked = _app.IsActive;

        _statsLabel.Text = _app.AppId == 0
            ? "保存後にタスクを登録できます。"
            : $"タスク {_app.TaskCount} 件（完了 {_app.DoneTaskCount} 件）　／　工数 予定 {_app.EstimateHours:0.#}h・実績 {_app.ActualHours:0.#}h";
    }

    private static void SetCombo(ComboBox combo, int value)
    {
        if (combo.DataSource is List<ComboItem> items && items.Any(i => i.Id == value))
        {
            combo.SelectedValue = value;
        }
        else
        {
            combo.SelectedIndex = 0;
        }
    }

    private static void SetDate(DateTimePicker picker, DateTime? value)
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

    private void Save()
    {
        var user = _services.RequireUser();
        if (!user.CanEdit)
        {
            MessageBox.Show(this, "この操作を行う権限がありません。", "権限", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(_codeBox.Text))
        {
            errors.Add("アプリコードを入力してください。");
        }
        else if (_services.Apps.ExistsAppCode(_codeBox.Text.Trim(), _app.AppId))
        {
            errors.Add($"アプリコード「{_codeBox.Text.Trim()}」は既に使用されています。");
        }

        if (string.IsNullOrWhiteSpace(_nameBox.Text))
        {
            errors.Add("アプリ名を入力してください。");
        }

        if (_releasedPicker.Checked && _nextReviewPicker.Checked && _releasedPicker.Value.Date > _nextReviewPicker.Value.Date)
        {
            errors.Add("次回棚卸日はリリース日以降の日付にしてください。");
        }

        if (errors.Count > 0)
        {
            MessageBox.Show(this, string.Join(Environment.NewLine, errors), "入力内容を確認してください",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _app.AppCode = _codeBox.Text.Trim();
        _app.AppName = _nameBox.Text.Trim();
        _app.Description = string.IsNullOrWhiteSpace(_descriptionBox.Text) ? null : _descriptionBox.Text;
        _app.DepartmentId = ToNullable(_departmentCombo);
        _app.OwnerUserId = ToNullable(_ownerCombo);
        _app.DeveloperUserId = ToNullable(_developerCombo);
        _app.PlatformId = ToNullable(_platformCombo);
        _app.CategoryId = ToNullable(_categoryCombo);
        _app.LifecycleStatus = LifecycleCodes[Math.Max(0, (_lifecycleCombo.SelectedValue as int? ?? 1) - 1)];
        _app.RiskLevel = RiskCodes[Math.Max(0, (_riskCombo.SelectedValue as int? ?? 1) - 1)];
        _app.UserCount = (int)_userCountNumeric.Value;
        _app.ReleasedOn = _releasedPicker.Checked ? _releasedPicker.Value.Date : null;
        _app.LastReviewOn = _lastReviewPicker.Checked ? _lastReviewPicker.Value.Date : null;
        _app.NextReviewOn = _nextReviewPicker.Checked ? _nextReviewPicker.Value.Date : null;
        _app.IsActive = _activeCheck.Checked;

        try
        {
            _services.Apps.Save(_app, user.UserId);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "保存に失敗しました", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        static int? ToNullable(ComboBox combo)
        {
            var value = combo.SelectedValue is int id ? id : 0;
            return value == 0 ? null : value;
        }
    }
}
