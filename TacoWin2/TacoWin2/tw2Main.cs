using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using TacoWin2_BanInfo;
using TacoWin2_sfenIO;
using TacoWin2_SMV;

namespace TacoWin2
{
    class tw2Main
    {
        // 棋譜
        private static List<kmove> kifu;

        // --- エンジンの状態管理 ---
        private static int tesuu = 0;
        private static Pturn turn = Pturn.Sente;
        private static tw2ai ai = new tw2ai();
        private static tw2aiChild aic = new tw2aiChild();
        private static ban ban = new ban();

        private static int inGame = 0;
        private static int nokori = 0;
        private static kmove[] mateMove = null;
        private static int mateMovePos = 0;
        private static int mateMoveNum = 0;

        private static Task<(List<diagTbl>, int)> aiTaskMain = null;
        private static Task ProGTask = null;

        private static Stopwatch sw = new Stopwatch();
        private static Process thisProcess = Process.GetCurrentProcess();
        private static Random rnds = new Random();

        // AI探索タイムアウト・中断用の非同期処理キャンセル管理クラス
        private static CancellationTokenSource searchCts;
        // AI詰み探索タイムアウト・中断用の非同期処理キャンセル管理クラス
        private static CancellationTokenSource mateCts;

        [STAThread]
        static void Main(string[] args)
        {
            InitializeApplication();
            InitializeEngineFiles();

            // USIメインループ
            while (true)
            {
                string str = Console.ReadLine();
                if (string.IsNullOrEmpty(str))
                {
                    Thread.Sleep(100);
                    continue;
                }

                Logger.Info("[RECV]" + str);

                string[] tokens = str.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                string command = tokens[0].ToLower();

                try
                {
                    switch (command)
                    {
                        case "usi":
                            HandleUsi(str);
                            break;
                        case "isready":
                            HandleIsReady(str);
                            break;
                        case "usinewgame":
                            HandleUsiNewGame(str);
                            break;
                        case "position":
                            HandlePosition(str, tokens);
                            break;
                        case "go":
                            HandleGo(str, tokens);
                            break;
                        case "ponderhit":
                            HandlePonderHit();
                            break;
                        case "stop":
                            HandleStop();
                            break;
                        case "gameover":
                            HandleGameOver();
                            break;
                        case "test":
                            HandleTestCommands(tokens);
                            break;
                        case "quit":
                            HandleQuit();
                            return; // プログラム終了
                        default:
                            break; // 未知のコマンドは無視
                    }
                } catch (Exception ex)
                {
                    Logger.Error(ex.Message);
                    Logger.Error(ex.StackTrace);
                }
            }
        }

        #region 初期化処理

        private static void InitializeApplication()
        {
            Application.SetHighDpiMode(HighDpiMode.SystemAware);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // ログレベルの設定
            Logger.CurrentLevel = LogLevel.DEBUG; // 必要に応じて INFO 等に変更

            // Loggerの出力先を登録 (DebugFormへ)
            Logger.OnLogReceived += (entry) =>
            {
                // ログレベルごとのプレフィックスを付ける
                string formattedMsg = $"[{entry.Timestamp:HH:mm:ss.fff}][{entry.Level}] {entry.Message}";

                // DebugFormのインスタンスがあれば出力 (UIスレッドでの実行を考慮)
                if (DebugForm.instance != null && !DebugForm.instance.IsDisposed)
                {
                    // フォームのコントロールにアクセスするため Invoke が必要な場合は適宜追加
                    DebugForm.instance.Invoke(new Action(() =>
                    {
                        DebugForm.instance.addMsg(formattedMsg);
                    }));
                }
            };

            Task.Run(() =>
            {
                Application.Run(new DebugForm()); // デバッグフォーム
                Console.WriteLine("bestmove resign");
            });
            Thread.Sleep(1000);

            Console.SetIn(new StreamReader(Console.OpenStandardInput(8192)));
            if (File.Exists("stdin.txt"))
            {
                Logger.Debug("System.IO.StreamReader stdin.txt");
                Console.SetIn(new StreamReader("stdin.txt"));
            }
        }

        /// <summary>
        /// エンジンの動作に必要なファイルを読み込む処理をまとめたメソッド。
        /// </summary>
        private static void InitializeEngineFiles()
        {
            LoadFile("default.ytj", sMove.load);
            LoadFile("mList", tw2stval.loadFile);
            LoadFile("childapp.bat", aic.load);
            LoadFile("komavalue.csv", KomaValues.LoadKomaValues);
        }

        private static void LoadFile(string path, Func<string, int> loadMethod)
        {
            int ret = loadMethod(path);
            if (ret < 0)
            {
                Logger.Error($"[NG]Load {path}");
            } else
            {
                Logger.Info($"[OK]Load {path}({ret})");
            }
        }

        #endregion

        #region コマンドハンドラ

        private static void HandleUsi(string rawStr)
        {
            aic.input(rawStr);
            Console.WriteLine("id name たこウインナー 2.3.8");
            Console.WriteLine("id author YAKITACO");
            Console.WriteLine("option name BookFile type string default default.ytj");
            Console.WriteLine("option name UseBook type check default true");
            Console.WriteLine("usiok");
        }

        private static void HandleIsReady(string rawStr)
        {
            aic.input(rawStr);
            if (inGame > 0)
            { // 連続対戦用
                if (inGame == 1) tw2_log.save(DebugForm.instance.getText(), (int)turn);
                DebugForm.instance.resetMsg();
            }
            ai.resetHash();
            Thread.Sleep(1000);
            Console.WriteLine("readyok");
            inGame = 1;
        }

        private static void HandleUsiNewGame(string rawStr)
        {
            aic.input(rawStr);
            tw2stval.reset();
            mateMove = null;
        }

        /// <summary>
        /// Parses and applies a position command to update the game state based on the specified input string and
        /// tokenized command parameters.
        /// </summary>
        /// <remarks>This method supports both 'startpos' and 'sfen' formats for initializing the board
        /// state. It updates the move list and board position according to the moves specified in the command. The
        /// method is intended for internal use in processing position commands within the engine.</remarks>
        /// <param name="rawStr">The raw position command string received from the input source. This string typically contains the full
        /// command as provided by the user or engine.</param>
        /// <param name="tokens">An array of tokens parsed from the position command string. The tokens determine the board setup method and
        /// the sequence of moves to apply.</param>
        private static void HandlePosition(string rawStr, string[] tokens)
        {
            aic.input(rawStr);
            kifu = new List<kmove>();
            ban = new ban();
            turn = Pturn.Sente;

            int movesStartIndex = 0;

            if (tokens[1] == "startpos")
            {
                movesStartIndex = 3;
                ban.startpos();
            } else if (tokens[1] == "sfen")
            {
                movesStartIndex = 7;
                sfenIO.sfen2ban(ref ban, tokens[2], tokens[4]);
                turn = (tokens[3] == "b") ? Pturn.Sente : Pturn.Gote;
            }

            // 手を更新(差分のみ)
            for (tesuu = 0; tesuu + movesStartIndex < tokens.Length; tesuu++)
            {
                byte oPos, nPos;
                bool nari;
                tw2usiIO.usi2pos(tokens[tesuu + movesStartIndex], out oPos, out nPos, out nari);

                ban.moveKoma(oPos, nPos, turn, nari, false);

                kmove tmp = new kmove();
                tmp.set(oPos, nPos, 0, 0, nari, turn);
                kifu.Add(tmp);
                turn = (Pturn)pturn.aturn((int)turn);
            }
            ban.renewMoveable();

            Logger.Debug(ban.debugShow());
            Logger.Debug(ban.banShow());
        }

        /// <summary>
        /// Handles the 'go' command by initiating the appropriate search or analysis task based on the provided command
        /// tokens.
        /// </summary>
        /// <remarks>This method interprets various subcommands such as 'btime', 'ponder', 'mate', and
        /// 'matetest' to control search behavior. It manages cancellation tokens and task priorities as needed for each
        /// operation.</remarks>
        /// <param name="rawStr">The raw command string received, representing the full input to be processed.</param>
        /// <param name="tokens">An array of command tokens parsed from the input string. The contents determine the type of search or
        /// analysis to perform.</param>
        private static void HandleGo(string rawStr, string[] tokens)
        {
            aic.input(rawStr);

            // 通常探索用Ctsをリセット
            searchCts?.Dispose();
            searchCts = new CancellationTokenSource();

            // 詰み探索用Ctsをリセット
            mateCts?.Dispose();
            mateCts = new CancellationTokenSource();

            if (tokens.Length > 1 && tokens[1] == "btime")
            {
                nokori = Convert.ToInt32(turn == Pturn.Sente ? tokens[2] : tokens[4]);
                Logger.Debug($"NOKORI = {nokori} / TESUU = {tesuu}");

                thisProcess.PriorityClass = ProcessPriorityClass.RealTime; // 優先度高
                sw.Restart();

                aiTaskMain = Task.Run(() => ThinkTask(nokori, tesuu, searchCts.Token), searchCts.Token);

                // 監視タスク稼働
                if (ProGTask == null || ProGTask.IsCompleted)
                {
                    ProGTask = Task.Run(() => MonitorProgress(searchCts.Token));
                }

                if (nokori > 3600000)
                {
                    Thread.Sleep(2000 + rnds.Next(0, nokori / 2000));
                }

                // 思考結果の受け取りと送信
                Task.Run(() => ProcessAndSendBestMove());

            } else if (tokens.Length > 1 && tokens[1] == "ponder")
            {
                nokori = Convert.ToInt32(turn == Pturn.Sente ? tokens[3] : tokens[5]);
                Logger.Debug($"nokori = {nokori}");

                if (mateMove != null)
                {
                    Logger.Debug($"Think Ponder. <<mate>>{mateMove.Length}");
                } else
                {

                    // 監視タスク稼働
                    if (ProGTask == null || ProGTask.IsCompleted)
                    {
                        ProGTask = Task.Run(() => MonitorProgress(searchCts.Token));
                    }

                    // 詰みが見えてない場合のみ先読み実施 (時間は固定の60を使用)
                    aiTaskMain = Task.Run(() => ThinkPonderTask(nokori, tesuu));


                }

            } else if (tokens.Length > 1 && tokens[1] == "mate")
            {
                thisProcess.PriorityClass = ProcessPriorityClass.RealTime;
                (kmove[] km, int best) = ai.thinkMateMove(turn, ban, 15, searchCts.Token, mateCts.Token);
                thisProcess.PriorityClass = ProcessPriorityClass.AboveNormal;

                if (best < 999)
                {
                    string pstr = "";
                    for (int i = 0; i < km.Length && (km[i].op > 0 || km[i].np > 0); i++)
                    {
                        pstr += " " + tw2usiIO.pos2usi(km[i].op, km[i].np, km[i].nari);
                    }
                    Console.WriteLine("checkmate" + pstr);
                    Logger.Debug("checkmate" + pstr);
                } else
                {
                    Console.WriteLine("checkmate nomate");
                    Logger.Debug("checkmate nomate");
                }
            } else if (tokens.Length > 1 && tokens[1] == "matetest")
            {
                ai.thinkMateMoveTest(turn, ban, 8);
            }
        }

        /// <summary>
        /// Handles the logic to process a ponder hit event, updating the game state and outputting the best move when a
        /// pondered move is played by the opponent.
        /// </summary>
        /// <remarks>This method is typically called when the engine detects that the opponent has played
        /// the move it was pondering. It outputs mate information if a forced mate sequence is available, or adjusts
        /// the timer and continues calculation otherwise. This method is intended for internal use within the engine's
        /// move processing workflow.</remarks>
        private static void HandlePonderHit()
        {
            if (mateMove != null)
            {
                // 詰みが見える場合
                string pstr = "";
                for (int i = mateMovePos + 1; i < mateMove.Length && mateMove[i].op > 0 && mateMove[i].np > 0; i++)
                {
                    pstr += " " + tw2usiIO.pos2usi(mateMove[i].op, mateMove[i].np, mateMove[i].nari);
                }
                Console.WriteLine($"info score mate {(mateMoveNum - mateMovePos)} pv {pstr}");
                Console.WriteLine($"bestmove {tw2usiIO.pos2usi(mateMove[mateMovePos].op, mateMove[mateMovePos].np, mateMove[mateMovePos].nari)} ponder {tw2usiIO.pos2usi(mateMove[mateMovePos + 1].op, mateMove[mateMovePos + 1].np, mateMove[mateMovePos + 1].nari)}");
                mateMovePos += 2;
            } else
            {
                AdjustTimerForPonderHit(nokori, tesuu);

                if (nokori > 3600000)
                {
                    Thread.Sleep(2000 + rnds.Next(0, nokori / 2000));
                }

                Task.Run(() => ProcessAndSendBestMove());
            }
        }

        /// <summary>
        /// Handles the stop command by cancelling ongoing AI search operations and finalizing the engine state.
        /// </summary>
        /// <remarks>This method cancels both normal and mate AI search tasks if they are running, outputs
        /// the best move found if available, and resets the engine state. It should be called when the engine needs to
        /// halt its current computation and report the result.</remarks>
        private static void HandleStop()
        {
            mateMove = null;

            // キャンセルを発行(AI通常探索用)
            if (searchCts != null && !searchCts.IsCancellationRequested)
            {
                searchCts.Cancel();
            }

            // キャンセルを発行(AI詰み探索用)
            if (mateCts != null && !mateCts.IsCancellationRequested)
            {
                mateCts.Cancel();
            }

            // 思考の終了を待機
            if (aiTaskMain != null)
            {
                (List<diagTbl> retMove, _) = aiTaskMain.Result;
                if (retMove != null && retMove.Count > 0)
                {
                    kmove[] km = retMove[0].kmv;
                    string sendStr = BuildBestMoveString(km);
                    Console.WriteLine(sendStr);
                    Logger.Debug("[SEND(stop)]" + sendStr);
                } else
                {
                    // 思考結果がない場合はダミー送信
                    Console.WriteLine("bestmove 4a3b");
                }
            }

            ResetEngineState();
        }

        /// <summary>
        /// Handles cleanup and state transitions when the game is over.
        /// </summary>
        /// <remarks>Cancels any ongoing AI search tasks and updates the game state to reflect that the
        /// game has ended. If a game is in progress, saves the current log before finalizing the state.</remarks>
        private static void HandleGameOver()
        {
            if (aiTaskMain != null)
            {             // キャンセルを発行(AI通常探索用)
                if (searchCts != null && !searchCts.IsCancellationRequested)
                {
                    searchCts.Cancel();
                }

                // キャンセルを発行(AI詰み探索用)
                if (mateCts != null && !mateCts.IsCancellationRequested)
                {
                    mateCts.Cancel();
                }
            }
            if (aiTaskMain != null)
            {
                _ = aiTaskMain.Result; // 終了待機
            }

            if (inGame == 1) tw2_log.save(DebugForm.instance.getText(), (int)turn);
            inGame = 2;
        }

        /// <summary>
        /// Performs cleanup operations and gracefully shuts down AI tasks and logging when quitting the application.
        /// </summary>
        /// <remarks>Cancels any ongoing AI search and mate search tasks if they are running, waits for
        /// the main AI task to complete, saves the current game log if a game is in progress, and shuts down the
        /// logger. This method should be called during application termination to ensure resources are released
        /// properly.</remarks>
        private static void HandleQuit()
        {
            if (aiTaskMain != null)
            {             // キャンセルを発行(AI通常探索用)
                if (searchCts != null && !searchCts.IsCancellationRequested)
                {
                    searchCts.Cancel();
                }

                // キャンセルを発行(AI詰み探索用)
                if (mateCts != null && !mateCts.IsCancellationRequested)
                {
                    mateCts.Cancel();
                }
            }
            if (aiTaskMain != null)
            {
                _ = aiTaskMain.Result;
            }

            if (inGame == 1) tw2_log.save(DebugForm.instance.getText(), (int)turn);

            Logger.Shutdown();
        }

        /// <summary>
        /// Parses and executes test commands based on the specified command-line tokens.
        /// </summary>
        /// <remarks>Supported command formats include specifying a CSV file, optionally followed by a
        /// filter type ('group' or 'name') and value, or an average iteration count ('avg'). Logs errors if required
        /// arguments are missing or invalid. This method is intended for internal use in handling test-related
        /// commands.</remarks>
        /// <param name="tokens">An array of command-line tokens representing the test command and its arguments. The first element should be
        /// the command name, followed by the CSV file name and optional arguments for filtering or iteration.</param>
        private static void HandleTestCommands(string[] tokens)
        {
            if (tokens.Length > 1)
            {
                string csvFile = tokens[1];
                string filterType = null;
                string filterValue = null;
                int iterations = 1;

                // 引数が4つある場合 (例: test testdata.csv group Tsumi  または  test testdata.csv avg 5)
                if (tokens.Length >= 4)
                {
                    string option = tokens[2].ToLower();

                    if (option == "avg")
                    {
                        if (!int.TryParse(tokens[3], out iterations) || iterations < 1)
                        {
                            Logger.Error("Invalid iteration count. Usage: test <csv> avg <count>");
                            return;
                        }
                    } else
                    {
                        // "group" または "name" として扱う
                        filterType = option;
                        filterValue = tokens[3];
                    }
                } else if (tokens.Length == 3)
                {
                    Logger.Error("test command is missing arguments. Usage: test <csv> [group|name|avg] <value>");
                    return;
                }

                Logger.Info($"Starting test with CSV: {csvFile}");
                // メインスレッドで同期的に実行
                AITestRunner.RunTest(csvFile, ai, filterType, filterValue, iterations);
            } else
            {
                Logger.Error("test command requires a CSV file name. Usage: test <csv> [group|name|avg] <value>");
            }
        }

        #endregion

        #region AI思考処理と結果送信の共通化

        // Goコマンド用のタイマーと深さの設定
        private static (List<diagTbl>, int) ThinkTask(int timeRest, int currentTurn, CancellationToken token)
        {
            if (timeRest < 30000)
            { // 0 - 30 sec
                // 通常探索(残り時間 - 2秒) : 詰み探索5秒
                searchCts.CancelAfter(((timeRest / 1000) - 2 < 10) ? ((timeRest / 1000) - 2) * 1000 : 10000);
                mateCts.CancelAfter(5000);
                return ai.thinkMove(turn, ban, kifu, 3, 0, 0, 5, 5, searchCts.Token, mateCts.Token);
            } else if (timeRest < 60000)
            { // 30 sec - 1min
                // 通常探索10秒 : 詰み探索5秒
                searchCts.CancelAfter(10000);
                mateCts.CancelAfter(5000);
                return ai.thinkMove(turn, ban, kifu, 4, 1, 5, 7, 5, searchCts.Token, mateCts.Token);
            } else if (currentTurn < 30 || timeRest < 180000)
            { // 1 - 3min
                // 通常探索15秒 : 詰み探索10秒
                searchCts.CancelAfter(15000);
                mateCts.CancelAfter(10000);
                return ai.thinkMove(turn, ban, kifu, 5, 1, 5, 7, 5, searchCts.Token, mateCts.Token);
            } else if (currentTurn < 40 || timeRest < 300000)
            { // 3 - 5min
                // 通常探索15秒 : 詰み探索10秒
                searchCts.CancelAfter(15000);
                mateCts.CancelAfter(10000);
                return ai.thinkMove(turn, ban, kifu, 5, 1, 6, 9, 5, searchCts.Token, mateCts.Token);
            } else if (currentTurn < 50 || timeRest < 450000)
            { // 5 - 7.5min
                // 通常探索15秒 : 詰み探索10秒
                searchCts.CancelAfter(15000);
                mateCts.CancelAfter(10000);
                return ai.thinkMove(turn, ban, kifu, 5, 1, 6, 11, 5, searchCts.Token, mateCts.Token);
            } else if (currentTurn < 50 || timeRest < 900000)
            { // 7.5 - 15min
                tw2stval.setStage(1);
                // 通常探索180秒 : 詰み探索50秒
                searchCts.CancelAfter(180000);
                mateCts.CancelAfter(50000);
                return ai.thinkMove(turn, ban, kifu, 6, 1, 8, 11, 5, searchCts.Token, mateCts.Token);
            } else if (currentTurn < 50 || timeRest < 3600000)
            { // 15 - 60min
                tw2stval.setStage(1);
                // 通常探索300秒 : 詰み探索50秒
                searchCts.CancelAfter(300000);
                mateCts.CancelAfter(50000);
                return ai.thinkMove(turn, ban, kifu, timeRest < 1800000 ? 6 : 7, 1, timeRest < 1800000 ? 16 : 0, 11, 5, searchCts.Token, mateCts.Token);
            } else if (currentTurn < 50 || timeRest < 7200000)
            { // 60 - 120min
                tw2stval.setStage(1);
                // 通常探索300秒 : 詰み探索50秒
                searchCts.CancelAfter(300000);
                mateCts.CancelAfter(50000);
                return ai.thinkMove(turn, ban, kifu, 7, 1, 8, 11, 5, searchCts.Token, mateCts.Token);
            } else
            { // 120min -
                tw2stval.setStage(1);
                // 通常探索600秒 : 詰み探索120秒
                searchCts.CancelAfter(600000);
                mateCts.CancelAfter(120000);
                return ai.thinkMove(turn, ban, kifu, 7, 1, 10, 11, 5, searchCts.Token, mateCts.Token);
            }



        }

        // Ponder用のタスク
        private static (List<diagTbl>, int) ThinkPonderTask(int timeRest, int currentTurn)
        {
            int depth = 4;
            if (timeRest >= 60000) depth = 5;
            if (currentTurn >= 40 && timeRest >= 300000) depth = 5; // 元のロジックに準拠
            if (currentTurn >= 50 && timeRest >= 450000) depth = 6;
            if (currentTurn >= 50 && timeRest >= 3600000) depth = 7;

            int wid = 5;
            if (timeRest >= 60000) wid = 7;
            if (currentTurn >= 40 && timeRest >= 300000) wid = 9;
            if (currentTurn >= 50 && timeRest >= 450000) wid = 11;

            return ai.thinkMove(turn, ban, kifu, depth, 1, 60, wid, 5, searchCts.Token, mateCts.Token);
        }

        private static void AdjustTimerForPonderHit(int timeRest, int currentTurn)
        {
            // 先読みからの切り替え時に、残り時間と現在の手数に応じてタイマーと深さを調整
            if (timeRest < 120000)
            {
                // 通常探索(残り時間 - 2秒) : 詰み探索5秒
                searchCts.CancelAfter(((timeRest / 1000) - 2 < 10) ? ((timeRest / 1000) - 2) * 1000 : 10000);
                mateCts.CancelAfter(5000);
                ai.UpdateDeepWidth(0);
                Logger.Debug("1[searchCts.timer=" + ((timeRest / 1000) - 2 < 10 ? ((timeRest / 1000) - 2) * 1000 : 10000) + "][mateCts.timer=5000]");

            } else if (currentTurn < 30 || timeRest < 180000)
            {
                // 通常探索15秒 : 詰み探索10秒
                searchCts.CancelAfter(15000);
                mateCts.CancelAfter(10000);
                ai.UpdateDeepWidth(0);
                Logger.Debug("2[searchCts.timer=15000][mateCts.timer=10000]");
            } else if (currentTurn < 40 || timeRest < 300000)
            {
                // 通常探索20秒 : 詰み探索10秒
                searchCts.CancelAfter(20000);
                mateCts.CancelAfter(10000);
                ai.UpdateDeepWidth(10);
                Logger.Debug("3[searchCts.timer=20000][mateCts.timer=10000]");
            } else if (currentTurn < 50 || timeRest < 450000)
            {
                // 通常探索20秒 : 詰み探索10秒
                searchCts.CancelAfter(20000);
                mateCts.CancelAfter(10000);
                ai.UpdateDeepWidth(12);
                Logger.Debug("4[searchCts.timer=20000][mateCts.timer=10000]");
            } else if (currentTurn < 50 || timeRest < 900000)
            {
                // 通常探索180秒 : 詰み探索50秒
                searchCts.CancelAfter(180000);
                mateCts.CancelAfter(50000);
                ai.UpdateDeepWidth(14);
                Logger.Debug("5[searchCts.timer=180000][mateCts.timer=50000]");
            } else if (currentTurn < 50 || timeRest < 1800000)
            {
                // 通常探索600秒 : 詰み探索120秒
                searchCts.CancelAfter(600000);
                mateCts.CancelAfter(120000);
                ai.UpdateDeepWidth(16);
                Logger.Debug("6[searchCts.timer=600000][mateCts.timer=120000]");
            } else if (currentTurn < 50 || timeRest < 3600000)
            {
                // 通常探索1200秒 : 詰み探索120秒
                searchCts.CancelAfter(1200000);
                mateCts.CancelAfter(120000);
                ai.UpdateDeepWidth(0);
                Logger.Debug("7[searchCts.timer=1200000][mateCts.timer=120000]");
            } else if (currentTurn < 50 || timeRest < 7200000)
            {
                // 通常探索1800秒 : 詰み探索120秒
                searchCts.CancelAfter(1800000);
                mateCts.CancelAfter(120000);
                ai.UpdateDeepWidth(8);
                Logger.Debug("8[searchCts.timer=1800000][mateCts.timer=120000]");
            } else
            {
                // 通常探索7200秒 : 詰み探索120秒
                searchCts.CancelAfter(7200000);
                mateCts.CancelAfter(120000);
                tw2stval.setStage(1);
                ai.UpdateDeepWidth(10);
                Logger.Debug("9[searchCts.timer=7200000][mateCts.timer=120000]");
            }
        }

        // タスクの結果を受け取り、コンソールに出力する共通ロジック
        private static void ProcessAndSendBestMove()
        {
            //if (aiTaskMain == null) return;
            Task.Run(() =>
            {
                (List<diagTbl> retMove, int best) = aiTaskMain.Result;
                sw.Stop();
                thisProcess.PriorityClass = ProcessPriorityClass.AboveNormal; // 優先度戻す

                // タイムアウトやキャンセルが発生していない場合のみ、結果を送信
                //if (!searchCts.Token.IsCancellationRequested)
                //{
                if (best < -10000)
                {
                    Console.WriteLine("bestmove resign");
                    Logger.Info("[SEND]bestmove resign (best=" + best + ")");
                } else
                {
                    kmove[] km = GenerateInfoScore(retMove, best);
                    string sendStr = BuildBestMoveString(km);

                    Console.WriteLine(sendStr);
                    Logger.Info("[SEND]" + sendStr);

                    if (best > 5000)
                    {
                        mateMove = km;
                        mateMovePos = 2;
                    }
                }

                TimeSpan ts = sw.Elapsed;
                Logger.Info($"　{ts}");
                //}

                ResetEngineState();
            });
        }

        /// <summary>
        /// AIの探索進捗を定期的に監視し、USIプロトコルに準拠した形式でノード数やNPSを出力するタスク。
        /// </summary>
        /// <param name="token">キャンセルトークン</param>
        /// <returns></returns>
        private static async Task MonitorProgress(CancellationToken token)
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    await Task.Delay(1000, token);

                    long elapsed = sw.ElapsedMilliseconds;
                    if (elapsed > 0)
                    {
                        long nps = (ai.tnum * 1000L) / elapsed;

                        // USIプロトコル形式で詳細情報を出力
                        // depth: 深さ, score cp: 評価値(歩の数×100), nodes: 局面数, nps: 速度, pv: 読み筋
                        string infoLine = $"info depth {ai.curDepth} score cp {ai.curScore} nodes {ai.tnum} nps {nps} time {elapsed}";

                        // 読み筋があれば追加
                        if (!string.IsNullOrEmpty(ai.curPV))
                        {
                            infoLine += $" pv {ai.curPV}";
                        }

                        // GUI（ShogiGUIなど）に送信
                        Console.WriteLine(infoLine);

                        // デバッグ用
                        DebugForm.instance.addMsg($"[DEBUG] D:{ai.curDepth} V:{ai.curScore} NPS:{nps} PV:{ai.curPV}");
                    }
                }
            } catch (TaskCanceledException) { }
        }

        private static kmove[] GenerateInfoScore(List<diagTbl> retMove, int best)
        {
            kmove[] km;
            string pstr = "";

            if (best > 5000)
            {
                for (mateMoveNum = 0; mateMoveNum < retMove[0].kmv.Length && retMove[0].kmv[mateMoveNum].op > 0 && retMove[0].kmv[mateMoveNum].np > 0; mateMoveNum++)
                {
                    pstr += " " + tw2usiIO.pos2usi(retMove[0].kmv[mateMoveNum].op, retMove[0].kmv[mateMoveNum].np, retMove[0].kmv[mateMoveNum].nari);
                }
                km = retMove[0].kmv;
                Console.WriteLine($"info score mate {mateMoveNum} pv {pstr}");
            } else
            {
                km = compBestMove(retMove, aic);
                for (mateMoveNum = 0; mateMoveNum < km.Length && km[mateMoveNum].op > 0 && km[mateMoveNum].np > 0; mateMoveNum++)
                {
                    pstr += " " + tw2usiIO.pos2usi(km[mateMoveNum].op, km[mateMoveNum].np, km[mateMoveNum].nari);
                }
                Console.WriteLine($"info score cp {ai.chkScore(ref ban, turn)} pv {pstr}");
            }
            return km;
        }

        private static string BuildBestMoveString(kmove[] km)
        {
            if (km == null || km.Length == 0) return "bestmove resign";

            if (km.Length > 1 && (km[1].op > 0 || km[1].np > 0))
            {
                return $"bestmove {tw2usiIO.pos2usi(km[0].op, km[0].np, km[0].nari)} ponder {tw2usiIO.pos2usi(km[1].op, km[1].np, km[1].nari)}";
            } else
            {
                return $"bestmove {tw2usiIO.pos2usi(km[0].op, km[0].np, km[0].nari)}";
            }
        }

        private static void ResetEngineState()
        {
            ai.resetHash();
            aic.clear();
        }

        #endregion

        private static kmove[] compBestMove(List<diagTbl> dlist, tw2aiChild aic)
        {
            kmove[] ret = null;
            int best = -99999;

            if (dlist.Count == 1 || aic.mList.Count < 1) return dlist[0].kmv;

            foreach (var dCnt in dlist)
            {
                int i;
                for (i = 0; i < aic.mList.Count; i++)
                {
                    if (dCnt.kmv[0].op == aic.mList[i].op &&
                        dCnt.kmv[0].np == aic.mList[i].np &&
                        dCnt.kmv[0].nari == aic.mList[i].nari)
                    {
                        Logger.Debug($"[cval]{(aic.mList[i].op + 0x11):X2}-{(aic.mList[i].np + 0x11):X2}:{aic.mList[i].val}");
                        break;
                    }
                }
                if (i == aic.mList.Count) continue;

                if (aic.mList[i].val > best)
                {
                    best = aic.mList[i].val;
                    ret = dCnt.kmv;
                }
            }

            return ret ?? dlist[0].kmv;
        }
    }
}