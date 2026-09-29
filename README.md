# 市民開発アプリ管理システム

現場部門が作った市民開発アプリ（Power Apps / Power Automate / Power BI / kintone など）の
開発タスクを、推進事務局と市民開発者が一緒に管理するための Windows デスクトップアプリケーションです。

- **UI**: C# / .NET 10 / Windows Forms（コードビハインドのみ。デザイナファイルなし）
- **DB**: Microsoft SQL Server（SQL Server 2022 Express で動作確認）
- **データアクセス**: Microsoft.Data.SqlClient によるパラメータ化SQL（ORM なし）

## 実装した機能（ご依頼の対象）

| # | 要件 | 実装 |
|---|------|------|
| ① | タスク一覧と詳細（タスクに目的別のカテゴリを持たせる） | 「タスク一覧・詳細」画面。目的別カテゴリ8種をマスタで保持し、一覧の絞り込み・色分け・詳細画面での選択に使用 |
| ② | ガントチャート | 「ガントチャート」画面。自前描画コントロールで予定／実績バー・進捗・依存関係・本日線・マイルストーンを表示。日／週／月で表示単位を切替 |
| ③ | 月別開発状況確認 | 「月別開発状況」画面。月別の起票・着手・完了・仕掛・遅延・工数をグラフと表で表示し、目的別カテゴリ×月のクロス集計も表示 |
| ④ | 各タスクへのチャット機能 | タスク詳細画面の「チャット」タブ。投稿・編集・削除・未読管理・状態変更の自動投稿に対応 |

あわせて、一般的な管理システムとして必要になる以下も実装しています。

- ダッシュボード（KPI・要対応タスク・直近のチャット・アプリ稼働状況）
- 市民開発アプリの台帳（所管部署・プラットフォーム・リスク区分・棚卸期限）
- マスタ管理（目的別カテゴリ・利用者／状態・プラットフォームは参照）
- ログイン認証と役割（管理者／推進事務局／市民開発者／レビュア／閲覧のみ）
- 変更履歴（監査ログ）、依存関係と循環チェック、CSV出力、楽観的排他制御

## 動作要件

| 項目 | 内容 |
|------|------|
| OS | Windows 10 / 11 |
| .NET | .NET 10 SDK（実行のみなら .NET 10 Desktop Runtime） |
| DB | SQL Server 2019 以降（Express 可）。Windows 認証で接続 |
| ツール | sqlcmd（DB構築スクリプトで使用） |

## セットアップ

### 1. データベースを作る

```powershell
pwsh -File build\setup-database.ps1
```

既定では `.\SQLEXPRESS` の `CitizenDevMgmtDb` を作成し、マスタとデモデータまで投入します。
接続先を変えたい場合は次のように指定します。

```powershell
pwsh -File build\setup-database.ps1 -Server ".\MSSQL2022" -DatabaseName "CitizenDevMgmtDb"
```

デモデータが不要なときは `-SkipDemoData` を付けてください。
個別に実行する場合は `db\01_schema.sql` → `db\02_seed_master.sql` → `db\03_seed_demo.sql` の順で
sqlcmd から流しても同じ結果になります。

### 2. 接続先を設定する（既定以外を使う場合）

`src\CitizenDevMgmt.App\appsettings.json` の接続文字列を編集します。
環境変数 `CITIZENDEV_CONNECTION` を設定した場合はそちらが優先されます。

```json
{
  "ConnectionStrings": {
    "CitizenDevMgmt": "Server=.\\SQLEXPRESS;Database=CitizenDevMgmtDb;Trusted_Connection=True;TrustServerCertificate=True;Encrypt=False;"
  },
  "Application": {
    "OrganizationName": "市民開発推進事務局",
    "ChatRefreshSeconds": 30
  }
}
```

### 3. ビルドして起動する

```powershell
dotnet run --project src\CitizenDevMgmt.App
```

### 4. ログインする

デモデータの利用者はいずれもパスワード `Passw0rd!` です。役割によって操作できる範囲が変わります。

| ログインID | 氏名 | 役割 | 主な権限 |
|-----------|------|------|---------|
| `admin` | 管理者 太郎 | システム管理者 | すべての操作 |
| `yamada` | 山田 健一 | 推進事務局 | タスク・アプリ・マスタの保守 |
| `sato` | 佐藤 美咲 | 推進事務局 | 同上 |
| `suzuki` | 鈴木 大輔 | 市民開発者 | タスク・アプリの登録・編集 |
| `yamamoto` | 山本 恵子 | レビュア | タスクの編集、チャット |
| `kimura` | 木村 亜希 | 閲覧のみ | 参照のみ（更新・投稿は不可） |

## テスト

```powershell
dotnet test tests\CitizenDevMgmt.Tests
```

182 件のテストがあります。うち 81 件は実際の SQL Server 上に
`CitizenDevMgmtDb_Test` / `CitizenDevMgmtDb_Demo_Test` を作成して実行する結合テストです
（`db\*.sql` をそのまま流して構築するため、SQLスクリプトの不具合も検出できます）。
SQL Server に接続できない環境ではこれらは失敗します。

## 画面の動作確認（スクリーンショット取得）

全画面を実データで描画し、PNG に保存する検証ツールを同梱しています。

```powershell
dotnet run --project tools\CitizenDevMgmt.UiSmoke -- build\screenshots
```

`build\screenshots` に各画面の PNG と `smoke-result.txt` が出力されます。
例外が発生した画面があると終了コード 1 になります。

## フォルダ構成

```
citizen-dev-mgmt
├─ db/                        SQLスクリプト（スキーマ・マスタ・デモデータ）
├─ docs/                      設計書
├─ build/                     DB構築・文字コード正規化スクリプト、スクリーンショット
├─ src/
│   ├─ CitizenDevMgmt.Core/   業務ロジック・データアクセス（画面に依存しない）
│   │   ├─ Data/              接続設定・SQL実行ヘルパー
│   │   ├─ Models/            エンティティ・集計用モデル
│   │   ├─ Repositories/      SQL（タスク・アプリ・チャット・履歴・集計）
│   │   └─ Services/          入力チェック・履歴・ガント座標計算・月別集計・認証
│   └─ CitizenDevMgmt.App/    Windows Forms
│       ├─ Forms/             ログイン・メイン・タスク詳細・アプリ編集・マスタ編集
│       ├─ Views/             メイン画面に差し込む6つの機能画面
│       └─ Controls/          ガントチャート・チャット・グラフ・KPIタイル
├─ tests/CitizenDevMgmt.Tests/ 単体テスト＋DB結合テスト
└─ tools/CitizenDevMgmt.UiSmoke/ 画面描画の検証ツール
```

詳細は [docs/設計書.md](docs/設計書.md) を参照してください。

## 既知の制約

- 認証は Windows 認証ではなくアプリ内のパスワード認証です（SHA-256 + ソルト）。ローカル検証用の簡易実装です。
- チャットの添付ファイル、メンション通知、メール通知は未実装です。
- ガントチャートはドラッグによる日程変更に対応していません（日程は詳細画面で編集します）。
- 同時実行はタスクの更新のみ楽観的排他（rowversion）で保護しています。
