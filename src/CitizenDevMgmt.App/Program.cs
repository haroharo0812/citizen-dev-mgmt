using CitizenDevMgmt.App.Forms;
using CitizenDevMgmt.Core.Data;
using CitizenDevMgmt.Core.Services;

namespace CitizenDevMgmt.App;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.SetCompatibleTextRenderingDefault(false);

        AppServices services;
        try
        {
            var config = AppConfig.Load();
            services = new AppServices(config);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"設定の読み込みに失敗しました。{Environment.NewLine}{ex.Message}",
                "市民開発アプリ管理システム", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        if (!services.Database.TryConnect(out var message))
        {
            var text = "データベースに接続できませんでした。" + Environment.NewLine + Environment.NewLine
                       + $"接続先: {services.Database.DescribeTarget()}" + Environment.NewLine
                       + $"内容  : {message}" + Environment.NewLine + Environment.NewLine
                       + "db フォルダの 01_schema.sql / 02_seed_master.sql / 03_seed_demo.sql を実行済みか、"
                       + "appsettings.json の接続文字列をご確認ください。";
            MessageBox.Show(text, "市民開発アプリ管理システム", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        using var login = new LoginForm(services);
        if (login.ShowDialog() != DialogResult.OK || services.CurrentUser is null)
        {
            return;
        }

        Application.Run(new MainForm(services));
    }
}
