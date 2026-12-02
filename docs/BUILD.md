# ビルド手順

## アプリ

1. Visual Studio 2017の「ユニバーサルWindowsプラットフォーム開発」とWindows 10 SDK 10.0.19041.0をインストールします。Windows Mobileの拡張SDK、ARMツール、およびVisual C++ 2015 UWPランタイムSDK (Microsoft.VCLibs 14.0) が必要です。.NET Nativeを使うRelease構成も対象です。
2. `NicoPlayerHohoema.sln` を開き、NuGetパッケージを復元します。
3. `Debug / ARM` または `Release / ARM` でビルドします。最低OSはWindows 10 Mobile 1703（15063）です。

VS2017の開発者PowerShell/コマンドプロンプトでは次の方法でもビルドできます。

```powershell
msbuild NicoPlayerHohoema.sln /t:Restore /p:Configuration=Debug /p:Platform=ARM
msbuild NicoPlayerHohoema.sln /t:Build /p:Configuration=Debug /p:Platform=ARM /p:GenerateAppxPackageOnBuild=true
```

標準では署名しない設定です。署名用の秘密鍵・個人のSDKパス・Store関連付け情報はリポジトリに含めません。SDKが見つからない場合は必要なVS2017/UWPコンポーネントを確認してください。独自配置のSDKはローカルの `SDKReferenceDirectoryRoot` で指定できます。

## 端末への配置と署名

VS2017のマニフェストデザイナーから開発用の証明書を作成し、Publisherが `CN=HohoemaDevelopment` と一致するようにしてください。生成したPFXはGit管理の対象外です。

`NicoPlayerHohoema/Signing.local.props.example` を `Signing.local.props` にコピーし、自分の証明書への相対パスと拇印に変更して署名を有効にできます。このローカル設定もGit管理の対象外です。パスワードを公開ファイルへ書かないでください。

証明書を端末へ信頼済みとして登録し、端末の開発者モードを有効にしてから、VS2017でデバイスを接続して配置します。Debug版はデバッグ用、Release版は.NET Native版です。必要なランタイム依存パッケージも端末へ配置してください。

既存の開発版と異なる証明書では、そのまま更新できない場合があります。既存の署名鍵を持つ開発者はローカルでその鍵を使用できます。鍵を他の利用者へ共有する必要はありません。

## 共通処理のテスト

.NET 8 SDK以降を使ってPC側で実行します。

```powershell
dotnet test tests/NiconicoDiagnostics.Tests/NiconicoDiagnostics.Tests.csproj
```

VS2017のアプリ用ソリューションに.NET 8のテストプロジェクトは含めていません。アプリはUWPで動作し、.NET 8は端末に要求しません。

## パッケージ検査

署名済みARMパッケージには次の検査を実行できます。

```powershell
powershell -File tools/verify_integrated_package.ps1 -PackagePath <作成したAPPXへのパス>
powershell -File tools/verify_player_lifecycle_fixes.ps1
```

ビルド成果物は `NicoPlayerHohoema/AppPackages` 以下に生成されます。PFX、ローカル署名設定、bin/obj、APPXはコミットしないでください。
