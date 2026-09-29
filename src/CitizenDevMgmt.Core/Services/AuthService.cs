using System.Security.Cryptography;
using System.Text;
using CitizenDevMgmt.Core.Models;
using CitizenDevMgmt.Core.Repositories;

namespace CitizenDevMgmt.Core.Services;

public sealed record AuthResult(bool Success, UserAccount? User, string Message);

/// <summary>
/// ログイン認証。
/// パスワードは SHA-256(ソルト + パスワード) の16進文字列で保持する。
/// SQL Server の HASHBYTES('SHA2_256', nvarchar) と一致させるため UTF-16LE でハッシュ化する。
/// </summary>
public sealed class AuthService
{
    private readonly MasterRepository _masters;

    public AuthService(MasterRepository masters) => _masters = masters;

    public static string ComputeHash(string salt, string password)
    {
        var bytes = Encoding.Unicode.GetBytes(salt + password);
        return Convert.ToHexString(SHA256.HashData(bytes));
    }

    public static string CreateSalt(string loginId) => "S_" + loginId;

    public AuthResult Authenticate(string loginId, string password)
    {
        if (string.IsNullOrWhiteSpace(loginId))
        {
            return new AuthResult(false, null, "ログインIDを入力してください。");
        }

        var (hash, salt, isActive) = _masters.GetPasswordInfo(loginId.Trim());
        if (hash is null || salt is null)
        {
            return new AuthResult(false, null, "ログインIDまたはパスワードが正しくありません。");
        }

        if (!isActive)
        {
            return new AuthResult(false, null, "このアカウントは無効化されています。管理者に連絡してください。");
        }

        var computed = ComputeHash(salt, password ?? string.Empty);
        if (!CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(computed), Encoding.ASCII.GetBytes(hash)))
        {
            return new AuthResult(false, null, "ログインIDまたはパスワードが正しくありません。");
        }

        var user = _masters.GetUserByLogin(loginId.Trim());
        return user is null
            ? new AuthResult(false, null, "利用者情報を取得できませんでした。")
            : new AuthResult(true, user, $"{user.UserName} としてログインしました。");
    }

    /// <summary>パスワードを変更する。</summary>
    public AuthResult ChangePassword(UserAccount user, string currentPassword, string newPassword)
    {
        var verify = Authenticate(user.LoginId, currentPassword);
        if (!verify.Success)
        {
            return new AuthResult(false, null, "現在のパスワードが正しくありません。");
        }

        if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 8)
        {
            return new AuthResult(false, null, "新しいパスワードは8文字以上で入力してください。");
        }

        var salt = CreateSalt(user.LoginId);
        _masters.UpdatePassword(user.UserId, ComputeHash(salt, newPassword), salt);
        return new AuthResult(true, user, "パスワードを変更しました。");
    }
}
