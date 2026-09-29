/* ============================================================================
   市民開発アプリ管理システム  デモデータ（動作検証用）
   実行方法: sqlcmd -S .\SQLEXPRESS -E -C -i 03_seed_demo.sql
   特徴    : 日付はすべて「実行時点の年の1月1日」を基準に相対生成するため、
             いつ実行してもガントチャート／月別集計が成立する。
   注意    : 明細系テーブル(t_app 以降)は全件削除してから再投入する。
   ============================================================================ */
:setvar DbName "CitizenDevMgmtDb"
GO
USE [$(DbName)];
GO
SET NOCOUNT ON;
GO

/* ---------------------------------------------------------------- 既存明細の削除 */
DELETE FROM dbo.t_task_comment_read;
DELETE FROM dbo.t_task_comment;
DELETE FROM dbo.t_task_history;
DELETE FROM dbo.t_task_dependency;
UPDATE dbo.t_task SET parent_task_id = NULL;
DELETE FROM dbo.t_task;
DELETE FROM dbo.t_app;
/* 空のテーブルに対する RESEED は「指定した値そのもの」が次の採番値になる。
   0 を指定すると task_id = 0 のタスクが生まれ、アプリ側で「未登録(0)」と区別できなくなるため 1 を指定する。 */
DBCC CHECKIDENT('dbo.t_task',         RESEED, 1) WITH NO_INFOMSGS;
DBCC CHECKIDENT('dbo.t_app',          RESEED, 1) WITH NO_INFOMSGS;
DBCC CHECKIDENT('dbo.t_task_comment', RESEED, 1) WITH NO_INFOMSGS;
DBCC CHECKIDENT('dbo.t_task_history', RESEED, 1) WITH NO_INFOMSGS;
GO

/* ============================================================================
   1. アプリ台帳
   ============================================================================ */
DECLARE @y0 date = DATEFROMPARTS(YEAR(GETDATE()), 1, 1);

INSERT INTO dbo.t_app
    (app_code, app_name, description, department_id, owner_user_id, developer_user_id,
     platform_id, category_id, lifecycle_status, risk_level, user_count,
     released_on, last_review_on, next_review_on, created_by, updated_by)
SELECT
    s.app_code, s.app_name, s.description,
    (SELECT department_id FROM dbo.m_department d WHERE d.department_code = s.department_code),
    (SELECT user_id FROM dbo.m_user u WHERE u.login_id = s.owner_login),
    (SELECT user_id FROM dbo.m_user u WHERE u.login_id = s.developer_login),
    (SELECT platform_id FROM dbo.m_platform p WHERE p.platform_code = s.platform_code),
    (SELECT category_id FROM dbo.m_category c WHERE c.category_code = s.category_code),
    s.lifecycle_status, s.risk_level, s.user_count,
    CASE WHEN s.released_offset IS NULL THEN NULL ELSE DATEADD(day, s.released_offset, @y0) END,
    CASE WHEN s.released_offset IS NULL THEN NULL ELSE DATEADD(day, s.released_offset + 60, @y0) END,
    CASE WHEN s.released_offset IS NULL THEN NULL ELSE DATEADD(day, s.released_offset + 240, @y0) END,
    (SELECT user_id FROM dbo.m_user u WHERE u.login_id = N'yamada'),
    (SELECT user_id FROM dbo.m_user u WHERE u.login_id = N'yamada')
FROM (VALUES
 (N'APP-001', N'経費申請ペーパーレス化アプリ',   N'紙の経費精算書をキャンバスアプリ化し、承認は Power Automate で回す。月間およそ400件の申請を電子化する。', N'D020', N'kimura',   N'suzuki',    N'PA_CANVAS',  N'PAPERLESS',   N'PROD',  N'MID',  320,  95),
 (N'APP-002', N'勤怠打刻もれリマインダー',       N'勤怠システムの未打刻者を毎朝抽出し、Teams へ個別通知するクラウドフロー。',                                 N'D030', N'takahashi',N'takahashi', N'FLOW_CLOUD', N'EFFICIENCY',  N'PROD',  N'LOW',  850,  40),
 (N'APP-003', N'請求書受領状況ダッシュボード',   N'受領・計上・支払のステータスを Power BI で可視化し、経理の月次確認を効率化する。',                          N'D040', N'inoue',    N'tanaka',    N'POWER_BI',   N'DATAVIZ',     N'PROD',  N'MID',   45, 130),
 (N'APP-004', N'営業日報アプリ',                 N'訪問記録をスマートフォンから登録し、案件ごとの活動履歴を蓄積する。',                                       N'D060', N'watanabe', N'watanabe',  N'PA_CANVAS',  N'CUSTOMER',    N'PILOT', N'MID',   60, 200),
 (N'APP-005', N'見積承認ワークフロー',           N'見積書の社内承認を電子化し、承認期限超過時にエスカレーションする。',                                       N'D050', N'ito',      N'ito',       N'FLOW_CLOUD', N'EFFICIENCY',  N'DEV',   N'HIGH',   0, NULL),
 (N'APP-006', N'購買発注RPA',                    N'基幹システムへの発注データ入力を Power Automate for desktop で自動化する。',                                N'D070', N'nakamura', N'nakamura',  N'FLOW_PAD',   N'INTEGRATION', N'DEV',   N'HIGH',   0, NULL),
 (N'APP-007', N'設備点検記録アプリ',             N'点検チェックシートをタブレット入力に切り替え、写真添付と自動集計を行う。',                                 N'D080', N'kobayashi',N'kobayashi', N'PA_CANVAS',  N'PAPERLESS',   N'PILOT', N'MID',   35, 215),
 (N'APP-008', N'品質不具合報告ボット',           N'不具合発生時の一次受付を Copilot Studio のエージェントで行い、担当部門へ振り分ける。',                      N'D090', N'kato',     N'kato',      N'COPILOT',    N'SHARING',     N'DEV',   N'MID',    0, NULL),
 (N'APP-009', N'問い合わせナレッジ検索',         N'サポート窓口の過去問い合わせを検索できるエージェント。企画段階。',                                         N'D100', N'yoshida',  N'yoshida',   N'COPILOT',    N'CUSTOMER',    N'PLAN',  N'MID',    0, NULL),
 (N'APP-010', N'市民開発アプリ棚卸台帳',         N'全社の市民開発アプリを登録・棚卸するための管理台帳。情報システム部が運用する。',                           N'D010', N'yamada',   N'sato',      N'SP_LIST',    N'GOVERNANCE',  N'PROD',  N'LOW',   60,  25),
 (N'APP-011', N'稟議書電子化アプリ',             N'稟議の起案から決裁までをモデル駆動アプリで管理し、決裁文書を電子保存する。',                               N'D020', N'kimura',   N'suzuki',    N'PA_MODEL',   N'PAPERLESS',   N'DEV',   N'HIGH',   0, NULL),
 (N'APP-012', N'在庫アラート通知',               N'在庫数が閾値を下回った際に製造・購買へ通知する。企画段階。',                                               N'D080', N'kobayashi',N'kobayashi', N'FLOW_CLOUD', N'INTEGRATION', N'PLAN',  N'LOW',    0, NULL)
) AS s(app_code, app_name, description, department_code, owner_login, developer_login,
       platform_code, category_code, lifecycle_status, risk_level, user_count, released_offset);
GO

/* ============================================================================
   2. タスク
      2-1. アプリごとの親タスク（サマリ行）
      2-2. 標準フェーズ（7工程）を子タスクとして自動生成
      2-3. アプリ横断タスク（推進事務局の活動）
   ============================================================================ */
DECLARE @y0 date = DATEFROMPARTS(YEAR(GETDATE()), 1, 1);

/* アプリごとの着手日オフセットと、どこまで完了しているか（done_phase）を定義 */
DECLARE @plan TABLE
(
    app_code     nvarchar(20) PRIMARY KEY,
    start_offset int,          /* 1/1 からの着手日オフセット */
    done_phase   int,          /* このフェーズ番号まで完了済み（7=全完了） */
    hold_phase   int NULL      /* 保留・中止にするフェーズ番号 */
);
/* @td = 1/1 から本日までの日数。進行中アプリは「現在のフェーズが今日にかかる」ように逆算する。
   フェーズの開始オフセット: 1=0, 2=11, 3=24, 4=50, 5=58, 6=71, 7=80 */
DECLARE @td int = DATEDIFF(day, @y0, CAST(GETDATE() AS date));

INSERT INTO @plan(app_code, start_offset, done_phase, hold_phase) VALUES
 (N'APP-001',            5, 7, NULL),   /* 年初に着手し完了済み                       */
 (N'APP-002',           30, 7, NULL),   /* 完了済み                                   */
 (N'APP-003',           62, 7, NULL),   /* 完了済み                                   */
 (N'APP-010',           12, 7, NULL),   /* 完了済み（棚卸台帳）                       */
 (N'APP-007', @td - 80 -  3, 6, NULL),  /* 本番リリース判定待ち（期限を3日超過）      */
 (N'APP-004', @td - 71 -  4, 5, NULL),  /* 利用者説明会・展開中                       */
 (N'APP-006', @td - 50 - 10, 3, 4),     /* セキュリティレビューで保留                 */
 (N'APP-005', @td - 24 - 12, 2, NULL),  /* アプリ開発中                               */
 (N'APP-008', @td - 24 - 20, 2, NULL),  /* アプリ開発中                               */
 (N'APP-011', @td - 11 -  5, 1, NULL),  /* 画面・データ設計中                         */
 (N'APP-009', @td + 10,      0, NULL),  /* これから着手                               */
 (N'APP-012', @td + 25,      0, NULL);  /* これから着手                               */

/* 標準フェーズ定義 */
DECLARE @phase TABLE
(
    phase_no      int PRIMARY KEY,
    phase_name    nvarchar(60),
    lead_days     int,            /* 着手日からの開始オフセット */
    duration_days int,
    category_code nvarchar(20),   /* NULL ならアプリのカテゴリを継承 */
    assignee_kind nvarchar(10),   /* DEV / REVIEWER / PM */
    is_milestone  bit,
    hours_per_day decimal(5,2)
);
INSERT INTO @phase VALUES
 (1, N'要件ヒアリング・業務整理',     0,  10, NULL,          N'DEV',      0, 1.5),
 (2, N'画面・データ設計',            11,  12, NULL,          N'DEV',      0, 1.5),
 (3, N'アプリ開発',                  24,  25, NULL,          N'DEV',      0, 2.5),
 (4, N'セキュリティ・権限レビュー',   50,   7, N'GOVERNANCE', N'REVIEWER', 0, 1.0),
 (5, N'受入テスト',                  58,  12, NULL,          N'DEV',      0, 2.0),
 (6, N'利用者説明会・展開',           71,   8, N'ENABLEMENT', N'PM',       0, 1.5),
 (7, N'本番リリース',                80,   0, NULL,          N'DEV',      1, 0.5);

/* 2-1. 親タスク */
INSERT INTO dbo.t_task
    (task_code, app_id, parent_task_id, category_id, status_id, priority, title, description,
     assignee_user_id, requester_user_id, planned_start_date, planned_end_date,
     progress_rate, estimate_hours, actual_hours, is_milestone, sort_order, created_by, updated_by)
SELECT
    a.app_code + N'-P',
    a.app_id, NULL, a.category_id,
    (SELECT status_id FROM dbo.m_status WHERE status_code =
        CASE WHEN p.done_phase >= 7 THEN N'RELEASED'
             WHEN p.done_phase <= 0 THEN N'NEW'
             ELSE N'DEV' END),
    CASE WHEN a.risk_level = N'HIGH' THEN 1 ELSE 2 END,
    a.app_name + N'（開発一式）',
    N'「' + a.app_name + N'」の開発全体を束ねるサマリタスク。配下のフェーズタスクで進捗を管理する。',
    a.developer_user_id, a.owner_user_id,
    DATEADD(day, p.start_offset, @y0),
    DATEADD(day, p.start_offset + 80, @y0),
    0, 0, 0, 0, 10,
    (SELECT user_id FROM dbo.m_user WHERE login_id = N'yamada'),
    (SELECT user_id FROM dbo.m_user WHERE login_id = N'yamada')
FROM dbo.t_app a
INNER JOIN @plan p ON p.app_code = a.app_code;

/* 2-2. フェーズ（子タスク） */
INSERT INTO dbo.t_task
    (task_code, app_id, parent_task_id, category_id, status_id, priority, title, description,
     assignee_user_id, requester_user_id, planned_start_date, planned_end_date,
     progress_rate, estimate_hours, actual_hours, is_milestone, sort_order, created_by, updated_by)
SELECT
    a.app_code + N'-' + RIGHT(N'0' + CAST(ph.phase_no AS nvarchar(2)), 2),
    a.app_id,
    (SELECT task_id FROM dbo.t_task pt WHERE pt.task_code = a.app_code + N'-P'),
    ISNULL((SELECT category_id FROM dbo.m_category c WHERE c.category_code = ph.category_code), a.category_id),
    (SELECT status_id FROM dbo.m_status WHERE status_code =
        CASE
            WHEN pl.hold_phase = ph.phase_no                 THEN N'HOLD'
            WHEN ph.phase_no <= pl.done_phase                THEN N'RELEASED'
            WHEN pl.start_offset + ph.lead_days > @td        THEN N'NEW'
            WHEN ph.phase_no =  pl.done_phase + 1            THEN
                 CASE ph.phase_no WHEN 1 THEN N'REQ' WHEN 2 THEN N'REQ' WHEN 3 THEN N'DEV'
                                  WHEN 4 THEN N'REVIEW' WHEN 5 THEN N'TEST' WHEN 6 THEN N'DEV'
                                  ELSE N'REVIEW' END
            ELSE N'NEW'
        END),
    CASE WHEN a.risk_level = N'HIGH' THEN 1 WHEN ph.phase_no IN (4, 7) THEN 1 ELSE 2 END,
    a.app_name + N'：' + ph.phase_name,
    CASE ph.phase_no
        WHEN 1 THEN N'現行業務の手順と帳票を洗い出し、自動化する範囲と対象外を明確にする。関係部門への確認事項も整理する。'
        WHEN 2 THEN N'画面遷移、入力項目、データ保持先（SharePoint リスト / Dataverse）を決めて設計メモにまとめる。'
        WHEN 3 THEN N'設計に沿ってアプリ本体を作成する。共通部品は市民開発者コミュニティのテンプレートを流用する。'
        WHEN 4 THEN N'アクセス権限、共有範囲、保持する個人情報の有無を情報システム部がレビューする。指摘事項は是正して再提出する。'
        WHEN 5 THEN N'業務部門の担当者が実データに近いテストデータで受入テストを実施し、判定結果を記録する。'
        WHEN 6 THEN N'利用者向けの操作説明会を開催し、簡易マニュアルと問い合わせ窓口を周知する。'
        ELSE        N'本番環境へ展開し、旧運用の停止日を通知する。リリース判定会議の結果を記録する。'
    END,
    CASE ph.assignee_kind
        WHEN N'REVIEWER' THEN (SELECT user_id FROM dbo.m_user WHERE login_id =
                                  CASE WHEN a.app_id % 2 = 0 THEN N'yamamoto' ELSE N'inoue' END)
        WHEN N'PM'       THEN (SELECT user_id FROM dbo.m_user WHERE login_id =
                                  CASE WHEN a.app_id % 2 = 0 THEN N'sato' ELSE N'yamada' END)
        ELSE a.developer_user_id
    END,
    a.owner_user_id,
    DATEADD(day, pl.start_offset + ph.lead_days, @y0),
    DATEADD(day, pl.start_offset + ph.lead_days + ph.duration_days, @y0),
    CASE
        WHEN pl.hold_phase = ph.phase_no          THEN 20
        WHEN ph.phase_no <= pl.done_phase         THEN 100
        WHEN pl.start_offset + ph.lead_days > @td THEN 0
        WHEN ph.phase_no =  pl.done_phase + 1     THEN 30 + (a.app_id * 7) % 50
        ELSE 0
    END,
    CAST((ph.duration_days + 1) * ph.hours_per_day AS decimal(9,2)),
    CASE
        WHEN pl.hold_phase = ph.phase_no          THEN CAST((ph.duration_days + 1) * ph.hours_per_day * 0.2 AS decimal(9,2))
        WHEN pl.start_offset + ph.lead_days > @td THEN 0
        WHEN ph.phase_no <= pl.done_phase     THEN CAST((ph.duration_days + 1) * ph.hours_per_day * (0.85 + (a.app_id % 5) * 0.08) AS decimal(9,2))
        WHEN ph.phase_no =  pl.done_phase + 1 THEN CAST((ph.duration_days + 1) * ph.hours_per_day * 0.4 AS decimal(9,2))
        ELSE 0
    END,
    ph.is_milestone,
    ph.phase_no * 10 + 10,
    (SELECT user_id FROM dbo.m_user WHERE login_id = N'yamada'),
    a.developer_user_id
FROM dbo.t_app a
INNER JOIN @plan  pl ON pl.app_code = a.app_code
CROSS JOIN @phase ph;

/* 2-3. アプリ横断タスク（推進事務局の活動） */
INSERT INTO dbo.t_task
    (task_code, app_id, parent_task_id, category_id, status_id, priority, title, description,
     assignee_user_id, requester_user_id, planned_start_date, planned_end_date,
     progress_rate, estimate_hours, actual_hours, is_milestone, sort_order, created_by, updated_by)
SELECT
    s.task_code, NULL, NULL,
    (SELECT category_id FROM dbo.m_category c WHERE c.category_code = s.category_code),
    (SELECT status_id   FROM dbo.m_status   st WHERE st.status_code = s.status_code),
    s.priority, s.title, s.description,
    (SELECT user_id FROM dbo.m_user u WHERE u.login_id = s.assignee_login),
    (SELECT user_id FROM dbo.m_user u WHERE u.login_id = N'yamada'),
    DATEADD(day, s.start_offset, @y0),
    DATEADD(day, s.start_offset + s.duration_days, @y0),
    s.progress_rate, s.estimate_hours, s.actual_hours, s.is_milestone, 900,
    (SELECT user_id FROM dbo.m_user WHERE login_id = N'yamada'),
    (SELECT user_id FROM dbo.m_user WHERE login_id = N'yamada')
FROM (VALUES
 (N'COM-001', N'GOVERNANCE', N'RELEASED', 1, N'市民開発ガイドラインの策定',               N'アプリの登録義務、利用可能なコネクタ、個人情報の取り扱い範囲を定めたガイドラインを策定し、全社に周知する。', N'sato',     10,  35, 100, 45.00, 48.50, 0),
 (N'COM-002', N'GOVERNANCE', N'RELEASED', 1, N'既存アプリの全社棚卸（第1回）',           N'既に現場で作られているアプリ・フローを洗い出し、棚卸台帳へ登録する。所有者不明のものは停止候補とする。',     N'yamada',   50,  30, 100, 60.00, 72.00, 0),
 (N'COM-003', N'ENABLEMENT', N'RELEASED', 2, N'市民開発者向け入門研修（春期）',           N'Power Apps / Power Automate の基礎研修を2日間で実施する。演習用の環境を人数分用意する。',                   N'sato',     60,  20, 100, 30.00, 33.00, 0),
 (N'COM-004', N'GOVERNANCE', N'RELEASED', 2, N'DLPポリシーの見直し',                     N'業務で必要なコネクタと禁止コネクタを再整理し、環境ごとの DLP ポリシーへ反映する。',                          N'yamamoto', 95,  25, 100, 28.00, 26.00, 0),
 (N'COM-005', N'DATAVIZ',    N'RELEASED', 2, N'内製化状況レポートの定例化',               N'アプリ件数・利用者数・削減時間を毎月レポートする仕組みを整える。経営会議への報告様式も合わせて決める。',       N'tanaka',  120,  25, 100, 32.00, 35.50, 0),
 (N'COM-006', N'ENABLEMENT', N'DEV',      2, N'市民開発者コミュニティの運営（下期）',     N'月1回の相談会と社内フォーラムを運営する。よくある質問はナレッジとして蓄積する。',                            N'sato',    180, 120,  55, 60.00, 33.00, 0),
 (N'COM-007', N'GOVERNANCE', N'TEST',     1, N'既存アプリの全社棚卸（第2回）',           N'第1回の棚卸結果を更新し、退職者が所有するアプリの引き継ぎ状況を確認する。',                                  N'yamada',  225,  30,  60, 60.00, 38.00, 0),
 (N'COM-008', N'ENABLEMENT', N'REQ',      2, N'市民開発者向け入門研修（秋期）',           N'春期研修の内容を見直し、実際の社内アプリを題材にした演習へ差し替える。',                                     N'sato',    250,  25,  35, 30.00, 10.50, 0),
 (N'COM-009', N'GOVERNANCE', N'NEW',      1, N'アプリ所有者不在時の引き継ぎ手順整備',     N'異動・退職時にアプリの所有者を引き継ぐ手順と、引き継ぎ漏れを検知する仕組みを整備する。',                     N'yamamoto', 275,  30,   0, 24.00,  0.00, 0),
 (N'COM-010', N'DATAVIZ',    N'NEW',      2, N'効果測定ダッシュボードの拡張',             N'削減時間の実測値を入力できるようにし、部門別の効果を比較できるようにする。',                                 N'tanaka',  290,  30,   0, 36.00,  0.00, 0),
 (N'COM-011', N'SHARING',    N'HOLD',     3, N'社内ポータルへの新着アプリ掲載',           N'ポータル刷新の方針が固まるまで着手を保留する。',                                                             N'kimura',  200,  20,  10, 16.00,  2.00, 0),
 (N'COM-012', N'EFFICIENCY', N'CANCELED', 3, N'紙の稟議書の一括スキャン代行手配',         N'稟議書電子化アプリの導入により不要となったため中止する。',                                                   N'suzuki',  140,  20,   0, 20.00,  4.00, 0),
 (N'COM-013', N'GOVERNANCE', N'REVIEW',   1, N'年次セキュリティ点検の報告',               N'高リスク判定アプリの点検結果を取りまとめ、情報セキュリティ委員会へ報告する。',                               N'yamamoto', 240,  20,  80, 20.00, 17.00, 1),
 (N'COM-014', N'INTEGRATION',N'NEW',      2, N'基幹システム連携APIの利用申請フロー整備',  N'市民開発アプリから基幹システムを参照する際の申請・承認手順を定める。',                                       N'tanaka',  300,  35,   0, 40.00,  0.00, 0)
) AS s(task_code, category_code, status_code, priority, title, description, assignee_login,
       start_offset, duration_days, progress_rate, estimate_hours, actual_hours, is_milestone);
GO

/* ---------------------------------------------------------------- 実績日・親タスクの集計 */
UPDATE t
SET actual_start_date = t.planned_start_date,
    actual_end_date   = CASE
                            WHEN DATEADD(day, (ABS(CHECKSUM(t.task_code)) % 5) - 2, t.planned_end_date) < t.planned_start_date
                                THEN t.planned_start_date
                            ELSE DATEADD(day, (ABS(CHECKSUM(t.task_code)) % 5) - 2, t.planned_end_date)
                        END
FROM dbo.t_task t
INNER JOIN dbo.m_status s ON s.status_id = t.status_id
WHERE s.status_kind = N'DONE';

UPDATE t
SET actual_start_date = t.planned_start_date
FROM dbo.t_task t
INNER JOIN dbo.m_status s ON s.status_id = t.status_id
WHERE s.status_kind IN (N'IN_PROGRESS', N'SUSPENDED');

/* 親タスクは子タスクから期間・工数・進捗を集計する */
UPDATE p
SET planned_start_date = c.min_start,
    planned_end_date   = c.max_end,
    actual_start_date  = c.min_actual_start,
    actual_end_date    = CASE WHEN c.open_count = 0 THEN c.max_actual_end ELSE NULL END,
    estimate_hours     = c.sum_estimate,
    actual_hours       = c.sum_actual,
    progress_rate      = CASE WHEN c.sum_estimate = 0 THEN 0
                              ELSE CAST(ROUND(c.weighted_progress / c.sum_estimate, 0) AS int) END
FROM dbo.t_task p
INNER JOIN (
    SELECT parent_task_id,
           MIN(planned_start_date) AS min_start,
           MAX(planned_end_date)   AS max_end,
           MIN(actual_start_date)  AS min_actual_start,
           MAX(actual_end_date)    AS max_actual_end,
           SUM(estimate_hours)     AS sum_estimate,
           SUM(actual_hours)       AS sum_actual,
           SUM(estimate_hours * progress_rate) AS weighted_progress,
           SUM(CASE WHEN actual_end_date IS NULL THEN 1 ELSE 0 END) AS open_count
    FROM dbo.t_task
    WHERE parent_task_id IS NOT NULL
    GROUP BY parent_task_id
) c ON c.parent_task_id = p.task_id;
/* 起票日（created_at）を予定開始日の10日前に寄せる。
   既定値のままだと全タスクの起票月が投入月に偏り、月別集計が実態と合わなくなるため。 */
DECLARE @nowStamp datetime2(0) = SYSDATETIME();

UPDATE dbo.t_task
SET created_at = CASE
        WHEN DATEADD(day, -10, CAST(planned_start_date AS datetime2(0))) > @nowStamp
            THEN DATEADD(hour, 10, DATEADD(day, -3, CAST(CAST(@nowStamp AS date) AS datetime2(0))))
        ELSE DATEADD(hour, 10, DATEADD(day, -10, CAST(planned_start_date AS datetime2(0))))
    END,
    updated_at = CASE
        WHEN actual_end_date IS NOT NULL THEN DATEADD(hour, 17, CAST(actual_end_date AS datetime2(0)))
        ELSE @nowStamp
    END
WHERE planned_start_date IS NOT NULL;
GO

GO

/* ============================================================================
   3. 依存関係（フェーズの順序 FS）
   ============================================================================ */
INSERT INTO dbo.t_task_dependency(predecessor_task_id, successor_task_id, dependency_type, lag_days, created_by)
SELECT pre.task_id, suc.task_id, N'FS', 0,
       (SELECT user_id FROM dbo.m_user WHERE login_id = N'yamada')
FROM dbo.t_task pre
INNER JOIN dbo.t_task suc
        ON suc.app_id = pre.app_id
       AND suc.parent_task_id = pre.parent_task_id
       AND suc.sort_order = pre.sort_order + 10
WHERE pre.parent_task_id IS NOT NULL;
GO

/* ============================================================================
   4. チャット（要件④）
   ============================================================================ */
DECLARE @now datetime2(0) = SYSDATETIME();

/* 4-1. 進行中タスクへの定型的なやりとり（担当者・依頼者・事務局の3者） */
INSERT INTO dbo.t_task_comment(task_id, user_id, body, posted_at, is_system)
SELECT t.task_id, t.assignee_user_id,
       N'このタスクに着手しました。'
       + CASE WHEN t.sort_order = 20 THEN N'関係部門へのヒアリング日程を今週中に確定させます。'
              WHEN t.sort_order = 30 THEN N'画面イメージを作成中です。項目の追加要望があればこのチャットにお願いします。'
              WHEN t.sort_order = 40 THEN N'開発は7割程度まで進みました。標準テンプレートを流用しているため想定より早く進んでいます。'
              WHEN t.sort_order = 50 THEN N'レビュー依頼の資料を添付フォルダに置きました。ご確認をお願いします。'
              WHEN t.sort_order = 60 THEN N'テストケースを業務部門と共有しました。今週から実データでの確認に入ります。'
              WHEN t.sort_order = 70 THEN N'説明会は各部門2回ずつ開催する予定です。日程調整中です。'
              ELSE N'進捗は随時こちらへ投稿します。' END,
       DATEADD(day, -14, @now), 0
FROM dbo.t_task t
INNER JOIN dbo.m_status s ON s.status_id = t.status_id
WHERE s.status_kind = N'IN_PROGRESS' AND t.assignee_user_id IS NOT NULL;

INSERT INTO dbo.t_task_comment(task_id, user_id, body, posted_at, is_system)
SELECT t.task_id, t.requester_user_id,
       N'ありがとうございます。業務側の確認が必要な点があれば、遠慮なくこちらへ書き込んでください。担当を割り当てます。',
       DATEADD(day, -12, @now), 0
FROM dbo.t_task t
INNER JOIN dbo.m_status s ON s.status_id = t.status_id
WHERE s.status_kind = N'IN_PROGRESS' AND t.requester_user_id IS NOT NULL;

INSERT INTO dbo.t_task_comment(task_id, user_id, body, posted_at, is_system)
SELECT t.task_id, (SELECT user_id FROM dbo.m_user WHERE login_id = N'sato'),
       N'推進事務局です。今月の進捗報告の締切は月末ですので、実績工数の入力をお願いします。',
       DATEADD(day, -5, @now), 0
FROM dbo.t_task t
INNER JOIN dbo.m_status s ON s.status_id = t.status_id
WHERE s.status_kind = N'IN_PROGRESS';

/* 4-2. 代表タスクでの具体的なやりとり */
DECLARE @t1 int = (SELECT task_id FROM dbo.t_task WHERE task_code = N'APP-005-03');  /* 見積承認：アプリ開発 */
DECLARE @t2 int = (SELECT task_id FROM dbo.t_task WHERE task_code = N'APP-006-04');  /* 購買発注RPA：レビュー（保留） */
DECLARE @t3 int = (SELECT task_id FROM dbo.t_task WHERE task_code = N'COM-007');     /* 棚卸第2回 */

INSERT INTO dbo.t_task_comment(task_id, user_id, body, posted_at, is_system) VALUES
 (@t1, (SELECT user_id FROM dbo.m_user WHERE login_id = N'ito'),
  N'承認ルートの分岐について相談です。金額が100万円を超える場合は部長承認の前に経理の事前確認を挟む、という理解で合っていますか。', DATEADD(day, -9, @now), 0),
 (@t1, (SELECT user_id FROM dbo.m_user WHERE login_id = N'inoue'),
  N'経理です。その理解で問題ありません。ただし事前確認は「確認」であって承認行為ではないため、否認ではなく差し戻しとして扱ってください。', DATEADD(day, -9, @now), 0),
 (@t1, (SELECT user_id FROM dbo.m_user WHERE login_id = N'ito'),
  N'承知しました。差し戻し時は起案者に通知が飛ぶようにします。分岐条件はフローの先頭でまとめて判定する形に変更します。', DATEADD(day, -8, @now), 0),
 (@t1, (SELECT user_id FROM dbo.m_user WHERE login_id = N'yamamoto'),
  N'情報システム部です。承認履歴は監査で参照されるため、削除できない形で保持してください。リストの項目を消す運用は避けたいです。', DATEADD(day, -7, @now), 0),
 (@t1, (SELECT user_id FROM dbo.m_user WHERE login_id = N'ito'),
  N'了解しました。履歴は別リストへ追記のみで保持し、アプリからは参照のみにします。設計メモを更新しました。', DATEADD(day, -6, @now), 0),

 (@t2, (SELECT user_id FROM dbo.m_user WHERE login_id = N'yamamoto'),
  N'レビューの結果、基幹システムへ自動入力する処理は無人実行の前提が整っていないため、一旦保留とします。実行端末の管理方法を決めてから再開しましょう。', DATEADD(day, -20, @now), 0),
 (@t2, (SELECT user_id FROM dbo.m_user WHERE login_id = N'nakamura'),
  N'承知しました。専用端末を購買部で用意できるか確認します。確認できたらこちらに書き込みます。', DATEADD(day, -19, @now), 0),
 (@t2, (SELECT user_id FROM dbo.m_user WHERE login_id = N'yamada'),
  N'推進事務局です。無人実行端末の標準構成は現在検討中です。11月には方針を出せる見込みですので、それまで保留で問題ありません。', DATEADD(day, -12, @now), 0),

 (@t3, (SELECT user_id FROM dbo.m_user WHERE login_id = N'yamada'),
  N'棚卸の回答期限は今月末です。未回答の部門には来週リマインドを送ります。', DATEADD(day, -10, @now), 0),
 (@t3, (SELECT user_id FROM dbo.m_user WHERE login_id = N'kimura'),
  N'総務部は回答済みです。2件は既に使われていないため廃止申請を出します。', DATEADD(day, -8, @now), 0),
 (@t3, (SELECT user_id FROM dbo.m_user WHERE login_id = N'sato'),
  N'ありがとうございます。廃止分は台帳のステータスを「廃止」に更新してください。停止の周知文面はこちらで用意します。', DATEADD(day, -7, @now), 0),
 (@t3, (SELECT user_id FROM dbo.m_user WHERE login_id = N'kobayashi'),
  N'製造部です。点検記録アプリの利用者が増えたため、棚卸票の利用者数を35名から48名に修正しました。', DATEADD(day, -2, @now), 0);

/* 4-3. システム投稿（状態変更の記録） */
INSERT INTO dbo.t_task_comment(task_id, user_id, body, posted_at, is_system)
SELECT t.task_id, ISNULL(t.updated_by, 1),
       N'状態が「' + s.status_name + N'」に変更されました。（進捗 ' + CAST(t.progress_rate AS nvarchar(3)) + N'%）',
       DATEADD(day, -3, @now), 1
FROM dbo.t_task t
INNER JOIN dbo.m_status s ON s.status_id = t.status_id
WHERE s.status_kind IN (N'IN_PROGRESS', N'SUSPENDED');
GO

/* 既読状態：推進事務局(yamada)は3日前までを既読、他は未読を残す */
INSERT INTO dbo.t_task_comment_read(task_id, user_id, last_read_comment_id, last_read_at)
SELECT c.task_id,
       (SELECT user_id FROM dbo.m_user WHERE login_id = N'yamada'),
       MAX(c.comment_id),
       DATEADD(day, -4, SYSDATETIME())
FROM dbo.t_task_comment c
WHERE c.posted_at < DATEADD(day, -4, SYSDATETIME())
GROUP BY c.task_id;
GO

/* ============================================================================
   5. 変更履歴
   ============================================================================ */
INSERT INTO dbo.t_task_history(task_id, operation, field_name, old_value, new_value, changed_at, changed_by)
SELECT t.task_id, N'INSERT', NULL, NULL, N'タスクを登録しました。', t.created_at, t.created_by
FROM dbo.t_task t;

INSERT INTO dbo.t_task_history(task_id, operation, field_name, old_value, new_value, changed_at, changed_by)
SELECT t.task_id, N'UPDATE', N'progress_rate', N'0', CAST(t.progress_rate AS nvarchar(10)),
       DATEADD(day, -6, SYSDATETIME()), t.updated_by
FROM dbo.t_task t
WHERE t.progress_rate > 0;

INSERT INTO dbo.t_task_history(task_id, operation, field_name, old_value, new_value, changed_at, changed_by)
SELECT t.task_id, N'UPDATE', N'status_id', N'開発中', s.status_name,
       DATEADD(day, -3, SYSDATETIME()), t.updated_by
FROM dbo.t_task t
INNER JOIN dbo.m_status s ON s.status_id = t.status_id
WHERE s.status_kind IN (N'DONE', N'SUSPENDED');
GO

/* ---------------------------------------------------------------- 結果確認 */
SELECT N't_app' AS table_name, COUNT(*) AS cnt FROM dbo.t_app
UNION ALL SELECT N't_task',              COUNT(*) FROM dbo.t_task
UNION ALL SELECT N't_task_dependency',   COUNT(*) FROM dbo.t_task_dependency
UNION ALL SELECT N't_task_comment',      COUNT(*) FROM dbo.t_task_comment
UNION ALL SELECT N't_task_comment_read', COUNT(*) FROM dbo.t_task_comment_read
UNION ALL SELECT N't_task_history',      COUNT(*) FROM dbo.t_task_history;
GO
PRINT N'デモデータの投入が完了しました。';
GO
