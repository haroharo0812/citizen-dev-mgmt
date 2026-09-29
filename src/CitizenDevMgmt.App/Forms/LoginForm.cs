using CitizenDevMgmt.Core.Models;
using CitizenDevMgmt.Core.Services;

namespace CitizenDevMgmt.App.Forms;

/// <summary>ログイン画面。</summary>
public sealed class LoginForm : Form
{
    private readonly AppServices _services;
    private readonly ComboBox _loginCombo = new();
    private readonly TextBox _passwordBox = new();
    private readonly Label _messageLabel = new();

    public LoginForm(AppServices services)
    {
        _services = services;
        BuildLayout();
        LoadUsers();
    }

    private void BuildLayout()
    {
        Text = "ログイン - 市民開発アプリ管理システム";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(460, 330);
        BackColor = Color.White;
        Font = UiTheme.FontNormal;

        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 96,
            BackColor = UiTheme.HeaderBack,
        };
        header.Controls.Add(new Label
        {
            Text = "市民開発アプリ管理システム",
            Font = new Font(UiTheme.FontFamilyName, 16F, FontStyle.Bold),
            ForeColor = Color.White,
            AutoSize = true,
            Location = new Point(24, 22),
        });
        header.Controls.Add(new Label
        {
            Text = "Citizen Development Application Management System",
            Font = UiTheme.FontSmall,
            ForeColor = Color.FromArgb(185, 202, 226),
            AutoSize = true,
            Location = new Point(26, 58),
        });
        Controls.Add(header);

        var loginLabel = new Label { Text = "ログインID", AutoSize = true, Location = new Point(28, 118), ForeColor = UiTheme.SubText };
        _loginCombo.SetBounds(28, 138, 400, 26);
        _loginCombo.DropDownStyle = ComboBoxStyle.DropDown;
        _loginCombo.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
        _loginCombo.AutoCompleteSource = AutoCompleteSource.ListItems;
        _loginCombo.Font = UiTheme.FontNormal;

        var passwordLabel = new Label { Text = "パスワード", AutoSize = true, Location = new Point(28, 176), ForeColor = UiTheme.SubText };
        _passwordBox.SetBounds(28, 196, 400, 26);
        _passwordBox.UseSystemPasswordChar = true;
        _passwordBox.Font = UiTheme.FontNormal;
        _passwordBox.Text = "Passw0rd!";

        _messageLabel.SetBounds(28, 228, 400, 34);
        _messageLabel.Font = UiTheme.FontSmall;
        _messageLabel.ForeColor = UiTheme.SubText;
        _messageLabel.Text = "※ 検証用データの初期パスワードは Passw0rd! です。";

        var okButton = UiTheme.CreateButton("ログイン", primary: true, width: 140);
        okButton.Location = new Point(288, 270);
        okButton.Click += (_, _) => TryLogin();

        var cancelButton = UiTheme.CreateButton("終了", width: 110);
        cancelButton.Location = new Point(168, 270);
        cancelButton.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        Controls.AddRange(loginLabel, _loginCombo, passwordLabel, _passwordBox, _messageLabel, okButton, cancelButton);

        AcceptButton = okButton;
        CancelButton = cancelButton;
    }

    private void LoadUsers()
    {
        try
        {
            var users = _services.Masters.GetUsers();
            foreach (var user in users)
            {
                _loginCombo.Items.Add(new UserListItem(user));
            }

            if (_loginCombo.Items.Count > 0)
            {
                _loginCombo.SelectedIndex = 0;
            }
        }
        catch (Exception ex)
        {
            _messageLabel.ForeColor = UiTheme.DangerText;
            _messageLabel.Text = "利用者の取得に失敗しました: " + ex.Message;
        }
    }

    private void TryLogin()
    {
        var loginId = _loginCombo.SelectedItem is UserListItem item
            ? item.User.LoginId
            : _loginCombo.Text.Trim();

        var result = _services.Auth.Authenticate(loginId, _passwordBox.Text);
        if (!result.Success || result.User is null)
        {
            _messageLabel.ForeColor = UiTheme.DangerText;
            _messageLabel.Text = result.Message;
            _passwordBox.Focus();
            _passwordBox.SelectAll();
            return;
        }

        _services.CurrentUser = result.User;
        DialogResult = DialogResult.OK;
        Close();
    }

    private sealed record UserListItem(UserAccount User)
    {
        public override string ToString() => $"{User.LoginId}　（{User.UserName} / {User.RoleName}）";
    }
}
