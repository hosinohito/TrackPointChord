# TrackPoint Chord

ThinkPad Compact Bluetooth Keyboard with TrackPoint (KT-1255) の中ボタンを通常のマウス中ボタンとして使い、左右同時押しと TrackPoint の移動をスクロールに変換する Windows 用の小さな常駐ソフトです。

A small Windows remapper for the Lenovo ThinkPad Compact Bluetooth Keyboard with TrackPoint (KT-1255). It restores conventional middle-button behavior and adds left/right-button chord scrolling.

## 動作

- 中ボタン：中クリックと中ドラッグ。アプリの標準マウス操作として送信する。
- 左右ボタン：最初の押下は即時に通す。先に押した側を保持し、250 ms以内に反対側を押すとスクロールモードに切り替える。両方を離すまでスクロールモードを維持する。
- スクロール：上下左右。通常のポインター移動24カウントごとにホイール1ノッチ。
- 通知領域アイコンの右クリックで Pause / Resume / Exit。
- Lenovo側のサービス・Fn機能は残し、専用スクロール常駐だけ無効化する。

先に送ったクリックを取り消すことはできない。特に右ボタン先行では、同時押しへの移行時に右クリックメニューが表示される場合がある。通常のクリック応答を優先した仕様。

## 対応環境・インストール

検証対象は Windows x64、KT-1255 Bluetooth（VID 17EF / PID 6048）、Lenovo ThinkPad Compact Keyboard with TrackPoint driver。別型番や異なるドライバー構成への対応は保証しない。

1. [Releases](https://github.com/hosinohito/TrackPointChord/releases) から Windows x64 ZIP を取得して、任意の固定フォルダーへ展開する。
2. 通常のログオンユーザーで Install.exe を起動する。Lenovoの専用スクロール常駐の停止・起動登録無効化には管理者権限が必要。
3. Lenovoのマウスプロパティで Preferred Scrolling（優先スクローリング）がオンになっていることを確認。反映されていない場合は適用、キーボード再接続または再ログオンする。
4. 展開した実行ファイルを同じフォルダーに置いたまま使う。

Uninstall.exe は本体・自動起動を解除し、既知のLenovo専用スクロール登録を復元して Preferred Scrolling をオフにする。ドライバー構成が元から異なる場合、以前の任意の設定を自動的に復元する方式ではない。実行前に元の設定を確認しておくこと。Disable-LenovoScroll.exe / Restore-LenovoScroll.exe はLenovo常駐の起動登録だけを単独で変更する。復元する際はTrackPointChordとの同時起動による競合に注意。

## 開発者向け：信号経路と構成

![TrackPoint Chord input flow, HID reports, Windows API and state machine](TrackPointChord-仕様図.svg)

[仕様図を拡大表示](TrackPointChord-仕様図.svg)

| ファイル | 役割 |
| --- | --- |
| TrackPointChord.cs | Raw Input、低レベルマウスフック、左右状態機械、中ドラッグの近似移動と入力注入 |
| Setup.cs | 実行ファイル名に応じて初期設定、解除、Lenovo常駐の無効化/復元を担当 |
| Build.ps1 | .NET Framework C# compilerによるx64ビルド |
| TrackPointChord-仕様図.svg | 物理入力、HID、Windows API、状態遷移 |

### 入力の内訳

| HID コレクション | 実機で確認した信号 | 処理 |
| --- | --- | --- |
| COL02: 標準マウス | Report 0x02：通常XY、左右ボタン | WM_INPUTのRAWMOUSE、WH_MOUSE_LLとのイベント照合 |
| COL07: FF00 | Report 0x15：中ボタン状態、Usage 0xFB | HidP_GetUsagesで判定し、中ボタンDOWN/UPをSendInput |
| COL08: FF10 | Report 0x16：符号付き2軸スクロール量 | 6相対カウント/単位へ近似変換し、SendInputの相対XYに変換 |

RegisterRawInputDevices、GetRawInputData、GetRawInputDeviceInfo、HidP_GetUsages、SetWindowsHookEx、CallNextHookEx、SendInput を使用する。対象HID以外の入力は原則通常通過。実装上の詳細は図とソースを参照。

中ボタンを物理的に保持すると、対象のキーボードは通常XYをそのまま送らず、FF10のスクロール量として報告する。したがって中ドラッグの移動を元のセンサー精度で完全復元することはできない。MotionSegmentは受け取った量の約1/3を直ちに送り、残りを6～22 msに分割する。新しい報告・ボタン解放時に未送信の変位を送る。元の移動量の近似であり、ファームウェア変更ではない。

### ビルド・テスト

PowerShellで実行する。Windowsに標準の .NET Framework 4.x C# コンパイラを利用し、追加NuGetパッケージは不要。

    .\Build.ps1
    Start-Process .\build\TrackPointChord.exe -ArgumentList '--selftest' -Wait -PassThru

セルフテストの終了コードは 0 が成功。左右先押し順、250 ms境界、解放順、通常クリック、状態リセット、および近似移動の変位保存を確認する。実機HID・アプリ別動作は別途検証が必要。本体・インストール状態の読み取り専用確認は、インストール済みフォルダーで Install.exe --check（成功は0）。

### 制約・安全性

- キーボードのキー入力を取得・記録せず、ネットワーク通信なし。マウスRaw Inputと対象デバイスのHID報告を扱う。
- 他のマウスと混用する際、入力元の照合が間に合わない場合がある。切替直後はポインターを少し動かしてから使用する。
- 管理者権限のアプリなど、入力注入が許可されない環境では変換できないことがある。
- 実機確認は対象KT-1255で行った。特定ドライバー前提の設定ツールは、異なる登録パスを検出した場合は中止する。
- ファームウェア内部は未解析・書き換えなし。USB KU-1255とBluetooth KT-1255を混同しない。
- 配布EXEは未署名。必要ならソースからビルドして利用すること。