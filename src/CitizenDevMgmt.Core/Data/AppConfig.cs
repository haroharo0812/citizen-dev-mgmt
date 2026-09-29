using System.Text.Json;

namespace CitizenDevMgmt.Core.Data;

/// <summary>
/// appsettings.json から接続文字列などを読み込む。
/// 探索順： 環境変数 CITIZENDEV_CONNECTION → 実行フォルダの appsettings.json → 既定値。
/// </summary>
public sealed class AppConfig
{
    public const string EnvironmentVariableName = "CITIZENDEV_CONNECTION";

    public const string DefaultConnectionString =
        @"Server=.\SQLEXPRESS;Database=CitizenDevMgmtDb;Trusted_Connection=True;TrustServerCertificate=True;Encrypt=False;Application Name=CitizenDevMgmt;";

    public string ConnectionString { get; init; } = DefaultConnectionString;

    /// <summary>画面のタイトルバーなどに表示する組織名。</summary>
    public string OrganizationName { get; init; } = "市民開発推進事務局";

    /// <summary>チャットの自動更新間隔（秒）。0以下で自動更新しない。</summary>
    public int ChatRefreshSeconds { get; init; } = 30;

    /// <summary>設定ファイルの読み込み元（診断表示用）。</summary>
    public string SourceDescription { get; init; } = "既定値";

    public static AppConfig Load(string? baseDirectory = null)
    {
        var envValue = Environment.GetEnvironmentVariable(EnvironmentVariableName);
        if (!string.IsNullOrWhiteSpace(envValue))
        {
            return new AppConfig
            {
                ConnectionString = envValue,
                SourceDescription = $"環境変数 {EnvironmentVariableName}",
            };
        }

        var dir = baseDirectory ?? AppContext.BaseDirectory;
        var path = Path.Combine(dir, "appsettings.json");
        if (!File.Exists(path))
        {
            return new AppConfig();
        }

        try
        {
            using var stream = File.OpenRead(path);
            using var doc = JsonDocument.Parse(stream, new JsonDocumentOptions
            {
                CommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true,
            });

            var root = doc.RootElement;
            var connection = DefaultConnectionString;
            if (root.TryGetProperty("ConnectionStrings", out var cs)
                && cs.TryGetProperty("CitizenDevMgmt", out var value)
                && value.ValueKind == JsonValueKind.String)
            {
                var text = value.GetString();
                if (!string.IsNullOrWhiteSpace(text))
                {
                    connection = text!;
                }
            }

            var organization = "市民開発推進事務局";
            var chatRefresh = 30;
            if (root.TryGetProperty("Application", out var app))
            {
                if (app.TryGetProperty("OrganizationName", out var org) && org.ValueKind == JsonValueKind.String)
                {
                    organization = org.GetString() ?? organization;
                }

                if (app.TryGetProperty("ChatRefreshSeconds", out var refresh) && refresh.TryGetInt32(out var seconds))
                {
                    chatRefresh = seconds;
                }
            }

            return new AppConfig
            {
                ConnectionString = connection,
                OrganizationName = organization,
                ChatRefreshSeconds = chatRefresh,
                SourceDescription = path,
            };
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"設定ファイルの読み込みに失敗しました。({path}) {ex.Message}", ex);
        }
    }
}
