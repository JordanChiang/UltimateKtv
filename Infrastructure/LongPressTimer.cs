using System;
using System.Windows.Threading;

namespace UltimateKtv
{
    /// <summary>
    /// 按住一段時間就觸發的長按偵測：按下時 <see cref="Start"/> 記下要處理的項目，時間到呼叫 onElapsed；
    /// 在那之前放開用 <see cref="Release"/> 取回項目 (= 單點)，已觸發過或已取消則取回 null，所以長按後放開不會再處理一次。
    /// 主控台歌曲列表的整列長按與最愛清單的刪除鍵共用。只在 UI 執行緒使用。
    /// </summary>
    internal sealed class LongPressTimer<T> where T : class
    {
        private readonly DispatcherTimer _timer;
        private T? _pending;

        public LongPressTimer(TimeSpan duration, Action<T> onElapsed)
        {
            _timer = new DispatcherTimer { Interval = duration };
            _timer.Tick += (s, e) =>
            {
                if (Release() is { } item) onElapsed(item);
            };
        }

        /// <summary>開始計時 (重新按下時從頭算)。</summary>
        public void Start(T item)
        {
            _timer.Stop();
            _pending = item;
            _timer.Start();
        }

        /// <summary>停止計時並取回還沒觸發的項目；已觸發或已取消傳回 null。</summary>
        public T? Release()
        {
            _timer.Stop();
            var item = _pending;
            _pending = null;
            return item;
        }

        /// <summary>放棄這次按壓 (移出按鈕、改按別的地方)。</summary>
        public void Cancel() => Release();
    }
}
