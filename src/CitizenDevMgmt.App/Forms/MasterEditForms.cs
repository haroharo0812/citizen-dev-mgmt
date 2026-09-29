using CitizenDevMgmt.Core.Models;
using CitizenDevMgmt.Core.Services;

namespace CitizenDevMgmt.App.Forms;

/// <summary>目的別カテゴリの登録・編集。</summary>
public sealed class CategoryEditForm : Form
{
    private readonly AppServices _services;
    private readonly Category _category;

    private readonly TextBox _codeBox = new();
    private readonly TextBox _nameBox = new();
    private readonly TextBox _purposeBox = new();
    private readonly NumericUpDown _orderNumeric = new();
    private readonly CheckBox _activeCheck = new();
    private readonly Panel _colorPreview = new();

    private string _colorHex;

    public CategoryEditForm(AppServices services, Category? category)
    {
        _services = services;
        _category = category ?? new Category
        {
            ColorHex = "#4A7EBB",
            DisplayOrder = (services.Categories.Count + 1) * 10,
            IsActive = true,
        };
        _colorHex = _category.ColorHex;

        BuildLayout();
        Bind();
    }

    private void BuildLayout()
    {
        Text = _category.CategoryId == 0 ? "目的別カテゴリの新規登録" : "目的別カテゴリの編集";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(560, 330);
        BackColor = Color.White;
        Font = UiTheme.FontNormal;
        ShowInTaskbar = false;

        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            ColumnCount = 2,
            AutoSize = true,
            Padding = new Padding(16, 16, 16, 8),
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        _codeBox.Width = 180;
        _nameBox.Width = 300;
        _purposeBox.Multiline = true;
        _purposeBox.Height = 72;
        _purposeBox.Width = 380;
        _purposeBox.ScrollBars = ScrollBars.Vertical;
        _orderNumeric.Maximum = 9999;
        _orderNumeric.Width = 80;
        _activeCheck.Text = "有効";
        _activeCheck.AutoSize = true;

        _colorPreview.Size = new Size(48, 24);
        _colorPreview.BorderStyle = BorderStyle.FixedSingle;
        var colorButton = UiTheme.CreateButton("色を選択", width: 96);
        colorButton.Click += (_, _) => PickColor();
        var colorPanel = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
        colorPanel.Controls.Add(_colorPreview);
        colorPanel.Controls.Add(colorButton);

        var row = 0;
        Add("カテゴリコード", _codeBox);
        Add("カテゴリ名", _nameBox);
        Add("目的の説明", _purposeBox);
        Add("表示色", colorPanel);
        Add("表示順", _orderNumeric);
        Add(string.Empty, _activeCheck);

        void Add(string label, Control control)
        {
            table.Controls.Add(UiTheme.CreateFieldLabel(label), 0, row);
            control.Margin = new Padding(3, 3, 3, 8);
            table.Controls.Add(control, 1, row);
            row++;
        }

        var footer = new Panel { Dock = DockStyle.Bottom, Height = 52, Padding = new Padding(12, 10, 12, 10) };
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

        Controls.Add(table);
        Controls.Add(footer);
        CancelButton = cancelButton;
    }

    private void Bind()
    {
        _codeBox.Text = _category.CategoryCode;
        _nameBox.Text = _category.CategoryName;
        _purposeBox.Text = _category.PurposeNote ?? string.Empty;
        _orderNumeric.Value = Math.Clamp(_category.DisplayOrder, 0, 9999);
        _activeCheck.Checked = _category.IsActive;
        _colorPreview.BackColor = UiTheme.ParseColor(_colorHex);
    }

    private void PickColor()
    {
        using var dialog = new ColorDialog { Color = UiTheme.ParseColor(_colorHex), FullOpen = true };
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        _colorHex = $"#{dialog.Color.R:X2}{dialog.Color.G:X2}{dialog.Color.B:X2}";
        _colorPreview.BackColor = dialog.Color;
    }

    private void Save()
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(_codeBox.Text))
        {
            errors.Add("カテゴリコードを入力してください。");
        }

        if (string.IsNullOrWhiteSpace(_nameBox.Text))
        {
            errors.Add("カテゴリ名を入力してください。");
        }

        if (!_activeCheck.Checked && _category.CategoryId != 0)
        {
            var usage = _services.Masters.CountCategoryUsage(_category.CategoryId);
            if (usage > 0)
            {
                errors.Add($"このカテゴリは{usage}件のタスク・アプリで使用されているため、無効にできません。");
            }
        }

        if (errors.Count > 0)
        {
            MessageBox.Show(this, string.Join(Environment.NewLine, errors), "入力内容を確認してください",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _category.CategoryCode = _codeBox.Text.Trim();
        _category.CategoryName = _nameBox.Text.Trim();
        _category.PurposeNote = string.IsNullOrWhiteSpace(_purposeBox.Text) ? null : _purposeBox.Text.Trim();
        _category.ColorHex = _colorHex;
        _category.DisplayOrder = (int)_orderNumeric.Value;
        _category.IsActive = _activeCheck.Checked;

        try
        {
            _services.Masters.SaveCategory(_category);
            _services.ClearMasterCache();
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "保存に失敗しました", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}

/// <summary>利用者の登録・編集。</summary>
public sealed class UserEditForm : Form
{
    private readonly AppServices _services;
    private readonly UserAccount _user;

    private readonly TextBox _loginBox = new();
    private readonly TextBox _nameBox = new();
    private readonly TextBox _emailBox = new();
    private readonly ComboBox _departmentCombo = new();
    private readonly ComboBox _roleCombo = new();
    private readonly CheckBox _activeCheck = new();

    private static readonly (string Code, string Name)[] Roles =
    {
        ("ADMIN", "システム管理者"),
        ("PM", "推進事務局"),
        ("DEV", "市民開発者"),
        ("REVIEWER", "レビュア"),
        ("VIEWER", "閲覧のみ"),
    };

    public UserEditForm(AppServices services, UserAccount? user)
    {
        _services = services;
        _user = user ?? new UserAccount { RoleCode = "DEV", IsActive = true };
        BuildLayout();
        Bind();
    }

    private void BuildLayout()
    {
        Text = _user.UserId == 0 ? "利用者の新規登録" : "利用者の編集";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(520, 300);
        BackColor = Color.White;
        Font = UiTheme.FontNormal;
        ShowInTaskbar = false;

        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            ColumnCount = 2,
            AutoSize = true,
            Padding = new Padding(16, 16, 16, 8),
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        _loginBox.Width = 180;
        _nameBox.Width = 220;
        _emailBox.Width = 280;
        _departmentCombo.DropDownStyle = ComboBoxStyle.DropDownList;
        _departmentCombo.Width = 220;
        _roleCombo.DropDownStyle = ComboBoxStyle.DropDownList;
        _roleCombo.Width = 180;
        _activeCheck.Text = "有効";
        _activeCheck.AutoSize = true;

        var row = 0;
        Add("ログインID", _loginBox);
        Add("氏名", _nameBox);
        Add("所属部署", _departmentCombo);
        Add("役割", _roleCombo);
        Add("メール", _emailBox);
        Add(string.Empty, _activeCheck);

        var note = new Label
        {
            Text = "※ パスワードはこの画面では変更できません（検証用データの初期値は Passw0rd!）。",
            AutoSize = true,
            ForeColor = UiTheme.SubText,
            Font = UiTheme.FontSmall,
        };
        table.Controls.Add(note, 1, row);

        void Add(string label, Control control)
        {
            table.Controls.Add(UiTheme.CreateFieldLabel(label), 0, row);
            control.Margin = new Padding(3, 3, 3, 8);
            table.Controls.Add(control, 1, row);
            row++;
        }

        var footer = new Panel { Dock = DockStyle.Bottom, Height = 52, Padding = new Padding(12, 10, 12, 10) };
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

        Controls.Add(table);
        Controls.Add(footer);
        CancelButton = cancelButton;
    }

    private void Bind()
    {
        var departments = new List<ComboItem> { new(0, "（未設定）") };
        departments.AddRange(_services.Departments.Select(d => new ComboItem(d.DepartmentId, d.DepartmentName)));
        _departmentCombo.DataSource = departments;
        _departmentCombo.DisplayMember = nameof(ComboItem.Text);
        _departmentCombo.ValueMember = nameof(ComboItem.Id);

        _roleCombo.DataSource = Roles.Select((r, i) => new ComboItem(i + 1, r.Name)).ToList();
        _roleCombo.DisplayMember = nameof(ComboItem.Text);
        _roleCombo.ValueMember = nameof(ComboItem.Id);

        _loginBox.Text = _user.LoginId;
        _loginBox.Enabled = _user.UserId == 0;
        _nameBox.Text = _user.UserName;
        _emailBox.Text = _user.Email ?? string.Empty;
        _departmentCombo.SelectedValue = _user.DepartmentId ?? 0;
        _roleCombo.SelectedValue = Array.FindIndex(Roles, r => r.Code == _user.RoleCode) + 1;
        _activeCheck.Checked = _user.IsActive;
    }

    private void Save()
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(_loginBox.Text))
        {
            errors.Add("ログインIDを入力してください。");
        }

        if (string.IsNullOrWhiteSpace(_nameBox.Text))
        {
            errors.Add("氏名を入力してください。");
        }

        if (_user.UserId == 0 && _services.Masters.GetUserByLogin(_loginBox.Text.Trim()) is not null)
        {
            errors.Add($"ログインID「{_loginBox.Text.Trim()}」は既に使用されています。");
        }

        if (errors.Count > 0)
        {
            MessageBox.Show(this, string.Join(Environment.NewLine, errors), "入力内容を確認してください",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _user.LoginId = _loginBox.Text.Trim();
        _user.UserName = _nameBox.Text.Trim();
        _user.Email = string.IsNullOrWhiteSpace(_emailBox.Text) ? null : _emailBox.Text.Trim();
        var departmentId = _departmentCombo.SelectedValue is int id ? id : 0;
        _user.DepartmentId = departmentId == 0 ? null : departmentId;
        var roleIndex = (_roleCombo.SelectedValue as int? ?? 3) - 1;
        _user.RoleCode = Roles[Math.Clamp(roleIndex, 0, Roles.Length - 1)].Code;
        _user.IsActive = _activeCheck.Checked;

        try
        {
            var newId = _services.Masters.SaveUser(_user);
            if (_user.UserId == 0)
            {
                // 新規作成時は初期パスワードを設定する
                var salt = AuthService.CreateSalt(_user.LoginId);
                _services.Masters.UpdatePassword(newId, AuthService.ComputeHash(salt, "Passw0rd!"), salt);
            }

            _services.ClearMasterCache();
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "保存に失敗しました", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
