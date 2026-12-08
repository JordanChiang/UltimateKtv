# UltimateKtv

**繁體中文** | [English](README.en.md)

UltimateKtv 是一套針對 Windows 平台開發的專業 KTV 點歌與播放系統，支援雙螢幕獨立顯示、手機網頁端遠端點歌、YouTube 線上影音搜索播放以及硬體加速解碼等多項進階功能，為家庭娛樂提供完整的解決風格。

## 功能簡介 (Features)

- **雙螢幕播放**：主控台點歌與電視畫面 (第二螢幕) 分開顯示，主控台可同步預覽播放畫面；也支援單螢幕模式。
- **多種點歌方式**：歌星 (可顯示歌星照片)、我的最愛、編號、語系 (可複選)、新進、排行、搜尋 (注音 / 筆劃 / 英數 / 編號 / 鍵盤)。我的最愛清單裡的歌曲可以直接從最愛刪除。
- **待播清單**：插播、順延、刪除；切歌、暫停、重播、單曲循環。已在待播清單的歌，在各歌曲列表 (含手機網頁) 的歌名前會顯示待播圖示 (YouTube 縮圖在右上角)；正在播放的歌不顯示。
- **人聲 / 伴唱**：一鍵切換，多音軌循環切換，可把目前聲道記為伴唱或固定聲道播放。
- **音量與音調**：每首歌記住最後音量、鎖定音量、升降調、男調/女調與固定音調。
- **手機網頁遠端點歌**：掃描 QR Code 即可用手機點歌與控制播放，可記名顯示點歌者。
- **YouTube 即時消除人聲**：任何 YouTube 原唱 MV 都能當伴唱帶唱，播放時即時消去人聲，不需另找 KTV 版；線上搜尋、下載至歌庫 (預設高畫質優先)，下載完自動點歌。
- **隨機播放**：待播清單沒歌時，自動從排行、新進或我的最愛挑歌。
- **跑馬燈與歌詞**：電視畫面顯示播放資訊與點歌提示。歌詞依序取用：歌曲旁同檔名的字幕檔 (`.ass` > `.ssa` > `.srt`，`.ass` 的樣式與逐字變色照檔案呈現)、影片內嵌的預設字幕軌、同檔名的 `.lrc` 檔，一次只顯示一種；YouTube 下載的影片也一樣。
- **錄音**：播放時把麥克風與播放的聲音混成 MP3 (320kbps)；隨機播放的歌不錄，開始錄音時錄音資料夾所在磁碟剩餘空間不到 10 GB 則該首不錄。
- **兩種播放引擎**：libmpv (預設) 或 DirectShow，皆支援硬體解碼。使用 DirectShow 時，播放中電視畫面的跑馬燈每秒只更新約 30 次 (依影片幀率而定)，開啟動態效果時更新的間隔還會不均勻，看起來會跳動 (關閉動態效果可改善)；libmpv 跟著螢幕更新率，沒有這個問題。
- **動態效果**：背景流動光暈 (切換分類換色、播放時呼吸、暫停時變暗、切歌時掃光)、玻璃質感半透明面板、點歌時歌名飛入待播清單；可用 `themesettings.json` 的 `VisualEffects` 一次關閉 (改了要重新啟動)。
- **歌庫**：Access (`CrazySong.mdb`) 或 SQLite (`CrazySong.db`)。執行目錄有 `CrazySong.db` 時優先使用 SQLite；`CrazySong.db` 由 CrazyKTV 加歌程式 (SongMgr) 的「匯出 SQLite 資料庫」產生。
- **配色與多國語言**：可自訂配色 (`SampleSettings/` 有範本，`StyleSimulator.exe` 可即時預覽)；介面語言檔放在 `Languages/`，可自行新增。
- **自動更新**：從 GitHub Release 檢查並套用新版本。Release 附一份 `update.json` 清單，把發佈檔案分成主程式、Codec、Codec_x86、Tools 四個元件 (若與加歌程式 SongMgr 一起發佈則多一個 SongMgr 元件)；更新時依檔案 SHA256 比對，只下載有變動的元件 (例如只改主程式時不必重抓解碼器與工具)；歌庫、SongMgr 的歌庫/自訂語系會保留不覆蓋；使用者可能自行更新的工具 (`yt-dlp`/`yt-dlp_x86`/`ffmpeg`) 採「沒動過才更新」——與上次安裝的版本相同 (沒改過) 才更新成新版，被你 `yt-dlp -U` 或手動換過就保留、不蓋回 (基準記在執行目錄的 `update-baseline.json`)；Codec/Codec_x86 與 `ffplay`/`ffprobe` 維持雜湊同步。若該版本沒有一起發佈 SongMgr，更新時會改從加歌程式自己的 Release (`JordanChiang/SongMgr`) 補上並保持更新 (同樣依 SHA256 只抓有變動的元件)：兩邊共用的 Codec_x86 是同一份、工具 exe 又依「沒動過才更新」處理，因此補 SongMgr 時通常只下載加歌程式本體 (`CrazyKTV_SongMgr.exe`、`SQLite.Interop.dll` 與 `SongMgr\` 資料；若本機還沒有 `ffplay`/`ffprobe` 則會補下載一次工具)，讓加歌程式自動安裝、不必手動下載。也可直接執行 `UltimateKtv.Updater.exe` 手動檢查 (x64 / x86 放在同一個資料夾時，依作業系統位元選擇要更新與啟動的主程式)。

---

## 畫面截圖 (Screenshots)

### 主控台點歌
![主控台點歌](Docs/Host.jpg)

### 手機網頁點歌
<img src="Docs/web.jpg" alt="手機網頁點歌" width="320">

### StyleSimulator 配色預覽
![StyleSimulator 配色預覽](Docs/StyleSimulator1.jpg)

---

## 使用說明 (User Guide)

### 設定視窗

**系統控制**
- **退出程式**：完全關閉 UltimateKtv。
- **介面語言**：切換程式介面語言，對應 `Languages/` 目錄下的語言檔。

**顯示與操作**
- **點播螢幕顯示**：開啟時主控台同步顯示播放畫面預覽；關閉可節省系統資源。
- **保持全螢幕播放**：開啟時影片拉伸填滿螢幕；關閉則維持原始長寬比 (可能出現黑邊)。
- **限制游標於主螢幕**：把滑鼠游標限制在主控台螢幕內，避免移到電視畫面干擾播放。

**點歌與歌庫**
- **新進歌曲天數**：歌曲加入後幾天內算「新進歌曲」。
- **歌曲排序方式**：點播次數 (依熱門程度)、加歌日期 (新歌在前)、字數。
- **語系點歌複選**：語系點歌時可同時選多個語系。
- **舊版聲道定義**：以相容舊版點歌系統的方式判定人聲/伴唱音軌。
- **點播次數更新**：播放進度超過多少百分比才計入一次點播次數 (10% - 90%)。
- **播放記錄自動保存次數**：保留最近幾次的播放記錄 (1 - 10)。
- **網路點播使用者記名**：手機點歌時記錄並顯示點歌者名稱。
- **更換歌庫磁碟代號**：歌曲檔案搬到其他磁碟或磁碟代號改變時，指定新的歌庫路徑。
- **YouTube 下載目錄**：YouTube 影片存放的資料夾 (預設為程式目錄的 `YoutubeDownloads/`)，可改到其他資料夾 (例如空間較大的磁碟)。原目錄已下載的影片不會自動搬移，要沿用請自行把檔案搬到新目錄，否則再點時會重新下載。
- **隨機播放**：待播清單沒有歌時，自動從指定類別 (國語排行、台語排行、新進歌曲、全部排行、我的最愛) 隨機挑歌，並可指定預設用「人聲」或「伴唱」。

**播放效能**
- **預先讀取**：提早把待播清單的下一首載入記憶體。歌曲放在 NAS 或較慢的裝置上時，開啟可減少換歌延遲。
- **APP記錄檔**：記錄詳細的運作日誌 `UltimateKtv_Log.txt`，供除錯使用，一般保持預設即可。

**影音硬體**
- **音響增益值**：全域音量增益 (100 - 500)，整體音量偏小時可調高。
- **播放引擎**：libmpv (預設) 或 DirectShow。找不到 `libmpv-2.dll` 時自動改用 DirectShow；變更後需重新啟動。DirectShow 播放中電視畫面的跑馬燈每秒只更新約 30 次，開啟動態效果時還會跳動，建議使用 libmpv (或關閉動態效果)。
- **視訊渲染器** (DirectShow)：VMR9 相容性較佳；EVR 效能與畫質較佳，Windows 10/11 建議使用。
- **音訊輸出裝置**：有多個音效輸出時，選擇接擴大機或喇叭的裝置。
- **啟用硬體解碼**：用顯示卡協助解碼，降低 CPU 使用率。主要對 CPU 較弱的電腦，或 HEVC、4K 等解碼量大的影片有幫助；較新的 CPU 播一般 1080p KTV 影片時，軟體解碼的負擔本來就低，開不開差異不大。
- **硬體解碼方式**：自動偵測、NVIDIA、Intel、DXVA2、D3D11，建議用自動偵測。

**錄音**
- **啟用錄音功能**、**錄音輸入裝置**、**錄音檔存放路徑**：開啟後播放歌曲時同步錄音，存到指定目錄。

**網路服務**
- **遠端點歌伺服器**：開啟區網內的手機點歌服務，畫面會顯示區網 QR Code。
- **公網IP連線**：設定對外連線的埠號。路由器設好轉發後，可用這個埠號產生 QR Code 讓外部網路的朋友連線點歌。

### YouTube 點歌與即時消除人聲
網路上找得到的歌，幾乎都能直接拿來唱：在主畫面的「Youtube」或手機網頁的「YouTube 點歌」搜尋影片並點歌，程式會下載到歌庫 (預設 `YoutubeDownloads/`，可在設定視窗更換)，下載完成自動加入待播清單。之後點過的影片會留在點播記錄，再點不必重新下載。

- **即時消除人聲**：播放時即時以分頻方式消去混在正中央的主唱人聲，保留伴奏。只在人聲頻段 (約 200 Hz – 12 kHz) 把左右聲道相減 (L−R)，低於此頻段的大鼓、貝斯與高於此頻段的鈸照原曲保留，不會像全頻相減那樣聲音變薄。原唱 MV、現場版、沒有 KTV 版本的冷門歌，都能當伴唱帶唱。
- **預設就是伴唱**：`YoutubeDefaultNoVocal` 預設開啟，YouTube 歌曲一開播就是消人聲狀態。個別影片的開播聲道記在點唱紀錄 (`YoutubeSongList.Track`：0=立體聲、1=左、2=右、3=消人聲)，可用 SongMgr 修改；新下載的影片依此設定寫入。
- **人聲/伴唱隨時切換**：按「人聲」聽原唱 (立體聲)，按「伴唱」回到消人聲；手機網頁的人聲/伴唱按鈕同樣有效。
- **兩種播放引擎效果一致**：DirectShow 與 libmpv 使用相同的消人聲處理。
- **高畫質下載**：`HighQualityYoutube` 開啟時優先下載 1080p / 720p。
- **剩餘空間**：影片長度與檔案大小不限，但下載目錄所在磁碟剩餘空間不到 10 GB 時不下載，主畫面會跳出提示 (手機網頁也會顯示下載失敗)；已下載過的影片照常播放。
- **我的最愛與插播**：點播記錄與我的最愛裡的影片和一般歌曲一樣能插播 (主畫面)；按 ♥ 加入我的最愛 (搜尋結果在縮圖左上角，點播記錄也可長按歌曲)；我的最愛清單裡的影片在主畫面與手機網頁都能直接點，還沒下載過的會先下載。插播在下載完成後才排到第一首。
- **播放紀錄**：YouTube 歌曲也會記入今日點唱與每次開機的點唱紀錄；待播清單的歌手欄顯示影片長度。

> 消人聲的原理是消去左右聲道相同的聲音，主唱放在正中央的歌曲效果最好；和聲、殘響或錄成單聲道的影片可能會留下部分人聲。

### 主畫面進階操作
- **人聲按鈕 (點擊)**：切換人聲；多音軌的歌曲會循環切換音軌。
- **人聲按鈕 (長按或右鍵)**：開啟進階選單
  - **設定此聲道為伴唱**：把目前聲道記為這首歌的伴唱，寫入歌庫。
  - **固定此聲道播放**：鎖定全系統的聲道輸出 (例如只輸出左聲道)，換歌也維持，直到再按人聲/伴唱解除。
- **音量**：每首歌最後播放的音量會自動記住並寫入歌庫；可鎖定音量讓每首歌都用同一音量。

### 手機網頁點歌
用手機掃描 QR Code 或輸入網址進入網頁版點歌。

- **點歌選單**
  - **搜尋歌曲**：輸入歌名或歌手搜尋，可依語言 (國/台/粵/英/日/韓) 篩選。
  - **歌星點歌**：依類別 (男/女/團體/外國) 瀏覽歌手並顯示歌星照片，沒有歌曲的歌星自動隱藏。
  - **新進點歌**：瀏覽最新加入的歌曲。
  - **排行點歌**：熱門點播排行，「單曲」與「合唱」分開排行。
  - **我的最愛**：點自己收藏的歌曲 (含 YouTube 影片)。
  - **YouTube 點歌**：線上搜尋 YouTube 影片並下載至歌庫，播放時即時消除人聲；可查看點播記錄。
  - **編號點歌**：直接輸入 5 或 6 位數編號點歌。
- **播放控制**
  - **點播清單**：查看已點歌曲，可插播 (移到第一首)、順延 (往後一位) 與刪除。
  - **切歌**、**人聲/伴唱**切換。
  - **設定選單**：音量 +/-、固定音量；升調、降調、原調；遠端結束程式。
- **其他**
  - **使用者記名**：設定開啟記名時，點播清單會顯示每首歌是誰點的。

### settings.json 進階設定
執行目錄的 `settings.json` 是所有設定的存放處，每一項都附有說明。下列設定只能在這裡修改 (改完重新啟動程式)：

| 設定 | 說明 |
| :--- | :--- |
| `ConsoleScreen` / `PlayerScreen` | 主控台與電視畫面使用的螢幕編號 |
| `SoundCurve` / `SoundCurveExponent` | 音量曲線 (線性 / 指數 / 對數) 與指數曲線形狀 |
| `HttpServerIp` / `HttpServerPort` | 遠端點歌伺服器監聽的 IP 與埠號 (預設 `0.0.0.0:8080`，埠號被占用時自動換) |
| `WebDefaultNumOrder` | 手機網頁開啟時直接進入「編號點歌」 |
| `VisualSingerStyle` / `SingerPhotoPath` / `VisualSingerNameFontSize` | 歌星照片顯示、照片目錄與歌星姓名字體大小 |
| `HighQualityYoutube` / `YoutubeDefaultNoVocal` | YouTube 優先下載高畫質、預設消除人聲 |
| `YoutubeSearchCount` / `YoutubeDownloadDir` | YouTube 搜尋筆數 (10 - 100) 與下載目錄 |
| `GitHubRepoUrl` | 檢查更新使用的 GitHub 倉庫 (格式: `Owner/Repo`) |

**跑馬燈與提示**

A. 播放中歌曲跑馬燈 (滾動式)
- `MarqueeTextString1`：點播歌曲且待播清單有歌時的文字範本
- `MarqueeTextString2`：點播歌曲且待播清單沒歌時的文字範本
- `MarqueeTextString3`：隨機播放且待播清單沒歌時的文字範本
- `MarqueeTextStartup`：啟動時在電視畫面顯示的文字範本
- 範本參數：`{0}`=目前歌名、`{1}`=目前歌手、`{2}`=下首歌名、`{3}`=下首歌手、`{4}`=區網網址、`{5}`=外網網址、`{6}`=點歌人、`{7}`=下首點歌人 (`{2}` `{3}` `{7}` 只在 `MarqueeTextString1` 有效)
- 樣式：`MarqueeTextFontFamily` (預設 微軟正黑體)、`MarqueeTextFontWeight` (預設 Bold)、`MarqueeTextFontSize` (12 - 128，預設 46)、`MarqueeTextFontStrokeThickness` (0 - 32，預設 8)、`MarqueeTextFillColor` (預設 `#FFFFFF`)、`MarqueeTextStrokeColor` (預設 `#000000`)
- 動畫：`MarqueeTextTimeHold` (單趟結束後停留毫秒，預設 1000)、`MarqueeTextTimeDuration` (速度 像素/秒，100 - 1000，預設 200)、`MarqueeTextPlayCount` (重複次數 0 - 10，0 為不顯示，預設 2)

B. 點播成功提示
- `MarqueeSongAddedString`：點歌成功時的文字範本 (`{0}`=歌名、`{1}`=歌手、`{4}`=區網網址、`{5}`=外網網址、`{6}`=網路點歌者，預設 `點播歌曲：{1} - {0}`)
- `MarqueeSongAddedFontFamily` (預設 微軟正黑體)、`MarqueeSongAddedFontSize` (12 - 128，預設 46)、`MarqueeSongAddedFillColor` (預設 `#90EE90`)、`MarqueeSongAddedTimeDuration` (顯示秒數 0 - 60，0 為不顯示，預設 3)

C. 系統廣播 (音量 / 音調 / 聲道 / 狀態) 提示
- `MarqueeBroadcastFontFamily` (預設 微軟正黑體)、`MarqueeBroadcastFontSize` (12 - 128，預設 48)、`MarqueeBroadcastFillColor` (預設 `#FFD700`)、`MarqueeBroadcastTimeDuration` (顯示秒數 0 - 60，0 為不顯示，預設 3)

---

## 系統建置環境 (Build Environment)

| 項目 | 說明 |
| :--- | :--- |
| **作業系統 (OS)** | Windows 10 / 11 |
| **開發框架 (Framework)** | .NET 8.0 (`net8.0-windows`) |
| **使用者介面 (UI)** | WPF (Windows Presentation Foundation) |
| **目標平台 (Platform)** | x86 / x64 |
| **開發工具 (IDE)** | Visual Studio 2022 |
| **核心套件 (NuGet)** | <ul><li>`MaterialDesignThemes` / `MaterialDesignColors` (UI 視覺框架)</li><li>`Microsoft.AspNetCore.Server.Kestrel` (內建網頁伺服器)</li><li>`JetDatabaseWriter` (Access 歌庫存取，純 managed、不需 Access 引擎)；`System.Data.SQLite` + `SQLitePCLRaw.lib.e_sqlite3` (SQLite 歌庫)</li><li>`YoutubeExplode` (YouTube 解析，yt-dlp 失敗時的退路)</li><li>`NAudio` (錄音)</li><li>`Newtonsoft.Json` (網頁點歌 API、更新檢查)</li><li>`QRCoder` (網頁點歌 QR Code 產生)</li></ul> |
| **播放引擎 (DirectShow)** | `CrazyKTV_MediaKit`、`DirectShowLib-2005`、LAV Filters (分離/影像/音訊解碼)、`SoundTouchDS` (升降調)、`AudioMixerDS` (消人聲、增益、限制器)，放在 `Codec/` (x64) 與 `Codec_x86/` (x86) |
| **播放引擎 (libmpv，預設)** | `libmpv-2.dll` 超過 GitHub 檔案上限不在 repo 中，建置時由 `Tools/Get-Libmpv.ps1` 自動下載 (x86 固定 20260412 版) |
| **外部工具** | `Tools/yt-dlp.exe` (x64 版用) 與 `Tools/yt-dlp_x86.exe` (x86 版用，32 位元 Windows 也能執行) 下載 YouTube、`Tools/ffmpeg.exe` (影像與音訊合併) |
| **執行需求** | 需安裝 .NET 8 Desktop Runtime (x64 版用 x64、x86 版用 x86 的 Runtime)；Access 歌庫 (`CrazySong.mdb`) 與 SQLite 歌庫都不需另外安裝 Microsoft Access Database Engine |
| **測試** | xUnit (`Tests/UltimateKtv.Tests`) |

**建置與測試**
```bash
# 需建置整個方案 (Updater、StyleSimulator、Tests 會連結主程式的部分原始檔)；平台只有 x86 / x64
dotnet build UltimateKtv.sln -p:Platform=x64

# 單元測試 (略過需連網的 YouTube 下載格式測試)
dotnet test Tests/UltimateKtv.Tests/UltimateKtv.Tests.csproj -p:Platform=x64 --filter "Category!=Network"
```
x64 輸出 `UltimateKtv.exe`，x86 輸出 `UltimateKtv_x86.exe`；相依 DLL 會在建置後搬到輸出目錄的 `libs\`。

**發佈 (Publish)**

發佈設定 (`Properties/PublishProfiles/FolderProfile.pubxml`) 為單一檔案 (`PublishSingleFile`)、framework-dependent、ReadyToRun。x64 與 x86 各發佈一次，可以發佈到同一個資料夾，兩者互不覆蓋：

```
UltimateKtv.exe / UltimateKtv_x86.exe       主程式 (受控 DLL 大多已包進 exe)
Codec\ / Codec_x86\                         各自的播放引擎 (不包進 exe，MediaKit 需以實體檔存在)
runtimes\win-x64\ / win-x86\                各自的 SQLite 原生檔 (e_sqlite3.dll)
libs\win-x64\ / win-x86\                    各自未包進 exe 的相依 DLL (目前為 MaterialDesign)
Tools\  Languages\  wwwroot\                兩者共用
```

`Images\`、`UltimateKtv.Updater.exe` (`Updater/` 另外發佈)、`StyleSimulator.exe` 等不在主程式的發佈輸出中，打包時需另外放入。舊版安裝資料夾留下的 `UltimateKtv.dll`、`*.deps.json`、`*.runtimeconfig.json`、`*.dll.config`，以及 `libs\` 根目錄的 DLL 不會被新版讀取，可保留或刪除 (`libs\win-x64\`、`libs\win-x86\` 是新版使用的，不可刪)。

**產生 Release 附檔**

把 x64、x86 與執行期資產都放進同一個發佈資料夾後，執行 `scripts/pack-release.ps1` 產生要上傳到 GitHub Release 的附檔：

```bash
powershell -ExecutionPolicy Bypass -File scripts\pack-release.ps1 -PublishDir <發佈資料夾>
```

會輸出 `update.json` (更新清單)、各元件 zip (`UltimateKtv_App_*`、`Codec_*`、`Codec_x86_*`、`Tools_*`) 與完整安裝包 (`UltimateKtv_<版本>.zip`)。

> **一起發佈 SongMgr (加歌程式，可選)**：先把 SongMgr 的發佈內容也複製進同一個發佈資料夾 (`CrazyKTV_SongMgr.exe` 與 `SQLite.Interop.dll` 攤在根目錄、資料在 `SongMgr\`)，腳本就會多產生一包 `SongMgr_*.zip` 元件。SongMgr 與 UltimateKtv 共用 `Codec_x86\`、`Tools\` (版本相容時不必重複放；SongMgr 需要的額外工具如 `ffplay`/`ffprobe` 再併入 `Tools\`)。沒有複製 SongMgr 時該元件會自動略過，照常只發 UltimateKtv。與上一版清單相同的元件不會重新打包、直接沿用舊 Release 的下載網址，所以 Codec / Tools 沒變時只需上傳主程式那一包；也因此**舊 Release 的附檔不能刪除**。建立 tag 為版本號的 Release 時，`update.json` 與完整包一定要上傳。沒有 `update.json` 的舊 Release 會退回下載完整包。

---

## 專案結構 (Project Structure)

原始碼依功能分資料夾，根目錄只放程式外殼 (`App`、`StartupSplash`、`MainWindow.xaml` 與依功能拆開的 `MainWindow.*.cs`)。

| 資料夾 | 內容 |
| :--- | :--- |
| `Playback/` | 播放場次與待播清單 (不依賴 WPF，可單元測試) |
| `Player/` | 播放引擎 (DirectShow / libmpv)、電視畫面視窗、錄音 |
| `Library/` | 資料庫存取與歌庫 (歌曲查詢與寫入) |
| `Settings/` | 設定檔與設定視窗 |
| `Themes/` | 配色、字型與按鈕樣式 |
| `Localization/` | 介面多國語言 (語言檔在 `Languages/`) |
| `Remote/` | 手機網頁遠端點歌的 HTTP 伺服器 (網頁在 `wwwroot/`) |
| `Youtube/` | YouTube 搜尋、下載佇列與縮圖快取 |
| `Marquee/` | 跑馬燈 |
| `Lyrics/` | 歌詞來源規則 (字幕檔 / 內嵌字幕軌 / LRC)、LRC 解析 |
| `Singers/` | 歌星照片與歌星清單 |
| `Update/` | 檢查與下載更新 (套用更新的 `Updater/` 是獨立程式) |
| `Infrastructure/` | 記錄檔、資源監控、電源管理等共用元件 |
| `Tests/` | 單元測試 (xUnit) |
| `StyleSimulator/` | 獨立的配色預覽工具 (讀寫自己所在資料夾的 `settings.json` / `themesettings.json`，與主程式放在同一個資料夾使用，或用「選擇 UltimateKtv 程式目錄」指定) |

`Codec*`、`Images`、`Languages`、`Tools`、`wwwroot`、`SampleSettings` 與歌庫 `CrazySong.mdb` / `CrazySong.db` 是執行時使用的資料與範本，保留在根目錄。

---

## 記錄檔資源使用紀錄 (Resource Usage Log)

程式執行目錄下的 `UltimateKtv_Log.txt` 會記錄程式的資源使用情況，用於追查記憶體洩漏或長時間執行後變慢的問題。

**記錄時機**
- 程式啟動時 (`Startup`)
- 之後每 5 分鐘一筆 (`Periodic`)
- 每首歌曲開始播放時 (`Song started`)
- 程式關閉時 (`Shutdown`)

**格式範例**
```
[21:05:00.123] [INFO] [Resource] Song started: WorkingSet=412MB (Peak=455MB), Private=520MB, ManagedHeap=85MB, GCCommitted=110MB, GC0/1/2=120/40/8, GCPause=95ms, CPU=6.3%, Threads=42, Handles=1180, GDI=210, USER=95, Uptime=1.25h
```

| 欄位 | 說明 |
| :--- | :--- |
| **WorkingSet / Peak** | 目前與最高的實體記憶體用量 |
| **Private** | 程式自己佔用的記憶體，持續上升通常代表記憶體洩漏 |
| **ManagedHeap / GCCommitted** | .NET 物件用掉的記憶體 |
| **GC0/1/2、GCPause** | 記憶體回收的累計次數與累計暫停時間 |
| **CPU** | 與上一筆之間的平均 CPU 使用率 (已除以核心數) |
| **Threads / Handles** | 執行緒數量、系統資源代號數量 |
| **GDI / USER** | 視窗繪圖物件數量，各有 10000 的上限，到了就會畫不出來或當掉 |
| **Uptime** | 程式已執行的時數 |

長時間使用後，比較各筆的 Private、Handles、GDI 是否持續上升，即可判斷是否有資源洩漏。記錄間隔可修改 `ResourceMonitor.Interval` (`Infrastructure/ResourceMonitor.cs`)。

---

## 授權 (License)

UltimateKtv 本身的原始碼以 [MIT License](LICENSE) 授權。

隨附的第三方元件 (`Codec/`、`Codec_x86/`、`Tools/` 與 NuGet 套件) 各依其授權條款散布，例如 LAV Filters 為 GPL-2.0 (見 `Codec/COPYING`)。
