using CitizenDevMgmt.Core.Models;
using CitizenDevMgmt.Core.Services;

namespace CitizenDevMgmt.App.Controls;

/// <summary>
/// タスクごとのチャット（要件④）。
/// 投稿の表示・投稿・編集・削除・既読管理を担当する。
/// </summary>
public sealed class ChatPanel : UserControl
{
    private readonly AppServices _services;
    private readonly FlowLayoutPanel _messageHost = new();
    private readonly TextBox _inputBox = new();
    private readonly Button _sendButton;
    private readonly Button _refreshButton;
    private readonly Label _headerLabel = new();
    private readonly Label _hintLabel = new();
    private readonly System.Windows.Forms.Timer _autoRefreshTimer = new();

    private int _taskId;
    private long _lastLoadedCommentId;

    public ChatPanel(AppServices services)
    {
        _services = services;
        _sendButton = UiTheme.CreateButton("送信 (Ctrl+Enter)", primary: true, width: 140);
        _refreshButton = UiTheme.CreateButton("更新", width: 70);

        BuildLayout();

        if (_services.Config.ChatRefreshSeconds > 0)
        {
            _autoRefreshTimer.Interval = _services.Config.ChatRefreshSeconds * 1000;
            _autoRefreshTimer.Tick += (_, _) => ReloadIfChanged();
        }
    }

    /// <summary>投稿が行われたとき（件数表示の更新用）。</summary>
    public event EventHandler? CommentPosted;

    public int CommentCount { get; private set; }

    private void BuildLayout()
    {
        BackColor = UiTheme.CardBack;
        Padding = new Padding(0);

        _headerLabel.Dock = DockStyle.Top;
        _headerLabel.Height = 28;
        _headerLabel.Font = UiTheme.FontBold;
        _headerLabel.ForeColor = UiTheme.HeaderBack;
        _headerLabel.TextAlign = ContentAlignment.MiddleLeft;
        _headerLabel.Padding = new Padding(8, 0, 0, 0);
        _headerLabel.Text = "チャット";

        _messageHost.Dock = DockStyle.Fill;
        _messageHost.FlowDirection = FlowDirection.TopDown;
        _messageHost.WrapContents = false;
        _messageHost.AutoScroll = true;
        _messageHost.BackColor = Color.FromArgb(247, 249, 252);
        _messageHost.Padding = new Padding(8, 8, 8, 8);
        _messageHost.Resize += (_, _) => AdjustBubbleWidths();

        var inputPanel = new Panel { Dock = DockStyle.Bottom, Height = 108, BackColor = UiTheme.CardBack, Padding = new Padding(8, 6, 8, 6) };

        _inputBox.Multiline = true;
        _inputBox.ScrollBars = ScrollBars.Vertical;
        _inputBox.Dock = DockStyle.Fill;
        _inputBox.Font = UiTheme.FontNormal;
        _inputBox.MaxLength = CommentService.MaxBodyLength;
        _inputBox.KeyDown += InputBoxOnKeyDown;

        var buttonRow = new Panel { Dock = DockStyle.Bottom, Height = 36 };
        _sendButton.Dock = DockStyle.Right;
        _sendButton.Click += (_, _) => Post();
        _refreshButton.Dock = DockStyle.Right;
        _refreshButton.Click += (_, _) => Reload();

        _hintLabel.Dock = DockStyle.Fill;
        _hintLabel.Font = UiTheme.FontSmall;
        _hintLabel.ForeColor = UiTheme.SubText;
        _hintLabel.TextAlign = ContentAlignment.MiddleLeft;
        _hintLabel.Text = "投稿内容はタスクの関係者全員が閲覧できます。";

        buttonRow.Controls.Add(_hintLabel);
        buttonRow.Controls.Add(_sendButton);
        buttonRow.Controls.Add(_refreshButton);

        inputPanel.Controls.Add(_inputBox);
        inputPanel.Controls.Add(buttonRow);

        Controls.Add(_messageHost);
        Controls.Add(inputPanel);
        Controls.Add(_headerLabel);
    }

    private void InputBoxOnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter && e.Control)
        {
            e.SuppressKeyPress = true;
            Post();
        }
    }

    /// <summary>表示対象のタスクを設定する。taskId が 0 のときは投稿不可。</summary>
    public void SetTask(int taskId)
    {
        _taskId = taskId;
        _inputBox.Enabled = taskId > 0 && _services.RequireUser().Role != UserRole.Viewer;
        _sendButton.Enabled = _inputBox.Enabled;
        Reload();

        if (taskId > 0 && _services.Config.ChatRefreshSeconds > 0)
        {
            _autoRefreshTimer.Start();
        }
        else
        {
            _autoRefreshTimer.Stop();
        }
    }

    public void StopAutoRefresh() => _autoRefreshTimer.Stop();

    private void ReloadIfChanged()
    {
        if (_taskId <= 0 || !Visible || FindForm() is not { } form || !form.Visible)
        {
            return;
        }

        try
        {
            var comments = _services.Comments.GetThread(_taskId, _services.CurrentUserId);
            var lastId = comments.Count == 0 ? 0 : comments[^1].CommentId;
            if (lastId != _lastLoadedCommentId)
            {
                Render(comments);
            }
        }
        catch
        {
            // 自動更新の失敗は利用者の操作を妨げないため無視する
        }
    }

    public void Reload()
    {
        if (_taskId <= 0)
        {
            _messageHost.Controls.Clear();
            _headerLabel.Text = "チャット（タスクを保存すると利用できます）";
            CommentCount = 0;
            return;
        }

        var comments = _services.Comments.GetThread(_taskId, _services.CurrentUserId);
        Render(comments);
        _services.Comments.MarkAsRead(_taskId, _services.CurrentUserId);
    }

    private void Render(List<TaskComment> comments)
    {
        CommentCount = comments.Count;
        _lastLoadedCommentId = comments.Count == 0 ? 0 : comments[^1].CommentId;

        var unreadCount = comments.Count(c => c.IsUnread);
        _headerLabel.Text = unreadCount > 0
            ? $"チャット（{comments.Count}件 / 未読 {unreadCount}件）"
            : $"チャット（{comments.Count}件）";

        _messageHost.SuspendLayout();
        _messageHost.Controls.Clear();

        if (comments.Count == 0)
        {
            _messageHost.Controls.Add(new Label
            {
                Text = "まだ投稿はありません。確認したいことや決まったことを記録してください。",
                AutoSize = true,
                ForeColor = UiTheme.SubText,
                Font = UiTheme.FontNormal,
                Margin = new Padding(6, 10, 6, 6),
            });
        }

        var unreadMarked = false;
        foreach (var comment in comments)
        {
            if (comment.IsUnread && !unreadMarked)
            {
                unreadMarked = true;
                _messageHost.Controls.Add(CreateUnreadSeparator());
            }

            _messageHost.Controls.Add(new MessageBubble(comment, _services.CurrentUserId, OnEditRequested, OnDeleteRequested));
        }

        _messageHost.ResumeLayout();
        AdjustBubbleWidths();
        ScrollToBottom();
    }

    private Control CreateUnreadSeparator()
    {
        var label = new Label
        {
            Text = "─────  ここから未読  ─────",
            AutoSize = true,
            Font = UiTheme.FontSmall,
            ForeColor = UiTheme.DangerText,
            Margin = new Padding(6, 8, 6, 4),
        };
        return label;
    }

    private void AdjustBubbleWidths()
    {
        var maxWidth = Math.Max(160, _messageHost.ClientSize.Width - 34);
        foreach (Control control in _messageHost.Controls)
        {
            if (control is MessageBubble bubble)
            {
                bubble.ApplyMaxWidth(maxWidth);
            }
        }
    }

    private void ScrollToBottom()
    {
        if (_messageHost.Controls.Count == 0)
        {
            return;
        }

        var last = _messageHost.Controls[^1];
        _messageHost.ScrollControlIntoView(last);
    }

    private void Post()
    {
        if (_taskId <= 0)
        {
            return;
        }

        var result = _services.Comments.Post(_taskId, _services.RequireUser(), _inputBox.Text);
        if (!result.Success)
        {
            MessageBox.Show(this, result.Message, "チャット", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _inputBox.Clear();
        Reload();
        CommentPosted?.Invoke(this, EventArgs.Empty);
    }

    private void OnEditRequested(TaskComment comment)
    {
        using var dialog = new TextInputDialog("投稿の編集", comment.Body);
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        var result = _services.Comments.Edit(comment.CommentId, _services.RequireUser(), dialog.InputText);
        if (!result.Success)
        {
            MessageBox.Show(this, result.Message, "チャット", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        Reload();
    }

    private void OnDeleteRequested(TaskComment comment)
    {
        if (MessageBox.Show(this, "この投稿を削除します。よろしいですか？", "確認",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
        {
            return;
        }

        var result = _services.Comments.Delete(comment.CommentId, _services.RequireUser());
        if (!result.Success)
        {
            MessageBox.Show(this, result.Message, "チャット", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        Reload();
        CommentPosted?.Invoke(this, EventArgs.Empty);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _autoRefreshTimer.Stop();
            _autoRefreshTimer.Dispose();
        }

        base.Dispose(disposing);
    }

    /// <summary>1件分の吹き出し。</summary>
    private sealed class MessageBubble : Panel
    {
        private readonly Label _bodyLabel = new();
        private readonly Label _headerLabel = new();
        private readonly TaskComment _comment;

        public MessageBubble(TaskComment comment, int currentUserId, Action<TaskComment> onEdit, Action<TaskComment> onDelete)
        {
            _comment = comment;
            var isOwn = comment.UserId == currentUserId;

            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Margin = new Padding(4, 3, 4, 3);
            Padding = new Padding(10, 6, 10, 8);
            BackColor = comment.IsSystem
                ? Color.FromArgb(252, 248, 232)
                : isOwn ? Color.FromArgb(223, 238, 252) : Color.White;

            var timeText = comment.PostedAt.ToString("yyyy/MM/dd HH:mm");
            var roleName = EnumMap.ToRoleName(EnumMap.ToUserRole(comment.RoleCode));
            var headerText = comment.IsSystem
                ? $"システム記録　{timeText}"
                : $"{comment.UserName}（{roleName}{(string.IsNullOrEmpty(comment.DepartmentName) ? string.Empty : " / " + comment.DepartmentName)}）　{timeText}";
            if (comment.IsEdited)
            {
                headerText += "　編集済み";
            }

            _headerLabel.Text = headerText;
            _headerLabel.AutoSize = true;
            _headerLabel.Font = UiTheme.FontSmall;
            _headerLabel.ForeColor = comment.IsSystem ? UiTheme.WarnText : UiTheme.SubText;
            _headerLabel.Location = new Point(10, 6);

            _bodyLabel.Text = comment.Body;
            _bodyLabel.AutoSize = true;
            _bodyLabel.Font = comment.IsSystem ? new Font(UiTheme.FontFamilyName, 9F, FontStyle.Italic) : UiTheme.FontNormal;
            _bodyLabel.ForeColor = Color.FromArgb(32, 42, 58);
            _bodyLabel.Location = new Point(10, 24);

            Controls.Add(_headerLabel);
            Controls.Add(_bodyLabel);

            if (!comment.IsSystem && isOwn)
            {
                var menu = new ContextMenuStrip();
                menu.Items.Add("編集", null, (_, _) => onEdit(_comment));
                menu.Items.Add("削除", null, (_, _) => onDelete(_comment));
                ContextMenuStrip = menu;
                _bodyLabel.ContextMenuStrip = menu;
                _headerLabel.ContextMenuStrip = menu;
            }

            Paint += (_, e) =>
            {
                using var pen = new Pen(comment.IsUnread ? UiTheme.DangerText : Color.FromArgb(220, 226, 236));
                e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            };
        }

        public void ApplyMaxWidth(int maxWidth)
        {
            var width = Math.Max(200, Math.Min(maxWidth, 720));
            _bodyLabel.MaximumSize = new Size(width - 24, 0);
            _headerLabel.MaximumSize = new Size(width - 24, 0);
            MinimumSize = new Size(Math.Min(width, 320), 0);
            MaximumSize = new Size(width, 0);
            _bodyLabel.Location = new Point(10, _headerLabel.Bottom + 4);
        }
    }
}

/// <summary>複数行のテキストを編集する簡易ダイアログ。</summary>
public sealed class TextInputDialog : Form
{
    private readonly TextBox _textBox = new();

    public TextInputDialog(string title, string initialText)
    {
        Text = title;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = false;
        MaximizeBox = false;
        ClientSize = new Size(520, 260);
        BackColor = Color.White;
        Font = UiTheme.FontNormal;

        _textBox.Multiline = true;
        _textBox.ScrollBars = ScrollBars.Vertical;
        _textBox.Dock = DockStyle.Fill;
        _textBox.Text = initialText;
        _textBox.Font = UiTheme.FontNormal;

        var buttonPanel = new Panel { Dock = DockStyle.Bottom, Height = 46, Padding = new Padding(8) };
        var okButton = UiTheme.CreateButton("保存", primary: true, width: 110);
        okButton.Dock = DockStyle.Right;
        okButton.Click += (_, _) =>
        {
            DialogResult = DialogResult.OK;
            Close();
        };
        var cancelButton = UiTheme.CreateButton("キャンセル", width: 110);
        cancelButton.Dock = DockStyle.Right;
        cancelButton.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        buttonPanel.Controls.Add(okButton);
        buttonPanel.Controls.Add(cancelButton);

        var host = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10) };
        host.Controls.Add(_textBox);

        Controls.Add(host);
        Controls.Add(buttonPanel);

        AcceptButton = null;
        CancelButton = cancelButton;
    }

    public string InputText => _textBox.Text;
}
