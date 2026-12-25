# UtaiteEncoder

歌ってみた投稿用エンコーダー。動画（または静止画）と完成したWAVを選ぶだけで、
YouTube用、ニコニコ動画用、X用の投稿ファイルを書き出す、Windows / Mac（Apple Silicon）対応の無料ソフトです。

C# + Avalonia 製。ffmpeg を同梱した配布版は BOOTH で公開しています: https://tsukimikado.booth.pm/items/9492980

## 機能

- YouTube用 MP4: 1440pへ拡大（縦動画は1440×2560、正方形動画は1440×1440。YouTubeでVP9配信になりやすくするため）、H.264 / AAC 384kbps 48kHz
- ニコニコ用 MKV: H.264 / FLAC無圧縮（高音質320kbps生成条件を目的とした構成、96kHz素材は576kbps生成条件を目的とした構成）
- X用 MP4: 最大1080p、H.264 High Profile / AAC-LC 192kbps 48kHz、最大60fps
- 縦3段レイアウト: 同じ映像を縦に3段並べ、上下と中央の彩度を0〜200％で別々に調整
- 頭出し自動検出: 動画の音声とWAVをFFT相互相関で照合し、ズレをms単位で検出
- ラウドネス正規化: loudnorm 2パスで -14 LUFS / -1.5 dBTP
- 横・縦・正方形の動画と静止画（イラスト1枚絵）に対応、15秒プレビュー、上書き確認、進捗バー、設定保存
- ドラッグ＆ドロップ振り分け
- 高速エンコード: WindowsはNVENC、MacはVideoToolbox。失敗時はCPUエンコードで自動再試行

## プライバシー

動画・音声の変換と頭出し検出は、すべてこのPCの中だけで処理します。
素材や音声データを外部サーバーへ送信したり、利用状況を収集したりしません。
前回のファイルパスと設定は、実行ファイルと同じフォルダの
`UtaiteEncoder.settings.json` に保存されます。

## ビルド

.NET 10 SDK が必要です。

```bat
:: Windows
build-win.bat
:: Mac向けクロスコンパイル＋ffmpeg同梱ZIP作成（Windows上で実行）
make-dist-mac-from-win.bat
:: Windows向けffmpeg同梱ZIP作成
make-dist-win.bat
```

```bash
# Mac
chmod +x build-mac.command make-dist-mac.command
./make-dist-mac.command
```

## 実行

配布版はffmpeg同梱のため追加インストール不要です。
ソースからビルドした場合は ffmpeg / ffprobe がPATH上か実行ファイルと同じフォルダに必要です。

## ライセンス

本体は自由に使ってください。再配布もOKです。

配布版に同梱する FFmpeg / FFprobe 9.1 は GPLv3 の条件で配布します。
Windows版は gyan.dev の essentials ビルド、Mac版は martin-riedl.de の
ビルドを、バージョン固定で使用します。ライセンス全文、ビルド構成、
対応するソースコードの入手方法とソース提供の申し出は、
`LICENSE-ffmpeg.txt` と `GPL-3.0.txt` を参照してください。
配布ZIPには、実際に同梱したバイナリの情報を記録した
`FFMPEG-BUILD-INFO.txt` も入ります。
