/* ============================================================================
   市民開発アプリ管理システム  スキーマ定義
   対象DB : Microsoft SQL Server 2019 以降 (SQL Server 2022 Express で検証)
   実行方法: sqlcmd -S .\SQLEXPRESS -E -C -i 01_schema.sql
   備考    : :setvar DbName で対象DB名を切り替え可能（テスト用DB作成に使用）
   ============================================================================ */
:setvar DbName "CitizenDevMgmtDb"
GO

USE master;
GO

IF DB_ID(N'$(DbName)') IS NULL
BEGIN
    DECLARE @sql nvarchar(max) = N'CREATE DATABASE [$(DbName)] COLLATE Japanese_CI_AS;';
    EXEC sp_executesql @sql;
END
GO

/* SQL Server Express は新しい DB を AUTO_CLOSE ON で作る。使っていない間に DB が閉じ、
   アプリを起動するたびに開き直して数秒遅れるので OFF にする（既にある DB にも効く） */
IF EXISTS (SELECT 1 FROM sys.databases WHERE name = N'$(DbName)' AND is_auto_close_on = 1)
    ALTER DATABASE [$(DbName)] SET AUTO_CLOSE OFF;
GO

ALTER DATABASE [$(DbName)] SET RECOVERY SIMPLE;
GO

USE [$(DbName)];
GO

/* ---------------------------------------------------------------------------
   既存オブジェクトの削除（再実行可能にするため。子→親の順）
   --------------------------------------------------------------------------- */
IF OBJECT_ID(N'dbo.v_task_list', N'V')        IS NOT NULL DROP VIEW dbo.v_task_list;
IF OBJECT_ID(N'dbo.v_app_summary', N'V')      IS NOT NULL DROP VIEW dbo.v_app_summary;
IF OBJECT_ID(N'dbo.v_task_chat_summary', N'V')IS NOT NULL DROP VIEW dbo.v_task_chat_summary;
GO

IF OBJECT_ID(N'dbo.t_task_comment_read', N'U') IS NOT NULL DROP TABLE dbo.t_task_comment_read;
IF OBJECT_ID(N'dbo.t_task_comment', N'U')      IS NOT NULL DROP TABLE dbo.t_task_comment;
IF OBJECT_ID(N'dbo.t_task_history', N'U')      IS NOT NULL DROP TABLE dbo.t_task_history;
IF OBJECT_ID(N'dbo.t_task_dependency', N'U')   IS NOT NULL DROP TABLE dbo.t_task_dependency;
IF OBJECT_ID(N'dbo.t_task', N'U')              IS NOT NULL DROP TABLE dbo.t_task;
IF OBJECT_ID(N'dbo.t_app', N'U')               IS NOT NULL DROP TABLE dbo.t_app;
IF OBJECT_ID(N'dbo.m_status', N'U')            IS NOT NULL DROP TABLE dbo.m_status;
IF OBJECT_ID(N'dbo.m_platform', N'U')          IS NOT NULL DROP TABLE dbo.m_platform;
IF OBJECT_ID(N'dbo.m_category', N'U')          IS NOT NULL DROP TABLE dbo.m_category;
IF OBJECT_ID(N'dbo.m_user', N'U')              IS NOT NULL DROP TABLE dbo.m_user;
IF OBJECT_ID(N'dbo.m_department', N'U')        IS NOT NULL DROP TABLE dbo.m_department;
GO

/* ===========================================================================
   1. マスタ
   =========================================================================== */

/* 部署マスタ */
CREATE TABLE dbo.m_department
(
    department_id     int            IDENTITY(1,1) NOT NULL,
    department_code   nvarchar(20)   NOT NULL,
    department_name   nvarchar(60)   NOT NULL,
    display_order     int            NOT NULL CONSTRAINT DF_m_department_order   DEFAULT(100),
    is_active         bit            NOT NULL CONSTRAINT DF_m_department_active  DEFAULT(1),
    created_at        datetime2(0)   NOT NULL CONSTRAINT DF_m_department_created DEFAULT(SYSDATETIME()),
    updated_at        datetime2(0)   NOT NULL CONSTRAINT DF_m_department_updated DEFAULT(SYSDATETIME()),
    CONSTRAINT PK_m_department PRIMARY KEY CLUSTERED (department_id),
    CONSTRAINT UQ_m_department_code UNIQUE (department_code)
);
GO

/* 利用者マスタ（役割: ADMIN=管理者 / PM=推進事務局 / DEV=市民開発者 / REVIEWER=レビュア / VIEWER=閲覧のみ） */
CREATE TABLE dbo.m_user
(
    user_id           int            IDENTITY(1,1) NOT NULL,
    login_id          nvarchar(40)   NOT NULL,
    user_name         nvarchar(60)   NOT NULL,
    department_id     int            NULL,
    email             nvarchar(120)  NULL,
    role_code         nvarchar(10)   NOT NULL CONSTRAINT DF_m_user_role     DEFAULT(N'DEV'),
    password_hash     nvarchar(200)  NULL,
    password_salt     nvarchar(60)   NULL,
    is_active         bit            NOT NULL CONSTRAINT DF_m_user_active   DEFAULT(1),
    created_at        datetime2(0)   NOT NULL CONSTRAINT DF_m_user_created  DEFAULT(SYSDATETIME()),
    updated_at        datetime2(0)   NOT NULL CONSTRAINT DF_m_user_updated  DEFAULT(SYSDATETIME()),
    CONSTRAINT PK_m_user PRIMARY KEY CLUSTERED (user_id),
    CONSTRAINT UQ_m_user_login UNIQUE (login_id),
    CONSTRAINT FK_m_user_department FOREIGN KEY (department_id) REFERENCES dbo.m_department(department_id),
    CONSTRAINT CK_m_user_role CHECK (role_code IN (N'ADMIN', N'PM', N'DEV', N'REVIEWER', N'VIEWER'))
);
GO

/* 目的別カテゴリマスタ（要件①：タスクに目的別のカテゴリを持たせる） */
CREATE TABLE dbo.m_category
(
    category_id       int            IDENTITY(1,1) NOT NULL,
    category_code     nvarchar(20)   NOT NULL,
    category_name     nvarchar(60)   NOT NULL,
    purpose_note      nvarchar(200)  NULL,          -- どういう目的のタスクを分類するかの説明
    color_hex         nvarchar(7)    NOT NULL CONSTRAINT DF_m_category_color   DEFAULT(N'#4A7EBB'),
    display_order     int            NOT NULL CONSTRAINT DF_m_category_order   DEFAULT(100),
    is_active         bit            NOT NULL CONSTRAINT DF_m_category_active  DEFAULT(1),
    created_at        datetime2(0)   NOT NULL CONSTRAINT DF_m_category_created DEFAULT(SYSDATETIME()),
    updated_at        datetime2(0)   NOT NULL CONSTRAINT DF_m_category_updated DEFAULT(SYSDATETIME()),
    CONSTRAINT PK_m_category PRIMARY KEY CLUSTERED (category_id),
    CONSTRAINT UQ_m_category_code UNIQUE (category_code),
    CONSTRAINT CK_m_category_color CHECK (color_hex LIKE N'#[0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f]')
);
GO

/* 開発プラットフォームマスタ */
CREATE TABLE dbo.m_platform
(
    platform_id       int            IDENTITY(1,1) NOT NULL,
    platform_code     nvarchar(20)   NOT NULL,
    platform_name     nvarchar(60)   NOT NULL,
    vendor_name       nvarchar(60)   NULL,
    display_order     int            NOT NULL CONSTRAINT DF_m_platform_order   DEFAULT(100),
    is_active         bit            NOT NULL CONSTRAINT DF_m_platform_active  DEFAULT(1),
    created_at        datetime2(0)   NOT NULL CONSTRAINT DF_m_platform_created DEFAULT(SYSDATETIME()),
    updated_at        datetime2(0)   NOT NULL CONSTRAINT DF_m_platform_updated DEFAULT(SYSDATETIME()),
    CONSTRAINT PK_m_platform PRIMARY KEY CLUSTERED (platform_id),
    CONSTRAINT UQ_m_platform_code UNIQUE (platform_code)
);
GO

/* タスク状態マスタ（status_kind で「未着手 / 進行中 / 完了 / 保留 / 中止」に正規化） */
CREATE TABLE dbo.m_status
(
    status_id         int            IDENTITY(1,1) NOT NULL,
    status_code       nvarchar(20)   NOT NULL,
    status_name       nvarchar(40)   NOT NULL,
    status_kind       nvarchar(12)   NOT NULL,
    color_hex         nvarchar(7)    NOT NULL CONSTRAINT DF_m_status_color   DEFAULT(N'#808080'),
    display_order     int            NOT NULL CONSTRAINT DF_m_status_order   DEFAULT(100),
    is_active         bit            NOT NULL CONSTRAINT DF_m_status_active  DEFAULT(1),
    created_at        datetime2(0)   NOT NULL CONSTRAINT DF_m_status_created DEFAULT(SYSDATETIME()),
    updated_at        datetime2(0)   NOT NULL CONSTRAINT DF_m_status_updated DEFAULT(SYSDATETIME()),
    CONSTRAINT PK_m_status PRIMARY KEY CLUSTERED (status_id),
    CONSTRAINT UQ_m_status_code UNIQUE (status_code),
    CONSTRAINT CK_m_status_kind CHECK (status_kind IN (N'NOT_STARTED', N'IN_PROGRESS', N'DONE', N'SUSPENDED', N'CANCELED'))
);
GO

/* ===========================================================================
   2. アプリ台帳
   =========================================================================== */
CREATE TABLE dbo.t_app
(
    app_id            int            IDENTITY(1,1) NOT NULL,
    app_code          nvarchar(20)   NOT NULL,
    app_name          nvarchar(120)  NOT NULL,
    description       nvarchar(1000) NULL,
    department_id     int            NULL,
    owner_user_id     int            NULL,          -- 業務オーナー（アプリの責任者）
    developer_user_id int            NULL,          -- 主担当の市民開発者
    platform_id       int            NULL,
    category_id       int            NULL,          -- アプリ自体の目的別カテゴリ
    lifecycle_status  nvarchar(12)   NOT NULL CONSTRAINT DF_t_app_lifecycle DEFAULT(N'PLAN'),
    risk_level        nvarchar(6)    NOT NULL CONSTRAINT DF_t_app_risk      DEFAULT(N'LOW'),
    user_count        int            NOT NULL CONSTRAINT DF_t_app_usercnt   DEFAULT(0),
    released_on       date           NULL,
    last_review_on    date           NULL,
    next_review_on    date           NULL,
    is_active         bit            NOT NULL CONSTRAINT DF_t_app_active    DEFAULT(1),
    created_at        datetime2(0)   NOT NULL CONSTRAINT DF_t_app_created   DEFAULT(SYSDATETIME()),
    created_by        int            NULL,
    updated_at        datetime2(0)   NOT NULL CONSTRAINT DF_t_app_updated   DEFAULT(SYSDATETIME()),
    updated_by        int            NULL,
    CONSTRAINT PK_t_app PRIMARY KEY CLUSTERED (app_id),
    CONSTRAINT UQ_t_app_code UNIQUE (app_code),
    CONSTRAINT FK_t_app_department FOREIGN KEY (department_id)     REFERENCES dbo.m_department(department_id),
    CONSTRAINT FK_t_app_owner      FOREIGN KEY (owner_user_id)     REFERENCES dbo.m_user(user_id),
    CONSTRAINT FK_t_app_developer  FOREIGN KEY (developer_user_id) REFERENCES dbo.m_user(user_id),
    CONSTRAINT FK_t_app_platform   FOREIGN KEY (platform_id)       REFERENCES dbo.m_platform(platform_id),
    CONSTRAINT FK_t_app_category   FOREIGN KEY (category_id)       REFERENCES dbo.m_category(category_id),
    CONSTRAINT CK_t_app_lifecycle  CHECK (lifecycle_status IN (N'PLAN', N'DEV', N'PILOT', N'PROD', N'SUSPENDED', N'RETIRED')),
    CONSTRAINT CK_t_app_risk       CHECK (risk_level IN (N'LOW', N'MID', N'HIGH')),
    CONSTRAINT CK_t_app_usercnt    CHECK (user_count >= 0)
);
GO

/* ===========================================================================
   3. タスク（要件①②③の中心テーブル）
   =========================================================================== */
CREATE TABLE dbo.t_task
(
    task_id             int            IDENTITY(1,1) NOT NULL,
    task_code           nvarchar(20)   NOT NULL,
    app_id              int            NULL,        -- 対象の市民開発アプリ（アプリ横断タスクはNULL可）
    parent_task_id      int            NULL,        -- WBS 親子（2階層想定）
    category_id         int            NOT NULL,    -- 要件①：目的別カテゴリ（必須）
    status_id           int            NOT NULL,
    priority            tinyint        NOT NULL CONSTRAINT DF_t_task_priority DEFAULT(2),  -- 1:高 2:中 3:低
    title               nvarchar(120)  NOT NULL,
    description         nvarchar(max)  NULL,
    assignee_user_id    int            NULL,
    requester_user_id   int            NULL,
    planned_start_date  date           NULL,
    planned_end_date    date           NULL,
    actual_start_date   date           NULL,
    actual_end_date     date           NULL,
    progress_rate       int            NOT NULL CONSTRAINT DF_t_task_progress  DEFAULT(0),
    estimate_hours      decimal(9,2)   NOT NULL CONSTRAINT DF_t_task_estimate  DEFAULT(0),
    actual_hours        decimal(9,2)   NOT NULL CONSTRAINT DF_t_task_actual    DEFAULT(0),
    is_milestone        bit            NOT NULL CONSTRAINT DF_t_task_milestone DEFAULT(0),
    sort_order          int            NOT NULL CONSTRAINT DF_t_task_sort      DEFAULT(100),
    is_deleted          bit            NOT NULL CONSTRAINT DF_t_task_deleted   DEFAULT(0),
    created_at          datetime2(0)   NOT NULL CONSTRAINT DF_t_task_created   DEFAULT(SYSDATETIME()),
    created_by          int            NULL,
    updated_at          datetime2(0)   NOT NULL CONSTRAINT DF_t_task_updated   DEFAULT(SYSDATETIME()),
    updated_by          int            NULL,
    row_version         rowversion     NOT NULL,
    CONSTRAINT PK_t_task PRIMARY KEY CLUSTERED (task_id),
    CONSTRAINT UQ_t_task_code UNIQUE (task_code),
    CONSTRAINT FK_t_task_app       FOREIGN KEY (app_id)            REFERENCES dbo.t_app(app_id),
    CONSTRAINT FK_t_task_parent    FOREIGN KEY (parent_task_id)    REFERENCES dbo.t_task(task_id),
    CONSTRAINT FK_t_task_category  FOREIGN KEY (category_id)       REFERENCES dbo.m_category(category_id),
    CONSTRAINT FK_t_task_status    FOREIGN KEY (status_id)         REFERENCES dbo.m_status(status_id),
    CONSTRAINT FK_t_task_assignee  FOREIGN KEY (assignee_user_id)  REFERENCES dbo.m_user(user_id),
    CONSTRAINT FK_t_task_requester FOREIGN KEY (requester_user_id) REFERENCES dbo.m_user(user_id),
    CONSTRAINT CK_t_task_progress  CHECK (progress_rate BETWEEN 0 AND 100),
    CONSTRAINT CK_t_task_priority  CHECK (priority IN (1, 2, 3)),
    CONSTRAINT CK_t_task_hours     CHECK (estimate_hours >= 0 AND actual_hours >= 0),
    CONSTRAINT CK_t_task_plan_span CHECK (planned_start_date IS NULL OR planned_end_date IS NULL OR planned_start_date <= planned_end_date),
    CONSTRAINT CK_t_task_act_span  CHECK (actual_start_date  IS NULL OR actual_end_date  IS NULL OR actual_start_date  <= actual_end_date),
    CONSTRAINT CK_t_task_selfparent CHECK (parent_task_id IS NULL OR parent_task_id <> task_id)
);
GO

CREATE INDEX IX_t_task_status   ON dbo.t_task(status_id)        INCLUDE(planned_end_date, progress_rate);
CREATE INDEX IX_t_task_category ON dbo.t_task(category_id);
CREATE INDEX IX_t_task_assignee ON dbo.t_task(assignee_user_id);
CREATE INDEX IX_t_task_app      ON dbo.t_task(app_id);
CREATE INDEX IX_t_task_plan     ON dbo.t_task(planned_start_date, planned_end_date);
CREATE INDEX IX_t_task_parent   ON dbo.t_task(parent_task_id);
GO

/* タスク依存関係（要件②：ガントチャートの依存線と日程整合チェック） */
CREATE TABLE dbo.t_task_dependency
(
    dependency_id       int            IDENTITY(1,1) NOT NULL,
    predecessor_task_id int            NOT NULL,
    successor_task_id   int            NOT NULL,
    dependency_type     nvarchar(2)    NOT NULL CONSTRAINT DF_t_dep_type DEFAULT(N'FS'), -- FS/SS/FF/SF
    lag_days            int            NOT NULL CONSTRAINT DF_t_dep_lag  DEFAULT(0),
    created_at          datetime2(0)   NOT NULL CONSTRAINT DF_t_dep_created DEFAULT(SYSDATETIME()),
    created_by          int            NULL,
    CONSTRAINT PK_t_task_dependency PRIMARY KEY CLUSTERED (dependency_id),
    CONSTRAINT UQ_t_task_dependency UNIQUE (predecessor_task_id, successor_task_id),
    CONSTRAINT FK_t_dep_pred FOREIGN KEY (predecessor_task_id) REFERENCES dbo.t_task(task_id),
    CONSTRAINT FK_t_dep_succ FOREIGN KEY (successor_task_id)   REFERENCES dbo.t_task(task_id),
    CONSTRAINT CK_t_dep_type CHECK (dependency_type IN (N'FS', N'SS', N'FF', N'SF')),
    CONSTRAINT CK_t_dep_self CHECK (predecessor_task_id <> successor_task_id)
);
GO

CREATE INDEX IX_t_dep_succ ON dbo.t_task_dependency(successor_task_id);
GO

/* ===========================================================================
   4. チャット（要件④：各タスクに対するチャット機能）
   =========================================================================== */
CREATE TABLE dbo.t_task_comment
(
    comment_id        bigint         IDENTITY(1,1) NOT NULL,
    task_id           int            NOT NULL,
    parent_comment_id bigint         NULL,          -- 返信（スレッド）
    user_id           int            NOT NULL,
    body              nvarchar(max)  NOT NULL,
    posted_at         datetime2(0)   NOT NULL CONSTRAINT DF_t_comment_posted  DEFAULT(SYSDATETIME()),
    updated_at        datetime2(0)   NULL,
    is_edited         bit            NOT NULL CONSTRAINT DF_t_comment_edited  DEFAULT(0),
    is_system         bit            NOT NULL CONSTRAINT DF_t_comment_system  DEFAULT(0),  -- 状態変更などの自動投稿
    is_deleted        bit            NOT NULL CONSTRAINT DF_t_comment_deleted DEFAULT(0),
    CONSTRAINT PK_t_task_comment PRIMARY KEY CLUSTERED (comment_id),
    CONSTRAINT FK_t_comment_task   FOREIGN KEY (task_id)           REFERENCES dbo.t_task(task_id),
    CONSTRAINT FK_t_comment_user   FOREIGN KEY (user_id)           REFERENCES dbo.m_user(user_id),
    CONSTRAINT FK_t_comment_parent FOREIGN KEY (parent_comment_id) REFERENCES dbo.t_task_comment(comment_id)
);
GO

CREATE INDEX IX_t_comment_task ON dbo.t_task_comment(task_id, posted_at);
GO

/* 既読管理（タスク×利用者で最後に読んだ投稿を保持し、未読件数を算出する） */
CREATE TABLE dbo.t_task_comment_read
(
    task_id              int          NOT NULL,
    user_id              int          NOT NULL,
    last_read_comment_id bigint       NULL,
    last_read_at         datetime2(0) NOT NULL CONSTRAINT DF_t_read_at DEFAULT(SYSDATETIME()),
    CONSTRAINT PK_t_task_comment_read PRIMARY KEY CLUSTERED (task_id, user_id),
    CONSTRAINT FK_t_read_task FOREIGN KEY (task_id) REFERENCES dbo.t_task(task_id),
    CONSTRAINT FK_t_read_user FOREIGN KEY (user_id) REFERENCES dbo.m_user(user_id)
);
GO

/* ===========================================================================
   5. 変更履歴（監査ログ）
   =========================================================================== */
CREATE TABLE dbo.t_task_history
(
    history_id        bigint         IDENTITY(1,1) NOT NULL,
    task_id           int            NOT NULL,
    operation         nvarchar(10)   NOT NULL,      -- INSERT / UPDATE / DELETE
    field_name        nvarchar(60)   NULL,
    old_value         nvarchar(400)  NULL,
    new_value         nvarchar(400)  NULL,
    changed_at        datetime2(0)   NOT NULL CONSTRAINT DF_t_hist_at DEFAULT(SYSDATETIME()),
    changed_by        int            NULL,
    CONSTRAINT PK_t_task_history PRIMARY KEY CLUSTERED (history_id),
    CONSTRAINT FK_t_hist_task FOREIGN KEY (task_id)    REFERENCES dbo.t_task(task_id),
    CONSTRAINT FK_t_hist_user FOREIGN KEY (changed_by) REFERENCES dbo.m_user(user_id),
    CONSTRAINT CK_t_hist_op   CHECK (operation IN (N'INSERT', N'UPDATE', N'DELETE'))
);
GO

CREATE INDEX IX_t_hist_task ON dbo.t_task_history(task_id, changed_at);
GO

/* ===========================================================================
   6. ビュー
   =========================================================================== */
GO
CREATE VIEW dbo.v_task_list
AS
SELECT
    t.task_id,
    t.task_code,
    t.title,
    t.description,
    t.app_id,
    a.app_code,
    a.app_name,
    t.parent_task_id,
    pt.title            AS parent_title,
    t.category_id,
    c.category_name,
    c.color_hex         AS category_color,
    t.status_id,
    s.status_code,
    s.status_name,
    s.status_kind,
    s.color_hex         AS status_color,
    t.priority,
    t.assignee_user_id,
    au.user_name        AS assignee_name,
    t.requester_user_id,
    ru.user_name        AS requester_name,
    d.department_id,
    d.department_name,
    t.planned_start_date,
    t.planned_end_date,
    t.actual_start_date,
    t.actual_end_date,
    t.progress_rate,
    t.estimate_hours,
    t.actual_hours,
    t.is_milestone,
    t.sort_order,
    t.created_at,
    t.updated_at,
    (SELECT COUNT(*) FROM dbo.t_task_comment cm
      WHERE cm.task_id = t.task_id AND cm.is_deleted = 0) AS comment_count,
    CASE
        WHEN s.status_kind IN (N'DONE', N'CANCELED') THEN 0
        WHEN t.planned_end_date IS NULL              THEN 0
        WHEN t.planned_end_date < CAST(GETDATE() AS date) THEN DATEDIFF(day, t.planned_end_date, CAST(GETDATE() AS date))
        ELSE 0
    END AS delay_days
FROM dbo.t_task            t
INNER JOIN dbo.m_category  c  ON c.category_id = t.category_id
INNER JOIN dbo.m_status    s  ON s.status_id   = t.status_id
LEFT  JOIN dbo.t_app       a  ON a.app_id      = t.app_id
LEFT  JOIN dbo.t_task      pt ON pt.task_id    = t.parent_task_id
LEFT  JOIN dbo.m_user      au ON au.user_id    = t.assignee_user_id
LEFT  JOIN dbo.m_user      ru ON ru.user_id    = t.requester_user_id
LEFT  JOIN dbo.m_department d ON d.department_id = a.department_id
WHERE t.is_deleted = 0;
GO

CREATE VIEW dbo.v_app_summary
AS
SELECT
    a.app_id,
    a.app_code,
    a.app_name,
    a.lifecycle_status,
    a.risk_level,
    a.user_count,
    a.released_on,
    a.next_review_on,
    d.department_name,
    p.platform_name,
    c.category_name,
    ou.user_name  AS owner_name,
    du.user_name  AS developer_name,
    (SELECT COUNT(*)      FROM dbo.t_task t WHERE t.app_id = a.app_id AND t.is_deleted = 0) AS task_count,
    (SELECT COUNT(*)      FROM dbo.t_task t INNER JOIN dbo.m_status s ON s.status_id = t.status_id
      WHERE t.app_id = a.app_id AND t.is_deleted = 0 AND s.status_kind = N'DONE')           AS done_task_count,
    (SELECT ISNULL(SUM(t.estimate_hours), 0) FROM dbo.t_task t WHERE t.app_id = a.app_id AND t.is_deleted = 0) AS estimate_hours,
    (SELECT ISNULL(SUM(t.actual_hours),   0) FROM dbo.t_task t WHERE t.app_id = a.app_id AND t.is_deleted = 0) AS actual_hours
FROM dbo.t_app a
LEFT JOIN dbo.m_department d ON d.department_id = a.department_id
LEFT JOIN dbo.m_platform   p ON p.platform_id   = a.platform_id
LEFT JOIN dbo.m_category   c ON c.category_id   = a.category_id
LEFT JOIN dbo.m_user       ou ON ou.user_id     = a.owner_user_id
LEFT JOIN dbo.m_user       du ON du.user_id     = a.developer_user_id;
GO

CREATE VIEW dbo.v_task_chat_summary
AS
SELECT
    t.task_id,
    COUNT(cm.comment_id)   AS comment_count,
    MAX(cm.posted_at)      AS last_posted_at
FROM dbo.t_task t
LEFT JOIN dbo.t_task_comment cm ON cm.task_id = t.task_id AND cm.is_deleted = 0
WHERE t.is_deleted = 0
GROUP BY t.task_id;
GO

PRINT N'スキーマ作成が完了しました。';
GO
