using CitizenDevMgmt.App.Forms;
using CitizenDevMgmt.Core.Services;

namespace CitizenDevMgmt.App.Views;

/// <summary>メイン画面に差し込まれる各機能画面の基底クラス。</summary>
public abstract class WorkspaceView : UserControl
{
    protected WorkspaceView(AppServices services, MainForm host)
    {
        Services = services;
        Host = host;
        BackColor = UiTheme.ContentBack;
        Font = UiTheme.FontNormal;
    }

    protected AppServices Services { get; }

    protected MainForm Host { get; }

    /// <summary>画面タイトル。</summary>
    public abstract string ViewTitle { get; }

    /// <summary>タイトル下の説明文。</summary>
    public virtual string ViewDescription => string.Empty;

    /// <summary>他画面での更新により再読み込みが必要になったかどうか。</summary>
    public bool IsDirty { get; private set; } = true;

    public void MarkDirty() => IsDirty = true;

    public void ReloadData()
    {
        LoadData();
        IsDirty = false;
    }

    protected abstract void LoadData();

    /// <summary>他の画面にも影響する更新を行ったときに呼ぶ。</summary>
    protected void NotifyDataChanged()
    {
        Host.InvalidateOtherViews();
    }

    protected void ShowError(Exception ex, string title = "エラー")
        => MessageBox.Show(this, ex.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Error);

    protected void ShowInfo(string message, string title = "情報")
        => MessageBox.Show(this, message, title, MessageBoxButtons.OK, MessageBoxIcon.Information);

    protected bool Confirm(string message, string title = "確認")
        => MessageBox.Show(this, message, title, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
}
