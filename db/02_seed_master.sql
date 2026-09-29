/* ============================================================================
   市民開発アプリ管理システム  マスタ初期データ
   実行方法: sqlcmd -S .\SQLEXPRESS -E -C -i 02_seed_master.sql
   備考    : 何度実行しても同じ状態になるよう MERGE 相当の処理にしている
   ============================================================================ */
:setvar DbName "CitizenDevMgmtDb"
GO
USE [$(DbName)];
GO
SET NOCOUNT ON;
GO

/* ---------------------------------------------------------------- 部署 */
MERGE dbo.m_department AS tgt
USING (VALUES
    (N'D010', N'情報システム部',       10),
    (N'D020', N'総務部',               20),
    (N'D030', N'人事部',               30),
    (N'D040', N'経理部',               40),
    (N'D050', N'営業企画部',           50),
    (N'D060', N'営業一部',             60),
    (N'D070', N'購買部',               70),
    (N'D080', N'製造部',               80),
    (N'D090', N'品質保証部',           90),
    (N'D100', N'カスタマーサポート部', 100)
) AS src(department_code, department_name, display_order)
ON tgt.department_code = src.department_code
WHEN MATCHED THEN UPDATE SET tgt.department_name = src.department_name,
                             tgt.display_order   = src.display_order,
                             tgt.updated_at      = SYSDATETIME()
WHEN NOT MATCHED THEN INSERT (department_code, department_name, display_order)
                      VALUES (src.department_code, src.department_name, src.display_order);
GO

/* ---------------------------------------------------------------- 目的別カテゴリ（要件①） */
MERGE dbo.m_category AS tgt
USING (VALUES
    (N'EFFICIENCY',  N'業務効率化・自動化',       N'手作業・転記作業の削減、定型処理の自動化を目的とするタスク',          N'#2E75B6', 10),
    (N'PAPERLESS',   N'ペーパーレス・脱紙帳票',   N'紙の申請書・台帳の電子化、押印廃止を目的とするタスク',                N'#548235', 20),
    (N'DATAVIZ',     N'データ可視化・分析',       N'実績の見える化、ダッシュボード化、分析基盤整備を目的とするタスク',    N'#7030A0', 30),
    (N'SHARING',     N'情報共有・社内連携',       N'部門間の情報共有、通知・依頼のフロー化を目的とするタスク',            N'#C55A11', 40),
    (N'GOVERNANCE',  N'内部統制・ガバナンス',     N'棚卸・権限管理・監査対応など統制強化を目的とするタスク',              N'#BF4040', 50),
    (N'CUSTOMER',    N'顧客対応・営業支援',       N'顧客接点の改善、営業活動の支援を目的とするタスク',                    N'#B58B00', 60),
    (N'INTEGRATION', N'基幹システム連携',         N'基幹システム・外部SaaSとのデータ連携を目的とするタスク',              N'#2F9C95', 70),
    (N'ENABLEMENT',  N'人材育成・内製化推進',     N'研修・ガイド整備・コミュニティ運営など内製化定着を目的とするタスク',  N'#6F7B8A', 80)
) AS src(category_code, category_name, purpose_note, color_hex, display_order)
ON tgt.category_code = src.category_code
WHEN MATCHED THEN UPDATE SET tgt.category_name = src.category_name,
                             tgt.purpose_note  = src.purpose_note,
                             tgt.color_hex     = src.color_hex,
                             tgt.display_order = src.display_order,
                             tgt.updated_at    = SYSDATETIME()
WHEN NOT MATCHED THEN INSERT (category_code, category_name, purpose_note, color_hex, display_order)
                      VALUES (src.category_code, src.category_name, src.purpose_note, src.color_hex, src.display_order);
GO

/* ---------------------------------------------------------------- 開発プラットフォーム */
MERGE dbo.m_platform AS tgt
USING (VALUES
    (N'PA_CANVAS',  N'Power Apps（キャンバス）',        N'Microsoft', 10),
    (N'PA_MODEL',   N'Power Apps（モデル駆動）',        N'Microsoft', 20),
    (N'FLOW_CLOUD', N'Power Automate（クラウドフロー）',N'Microsoft', 30),
    (N'FLOW_PAD',   N'Power Automate for desktop',      N'Microsoft', 40),
    (N'POWER_BI',   N'Power BI',                        N'Microsoft', 50),
    (N'COPILOT',    N'Copilot Studio',                  N'Microsoft', 60),
    (N'SP_LIST',    N'SharePoint リスト',               N'Microsoft', 70),
    (N'FORMS',      N'Microsoft Forms',                 N'Microsoft', 80),
    (N'OFFICE_SCR', N'Office スクリプト / Excel VBA',   N'Microsoft', 90),
    (N'KINTONE',    N'kintone',                         N'サイボウズ', 100)
) AS src(platform_code, platform_name, vendor_name, display_order)
ON tgt.platform_code = src.platform_code
WHEN MATCHED THEN UPDATE SET tgt.platform_name = src.platform_name,
                             tgt.vendor_name   = src.vendor_name,
                             tgt.display_order = src.display_order,
                             tgt.updated_at    = SYSDATETIME()
WHEN NOT MATCHED THEN INSERT (platform_code, platform_name, vendor_name, display_order)
                      VALUES (src.platform_code, src.platform_name, src.vendor_name, src.display_order);
GO

/* ---------------------------------------------------------------- タスク状態 */
MERGE dbo.m_status AS tgt
USING (VALUES
    (N'NEW',      N'未着手',       N'NOT_STARTED', N'#9E9E9E', 10),
    (N'REQ',      N'要件定義',     N'IN_PROGRESS', N'#5B9BD5', 20),
    (N'DEV',      N'開発中',       N'IN_PROGRESS', N'#4472C4', 30),
    (N'TEST',     N'テスト中',     N'IN_PROGRESS', N'#ED7D31', 40),
    (N'REVIEW',   N'レビュー待ち', N'IN_PROGRESS', N'#7030A0', 50),
    (N'RELEASED', N'リリース済',   N'DONE',        N'#548235', 60),
    (N'HOLD',     N'保留',         N'SUSPENDED',   N'#A6A600', 70),
    (N'CANCELED', N'中止',         N'CANCELED',    N'#7F7F7F', 80)
) AS src(status_code, status_name, status_kind, color_hex, display_order)
ON tgt.status_code = src.status_code
WHEN MATCHED THEN UPDATE SET tgt.status_name   = src.status_name,
                             tgt.status_kind   = src.status_kind,
                             tgt.color_hex     = src.color_hex,
                             tgt.display_order = src.display_order,
                             tgt.updated_at    = SYSDATETIME()
WHEN NOT MATCHED THEN INSERT (status_code, status_name, status_kind, color_hex, display_order)
                      VALUES (src.status_code, src.status_name, src.status_kind, src.color_hex, src.display_order);
GO

/* ---------------------------------------------------------------- 利用者
   パスワードは全員 Passw0rd! （ローカル検証用）。
   hash = SHA2_256(salt + password) を16進文字列化したもの。
   C#側は Encoding.Unicode（UTF-16LE）で同じ計算をするため HASHBYTES の結果と一致する。 */
DECLARE @pw nvarchar(50) = N'Passw0rd!';

MERGE dbo.m_user AS tgt
USING (VALUES
    (N'admin',    N'管理者 太郎',   N'D010', N'ADMIN',    N'admin@example.local'),
    (N'yamada',   N'山田 健一',     N'D010', N'PM',       N'yamada@example.local'),
    (N'sato',     N'佐藤 美咲',     N'D010', N'PM',       N'sato@example.local'),
    (N'suzuki',   N'鈴木 大輔',     N'D020', N'DEV',      N'suzuki@example.local'),
    (N'takahashi',N'高橋 由紀',     N'D030', N'DEV',      N'takahashi@example.local'),
    (N'tanaka',   N'田中 誠',       N'D040', N'DEV',      N'tanaka@example.local'),
    (N'ito',      N'伊藤 彩',       N'D050', N'DEV',      N'ito@example.local'),
    (N'watanabe', N'渡辺 隆',       N'D060', N'DEV',      N'watanabe@example.local'),
    (N'nakamura', N'中村 千夏',     N'D070', N'DEV',      N'nakamura@example.local'),
    (N'kobayashi',N'小林 直樹',     N'D080', N'DEV',      N'kobayashi@example.local'),
    (N'kato',     N'加藤 沙織',     N'D090', N'DEV',      N'kato@example.local'),
    (N'yoshida',  N'吉田 学',       N'D100', N'DEV',      N'yoshida@example.local'),
    (N'yamamoto', N'山本 恵子',     N'D010', N'REVIEWER', N'yamamoto@example.local'),
    (N'inoue',    N'井上 浩二',     N'D040', N'REVIEWER', N'inoue@example.local'),
    (N'kimura',   N'木村 亜希',     N'D020', N'VIEWER',   N'kimura@example.local')
) AS src(login_id, user_name, department_code, role_code, email)
ON tgt.login_id = src.login_id
WHEN MATCHED THEN UPDATE SET tgt.user_name     = src.user_name,
                             tgt.department_id = (SELECT department_id FROM dbo.m_department d WHERE d.department_code = src.department_code),
                             tgt.role_code     = src.role_code,
                             tgt.email         = src.email,
                             tgt.password_salt = N'S_' + src.login_id,
                             tgt.password_hash = CONVERT(nvarchar(200), HASHBYTES('SHA2_256', N'S_' + src.login_id + @pw), 2),
                             tgt.updated_at    = SYSDATETIME()
WHEN NOT MATCHED THEN INSERT (login_id, user_name, department_id, role_code, email, password_salt, password_hash)
                      VALUES (src.login_id, src.user_name,
                              (SELECT department_id FROM dbo.m_department d WHERE d.department_code = src.department_code),
                              src.role_code, src.email,
                              N'S_' + src.login_id,
                              CONVERT(nvarchar(200), HASHBYTES('SHA2_256', N'S_' + src.login_id + @pw), 2));
GO

SELECT N'm_department' AS table_name, COUNT(*) AS cnt FROM dbo.m_department
UNION ALL SELECT N'm_category', COUNT(*) FROM dbo.m_category
UNION ALL SELECT N'm_platform', COUNT(*) FROM dbo.m_platform
UNION ALL SELECT N'm_status',   COUNT(*) FROM dbo.m_status
UNION ALL SELECT N'm_user',     COUNT(*) FROM dbo.m_user;
GO
PRINT N'マスタ初期データの投入が完了しました。';
GO
