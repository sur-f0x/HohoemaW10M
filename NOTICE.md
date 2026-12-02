# 出典・著作権表記

本プロジェクトは [tor4kichi/Hohoema](https://github.com/tor4kichi/Hohoema) 0.17.1を基にしています。元の画面・画像・設定の構成、コメント表示などの実装は元プロジェクトの成果物に由来します。元の作者・貢献者の権利は各権利者に帰属します。

現行APIへの移植では、同プロジェクトの現行developと [tor4kichi/NiconicoToolkit](https://github.com/tor4kichi/NiconicoToolkit) のAPI呼出し・モデルも参照しました。対象にはコメント配置、関連動画・次パート、フォロー新着、ランキングのカテゴリ、マイリスト、生放送の検索と視聴セッションが含まれます。

本リポジトリのライセンスはGPL-3.0です。NuGet等で利用するライブラリには各ライセンスが適用されます。元アプリに同梱されていたライブラリ表記は `NicoPlayerHohoema/Assets/LibLisencies/` に保持しています。そこに表記されるライブラリのすべてを本派生版が実行時に使用するわけではありません。

本派生版ではFFmpeg/OpenNiconico2等の旧ネイティブ再生ライブラリを組み込まず、Windows標準メディア機能とC#の配信互換処理を使用します。
