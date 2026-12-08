# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

UltimateKtv：Windows 上的 KTV 點歌/播放系統 (WPF, .NET 8, x86/x64)。主控台點歌、電視畫面 (第二螢幕) 播放、手機網頁遠端點歌、YouTube 搜尋下載。
程式碼註解、文件、UI 字串皆為繁體中文；領域用語以 [GLOSSARY.md](GLOSSARY.md) 為準 (例如「待播清單」不叫 playlist/queue、「播放場次」不叫 player)，新程式碼與註解請沿用。

## 建置與測試

```bash
# 一定要 build 整個方案：Updater / StyleSimulator / Tests 以「連結原始檔」方式編譯主程式的部分檔案
dotnet build UltimateKtv.sln -p:Platform=x64 -nologo

# 測試 (xUnit)
dotnet test Tests/UltimateKtv.Tests/UltimateKtv.Tests.csproj -p:Platform=x64

# 單一測試
dotnet test Tests/UltimateKtv.Tests/UltimateKtv.Tests.csproj -p:Platform=x64 --filter "FullyQualifiedName~SongQueryTests.Sort"

# 略過連網測試 (YouTube 下載格式)
dotnet test Tests/UltimateKtv.Tests/UltimateKtv.Tests.csproj -p:Platform=x64 --filter "Category!=Network"
```

- `YoutubeFormatNetworkTests` (`Category=Network`) 會實際連 YouTube，用 repo 的 `Tools/yt-dlp.exe` 與 YoutubeExplode 確認下載仍選到高畫質 H.264 + AAC-LC 128k 並能下載音訊。預設會跑，沒有網路時會失敗；失敗時先 `Tools/yt-dlp.exe -U` 更新再判斷是否 YouTube 改版。

- 平台只有 x86 / x64，沒有 Any CPU。x64 輸出 `UltimateKtv.exe` 並使用 `Codec\`；x86 輸出 `UltimateKtv_x86.exe` 並使用 `Codec_x86\`。`dotnet sln add` 會加入 Any CPU 設定，需手動改成只有 x86/x64。
- x86 的 apphost 由 csproj 的 `SetAppHostLargeAddressAware` (接在 `_CreateAppHost` 後，build 與單一檔案 publish 都經過) 打開 LargeAddressAware：沒有它只有 2 GB 位址空間，一般歌播放時虛擬記憶體已約 1.7 GB，播 4K 影片 (mpv 主播放 + 預覽一起解碼) 就用完，WPF 文字排版丟 `COMException 0x80070008`、Access 丟 `System resource exceeded`。
- `libmpv-2.dll` 超過 GitHub 檔案上限不在 repo 中；build 前的 `FetchLibmpv` target 會呼叫 `Tools/Get-Libmpv.ps1` 下載。x86 必須用 20260412 版 (之後的 i686 版初始化即 abort)。
- PostBuild 會把輸出目錄的 `*.dll` 搬到 `libs\`，並複製 Codec、Images 與 Updater exe；輸出根目錄看不到相依 DLL 是正常的。
- 單一檔案發佈時 `MaterialDesignThemes.Wpf.dll` 刻意不包進 exe，放在 `libs\win-x64\` / `libs\win-x86\` (csproj 的 `ExcludeMaterialDesignFromSingleFile` + `MovePublishedFiles`，`App.OnAssemblyResolve` 先找這裡)：它的圖示名 `MCircle` 和 `UltimateKtv.dll` 的 `DownloadProgress` / `DownloadError` / `UserControl` 等字串湊在同一個檔案時，會符合社群 YARA 規則 `Hangover_Smackdown_Downloader`，Hybrid Analysis 會把 exe 判成 malicious。之後要讓其他 DLL 不包進 exe 也走同一條路徑。
- `icon.ico`、`Updater/UpdaterIcon.ico` 的每個尺寸都是**未壓縮的 32bpp BMP**，不要換回 PNG 壓縮：全 PNG 的圖示會讓 exe 的 `.rsrc` 熵接近 8，Hybrid Analysis 標「高熵區段 / 資源熵異常」、VirusTotal 的 ML 引擎 (Cylance、Malwarebytes) 判為異常 (x86 apphost 因此 44 分)。換圖示時用 `python scripts/ico-png-to-bmp.py <原.ico> <新.ico>` 重新封裝 (像素不變)。`UpdaterIcon.ico` 只放 16–64 px，不要加回 128/256：Updater 程式碼只有約 20 KB，未壓縮的 128/256 BMP 讓 exe 約 95% 是資源，VirusTotal 的 APEX、Elastic、Microsoft (`Wacapew.C!ml`) ML 因此判為惡意；拿掉後只剩對任何新檔都會報的 Bkav。
- Updater 刻意關閉確定性建置 (`Deterministic=false`)：確定性建置的 PE 時間戳記是雜湊值 (落在 2050 年代)，「未來的編譯時間」讓 CrowdStrike ML 以 60% 判為惡意、Hybrid Analysis 75 分；改真實時間戳記後為 no specific threat。主程式 exe 的標頭來自 apphost 範本，本來就是真實時間戳記，不受影響。
- 主程式執行中會鎖住 bin 內的 exe；驗證 build 時可加 `-p:OutDir=<其他資料夾>/`。
- XAML 的 `StaticResource` 缺漏、資源型別錯誤只會在執行時爆 (build 會過)。改了 XAML 資源要實際啟動並查看執行目錄的 `UltimateKtv_Log.txt`。
- 未啟用分析器 (`RunAnalyzersDuringBuild=False`)，沒有 lint 步驟。

### 共用 (連結) 原始檔的限制

這些檔案被其他專案以 `<Compile Include="..\X.cs" Link=...>` 編譯，**不可引用只存在主程式的類別** (例如 `Loc`、WPF 視窗、`UKtvPlayer`)：

| 專案 | 連結的檔案 |
| :--- | :--- |
| `Updater` (net471, 一律 x86) | `Update/ZipHelper.cs` |
| `StyleSimulator` | `Settings/AppSettings.cs`, `Themes/ThemeSettings.cs`, `Themes/NavMenu.cs`, `Themes/RowStyleBrushes.cs`, `Themes/AmbientBackground.cs`, `Themes/MicroFx.cs` |
| `scripts/MdbTool` (測試腳本用，不在 sln 裡) | `Library/AccessDatabase.cs` |
| `Tests/UltimateKtv.Tests` | `Playback/*.cs`, `Infrastructure/AppLogger.cs`, `Library/` 的 `AccessDatabase.cs`、`Db.cs`、`DbHelper.cs`、`DataTableExtension.cs`、`AudioChannel.cs`、`SongLibrary.cs`、`Song.cs`、`Singer.cs`、`SongQuery.cs`, `Lyrics/LyricsSource.cs`, `Youtube/YoutubeVideoId.cs`, `Youtube/YoutubeRecordId.cs`, `Youtube/YoutubeDuration.cs`, `Youtube/YoutubeDownloadQueue.cs`, `Youtube/YoutubeFormat.cs`, `Settings/AppSettings.cs`, `Settings/SettingsJson.cs`, `Themes/ThemeSettings.cs`, `Themes/NavMenu.cs`, `Remote/WebCultureMatcher.cs`, `Remote/RemoteCommands.cs`, `Player/MpvNative.cs`, `Player/DirectShowAudioRenderer.cs`, `Update/UpdateManifest.cs` |

搬移或改名這些檔案時，要一併改上述專案 csproj 的 `Include` 路徑。

因此 `Playback/` 底下的檔案必須維持不依賴 WPF / 播放引擎；與 player 的 adapter (`PlayerTarget`) 放在 `MainWindow.Player.cs`。主程式 csproj 用 `DefaultItemExcludes` 排除 `Updater\**`、`StyleSimulator\**`、`Tests\**`、`scripts\**`。

## 架構

### 檔案配置
原始碼依功能放資料夾；namespace 不跟資料夾 (大多是 `UltimateKtv`)，搬檔不必改 `using` / `xmlns`。根目錄只放程式外殼 (`App`、`StartupSplash`、`MainWindow.xaml` 與 `MainWindow.*.cs`)。

| 資料夾 | 內容 |
| :--- | :--- |
| `Playback/` | 播放場次、待播清單、點唱紀錄 (不依賴 WPF) |
| `Player/` | 播放引擎、`MediaHostManager`、電視畫面 `VideoDisplayWindow`、錄音 |
| `Library/` | 資料庫與歌庫 (`Db`、`SongDatas`、`SongQuery`、`SongLibrary`) |
| `Settings/` | `AppSettings`、`SettingsManager`、設定視窗 |
| `Themes/` | 配色 xaml 與 `ThemeSettings` / `ThemeSettingsHandler` / `RowStyleBrushes`、動態效果 (`VisualEffects`：背景 `AmbientBackground`、微互動 `MicroFx`) |
| `Localization/` | `Loc` (語言檔本身在 `Languages/`) |
| `Remote/` | 手機遠端點歌 (`HttpServer`、`HttpServerHelper`、`RemoteControl`) |
| `Youtube/`、`Marquee/`、`Lyrics/`、`Singers/`、`Update/` | 各自功能 |
| `Infrastructure/` | Log、資源監控、電源管理、共用 converter、長按偵測 (`LongPressTimer`) |

執行期資產 (`Codec*`、`Images`、`Languages`、`Tools`、`wwwroot`、`SampleSettings`、mdb) 留在根目錄：執行目錄路徑、PostBuild 與 pack URI 綁著它們。

### 主視窗 = 一個 partial class 拆成多檔
`MainWindow` 依功能拆成 `MainWindow.*.cs` (Player、WaitingList、QuickSearch、Favorites、Youtube、RandomPlay、Pitch、Filters、Views、Display、Settings…)，共用同一份 `MainWindow.xaml`。大部分 UI 邏輯在這裡，找功能時先看檔名對應的 partial。

### 播放：三層
1. **`Playback/PlaybackSession`** — 擁有待播清單與正在播放的歌，決定何時開播下一首 (點歌、插播、切歌、重唱、單曲循環、隨機歌被切掉)。只能在 UI 執行緒呼叫；待播清單只能透過它的方法修改。只依賴 `IPlaybackTarget` (Open/Stop + Opened/Ended/Failed)，所以可用 `FakePlaybackTarget` 單元測試。
   開播後要做的紀錄在 **`Playback/PlayRecorder`** (第一首清空今日點唱、記錄點唱、播放進度過門檻加播放次數、YouTube 長度，隨機歌不記)；錄音的開始/停止也是訂閱場次事件 (`MainWindow.Player.cs`)。
   主控台音量滑桿的規則 (開播音量、音量鎖定、靜音、播完存回歌庫) 在 **`Playback/SongVolume`**，滑桿只顯示它的 `Level`。
2. **`MainWindow.Player.cs` 的 `PlayerTarget`** — `IPlaybackTarget` 的實作，開檔前套用音量/聲道設定，並把引擎事件帶回 UI 執行緒。
3. **`Player/UKtvPlayer`** — 播放引擎介面，兩個實作：`MpvPlayer` (預設，libmpv，`PlayerEngine=1`) 與 `DirectShowPlayer` (CrazyKTV_MediaKit + LAV filters，`PlayerEngine=0`)。`MediaHostManager` 是全程式唯一 player 的 singleton，libmpv 載入失敗時退回 DirectShow。

libmpv 的影片是原生視窗，WPF 元素疊不上去：電視畫面的跑馬燈/歌詞由 `ITvOverlay` 處理 (`Player/MpvOsd.cs` 用 mpv overlay 合成；DirectShow 直接用 WPF 疊加)，主控台預覽是第二個 mpv 軟體渲染實例 (`MpvPreview` → `D3DImageSurface`)。兩個引擎的音訊處理 (消人聲、增益、限制器、音量) 必須與 MediaKit 一致。

歌詞來源的規則在 `Lyrics/LyricsSource` (同檔名字幕檔 `.ass` > `.ssa` > `.srt` > 內嵌預設字幕軌 > `.lrc`，一次一種)：字幕檔在開檔前由 `PlayerTarget` 交給引擎 (`UKtvPlayer.SubtitleFile`)，內嵌軌與 `.lrc` 在 MediaOpened 才決定 (`LoadLyricsForSong`)；`.lrc` 由程式畫在電視疊加層，其他由引擎渲染。mpv 用 `sub-files` (關掉 `sub-auto`，否則會把 `.lrc`、`歌名.zh-TW.srt` 也載入)；DirectShow 由 MediaKit 的 VSFilter 畫，VSFilter 會載入所有同名開頭的字幕檔、沒有 BOM 一律當 ANSI，所以 MediaKit 交給它的是暫存資料夾裡改了唯一檔名的複本 (合法 UTF-8 補 BOM)。`.srt` 的外觀沿用 LRC 歌詞 (`VideoDisplayWindow.GetPlainSubtitleStyle`)，`.ass` 一律照檔案；DirectShow 只套得上字型、字級、粗體、顏色與有無陰影 (VSFilter 的 `put_TextSettings` 沒有底部距離、陰影位移/顏色，固定 2 px)，mpv 全部套用。兩個平台的 `vsfilter.dll` 都是 MPC-HC 官方 GitHub release 1.7.13 的 standalone filters (原本 x86 的 1.7.17 nightly 用 `put_TextSettings` 設 `.srt` 外觀時陰影/外框會畫錯位置)。

### 歌庫 / 資料庫
- **`Db`** — 唯一的資料庫入口。執行目錄有 `CrazySong.db` 就用 SQLite，否則用 `CrazySong.mdb` (Access)。SQL 一律用 `?` 位置參數；兩種資料庫的 SQL 差異 (例如 `IIF` vs `COALESCE`) 用 `Db.IsAccess` 分支。
  Access 由 **`Library/AccessDatabase`** 以純 managed 的 `JetDatabaseWriter` 直接讀寫 mdb (不需 ACE / Jet OLE DB，x86/x64 同一條路徑)。套件沒有 SQL 引擎，`AccessDatabase` 只直譯程式用到的子集 (單表 SELECT/UPDATE/DELETE/INSERT/CREATE TABLE，`WHERE` 支援 `= <> < >`、`IS NULL`、`AND/OR/NOT`、`IIF`、`+`；沒有 `LIKE`、`JOIN`、`ALTER`、其他函式)，不支援的語法丟 `NotSupportedException`：新增 Access 會跑到的 SQL 時要確認它支援 (或擴充它並在 `AccessDatabaseTests` 加測試)。字串比較分大小寫 (同 SQLite)。每次操作重新開檔，以共用模式開啟並忽略既有 `.ldb`，讓 SongMgr 同時開著歌庫也能讀寫；套件沒有 `ALTER COLUMN`，改欄位長度用 `AccessDatabase.SetTextColumnLength` (在一個交易裡以新長度重建資料表：欄位順序、屬性、索引照舊；會截斷資料或表有關聯時拒絕)，啟動時用它修正 `YoutubeSongList.Name` 與 `ktv_User` / `ktv_Favorite` 的長度。決定資料庫種類的是靜態建構子，測試必須在第一次碰 `Db` 前建立 SQLite 檔。
  `CrazySong.db` 由 CrazyKTV 加歌程式 (SongMgr) 的「匯出 SQLite 資料庫」從 mdb 產生 (本程式不轉檔)；其 `DATETIME` 欄位讀取時會被解析成 `DateTime`，只認 `yyyy-MM-dd HH:mm:ss`，寫入日期要用這個格式，否則整張表讀不出來。原生 `e_sqlite3.dll` 來自 `SQLitePCLRaw.lib.e_sqlite3` (csproj 的 `TrimSqliteNative` 只留當前平台)。
- **`SongDatas`** — 啟動時從 DB 載入的記憶體快取 (歌曲、歌星、語系、年代…)，查詢都打記憶體而不是 DB。歌星是有型別的 `Singer` (`Library/Singer.cs`，原始欄位在 `Columns`)。
- **`SongQuery`** — 新歌、排行、語系篩選、快速搜尋、歌星的歌與歌曲排序的規則，以及歌星清單 (只留有歌的歌星與排序、主畫面歌手類別按鈕、快速搜尋歌星、手機歌星篩選)；主畫面、隨機播放、手機點歌共用。外部條件由 `SongQueryOptions` 傳入 (不自己讀設定或系統時間)，所以可純測試。
- **`SongLibrary`** — 歌庫的寫入 (播放次數、音量、伴唱音軌、我的最愛、點唱紀錄、YouTube 紀錄)，SQL 都集中在這裡。寫入後需要時由呼叫端自行重新載入 `SongDatas`。
- `CrazySong.mdb` 是進版控的歌庫檔；播放/切歌會把音量等寫回它，實測腳本若會播放歌曲應先備份。

### 手機遠端點歌 (HTTP)
`HttpServer` (Kestrel，預設 port 8080，被占用時自動換 port) 服務 `wwwroot/index.html` 單頁，以 query type 字串分派 API (`searchsong`、`ordersong`、`orderyoutube`、`skipsong`、`voldown`、`quit`…，見 `HttpServer.CreateApi` 的 API 表；Silent 表示輪詢類查詢不寫 AppLogger)，實作在 `HttpServerHelper`，並以 SSE (`events`) 推播狀態。這些 API 也可用來自動化點歌做實機驗證。
HTTP 請求在 Kestrel 執行緒上；需要碰主程式 (點歌、播放控制、待播清單、YouTube 佇列) 的 handler 一律透過 `RemoteControl` (`HttpServer.Remote`)，由它切到 UI 執行緒，不要在 `HttpServerHelper` 直接用 `Application.Current.MainWindow` 或 `Dispatcher`。播放控制指令 (切歌、人聲/伴唱、待播清單移動、音量、升降 Key、結束) 集中在 `Remote/RemoteCommands` (只依賴 `IRemoteControl`，有單元測試)，新增時在它的指令表加一列並在 `IRemoteControl` / `RemoteControl` 加方法。`RemoteControl` 的方法：與主畫面按鈕相同、不需結果的動作用 `Post` (BeginInvoke，立即返回)，需要結果的用 `Invoke`。

### 設定、主題、語言
- `settings.json` (執行目錄) ↔ `AppSettings`，由 `SettingsManager` 載入；`SettingsJson.Load` 是容錯載入：單一項目錯誤只退回該項預設值並回寫修正。屬性上的 `[Description]` 會成為設定檔說明。
- 設定的有效範圍以 `AppSettings` 的常數宣告一次，`AppSettings.Normalize()` 在載入與存檔時把超出範圍的值拉回上下限；新增有範圍的設定時加在這裡，不要在各處自己 clamp。設定視窗按「套用」呼叫 `SettingsManager.ApplyChanges(previous)`，需要依設定調整狀態的地方訂閱 `SettingsChanged` (主程式在 `MainWindow.OnSettingsChanged`)。
- `ThemeSettings` / `ThemeSettingsHandler` 管配色與字型；`SampleSettings/theme_*.json` 是範本配色。`Themes/Colors.xaml` 不能用 `<StaticResource x:Key ResourceKey>` 做顏色別名 (會啟動即 XamlParseException)。`StyleSimulator` 是獨立的預覽配色工具。
- `Loc` — 介面多國語言。`Languages/{culture}.json` 為平面 key→字串，載入後寫成 `Str.{key}` 應用程式資源，XAML 用 `{DynamicResource Str.xxx}`、程式用 `Loc.T("key")`。`zh-TW.json` 是基準語言 (也內嵌進 exe)，其他語言缺的 key 退回 zh-TW；新增 UI 字串至少要加到 `zh-TW.json`。`Web.` 開頭的 key 給遠端網頁，依裝置 Accept-Language 回應：比對的是語言檔的 `Language.Code` (未填時用檔名)，不是檔名 (`WebCultureMatcher`)，所以語言檔可用 `Deutsch_German_德文.json` 這類自訂檔名。

### 其他模組
- `Marquee/` — 跑馬燈 (`MarqueeAPI` → `MarqueeManager` → `MarqueeControl`)，用法見 `Marquee/MARQUEE_USAGE.md`、`STATIC_TEXT_USAGE.md`。
- YouTube — `Youtube/YoutubeDownloadQueue` 是下載佇列 (以影片 ID 去重、一次一部、失敗不中斷、可取消)，下載器在 `IYoutubeDownloader` 後面 (`YtDlpDownloader`：`Tools/yt-dlp.exe` 失敗改用 YoutubeExplode 分別下載影像/音訊再以 ffmpeg 合併)，要抓哪種格式 (客戶端、H.264 + AAC-LC 128k) 集中在 `YoutubeFormat`；`YoutubeVideoId` 是影片 ID 與快取檔名「{歌名}_{videoId}.mp4」的規則；`YoutubeRecordId` 是 `YoutubeSongList` 紀錄 Id 的編號規則 (欄位 TEXT(5)：`Y0001`–`Y9999` 後接 `YA000`–`YZZZZ`，新紀錄取最小空號)。`MainWindow.Youtube.cs` 訂閱佇列事件更新畫面、下載完點歌。點唱紀錄的 SongId 可能是紀錄 Id (`Y0017`) 或影片 ID，比對同一部影片一律用 `YoutubeVideoId.Resolve`。
  YouTube 的我的最愛、今日點唱 (`****`) 與每次開機的點唱紀錄存在本程式自建的 `YoutubeFavorite` 表 (User_Id + 影片 ID + 歌名/長度)，不寫進 `ktv_Favorite`：那張表歸 SongMgr 管、只認歌庫 Song_Id，而且沒下載過的影片查不到歌名。清單合併的規則在 `SongQuery.FavoritesOf`；YouTube 歌在待播清單的歌手欄顯示 `QueuedSong.Duration` (`SingerName` 維持空白，跑馬燈與正在播放不帶頻道/長度)。
- `Update/UpdateManager` + `Updater/` — 從 GitHub Release 檢查與套用更新；Updater 是獨立 net471 x86 exe。Release 附 `update.json` 清單把發佈檔分成 `App`/`Codec`/`Codec_x86`/`Tools` 四個元件 (各一個 zip)，與加歌程式 SongMgr 一起發佈時再多一個可選的 `SongMgr` 元件 (`CrazyKTV_SongMgr.exe` 與它的 `SQLite.Interop.dll` 攤在根目錄 + `SongMgr\` 資料，共用 `Codec_x86\`/`Tools\`；SongMgr 是獨立方案，發佈時手動把它的 publish 併進同一資料夾，沒放就自動略過)。`UpdateManager` 依每個檔案的 SHA256 比對本機，只下載有變動的元件 (全解到同一暫存夾再交給 Updater 覆蓋)；每個元件解壓後立刻用 `FindMismatch` 逐檔比對清單雜湊 (`SafeExtractZip` 解壓失敗只警告略過，例如被防毒擋下)，不符就在動到程式資料夾前中止。沒有 `update.json` 的舊 release 退回下載完整包 (不驗證)。UltimateKtv 的 `update.json` **沒有** `SongMgr` 元件 (未一起發佈) 時，`BuildSongMgrPlanAsync` 會改讀 SongMgr 自己的 repo (`JordanChiang/SongMgr`) 的 `update.json`，用同一套雜湊差異補上 SongMgr 的 `App`/`Codec_x86`/`Tools`；這條補充路徑獨立於 UltimateKtv 是否有新版 (所以 `CheckForUpdatesAsync` 不在版本相同時提早 return；但沒有新版時 `BuildDownloadPlanAsync` 只讀清單判斷有無 `SongMgr` 元件、不比對 UltimateKtv 本身的雜湊，避免每次啟動讀數百 MB)，沒裝 SongMgr 的使用者也會被裝上。共用檔的處理：`Codec_x86` 使用者不會自行更換，兩邊維持同檔同雜湊 (實測已一致；更新 `Codec_x86\CrazyKTV_MediaKit.dll` 等檔時 SongMgr 的 `Codec_x86` 也要換成同一個檔一起發佈，否則補 SongMgr 會把舊檔蓋回來)，補 SongMgr 時雜湊相同自動跳過 (`ffplay`/`ffprobe` 同理，不列入保留、跟 SongMgr 的 Tools 同步)；`Tools\` 的工具 exe (`yt-dlp(_x86).exe`/`ffmpeg`) 改列 `ProtectedTools`，採「沒動過才覆蓋」：比對執行目錄 `update-baseline.json` 記的上次安裝雜湊，本機==基準 (沒動過) 才更新成新版、被使用者改過 (`yt-dlp -U`/手動換 ffmpeg) 就保留 (判斷在 `NeedsUpdate`/`DecideProtected`，只走主程式自動更新路徑；`ApplyProtectedTools` 在套用前處理這 3 個檔並從解壓夾移除)，所以補 SongMgr 通常只下載它的 `App` (`CrazyKTV_SongMgr.exe` + `SQLite.Interop.dll` + `SongMgr\`；本機還沒有 `ffplay`/`ffprobe` 時才會補抓一次工具)。手動模式的獨立 `Updater` (`RunIndependentUpdateCheck`) 只抓 UltimateKtv 完整包、不處理 SongMgr。清單模型與雜湊/比對的純函式在 `Update/UpdateManifest.cs`；`KeepExisting` (歌庫、`SongMgr\CrazySongMgr.mdb/.db`、`SongMgr\Custom.lang`) 永遠保留、不列入變動判斷；工具 exe `yt-dlp(_x86).exe`/`ffmpeg` 另走 `ProtectedTools` 的「沒動過才覆蓋」(基準檔 `update-baseline.json`，pack-release 會排除、不進發佈包)，`ffplay`/`ffprobe` 則一般雜湊同步。**`Updater/Program.cs` 也有一份跳過清單**：歌庫/語系對應 `KeepExisting`、要一起維護；工具 exe 在那裡只是手動模式 (`RunIndependentUpdateCheck`) 的保守保留 (自動更新路徑已由主程式先處理)。元件定義與各 zip 由 `scripts/pack-release.ps1` 產生 (與上一版相同的元件沿用舊網址，故舊 release 附檔不可刪)。腳本含中文註解，須存成 UTF-8 **with BOM**，否則 Windows PowerShell 5.1 會以 ANSI 解讀而解析失敗。
- `ResourceMonitor` — 每 5 分鐘與每首歌開播時把記憶體/Handle/GDI 用量寫進 `UltimateKtv_Log.txt`，用來追資源洩漏 (欄位說明見 README)。

## UI 規則

- 需支援觸控螢幕：按鈕與圖示要維持足夠大小。
- 效能優化時保留既有視覺效果 (光暈、陰影、圓角等)，不以拿掉效果換效能。

## Commit 前

- 對照 README 是否要跟著改：改動涉及使用者看得到的功能或行為、設定項目或預設值、執行需求、發佈或打包佈局時，同一個 commit 一併更新 README (必要時也更新 CLAUDE.md 的對應段落)。
- README 是寫給使用者的：內部修正、效能調校、重構、UI 細節、診斷工具、開發流程不寫進 README；build / publish 會自動處理的事不必強調。說法有成立條件時要寫準確。
