using CitizenDevMgmt.App.Views;
using CitizenDevMgmt.Core.Services;

namespace CitizenDevMgmt.App.Forms;

/// <summary>メイン画面。左のナビゲーションで各機能の画面を切り替える。</summary>
public sealed class MainForm : Form
{
    private readonly AppServices _services;
    private readonly Panel _contentPanel = new();
    private readonly Panel _navPanel = new();
    private readonly Label _viewTitleLabel = new();
    private readonly Label _viewDescriptionLabel = new();
    private readonly StatusStrip _statusStrip = new();
    private readonly ToolStripStatusLabel _statusMessage = new();
    private readonly ToolStripStatusLabel _statusConnection = new();
    private readonly ToolStripStatusLabel _statusUser = new();
    private readonly List<NavButton> _navButtons = new();
    private readonly Dictionary<string, WorkspaceView> _views = new();

    private WorkspaceView? _currentView;

    public MainForm(AppServices services)
    {
        _services = services;
        BuildLayout();
        ShowView("dashboard");
    }

    /// <summary>テスト・スクリーンショット取得用に、任意の画面へ切り替える。</summary>
    public void NavigateTo(string key) => ShowView(key);

    public WorkspaceView? CurrentView => _currentView;

    private void BuildLayout()
    {
        var user = _services.RequireUser();

        Text = $"市民開発アプリ管理システム － {_services.Config.OrganizationName}";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1440, 900);
        MinimumSize = new Size(1180, 720);
        BackColor = UiTheme.ContentBack;
        Font = UiTheme.FontNormal;
        KeyPreview = true;

        // ---------------------------------------------------------------- ヘッダー
        var header = new Panel { Dock = DockStyle.Top, Height = 56, BackColor = UiTheme.HeaderBack };
        header.Controls.Add(new Label
        {
            Text = "市民開発アプリ管理システム",
            Font = new Font(UiTheme.FontFamilyName, 13F, FontStyle.Bold),
            ForeColor = Color.White,
            AutoSize = true,
            Location = new Point(18, 15),
        });

        var userLabel = new Label
        {
            Text = $"{user.UserName}（{user.RoleName} / {user.DepartmentName}）",
            Font = UiTheme.FontNormal,
            ForeColor = Color.FromArgb(205, 218, 238),
            AutoSize = true,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
        };
        header.Controls.Add(userLabel);

        var refreshButton = UiTheme.CreateButton("再読み込み(F5)", width: 120);
        refreshButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        refreshButton.Click += (_, _) => ReloadCurrentView();
        header.Controls.Add(refreshButton);

        header.Resize += (_, _) =>
        {
            userLabel.Location = new Point(header.Width - userLabel.Width - 150, 19);
            refreshButton.Location = new Point(header.Width - refreshButton.Width - 16, 13);
        };
        Controls.Add(header);

        // ---------------------------------------------------------------- ナビゲーション
        _navPanel.Dock = DockStyle.Left;
        _navPanel.Width = 208;
        _navPanel.BackColor = UiTheme.NavBack;
        _navPanel.Padding = new Padding(0, 12, 0, 0);
        Controls.Add(_navPanel);

        AddNavButton("dashboard", "ダッシュボード", "全体の状況をひと目で確認");
        AddNavButton("tasks", "タスク一覧・詳細", "目的別カテゴリで絞り込み");
        AddNavButton("gantt", "ガントチャート", "日程と進捗を時系列で確認");
        AddNavButton("monthly", "月別開発状況", "月ごとの起票・完了・工数");
        AddNavButton("apps", "アプリ台帳", "市民開発アプリの管理");
        AddNavButton("masters", "マスタ管理", "カテゴリ・利用者の保守");

        var navFooter = new Label
        {
            Dock = DockStyle.Bottom,
            Height = 64,
            Text = $"　接続先\n　{_services.Database.DescribeTarget()}",
            Font = UiTheme.FontSmall,
            ForeColor = UiTheme.SubText,
            TextAlign = ContentAlignment.MiddleLeft,
        };
        _navPanel.Controls.Add(navFooter);

        // ---------------------------------------------------------------- コンテンツ
        var contentHost = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.ContentBack, Padding = new Padding(16, 12, 16, 8) };
        Controls.Add(contentHost);
        contentHost.BringToFront();

        var titleBar = new Panel { Dock = DockStyle.Top, Height = 52, BackColor = UiTheme.ContentBack };
        _viewTitleLabel.Font = UiTheme.FontTitle;
        _viewTitleLabel.ForeColor = UiTheme.HeaderBack;
        _viewTitleLabel.AutoSize = true;
        _viewTitleLabel.Location = new Point(2, 4);
        _viewDescriptionLabel.Font = UiTheme.FontSmall;
        _viewDescriptionLabel.ForeColor = UiTheme.SubText;
        _viewDescriptionLabel.AutoSize = true;
        _viewDescriptionLabel.Location = new Point(4, 31);
        titleBar.Controls.Add(_viewTitleLabel);
        titleBar.Controls.Add(_viewDescriptionLabel);

        _contentPanel.Dock = DockStyle.Fill;
        _contentPanel.BackColor = UiTheme.ContentBack;

        contentHost.Controls.Add(_contentPanel);
        contentHost.Controls.Add(titleBar);

        // ---------------------------------------------------------------- ステータスバー
        _statusStrip.Items.Add(_statusMessage);
        _statusStrip.Items.Add(new ToolStripStatusLabel { Spring = true });
        _statusStrip.Items.Add(_statusUser);
        _statusStrip.Items.Add(_statusConnection);
        _statusStrip.SizingGrip = false;
        _statusStrip.BackColor = Color.FromArgb(236, 240, 246);
        _statusMessage.Text = "準備完了";
        _statusUser.Text = $"ログイン: {user.UserName}";
        _statusConnection.Text = $"DB: {_services.Database.DescribeTarget()}";
        Controls.Add(_statusStrip);

        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.F5)
            {
                ReloadCurrentView();
            }
        };
    }

    private void AddNavButton(string key, string text, string description)
    {
        var button = new NavButton(key, text, description);
        button.Click += (_, _) => ShowView(key);
        button.Dock = DockStyle.Top;
        _navPanel.Controls.Add(button);
        _navPanel.Controls.SetChildIndex(button, 0);
        _navButtons.Add(button);
    }

    private void ShowView(string key)
    {
        if (!_views.TryGetValue(key, out var view))
        {
            view = CreateView(key);
            _views[key] = view;
        }

        foreach (var button in _navButtons)
        {
            button.SetSelected(button.Key == key);
        }

        if (!ReferenceEquals(_currentView, view))
        {
            _contentPanel.SuspendLayout();
            _contentPanel.Controls.Clear();
            view.Dock = DockStyle.Fill;
            _contentPanel.Controls.Add(view);
            _contentPanel.ResumeLayout();
            _currentView = view;
        }

        _viewTitleLabel.Text = view.ViewTitle;
        _viewDescriptionLabel.Text = view.ViewDescription;
        ReloadCurrentView();
    }

    private WorkspaceView CreateView(string key) => key switch
    {
        "dashboard" => new DashboardView(_services, this),
        "tasks" => new TaskListView(_services, this),
        "gantt" => new GanttView(_services, this),
        "monthly" => new MonthlyView(_services, this),
        "apps" => new AppLedgerView(_services, this),
        "masters" => new MasterView(_services, this),
        _ => throw new ArgumentOutOfRangeException(nameof(key), key, "未知の画面です。"),
    };

    public void ReloadCurrentView()
    {
        if (_currentView is null)
        {
            return;
        }

        try
        {
            Cursor = Cursors.WaitCursor;
            _currentView.ReloadData();
            SetStatus($"{_currentView.ViewTitle} を更新しました（{DateTime.Now:HH:mm:ss}）");
        }
        catch (Exception ex)
        {
            SetStatus("エラー: " + ex.Message, isError: true);
            MessageBox.Show(this, $"データの取得に失敗しました。{Environment.NewLine}{ex.Message}",
                "エラー", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            Cursor = Cursors.Default;
        }
    }

    /// <summary>他の画面のキャッシュを破棄し、次回表示時に再読み込みさせる。</summary>
    public void InvalidateOtherViews()
    {
        foreach (var pair in _views.Where(p => !ReferenceEquals(p.Value, _currentView)).ToList())
        {
            pair.Value.MarkDirty();
        }
    }

    public void SetStatus(string message, bool isError = false)
    {
        _statusMessage.Text = message;
        _statusMessage.ForeColor = isError ? UiTheme.DangerText : Color.FromArgb(40, 52, 70);
    }

    /// <summary>ナビゲーションの1項目。</summary>
    private sealed class NavButton : Panel
    {
        private readonly Label _title = new();
        private readonly Label _description = new();
        private bool _selected;

        public NavButton(string key, string text, string description)
        {
            Key = key;
            Height = 54;
            Cursor = Cursors.Hand;
            BackColor = UiTheme.NavBack;

            _title.Text = text;
            _title.Font = UiTheme.FontBold;
            _title.ForeColor = UiTheme.NavText;
            _title.AutoSize = true;
            _title.Location = new Point(18, 9);

            _description.Text = description;
            _description.Font = UiTheme.FontSmall;
            _description.ForeColor = UiTheme.SubText;
            _description.AutoSize = true;
            _description.Location = new Point(19, 29);

            Controls.Add(_title);
            Controls.Add(_description);

            foreach (Control control in Controls)
            {
                control.Click += (_, e) => OnClick(e);
                control.MouseEnter += (_, e) => OnMouseEnter(e);
                control.MouseLeave += (_, e) => OnMouseLeave(e);
            }
        }

        public string Key { get; }

        public void SetSelected(bool selected)
        {
            _selected = selected;
            BackColor = selected ? UiTheme.NavSelected : UiTheme.NavBack;
            _title.ForeColor = selected ? UiTheme.NavSelectedText : UiTheme.NavText;
            _description.ForeColor = selected ? Color.FromArgb(190, 206, 230) : UiTheme.SubText;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            if (!_selected)
            {
                BackColor = UiTheme.AccentLight;
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (!_selected)
            {
                BackColor = UiTheme.NavBack;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (_selected)
            {
                using var brush = new SolidBrush(UiTheme.Accent);
                e.Graphics.FillRectangle(brush, 0, 0, 4, Height);
            }
        }
    }
}
