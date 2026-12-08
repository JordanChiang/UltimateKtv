using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using MaterialDesignThemes.Wpf;
using UltimateKtv.Enums;

namespace UltimateKtv
{
    public partial class MainWindow
    {
        /// <summary>
        /// 歌曲列表列內的「♥」按鈕：加入最愛
        /// </summary>
        private void SongFavoriteButton_Click(object sender, RoutedEventArgs e)
        {
            // 縮圖格的 ♥ 在 ThumbnailButton 的範本裡：Click 會冒泡到外層，不擋下會同時點歌
            e.Handled = true;
            if ((sender as FrameworkElement)?.DataContext is not SongDisplayItem songItem || string.IsNullOrEmpty(songItem.SongId)) return;
            AppLogger.Log($"User action: Favorite button clicked for song '{songItem.SongName}'");
            // Clone: 列表與縮圖格使用固定列，換頁時列的內容會被改掉
            ShowAddToFavoriteDialog(songItem.Clone());
            ClearSongGridsSelection();
        }

        /// <summary>
        /// 加入最愛視窗的「歌曲: 歌名」：歌名用主題色加粗，和標籤、下面的歌手/來源分得清楚 (一般歌與 YouTube 歌相同)。
        /// </summary>
        private TextBlock CreateFavoriteSongLabel(string songName)
        {
            var label = new TextBlock
            {
                FontSize = (double)FindResource("FontSizeS"),
                Margin = new Thickness(0, 0, 0, 5),
                TextWrapping = TextWrapping.Wrap
            };
            // 語言檔的格式是「歌曲: {0}」；翻譯沒有 {0} 時整句照舊顯示，不上色
            string template = Loc.T("Fav.SongLabel");
            int index = template.IndexOf("{0}", StringComparison.Ordinal);
            if (index < 0)
            {
                label.Text = Loc.T("Fav.SongLabel", songName);
                return label;
            }
            var name = new System.Windows.Documents.Run(songName) { FontWeight = FontWeights.SemiBold };
            name.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty,
                TryFindResource("PrimaryHueMidBrush") != null ? "PrimaryHueMidBrush" : "PrimaryBrush");
            label.Inlines.Add(new System.Windows.Documents.Run(template[..index]));
            label.Inlines.Add(name);
            label.Inlines.Add(new System.Windows.Documents.Run(template[(index + 3)..]));
            return label;
        }

        /// <summary>
        /// 最愛視窗歌名下面的一行：歌手；YouTube 歌的歌手欄放的是長度/頻道，改顯示來源與長度。
        /// </summary>
        private TextBlock CreateFavoriteSourceLabel(SongDisplayItem songItem) => new TextBlock
        {
            Text = songItem.IsYoutube
                ? Loc.T("Fav.YoutubeSource", string.IsNullOrEmpty(songItem.Duration) ? Loc.T("Youtube.UnknownLength") : songItem.Duration)
                : Loc.T("Fav.SingerLabel", songItem.SingerName),
            FontSize = (double)FindResource("FontSizeS"),
            Margin = new Thickness(0, 0, 0, 15),
            TextWrapping = TextWrapping.Wrap
        };

        /// <summary>
        /// 加入最愛與從最愛刪除共用的視窗開頭：標題、「歌曲: 歌名」、歌手/來源。
        /// 固定寬度：只設 MinWidth 時對話框量內容不限寬，長歌名 (YouTube 標題) 不會換行而把視窗撐寬。
        /// </summary>
        private StackPanel CreateFavoriteDialogContent(string title, SongDisplayItem songItem)
        {
            var content = new StackPanel { Margin = new Thickness(20), Width = 400 };
            content.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = (double)FindResource("FontSizeM"),
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 15)
            });
            content.Children.Add(CreateFavoriteSongLabel(songItem.SongName));
            content.Children.Add(CreateFavoriteSourceLabel(songItem));
            return content;
        }

        /// <summary>最愛視窗的按鈕 (110×50，維持觸控大小)。</summary>
        private static Button CreateFavoriteDialogButton(string text)
        {
            var button = new Button { Content = text, Width = 110, Height = 50 };
            ThemeSettingsHandler.ApplyOutlinedButtonStyle(button, 18);
            return button;
        }

        /// <summary>最愛視窗右下角的按鈕列，依序排列、按鈕間隔 10。</summary>
        private static StackPanel CreateFavoriteDialogButtons(params Button[] buttons)
        {
            var panel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            for (int i = 0; i < buttons.Length; i++)
            {
                if (i < buttons.Length - 1) buttons[i].Margin = new Thickness(0, 0, 10, 0);
                panel.Children.Add(buttons[i]);
            }
            return panel;
        }

        /// <summary>
        /// Shows a dialog to select which user to add the song to their favorites
        /// </summary>
        private async void ShowAddToFavoriteDialog(SongDisplayItem songItem)
        {
            try
            {
                // Get list of users, excluding internal User_Ids
                var users = GetUserListForFavorites();

                if (users.Count == 0)
                {
                    DebugLog("No users available for adding to favorites");
                    AppLogger.Log("No users available for adding to favorites");
                    return;
                }

                var dialogContent = CreateFavoriteDialogContent(Loc.T("Song.AddFavorite"), songItem);

                dialogContent.Children.Add(new TextBlock
                {
                    Text = Loc.T("Fav.SelectUser"),
                    FontSize = (double)FindResource("FontSizeM"),
                    FontWeight = FontWeights.SemiBold,
                    Margin = new Thickness(0, 0, 0, 10)
                });

                // Create a styled ListBox for user selection with borders
                var userListBox = new ListBox
                {
                    ItemsSource = users,
                    DisplayMemberPath = "UserName",
                    FontSize = (double)FindResource("FontSizeL"),
                    Height = 300,
                    Margin = new Thickness(0, 0, 0, 15),
                    BorderThickness = new Thickness(2),
                    Padding = new Thickness(5)
                };

                // Try to find theme brushes, fallback to solid colors if not found
                var borderBrush = TryFindResource("PrimaryHueMidBrush") as System.Windows.Media.Brush 
                    ?? (System.Windows.Media.Brush)FindResource("PrimaryBrush");
                var dividerBrush = TryFindResource("MaterialDesignDivider") as System.Windows.Media.Brush
                    ?? (System.Windows.Media.Brush)FindResource("BrushBorderDefault");

                userListBox.BorderBrush = borderBrush;

                // Create a custom ItemContainerStyle for better visibility
                var itemStyle = new Style(typeof(ListBoxItem));
                itemStyle.Setters.Add(new Setter(ListBoxItem.PaddingProperty, new Thickness(10, 8, 10, 8)));
                itemStyle.Setters.Add(new Setter(ListBoxItem.MarginProperty, new Thickness(2)));
                itemStyle.Setters.Add(new Setter(ListBoxItem.BorderThicknessProperty, new Thickness(1)));
                itemStyle.Setters.Add(new Setter(ListBoxItem.BorderBrushProperty, dividerBrush));
                
                userListBox.ItemContainerStyle = itemStyle;

                dialogContent.Children.Add(userListBox);

                var cancelButton = CreateFavoriteDialogButton(Loc.T("Common.Cancel"));
                var confirmButton = CreateFavoriteDialogButton(Loc.T("Common.OK"));

                cancelButton.Click += (s, args) => DialogHost.CloseDialogCommand.Execute(null, null);
                
                confirmButton.Click += (s, args) =>
                {
                    if (userListBox.SelectedItem is UserInfo selectedUser)
                    {
                        DialogHost.CloseDialogCommand.Execute(null, null);
                        if (songItem.IsYoutube)
                            AddYoutubeToUserFavorites(songItem, selectedUser.UserId, selectedUser.UserName);
                        else
                            AddSongToUserFavorites(songItem.SongId, selectedUser.UserId, selectedUser.UserName);
                    }
                    else
                    {
                        DebugLog("No user selected in add to favorites dialog");
                    }
                };
                dialogContent.Children.Add(CreateFavoriteDialogButtons(confirmButton, cancelButton));

                await ShowDialogSafeAsync(new ContentControl { Content = dialogContent }, "RootDialog");
            }
            catch (Exception ex)
            {
                DebugLog($"Error showing add to favorite dialog: {ex.Message}");
                AppLogger.LogError("Failed to show add to favorite dialog", ex);
            }
            finally
            {
                ClearSongGridsSelection();
            }
        }

        /// <summary>
        /// Gets a list of users for favorites, excluding internal User_Ids
        /// </summary>
        private List<UserInfo> GetUserListForFavorites()
        {
            if (SongDatas.FavoriteUserData == null)
                return new List<UserInfo>();

            var users = new List<UserInfo>();

            foreach (System.Data.DataRow row in SongDatas.FavoriteUserData.Rows)
            {
                var userId = row["User_Id"]?.ToString() ?? "";
                var userName = row["User_Name"]?.ToString() ?? "";

                if (string.IsNullOrEmpty(userId) || string.IsNullOrEmpty(userName))
                    continue;

                // Exclude internal User_Ids
                if (IsInternalUserId(userId))
                    continue;

                users.Add(new UserInfo { UserId = userId, UserName = userName });
            }

            return users.OrderBy(u => u.UserName).ToList();
        }

        /// <summary>
        /// Gets a list of user names for favorites (for use in UserOptionsWindow).
        /// Uses the same filtering logic as GetUserListForFavorites.
        /// </summary>
        public List<string> GetFavoriteUserNames()
        {
            return GetUserListForFavorites().Select(u => u.UserName).ToList();
        }

        /// <summary>
        /// Checks if a User_Id is internal (should not be shown to users)
        /// </summary>
        private bool IsInternalUserId(string userId)
        {
            // Exclude "****" (today's play)
            if (userId == "****")
                return true;

            // Exclude "####" (last play)
            if (userId == "####")
                return true;

            // Exclude timestamp format "MM/dd HH:mm"
            if (userId.Length == 11 && userId[2] == '/' && userId[5] == ' ' && userId[8] == ':')
                return true;

            return false;
        }

        /// <summary>
        /// Adds a song to a user's favorites
        /// </summary>
        private void AddSongToUserFavorites(string songId, string userId, string userName)
        {
            try
            {
                // Check if song already exists in user's favorites by querying the database directly
                bool alreadyExists = SongLibrary.IsFavorite(userId, songId);

                DebugLog($"AddSongToUserFavorites: Checking if Song_Id={songId} exists for User_Id={userId}, alreadyExists={alreadyExists}");

                if (alreadyExists)
                {
                    DebugLog($"Song {songId} already exists in user {userId} ({userName}) favorites");
                    AppLogger.Log($"Song {songId} already in favorites for user {userName}");
                    
                    // Show feedback to user
                    MarqueeAPI.ShowText(Loc.T("Fav.AlreadyIn", userName), MarqueeDisplayDevice.ConsoleScreen);
                    return;
                }

                // Insert the new favorite
                bool added = SongLibrary.AddFavorite(userId, songId);

                DebugLog($"AddSongToUserFavorites: added={added}");

                if (added)
                {
                    DebugLog($"Added song {songId} to user {userId} ({userName}) favorites");
                    AppLogger.Log($"Successfully added song {songId} to {userName}'s favorites");
                    
                    // Reload favorite data to refresh in-memory cache
                    SongDatas.ReloadFavoriteData();
                    
                    // Show success feedback to user
                    MarqueeAPI.ShowText(Loc.T("Fav.Added", userName), MarqueeDisplayDevice.ConsoleScreen);
                }
                else
                {
                    DebugLog($"Failed to add song {songId} to user {userId} favorites - no rows affected");
                    AppLogger.LogError($"Failed to add song {songId} to {userName}'s favorites", null);
                    
                    // Show failure feedback to user
                    MarqueeAPI.ShowText(Loc.T("Fav.AddFailed"), MarqueeDisplayDevice.ConsoleScreen);
                }
            }
            catch (Exception ex)
            {
                DebugLog($"Error adding song to favorites: {ex.Message}");
                AppLogger.LogError($"Failed to add song to favorites: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// YouTube 歌加入使用者的最愛：以影片 ID 記錄 (點唱紀錄的編號會被清除，不能用)，歌名與長度一起存。
        /// </summary>
        private void AddYoutubeToUserFavorites(SongDisplayItem song, string userId, string userName)
        {
            try
            {
                string videoId = YoutubeVideoId.Resolve(song.YoutubeId, song.SongId, song.FilePath);
                if (!YoutubeVideoId.IsValid(videoId))
                {
                    AppLogger.Log($"YouTube favorite: no video ID for '{song.SongName}' (SongId={song.SongId}), skipped.");
                    MarqueeAPI.ShowText(Loc.T("Fav.AddFailed"), MarqueeDisplayDevice.ConsoleScreen);
                    return;
                }

                if (SongLibrary.IsYoutubeFavorite(userId, videoId))
                {
                    AppLogger.Log($"YouTube {videoId} already in favorites for user {userName}");
                    MarqueeAPI.ShowText(Loc.T("Fav.AlreadyIn", userName), MarqueeDisplayDevice.ConsoleScreen);
                    return;
                }

                if (SongLibrary.AddYoutubeFavorite(userId, videoId, song.SongName, YoutubeDuration.ParseSeconds(song.Duration)))
                {
                    AppLogger.Log($"Successfully added YouTube {videoId} to {userName}'s favorites");
                    SongDatas.ReloadFavoriteData();
                    MarqueeAPI.ShowText(Loc.T("Fav.Added", userName), MarqueeDisplayDevice.ConsoleScreen);
                }
                else
                {
                    AppLogger.LogError($"Failed to add YouTube {videoId} to {userName}'s favorites", null);
                    MarqueeAPI.ShowText(Loc.T("Fav.AddFailed"), MarqueeDisplayDevice.ConsoleScreen);
                }
            }
            catch (Exception ex)
            {
                AppLogger.LogError($"Failed to add YouTube song to favorites: {ex.Message}", ex);
                MarqueeAPI.ShowText(Loc.T("Fav.AddFailed"), MarqueeDisplayDevice.ConsoleScreen);
            }
        }

        // ---------------- 從我的最愛刪除 ----------------

        /// <summary>歌曲列表 (SongListGrid) 目前顯示的是誰的最愛；null 表示不是最愛清單 (歌星的歌等)。</summary>
        private (string UserId, string UserName)? _favoriteListUser;

        /// <summary>按住刪除鍵多久就詢問刪除 (不必等放開)；單點則在放開時詢問。</summary>
        private static readonly TimeSpan FavoriteRemoveLongPressDuration = TimeSpan.FromMilliseconds(600);
        private LongPressTimer<FavoriteRemoveRequest>? _favoriteRemoveLongPress;
        private LongPressTimer<FavoriteRemoveRequest> FavoriteRemoveLongPress =>
            _favoriteRemoveLongPress ??= new LongPressTimer<FavoriteRemoveRequest>(FavoriteRemoveLongPressDuration, ConfirmRemoveFavorite);

        /// <summary>
        /// 要從誰的最愛刪除哪一首。按下時就記下，長按計時到時清單即使已換成別人的最愛也不會刪錯。
        /// </summary>
        private sealed record FavoriteRemoveRequest(SongDisplayItem Song, string UserId, string UserName);

        /// <summary>
        /// 目前顯示的是最愛清單時，為這一列建立刪除請求；不是最愛清單或空白列傳回 null。
        /// Clone: 列表使用固定列，換頁時列的內容會被改掉。
        /// </summary>
        private FavoriteRemoveRequest? CaptureFavoriteRemove(object? rowItem) =>
            _favoriteListUser is { } user && rowItem is SongDisplayItem song && !string.IsNullOrEmpty(song.SongId)
                ? new FavoriteRemoveRequest(song.Clone(), user.UserId, user.UserName)
                : null;

        /// <summary>
        /// 歌曲列表的操作欄：最愛清單用「插播 + 刪除」，其他用「插播 + ♥」。在每次換頁時呼叫，模板相同就不重設 (重設會重建儲存格)。
        /// </summary>
        private void UpdateSongListActionsColumn()
        {
            string key = _favoriteListUser != null ? "FavoriteSongActionsCellTemplate" : "SongListActionsCellTemplate";
            if (TryFindResource(key) is DataTemplate template && !ReferenceEquals(SongListActionsColumn.CellTemplate, template))
                SongListActionsColumn.CellTemplate = template;
        }

        private void FavoriteRemoveButton_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (CaptureFavoriteRemove((sender as FrameworkElement)?.DataContext) is { } request)
                FavoriteRemoveLongPress.Start(request);
        }

        private void FavoriteRemoveButton_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            // 長按還沒到時間就放開 = 單點，一樣詢問；已由長按詢問過 (Release 傳回 null) 就不再問
            if (_favoriteRemoveLongPress?.Release() is { } request)
                ConfirmRemoveFavorite(request);
        }

        private void FavoriteRemoveButton_MouseLeave(object sender, MouseEventArgs e) => _favoriteRemoveLongPress?.Cancel();

        private void FavoriteRemoveButton_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
        {
            // 不讓右鍵選取這一列
            e.Handled = true;
        }

        private void FavoriteRemoveButton_PreviewMouseRightButtonUp(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            _favoriteRemoveLongPress?.Cancel();
            if (CaptureFavoriteRemove((sender as FrameworkElement)?.DataContext) is { } request)
                ConfirmRemoveFavorite(request);
        }

        /// <summary>最愛清單的整列右鍵：不選取這一列，放開時詢問刪除 (列內按鈕自己處理)。</summary>
        private void SongListGrid_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (FavoriteRemoveForRightClick(e) != null) e.Handled = true;
        }

        private void SongListGrid_PreviewMouseRightButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (FavoriteRemoveForRightClick(e) is not { } request) return;
            e.Handled = true;
            ConfirmRemoveFavorite(request);
        }

        /// <summary>
        /// 右鍵點在最愛清單的哪一首 (不含列內按鈕、空白列)。觸控長按放開時 WPF 會補發右鍵，
        /// 那時整列的 2 秒長按已經詢問過 (或還沒到時間就放開 = 點歌)，所以觸控來的右鍵不處理。
        /// </summary>
        private FavoriteRemoveRequest? FavoriteRemoveForRightClick(MouseButtonEventArgs e)
        {
            if (_favoriteListUser == null || e.StylusDevice != null) return null;
            if (e.OriginalSource is not DependencyObject source) return null;
            if (source is ButtonBase || FindVisualParent<ButtonBase>(source) != null) return null;
            return FindVisualParent<DataGridRow>(source) is { } row ? CaptureFavoriteRemove(row.Item) : null;
        }

        /// <summary>
        /// 詢問是否把歌從按下時那位使用者的最愛刪除，確定後刪除並重新整理清單 (停在原本那一頁)。
        /// </summary>
        private async void ConfirmRemoveFavorite(FavoriteRemoveRequest request)
        {
            // 觸控長按刪除鍵：計時到已開了視窗，放開時補發的右鍵又會叫一次，不重複詢問
            if (DialogHost.IsDialogOpen("RootDialog")) return;
            var songItem = request.Song;
            try
            {
                AppLogger.Log($"User action: Remove favorite requested for song '{songItem.SongName}' (user {request.UserName})");

                var dialogContent = CreateFavoriteDialogContent(Loc.T("Fav.RemoveTitle"), songItem);
                dialogContent.Children.Add(new TextBlock
                {
                    Text = Loc.T("Fav.RemoveConfirm", request.UserName),
                    FontSize = (double)FindResource("FontSizeS"),
                    FontWeight = FontWeights.SemiBold,
                    Margin = new Thickness(0, 0, 0, 20),
                    TextWrapping = TextWrapping.Wrap
                });

                var removeButton = CreateFavoriteDialogButton(Loc.T("Fav.Remove"));
                removeButton.Command = DialogHost.CloseDialogCommand;
                removeButton.CommandParameter = true;
                var cancelButton = CreateFavoriteDialogButton(Loc.T("Common.Cancel"));
                cancelButton.Command = DialogHost.CloseDialogCommand;
                cancelButton.CommandParameter = false;
                dialogContent.Children.Add(CreateFavoriteDialogButtons(removeButton, cancelButton));

                var result = await ShowDialogSafeAsync(new ContentControl { Content = dialogContent }, "RootDialog");
                if (result is not true) return;

                RemoveSongFromUserFavorites(songItem, request.UserId, request.UserName);
            }
            catch (Exception ex)
            {
                AppLogger.LogError("Failed to remove favorite", ex);
                MarqueeAPI.ShowText(Loc.T("Fav.RemoveFailed"), MarqueeDisplayDevice.ConsoleScreen);
            }
            finally
            {
                ClearSongGridsSelection();
            }
        }

        /// <summary>
        /// 從使用者的最愛刪除一首歌：歌庫的歌刪 ktv_Favorite，YouTube 歌以影片 ID 刪 YoutubeFavorite。
        /// </summary>
        private void RemoveSongFromUserFavorites(SongDisplayItem songItem, string userId, string userName)
        {
            bool removed;
            if (songItem.IsYoutube)
            {
                string videoId = YoutubeVideoId.Resolve(songItem.YoutubeId, songItem.SongId, songItem.FilePath);
                removed = YoutubeVideoId.IsValid(videoId) && SongLibrary.RemoveYoutubeFavorite(userId, videoId);
            }
            else
            {
                removed = SongLibrary.RemoveFavorite(userId, songItem.SongId);
            }

            if (!removed)
            {
                AppLogger.Log($"Remove favorite: song '{songItem.SongName}' (SongId={songItem.SongId}) not removed for user {userName}");
                MarqueeAPI.ShowText(Loc.T("Fav.RemoveFailed"), MarqueeDisplayDevice.ConsoleScreen);
                return;
            }

            AppLogger.Log($"Removed song {songItem.SongId} from {userName}'s favorites");
            SongDatas.ReloadFavoriteData();
            MarqueeAPI.ShowText(Loc.T("Fav.Removed", userName), MarqueeDisplayDevice.ConsoleScreen);

            // 對話框開著時不能換頁或換清單，這裡通常還是同一位使用者的清單；保險起見仍比對
            if (_favoriteListUser?.UserId == userId)
            {
                int page = _currentSongPage;
                LoadFavoriteSongsForUser(userName);
                if (page > 1)
                {
                    _currentSongPage = Math.Min(page, _totalSongPages);
                    LoadSongPage(_currentSongPage);
                }
            }
        }

        /// <summary>
        /// Helper class to hold user information
        /// </summary>
        private class UserInfo
        {
            public string UserId { get; set; } = "";
            public string UserName { get; set; } = "";
        }
    }
}
