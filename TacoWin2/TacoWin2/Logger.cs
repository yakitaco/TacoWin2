using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;

namespace TacoWin2
{
    public enum LogLevel
    {
        TRACE = 0,
        DEBUG = 1,
        INFO = 2,
        WARN = 3,
        ERROR = 4,
        NONE = 99 // 出力しない
    }

    public class LogEntry
    {
        public LogLevel Level { get; set; }
        public string Message { get; set; }
        public DateTime Timestamp { get; set; }
    }

    public static class Logger
    {
        // 現在の出力レベル設定（外部から変更可能）
        public static LogLevel CurrentLevel { get; set; } = LogLevel.INFO;

        // ログ出力先の登録用イベント
        public static event Action<LogEntry> OnLogReceived;

        // 非同期キューイング用
        private static readonly BlockingCollection<LogEntry> logQueue = new BlockingCollection<LogEntry>();
        private static readonly CancellationTokenSource cts = new CancellationTokenSource();

        static Logger()
        {
            // バックグラウンドでログを取り出して処理する専用タスクを開始
            Task.Factory.StartNew(ProcessLogs, cts.Token, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        }

        // ==========================================
        // 通常のログ出力
        // ==========================================
        public static void Trace(string message) => Log(LogLevel.TRACE, message);
        public static void Debug(string message) => Log(LogLevel.DEBUG, message);
        public static void Info(string message) => Log(LogLevel.INFO, message);
        public static void Warn(string message) => Log(LogLevel.WARN, message);
        public static void Error(string message) => Log(LogLevel.ERROR, message);

        // ==========================================
        // ★ 高速化用：遅延評価版（文字列生成コストを回避）
        // ==========================================
        public static void Trace(Func<string> messageProvider) => Log(LogLevel.TRACE, messageProvider);
        public static void Debug(Func<string> messageProvider) => Log(LogLevel.DEBUG, messageProvider);
        public static void Info(Func<string> messageProvider) => Log(LogLevel.INFO, messageProvider);

        private static void Log(LogLevel level, string message)
        {
            if (level < CurrentLevel) return; // レベル未満なら何もしない（超高速リターン）
            logQueue.Add(new LogEntry { Level = level, Message = message, Timestamp = DateTime.Now });
        }

        private static void Log(LogLevel level, Func<string> messageProvider)
        {
            if (level < CurrentLevel) return;
            // 出力対象のときだけ Func を実行して重い文字列生成を行う
            logQueue.Add(new LogEntry { Level = level, Message = messageProvider(), Timestamp = DateTime.Now });
        }

        private static void ProcessLogs()
        {
            try
            {
                // キューにデータが入るまで待機し、入ったら取り出してイベント発火
                foreach (var entry in logQueue.GetConsumingEnumerable(cts.Token))
                {
                    OnLogReceived?.Invoke(entry);
                }
            } catch (OperationCanceledException)
            {
                // アプリ終了時
            }
        }

        public static void Shutdown()
        {
            cts.Cancel();
            logQueue.CompleteAdding();
        }
    }
}