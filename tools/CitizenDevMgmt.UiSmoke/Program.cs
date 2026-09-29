using CitizenDevMgmt.App.Forms;
using CitizenDevMgmt.Core.Data;
using CitizenDevMgmt.Core.Services;

namespace CitizenDevMgmt.UiSmoke;

/// <summary>
/// 画面の起動確認とスクリーンショット取得を行う検証ツール。
/// 使い方: dotnet run --project tools/CitizenDevMgmt.UiSmoke -- [出力フォルダ]
/// 各画面を実データで描画して PNG に保存し、例外が出た場合は終了コード 1 を返す。
/// </summary>
internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();

        var outputDirectory = args.Length > 0
            ? args[0]
            : Path.Combine(AppContext.BaseDirectory, "screenshots");
        Directory.CreateDirectory(outputDirectory);

        var log = new List<string>();
        var failed = false;

        try
        {
            var services = new AppServices(AppConfig.Load());
            if (!services.Database.TryConnect(out var message))
            {
                Console.Error.WriteLine("DB接続に失敗: " + message);
                return 2;
            }

            var auth = services.Auth.Authenticate("yamada", "Passw0rd!");
            if (!auth.Success || auth.User is null)
            {
                Console.Error.WriteLine("ログインに失敗: " + auth.Message);
                return 3;
            }

            services.CurrentUser = auth.User;

            // ---- ログイン画面
            Capture(outputDirectory, "01_login", () =>
            {
                var form = new LoginForm(services);
                return (form, null);
            }, log, ref failed);

            // ---- メイン画面の各ビュー
            using var main = new MainForm(services);
            main.Size = new Size(1600, 1000);
            main.StartPosition = FormStartPosition.Manual;
            main.Location = new Point(0, 0);
            main.Show();
            Pump();

            var views = new (string Key, string FileName)[]
            {
                ("dashboard", "02_dashboard"),
                ("tasks", "03_task_list"),
                ("gantt", "04_gantt"),
                ("monthly", "05_monthly"),
                ("apps", "06_app_ledger"),
                ("masters", "07_masters"),
            };

            foreach (var (key, fileName) in views)
            {
                try
                {
                    main.NavigateTo(key);
                    Pump();
                    SaveBitmap(main, Path.Combine(outputDirectory, fileName + ".png"));
                    log.Add($"OK   {fileName} ({main.CurrentView?.ViewTitle})");
                }
                catch (Exception ex)
                {
                    failed = true;
                    log.Add($"NG   {fileName}: {ex}");
                }
            }

            // ---- タスク詳細（チャット付き）
            var chatTask = services.TasksRepository
                .Search(new Core.Models.TaskSearchCondition { Keyword = "見積承認ワークフロー：アプリ開発" }, services.CurrentUserId)
                .FirstOrDefault()
                ?? services.TasksRepository.Search(new Core.Models.TaskSearchCondition(), services.CurrentUserId).First();

            Capture(outputDirectory, "08_task_detail", () =>
            {
                var form = new TaskEditForm(services, chatTask.TaskId) { Size = new Size(1280, 820) };
                return (form, null);
            }, log, ref failed);

            // ---- アプリ編集
            var app = services.Apps.GetAll().First();
            Capture(outputDirectory, "09_app_edit", () =>
            {
                var form = new AppEditForm(services, app.AppId);
                return (form, null);
            }, log, ref failed);

            main.Close();
            Pump();
        }
        catch (Exception ex)
        {
            failed = true;
            log.Add("FATAL " + ex);
        }

        var logPath = Path.Combine(outputDirectory, "smoke-result.txt");
        File.WriteAllLines(logPath, log);
        foreach (var line in log)
        {
            Console.WriteLine(line);
        }

        Console.WriteLine(failed ? "UI SMOKE: FAILED" : "UI SMOKE: OK");
        return failed ? 1 : 0;
    }

    private static void Capture(string directory, string fileName, Func<(Form Form, Action<Form>? Prepare)> factory,
        List<string> log, ref bool failed)
    {
        Form? form = null;
        try
        {
            var (created, prepare) = factory();
            form = created;
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(0, 0);
            form.ShowInTaskbar = false;
            form.Show();
            Pump();
            prepare?.Invoke(form);
            Pump();
            SaveBitmap(form, Path.Combine(directory, fileName + ".png"));
            log.Add($"OK   {fileName} ({form.Text})");
        }
        catch (Exception ex)
        {
            failed = true;
            log.Add($"NG   {fileName}: {ex}");
        }
        finally
        {
            form?.Close();
            form?.Dispose();
            Pump();
        }
    }

    private static void SaveBitmap(Form form, string path)
    {
        using var bitmap = new Bitmap(form.Width, form.Height);
        form.DrawToBitmap(bitmap, new Rectangle(0, 0, form.Width, form.Height));
        bitmap.Save(path, System.Drawing.Imaging.ImageFormat.Png);
    }

    /// <summary>レイアウトと描画を確定させるためにメッセージを処理する。</summary>
    private static void Pump(int rounds = 6)
    {
        for (var i = 0; i < rounds; i++)
        {
            Application.DoEvents();
            Thread.Sleep(80);
        }
    }
}
