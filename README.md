# Hohoema (Re:W10M)

Windows 10 Mobile向けのニコニコ動画クライアントです。[tor4kichi/Hohoema](https://github.com/tor4kichi/Hohoema) 0.17.1のUIをベースに、現行APIへの対応と必要な互換処理を追加しています。

- このプロジェクト: https://github.com/sur-f0x/HohoemaW10M
- 元のプロジェクト: https://github.com/tor4kichi/Hohoema
- 対象: Windows 10 Mobile 1703（10.0.15063.0以降）/ ARM32。開発中の実機確認にはLumia 950とLenovo 503LVを使用しています。

## 機能

- 動画のストリーミング再生、画質変更、シーク、再生速度、続きから再生。
- 映像領域に合わせた同期コメント、NG設定、同時表示数の設定、コメント投稿。
- コメント表示数の調整(40~120件まで)
- Cookieによるログイン。セッションは端末内で暗号化して保存します。
- 現行23カテゴリのランキング、キーワード/タグ検索、投稿者情報・動画一覧、関連動画・次パート・投稿者コメントのジャンプ先表示。
- 視聴履歴、アカウントのマイリスト・あとで見る、従来の端末内あとで見る。
- 動画のキャッシュ取得・管理・オフライン再生、保存先の変更。
- バックグラウンド再生、システムの再生操作とタイトル表示。タスク一覧から明示的に閉じると再生を停止して終了します。
- 総合ランキング上位3件のライブタイル（中/横長、12時間間隔）。
- フォロー新着。
- 動画URLおよび `hohoema://watch/sm*` の起動処理。

コミュニティ機能、開発者への寄付、Twitter連携は含めません。元のUIの配置を保ちながら移植していますが、旧版の全機能の復元を保証するものではありません。

## 動作確認と制限

開発中にLumia 950で動画再生・シーク・同期コメントなどを確認し、コメント描画は同端末で60fpsの動作を確認しています。

生放送の表示/投稿、タイムシフトの新規予約・視聴権の取得/購入・シーク、旧ローカルマイリストの新規作成とテーマ色編集は未対応です。ジャンプ先はカードを選んで開く方式です。キャッシュの中断再開には対応していません。視聴権のない動画/放送、DRM、非対応コーデックや配信方式は再生できません。

ニコニコ側のAPI・認証・配信形式の変更により利用できなくなることがあります。本アプリはニコニコ公式アプリではありません。自己責任でご利用ください。

## ソース構成

元のアプリと同じ `NicoPlayerHohoema.sln` / `NicoPlayerHohoema` を中心とした構成です。

```text
NicoPlayerHohoema.sln
NicoPlayerHohoema/
  App.xaml                 アプリの起動・ライフサイクル
  Views/Classic/           移植した旧Hohoemaの画面
  Views/                   シェル、コメント描画、互換部品
  ViewModels/              画面の状態
  Services/                保存、認証、ライブタイル等
  Modern/                  現行APIとの接続、配信互換処理
  Core/                    API・HLS・fMP4等の共通処理
  Assets/                  アプリ画像とライセンス表記
  Strings/                 言語リソース
  Package.appxmanifest
  NicoPlayerHohoema.csproj
tests/NiconicoDiagnostics.Tests/
tools/
docs/
```

`NiconicoDiagnostics.Core` という内部名前空間は既存コードとの互換性のため保持しています。検証用アプリへの依存はありません。古い検証用UI、参照用リポジトリ、開発環境、ログ、メディア断片、ビルド成果物、秘密鍵は収録していません。

## ビルド

[ビルド手順](docs/BUILD.md)を参照してください。アプリはVisual Studio 2017、UWP開発ツール、Windows 10 SDK 10.0.19041.0でビルドします。最低OSは15063です。`NicoPlayerHohoema.sln` を開き、`Debug / ARM` または `Release / ARM` を選択します。

開発用署名証明書は各自で作成してください。秘密鍵を共有する必要はありません。署名なしビルドの出力は端末にインストールできないため、配置する場合は署名設定が必要です。

表示上のバージョンは **1.0** です。既存開発版からの更新とデータ保持のため、Windows内部のパッケージ番号は **1.10.0.0**、パッケージIDは従来の値を維持しています。

## テスト

PC側のテストには.NET 8 SDK以降が必要です。Windows 10 Mobile上で.NET 8を使用するわけではありません。

```powershell
dotnet test tests/NiconicoDiagnostics.Tests/NiconicoDiagnostics.Tests.csproj
```

256件のテストが対象です。端末の表示、タスク切り替え、再生やタッチ操作の確認は別途必要です。[確認項目](docs/TESTING.md)を参照してください。

## 認証情報について

Cookie、セッションキー、配信URL、認証情報を含む通信ログはGitHubのIssueやコミットへ載せないでください。アプリで扱うアカウント情報やキャッシュは端末に保存され、このリポジトリへ送信する機能はありません。

## ライセンスと謝辞

[GPL-3.0](LICENSE)。元のHohoemaと各ライブラリの著作権・ライセンス表記を尊重してください。[NOTICE.md](NOTICE.md)と `NicoPlayerHohoema/Assets/LibLisencies/` に出典・表記を収録しています。元プロジェクトの作者が、この派生版を提供・サポートしていることを意味するものではありません。
