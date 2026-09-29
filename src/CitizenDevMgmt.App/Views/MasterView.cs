using CitizenDevMgmt.App.Forms;
using CitizenDevMgmt.Core.Models;
using CitizenDevMgmt.Core.Services;

namespace CitizenDevMgmt.App.Views;

/// <summary>マスタ管理（目的別カテゴリ・利用者・状態・プラットフォーム）。</summary>
public sealed class MasterView : WorkspaceView
{
    private readonly TabControl _tabs = new();
    private readonly DataGridView _categoryGrid = new();
    private readonly DataGridView _userGrid = new();
    private readonly DataGridView _statusGrid = new();
    private readonly DataGridView _platformGrid = new();
    private readonly Label _permissionLabel = new();

    public MasterView(AppServices services, MainForm host) : base(services, host)
    {
        BuildLayout();
    }

    public override string ViewTitle => "マスタ管理";

    public override string ViewDescription => "タスクの目的別カテゴリや利用者を保守します。状態・プラットフォームは参照のみです。";

    private void BuildLayout()
    {
        _tabs.Dock = DockStyle.Fill;
        _tabs.Font = UiTheme.FontNormal;

        _tabs.TabPages.Add(BuildCategoryTab());
        _tabs.TabPages.Add(BuildUserTab());
        _tabs.TabPages.Add(BuildReadOnlyTab("状態", _statusGrid, new[]
        {
            ("コード", 110), ("状態名", 160), ("区分", 110), ("表示順", 70),
        }));
        _tabs.TabPages.Add(BuildReadOnlyTab("プラットフォーム", _platformGrid, new[]
        {
            ("コード", 120), ("名称", 260), ("提供元", 140), ("表示順", 70),
        }));

        _permissionLabel.Dock = DockStyle.Bottom;
        _permissionLabel.Height = 24;
        _permissionLabel.Font = UiTheme.FontSmall;
        _permissionLabel.ForeColor = UiTheme.SubText;
        _permissionLabel.TextAlign = ContentAlignment.MiddleLeft;

        Controls.Add(_tabs);
        Controls.Add(_permissionLabel);
    }

    private TabPage BuildCategoryTab()
    {
        var page = new TabPage("目的別カテゴリ") { BackColor = UiTheme.CardBack, Padding = new Padding(10) };

        var commandPanel = new Panel { Dock = DockStyle.Top, Height = 42 };
        var newButton = UiTheme.CreateButton("新規登録", primary: true, width: 100);
        newButton.Dock = DockStyle.Left;
        newButton.Click += (_, _) => EditCategory(null);
        var editButton = UiTheme.CreateButton("編集", width: 84);
        editButton.Dock = DockStyle.Left;
        editButton.Click += (_, _) =>
        {
            if (_categoryGrid.CurrentRow?.Tag is Category category)
            {
                EditCategory(category);
            }
        };
        commandPanel.Controls.Add(editButton);
        commandPanel.Controls.Add(newButton);

        UiTheme.ApplyGridStyle(_categoryGrid);
        _categoryGrid.RowTemplate.Height = 28;
        _categoryGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "color", HeaderText = "色", Width = 44 });
        _categoryGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "code", HeaderText = "コード", Width = 120 });
        _categoryGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "name", HeaderText = "カテゴリ名", Width = 180 });
        _categoryGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "purpose", HeaderText = "目的の説明", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        _categoryGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "usage", HeaderText = "使用件数", Width = 76 });
        _categoryGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "order", HeaderText = "表示順", Width = 64 });
        _categoryGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "active", HeaderText = "有効", Width = 52 });
        _categoryGrid.CellPainting += (_, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex != 0 || _categoryGrid.Rows[e.RowIndex].Tag is not Category category)
            {
                return;
            }

            e.PaintBackground(e.CellBounds, true);
            using var brush = new SolidBrush(UiTheme.ParseColor(category.ColorHex));
            e.Graphics!.FillRectangle(brush, e.CellBounds.X + 8, e.CellBounds.Y + 6, 26, e.CellBounds.Height - 13);
            e.Handled = true;
        };
        _categoryGrid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0 && _categoryGrid.Rows[e.RowIndex].Tag is Category category)
            {
                EditCategory(category);
            }
        };

        page.Controls.Add(_categoryGrid);
        page.Controls.Add(commandPanel);
        return page;
    }

    private TabPage BuildUserTab()
    {
        var page = new TabPage("利用者") { BackColor = UiTheme.CardBack, Padding = new Padding(10) };

        var commandPanel = new Panel { Dock = DockStyle.Top, Height = 42 };
        var newButton = UiTheme.CreateButton("新規登録", primary: true, width: 100);
        newButton.Dock = DockStyle.Left;
        newButton.Click += (_, _) => EditUser(null);
        var editButton = UiTheme.CreateButton("編集", width: 84);
        editButton.Dock = DockStyle.Left;
        editButton.Click += (_, _) =>
        {
            if (_userGrid.CurrentRow?.Tag is UserAccount user)
            {
                EditUser(user);
            }
        };
        commandPanel.Controls.Add(editButton);
        commandPanel.Controls.Add(newButton);

        UiTheme.ApplyGridStyle(_userGrid);
        _userGrid.RowTemplate.Height = 28;
        _userGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "ログインID", Width = 120 });
        _userGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "氏名", Width = 140 });
        _userGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "所属部署", Width = 160 });
        _userGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "役割", Width = 130 });
        _userGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "メール", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        _userGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "有効", Width = 52 });
        _userGrid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0 && _userGrid.Rows[e.RowIndex].Tag is UserAccount user)
            {
                EditUser(user);
            }
        };

        page.Controls.Add(_userGrid);
        page.Controls.Add(commandPanel);
        return page;
    }

    private static TabPage BuildReadOnlyTab(string title, DataGridView grid, (string Header, int Width)[] columns)
    {
        var page = new TabPage(title) { BackColor = UiTheme.CardBack, Padding = new Padding(10) };
        UiTheme.ApplyGridStyle(grid);
        grid.RowTemplate.Height = 28;
        foreach (var (header, width) in columns)
        {
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = header, Width = width });
        }

        page.Controls.Add(grid);
        return page;
    }

    protected override void LoadData()
    {
        var canManage = Services.RequireUser().CanManageMaster;
        _permissionLabel.Text = canManage
            ? "マスタの登録・編集が可能な役割でログインしています。"
            : "現在の役割ではマスタの編集はできません（参照のみ）。";

        // ---- カテゴリ
        _categoryGrid.Rows.Clear();
        foreach (var category in Services.Masters.GetCategories(includeInactive: true))
        {
            var usage = Services.Masters.CountCategoryUsage(category.CategoryId);
            var index = _categoryGrid.Rows.Add(
                string.Empty,
                category.CategoryCode,
                category.CategoryName,
                category.PurposeNote ?? string.Empty,
                $"{usage}件",
                category.DisplayOrder,
                category.IsActive ? "○" : string.Empty);
            _categoryGrid.Rows[index].Tag = category;
        }

        // ---- 利用者
        _userGrid.Rows.Clear();
        foreach (var user in Services.Masters.GetUsers(includeInactive: true))
        {
            var index = _userGrid.Rows.Add(
                user.LoginId,
                user.UserName,
                user.DepartmentName,
                user.RoleName,
                user.Email ?? string.Empty,
                user.IsActive ? "○" : string.Empty);
            _userGrid.Rows[index].Tag = user;
        }

        // ---- 状態
        _statusGrid.Rows.Clear();
        foreach (var status in Services.Masters.GetStatuses(includeInactive: true))
        {
            _statusGrid.Rows.Add(status.StatusCode, status.StatusName,
                EnumMap.ToStatusKindName(status.Kind), status.DisplayOrder);
        }

        // ---- プラットフォーム
        _platformGrid.Rows.Clear();
        foreach (var platform in Services.Masters.GetPlatforms(includeInactive: true))
        {
            _platformGrid.Rows.Add(platform.PlatformCode, platform.PlatformName,
                platform.VendorName ?? string.Empty, platform.DisplayOrder);
        }

        Host.SetStatus("マスタ管理を表示しました。");
    }

    private void EditCategory(Category? category)
    {
        if (!Services.RequireUser().CanManageMaster)
        {
            ShowInfo("この操作を行う権限がありません（管理者・推進事務局のみ）。", "権限");
            return;
        }

        using var form = new CategoryEditForm(Services, category);
        if (form.ShowDialog(this) == DialogResult.OK)
        {
            NotifyDataChanged();
            ReloadData();
        }
    }

    private void EditUser(UserAccount? user)
    {
        if (!Services.RequireUser().CanManageMaster)
        {
            ShowInfo("この操作を行う権限がありません（管理者・推進事務局のみ）。", "権限");
            return;
        }

        using var form = new UserEditForm(Services, user);
        if (form.ShowDialog(this) == DialogResult.OK)
        {
            NotifyDataChanged();
            ReloadData();
        }
    }
}
