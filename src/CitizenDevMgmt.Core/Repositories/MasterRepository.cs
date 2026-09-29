using CitizenDevMgmt.Core.Data;
using CitizenDevMgmt.Core.Models;
using Microsoft.Data.SqlClient;

namespace CitizenDevMgmt.Core.Repositories;

/// <summary>マスタ（部署・利用者・カテゴリ・プラットフォーム・状態）の読み書き。</summary>
public sealed class MasterRepository
{
    private readonly SqlDatabase _db;

    public MasterRepository(SqlDatabase db) => _db = db;

    // ------------------------------------------------------------------ 部署
    public List<Department> GetDepartments(bool includeInactive = false)
    {
        const string sql = @"
SELECT department_id, department_code, department_name, display_order, is_active
FROM dbo.m_department
WHERE (@includeInactive = 1 OR is_active = 1)
ORDER BY display_order, department_id;";
        return _db.Query(sql, MapDepartment, new { includeInactive });
    }

    private static Department MapDepartment(SqlDataReader r) => new()
    {
        DepartmentId = r.GetInt("department_id"),
        DepartmentCode = r.GetStringOrEmpty("department_code"),
        DepartmentName = r.GetStringOrEmpty("department_name"),
        DisplayOrder = r.GetIntOrDefault("display_order"),
        IsActive = r.GetBoolOrFalse("is_active"),
    };

    // ------------------------------------------------------------------ 利用者
    private const string UserSelect = @"
SELECT u.user_id, u.login_id, u.user_name, u.department_id,
       ISNULL(d.department_name, N'') AS department_name,
       u.email, u.role_code, u.is_active
FROM dbo.m_user u
LEFT JOIN dbo.m_department d ON d.department_id = u.department_id";

    public List<UserAccount> GetUsers(bool includeInactive = false)
    {
        var sql = UserSelect + @"
WHERE (@includeInactive = 1 OR u.is_active = 1)
ORDER BY u.user_id;";
        return _db.Query(sql, MapUser, new { includeInactive });
    }

    public UserAccount? GetUser(int userId)
        => _db.Query(UserSelect + " WHERE u.user_id = @userId;", MapUser, new { userId }).FirstOrDefault();

    public UserAccount? GetUserByLogin(string loginId)
        => _db.Query(UserSelect + " WHERE u.login_id = @loginId;", MapUser, new { loginId }).FirstOrDefault();

    /// <summary>ログイン認証用にハッシュとソルトを取得する。</summary>
    public (string? Hash, string? Salt, bool IsActive) GetPasswordInfo(string loginId)
    {
        const string sql = "SELECT password_hash, password_salt, is_active FROM dbo.m_user WHERE login_id = @loginId;";
        var rows = _db.Query(sql, r => (
            Hash: r.GetNullableString("password_hash"),
            Salt: r.GetNullableString("password_salt"),
            IsActive: r.GetBoolOrFalse("is_active")), new { loginId });
        return rows.Count == 0 ? (null, null, false) : rows[0];
    }

    public void UpdatePassword(int userId, string hash, string salt)
    {
        const string sql = @"
UPDATE dbo.m_user
SET password_hash = @hash, password_salt = @salt, updated_at = SYSDATETIME()
WHERE user_id = @userId;";
        _db.Execute(sql, new { userId, hash, salt });
    }

    public int SaveUser(UserAccount user)
    {
        if (user.UserId == 0)
        {
            const string sql = @"
INSERT INTO dbo.m_user(login_id, user_name, department_id, email, role_code, is_active)
OUTPUT INSERTED.user_id
VALUES(@LoginId, @UserName, @DepartmentId, @Email, @RoleCode, @IsActive);";
            return _db.ExecuteScalar<int>(sql, new
            {
                user.LoginId,
                user.UserName,
                user.DepartmentId,
                user.Email,
                user.RoleCode,
                user.IsActive,
            });
        }

        const string updateSql = @"
UPDATE dbo.m_user
SET login_id = @LoginId, user_name = @UserName, department_id = @DepartmentId,
    email = @Email, role_code = @RoleCode, is_active = @IsActive, updated_at = SYSDATETIME()
WHERE user_id = @UserId;";
        _db.Execute(updateSql, new
        {
            user.UserId,
            user.LoginId,
            user.UserName,
            user.DepartmentId,
            user.Email,
            user.RoleCode,
            user.IsActive,
        });
        return user.UserId;
    }

    private static UserAccount MapUser(SqlDataReader r) => new()
    {
        UserId = r.GetInt("user_id"),
        LoginId = r.GetStringOrEmpty("login_id"),
        UserName = r.GetStringOrEmpty("user_name"),
        DepartmentId = r.GetNullableInt("department_id"),
        DepartmentName = r.GetStringOrEmpty("department_name"),
        Email = r.GetNullableString("email"),
        RoleCode = r.GetStringOrEmpty("role_code"),
        IsActive = r.GetBoolOrFalse("is_active"),
    };

    // ------------------------------------------------------------------ 目的別カテゴリ
    public List<Category> GetCategories(bool includeInactive = false)
    {
        const string sql = @"
SELECT category_id, category_code, category_name, purpose_note, color_hex, display_order, is_active
FROM dbo.m_category
WHERE (@includeInactive = 1 OR is_active = 1)
ORDER BY display_order, category_id;";
        return _db.Query(sql, MapCategory, new { includeInactive });
    }

    public Category? GetCategory(int categoryId)
        => _db.Query(@"
SELECT category_id, category_code, category_name, purpose_note, color_hex, display_order, is_active
FROM dbo.m_category WHERE category_id = @categoryId;", MapCategory, new { categoryId }).FirstOrDefault();

    public int SaveCategory(Category category)
    {
        if (category.CategoryId == 0)
        {
            const string sql = @"
INSERT INTO dbo.m_category(category_code, category_name, purpose_note, color_hex, display_order, is_active)
OUTPUT INSERTED.category_id
VALUES(@CategoryCode, @CategoryName, @PurposeNote, @ColorHex, @DisplayOrder, @IsActive);";
            return _db.ExecuteScalar<int>(sql, new
            {
                category.CategoryCode,
                category.CategoryName,
                category.PurposeNote,
                category.ColorHex,
                category.DisplayOrder,
                category.IsActive,
            });
        }

        const string updateSql = @"
UPDATE dbo.m_category
SET category_code = @CategoryCode, category_name = @CategoryName, purpose_note = @PurposeNote,
    color_hex = @ColorHex, display_order = @DisplayOrder, is_active = @IsActive, updated_at = SYSDATETIME()
WHERE category_id = @CategoryId;";
        _db.Execute(updateSql, new
        {
            category.CategoryId,
            category.CategoryCode,
            category.CategoryName,
            category.PurposeNote,
            category.ColorHex,
            category.DisplayOrder,
            category.IsActive,
        });
        return category.CategoryId;
    }

    /// <summary>カテゴリが使用中（タスク・アプリから参照されている）かを返す。</summary>
    public int CountCategoryUsage(int categoryId)
        => _db.ExecuteScalar<int>(@"
SELECT (SELECT COUNT(*) FROM dbo.t_task WHERE category_id = @categoryId AND is_deleted = 0)
     + (SELECT COUNT(*) FROM dbo.t_app  WHERE category_id = @categoryId);", new { categoryId });

    private static Category MapCategory(SqlDataReader r) => new()
    {
        CategoryId = r.GetInt("category_id"),
        CategoryCode = r.GetStringOrEmpty("category_code"),
        CategoryName = r.GetStringOrEmpty("category_name"),
        PurposeNote = r.GetNullableString("purpose_note"),
        ColorHex = r.GetStringOrEmpty("color_hex"),
        DisplayOrder = r.GetIntOrDefault("display_order"),
        IsActive = r.GetBoolOrFalse("is_active"),
    };

    // ------------------------------------------------------------------ プラットフォーム
    public List<PlatformItem> GetPlatforms(bool includeInactive = false)
    {
        const string sql = @"
SELECT platform_id, platform_code, platform_name, vendor_name, display_order, is_active
FROM dbo.m_platform
WHERE (@includeInactive = 1 OR is_active = 1)
ORDER BY display_order, platform_id;";
        return _db.Query(sql, r => new PlatformItem
        {
            PlatformId = r.GetInt("platform_id"),
            PlatformCode = r.GetStringOrEmpty("platform_code"),
            PlatformName = r.GetStringOrEmpty("platform_name"),
            VendorName = r.GetNullableString("vendor_name"),
            DisplayOrder = r.GetIntOrDefault("display_order"),
            IsActive = r.GetBoolOrFalse("is_active"),
        }, new { includeInactive });
    }

    // ------------------------------------------------------------------ 状態
    public List<TaskStatusDef> GetStatuses(bool includeInactive = false)
    {
        const string sql = @"
SELECT status_id, status_code, status_name, status_kind, color_hex, display_order, is_active
FROM dbo.m_status
WHERE (@includeInactive = 1 OR is_active = 1)
ORDER BY display_order, status_id;";
        return _db.Query(sql, r => new TaskStatusDef
        {
            StatusId = r.GetInt("status_id"),
            StatusCode = r.GetStringOrEmpty("status_code"),
            StatusName = r.GetStringOrEmpty("status_name"),
            StatusKindCode = r.GetStringOrEmpty("status_kind"),
            ColorHex = r.GetStringOrEmpty("color_hex"),
            DisplayOrder = r.GetIntOrDefault("display_order"),
            IsActive = r.GetBoolOrFalse("is_active"),
        }, new { includeInactive });
    }
}
