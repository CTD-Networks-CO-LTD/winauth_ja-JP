# Windows Authenticator (WinAuth_ja-JP)

*WinAuth は、RFC 6238（時刻ベース TOTP）および RFC 4226（カウンターベース HOTP）に準拠した、Windows 向けのポータブルなオープンソース二要素認証（2FA）クライアントです。Google Authenticator 互換の各種 Web サービス<s>や暗号資産取引所のほか、Steam、Battle.net、Guild Wars 2、Glyph（Rift / ArcheAge）</s>など多様なサービスに対応しています。*

本リポジトリは、Colin Mackie 氏によるオリジナルの WinAuth をベースに、CTD Networks Co., Ltd. にて **.NET 10 への移行**、**暗号基盤の刷新（WINAUTH4）**、および **セキュリティ脆弱性の改修** を行ったバージョン（v4.0 以降）です。

<table>
  <tbody>
    <tr>
      <td align="center">日本語/（英語）対応しました(4.1.3~)</td>
      <td align="center">WinAuth 動作画面</td>
    </tr>
    <tr>
      <td align="center">
        <img width="60%" alt="1_日本語対応(4 1 3)"
             src="https://github.com/user-attachments/assets/4331d5e3-7fad-4402-9ec4-d422248f6ede" />
      </td>
      <td rowspan="2" align="center" valign="middle">
        <img alt="WinAuth 動作画面" src="docs/images/winauth-preview.png" />
        <p>※ 画面内のアカウントおよびワンタイムパスワードはすべてテスト用のダミーデータです。</p>
      </td>
    </tr>
    <tr>
      <td align="center">
        <img width="60%" alt="2_日本語対応(4 1 3)" src="https://github.com/user-attachments/assets/e368af18-aace-4875-9f37-2cd895702731" />
      </td>
    </tr>
  </tbody>
</table>

---

## 主な機能・特徴

* **標準規格および主要サービスへの対応**
  * 時刻ベースの RFC 6238（TOTP：Google Authenticator、Microsoft Authenticator、Okta Verify 等）およびカウンターベースの RFC 4226（HOTP）に対応
  * <s>Steam（Steam Guard およびトレード確認機能）、Battle.net、Guild Wars 2、Trion / Glyph などの各種ゲーム・Web サービスに対応</s> ※オリジナル改修後の動作は未確認
* **効率的な操作性**
  * 複数の認証器（ワンタイムパスワード）を一覧表示し、自動更新またはオンデマンドでコードを表示
  * システムトレイ常駐、ホットキー割り当てによるコード通知・自動キーボード入力・クリップボードコピーに対応
  * 標準アイコンの選択やカスタムアイコンの設定が可能
  * `otpauth://` URI 形式等でのインポート・エクスポートに対応
* **ポータブル運用に対応**
  * USBドライブや社内NAS上のPJフォルダに配置など、インストーラー不要で単一の `WinAuth.exe` から実行可能
  * 実行ファイルと同じフォルダに設定ファイルを配置することで、レジストリや他フォルダを変更しないポータブルモードで動作
    * 例：`start "" "%~dp0WinAuth\WinAuth.exe" "%~dp0WinAuth\winauth.xml"`
    * `winauth.xml`は、デフォルトでは Windows のローミングプロファイル配下（%AppData%\WinAuth\winauth.xml、例: C:\Users\<ユーザー名>\AppData\Roaming\WinAuth\winauth.xml）に保存されます。
* **[v4.1.5] カスタムURLスキーム起動に対応（`winauth-ja-jp://`）**
  * 歯車メニューの「URLスキーム (winauth-ja-jp://) を登録」または `WinAuth.exe --register-url`（解除は `--unregister-url`）により、管理者権限不要（`HKCU`）でブラウザや社内ポータルからのリンク起動が可能
  * 環境変数 `WINAUTH_ALLOWED_ROOTS`（セミコロン区切り）または `WinAuth.exe` 同階層の `winauth-url.json`（`AllowedRoots` / `DefaultRoot`、環境変数展開対応）で許可したベースフォルダ配下の `winauth.xml` のみを安全に読み込み（例: `winauth-ja-jp://open/project-a`）
  * 設定ファイル単位で多重起動を制御するため、異なるプロジェクトの `winauth.xml` は複数ウィンドウで同時表示でき、同一ファイルを再度開いた場合は既存のウィンドウを前面表示
* **強化されたセキュリティと後方互換性**
  * **WINAUTH4 暗号基盤**: PBKDF2（600,000 反復）による鍵導出と **AES-256-GCM**（認証付き暗号）により、秘密鍵データの機密性と完全性（改ざん検知）を保護
  * ユーザー設定のパスワード保護に加え、Windows アカウント／マシンへの紐付け（DPAPI）、YubiKey によるハードウェア保護、認証器単位での個別パスワード設定に対応
  * **後方互換性**: 従来の WinAuth 3 系（WINAUTH3 形式）で作成された設定ファイル（`winauth.xml`）もそのまま読み込み可能
  * XXE（XML 外部エンティティ）攻撃対策など各種セキュリティ強化を実施済み

---

## 動作環境

* **対応 OS**: Windows 10 / Windows 11（x64）
* **必須ランタイム**: [.NET 10 Desktop Runtime（x64）](https://dotnet.microsoft.com/ja-jp/download/dotnet/10.0#:~:text=.NET%20Desktop%20%E3%83%A9%E3%83%B3%E3%82%BF%E3%82%A4%E3%83%A0)（Windows デスクトップ ランタイム 10.0）

---

## ダウンロードと使い方

### ダウンロード
最新版のバイナリは本リポジトリの [Releases](https://github.com/CTD-Networks-CO-LTD/winauth/releases) ページからダウンロードできます。
* **`WinAuth-<バージョン>.zip`**: 通常版（`WinAuth.exe` 単体アーカイブ）
* **`WinAuth-<バージョン>-portable.zip`**: ポータブル版（`WinAuth.exe` および初期 `winauth.xml` を同梱。展開するだけで同フォルダ内でポータブル動作）

※これらの自動ビルドはすべて GitHub Actions（release.yml）内で完結されています。<br>
※バイナリの整合性検証が必要な場合は、GitHub Releases ページに表示される SHA-256 ダイジェストをご確認ください。

### 基本的な使い方
1. 事前に [.NET 10 Desktop Runtime（x64）](https://dotnet.microsoft.com/ja-jp/download/dotnet/10.0#:~:text=.NET%20Desktop%20%E3%83%A9%E3%83%B3%E3%82%BF%E3%82%A4%E3%83%A0) がインストールされていることを確認します。
2. ダウンロードした ZIP ファイルを展開し、`WinAuth.exe` を任意のフォルダに配置して起動します。
   - インストール作業は不要です。
   - `.NET 10 Desktop Runtime` 未導入の状態で起動した場合は表示される案内に従って公式インストーラーを導入してください。

    |<img width="50%" alt="NET10のDesktop Rantimeインストールが促されます" src="https://github.com/user-attachments/assets/e4658d17-cb8a-48e4-9143-42b8c535defb" />|<img width="30%" alt="NET10DesktopRuntimeインストール(1)" src="https://github.com/user-attachments/assets/542609a3-4ded-4136-bfa4-30e693ff5f09" />|
    |:--:|:--:|
    |<img width="30%" alt="NET10DesktopRuntimeインストール(2)" src="https://github.com/user-attachments/assets/d785253b-b868-4add-aa48-5cfc8a7f34d6" />|<img width="30%" alt="NET10DesktopRuntimeインストール(3)" src="https://github.com/user-attachments/assets/1c5cb1c2-7da2-444d-a433-94098148679e" />|

4. **［Add］** ボタンをクリックし、認証器の追加またはインポートを行います。
5. 登録した認証器を右クリックすると、コードのコピーや詳細設定などのコンテキストメニューが表示されます。
6. 自動更新を無効にしている場合は、右側のアイコンをクリックすると現在のコードが表示されます。
7. 歯車（オプション）アイコンからアプリケーション全体の設定を行えます。

---

## ソースコードからのビルド

ソースコードからビルドおよび単体テストを実行するには、**.NET 10 SDK** が必要です。

```powershell
dotnet restore WinAuth.sln
dotnet build WinAuth.sln -c Release
dotnet test WinAuth.sln -c Release
```

YubiKey ネイティブ DLL のビルド方法や単一実行ファイル（`PublishSingleFile`）の発行手順など、詳細は [COMPILING.md](COMPILING.md) を参照してください。

---

## よくある質問（FAQ）

#### 安全ですか？
二要素認証はセキュリティの層を追加するものであり、単体で 100% の安全を保証するものではありません。物理的に独立したハードウェアトークン等と比較すると PC 上で動作するソフトウェアには固有のリスクがありますが、WinAuth では秘密鍵データを暗号化されたファイル（AES-256-GCM / DPAPI 等）として保護し、PC 上で可能な限り安全に管理できるよう設計されています。マスターパスワードの設定および設定ファイルの適切な管理を強く推奨します。

#### ウイルス・マルウェア・キーロガーなどの心配はありませんか？
WinAuth はオープンソースソフトウェアとして公開されており、誰でもソースコードを検証し、自身でビルドすることができます。
外部のサードパーティサーバーへ個人情報やアカウント情報を送信することはなく、他の実行ファイルを勝手にインストールすることもありません。

#### 認証器のデータはどこに保存されますか？
クラウドや外部サーバーには一切保存されません。デフォルトでは Windows のローミングプロファイル配下（`%AppData%\WinAuth\winauth.xml`、例: `C:\Users\<ユーザー名>\AppData\Roaming\WinAuth\winauth.xml`）に保存されます。
また、`winauth.xml` を `WinAuth.exe` と同じフォルダに配置する（ポータブルモード）か、起動時のコマンドライン引数で任意のファイルパスを指定して使用することも可能です。PC の故障や紛失に備え、定期的にバックアップを取得してください。

#### .NET 10 Desktop Runtime をインストールしたのに「You must install or update .NET to run this application.」と表示されて起動しません
旧バージョンのバイナリをご利用の場合、過去の開発環境等で設定されたユーザー／システム環境変数 `DOTNET_ROOT`（例: `C:\Users\<ユーザー名>\.dotnet`）が残存していると、システム標準パス（`C:\Program Files\dotnet\`）のランタイムが認識されないことがあります。
最新の修正版へアップデートするか、不要な環境変数 `DOTNET_ROOT` を削除して端末を再起動（またはサインアウト／再サインイン）してください。

```powershell
# PowerShell でユーザー環境変数 DOTNET_ROOT を確認・削除する例
[System.Environment]::GetEnvironmentVariable('DOTNET_ROOT', 'User')
[System.Environment]::SetEnvironmentVariable('DOTNET_ROOT', $null, 'User')
```

---

## 商標について

本文中に記載されている製品名・サービス名（Blizzard、Battle.net、World of Warcraft、Diablo、ArenaNet、Guild Wars 2、Trion、Rift、Google、Microsoft、Okta、Steam 等）は、各社の商標または登録商標です。

---

## 著作権・クレジット

* オリジナル開発者: Colin Mackie（Copyright © 2010-2017 Colin Mackie）
* .NET 10 移行・セキュリティ改修: CTD Networks Co., Ltd.（Copyright © 2013-2026 Colin Mackie / Modified 2026 CTD Networks Co., Ltd.）

---

## ライセンス

本プログラムはフリーソフトウェアです。Free Software Foundation が公表した **GNU General Public License（バージョン 3、またはそれ以降のバージョン）** の条件の下で再頒布および改変することができます。

本プログラムは有用であることを願って頒布されますが、商品性や特定目的への適合性の暗黙の保証を含め、**いかなる保証もありません**。詳細は [LICENSE](LICENSE) または <https://www.gnu.org/licenses/> を参照してください。
