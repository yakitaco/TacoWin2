using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TacoWin2_BanInfo;
using TacoWin2_SMV;

namespace TacoWin2
{

    partial class tw2ai
    {

        struct hashTbl : IComparable<hashTbl>
        {
            public ulong hash;
            public int val;
            public int depth;
            public kmove[] kmv;

            public hashTbl(ulong _hash, int _val, int _depth, kmove[] _kmv)
            {
                hash = _hash;
                val = _val;
                depth = _depth;
                kmv = _kmv;
            }

            public int CompareTo(hashTbl ohash)
            {
                return hash.CompareTo(ohash.hash);
            }

        }

        public int tnum = 0;          // 探索局面数
        public int curDepth = 0;      // 現在の探索深さ
        public int curScore = 0;      // 現在の評価値 (先手から見た値)
        public string curPV = "";     // 現在の読み筋 (USI形式の文字列)

        // --- ThreadLocalによるロックフリーのメモリプール ---
        private const int MAX_SEARCH_DEPTH = 128;
        private const int MAX_MOVES = 600;
        private static ThreadLocal<kmove[][]> threadLocalMoveLists = new ThreadLocal<kmove[][]>(() =>
        {
            var lists = new kmove[MAX_SEARCH_DEPTH][];
            for (int i = 0; i < MAX_SEARCH_DEPTH; i++)
            {
                lists[i] = new kmove[MAX_MOVES];
            }
            return lists;
        });

        List<hashTbl> aList = new List<hashTbl>();
        List<diagTbl>[] deepList;

        Random rnds = new System.Random();

        // thread同時数
        static int workMin;
        static int ioMin;
        Object lockObj = new Object();
        Object lockObj_hash = new Object();
        int mateDepMax = 0;

        // 反復深化の幅制限 (0なら幅制限なし、1なら最善手のみ、2以上なら上位n手を展開)
        private volatile int _deepWidth = 0;

        static tw2ai()
        {
            // thread同時数取得
            ThreadPool.GetMinThreads(out workMin, out ioMin);
            Console.Write("workMin={0},ioMin={1}\n", workMin, ioMin);
        }

        public tw2ai()
        {
            resetHash();
        }

        /// <summary>
        /// 反復深化の幅制限を更新します。探索途中で幅を広げる際に呼び出されます。
        /// </summary>
        /// <param name="newWidth">更新後の幅制限値</param>
        public void UpdateDeepWidth(int newWidth)
        {
            _deepWidth = newWidth;
        }

        public void resetHash()
        {
            aList = new List<hashTbl>();

            deepList = new List<diagTbl>[32];
            for (int i = 0; i < 32; i++)
            {
                deepList[i] = new List<diagTbl>();
            }


        }

        int chkHash(ulong hash, int depth, out int val, out kmove[] kmv)
        {
            val = 0;
            kmv = null;
            if (aList.Count == 0)
            {
                return 0;
            } else
            {
                int idx = aList.BinarySearch(new hashTbl(hash, val, depth, null));
                if (idx < 0)
                {
                    return 0;
                } else
                {
                    /* ハッシュに存在 */
                    val = aList[idx].val;
                    kmv = aList[idx].kmv;
                    return 1;
                }
            }
        }

        int addHash(ulong hash, int depth, int val, kmove[] kmv)
        {
            if (aList.Count == 0)
            {
                /* 最初の登録 */
                aList.Add(new hashTbl(hash, val, depth, kmv));
                return 0;
            } else
            {
                hashTbl n = new hashTbl(hash, val, depth, kmv);
                int idx = aList.BinarySearch(n, null);
                if (idx < 0)
                {
                    /* ハッシュに存在しない */
                    aList.Insert(~idx, n);
                    return 0;
                } else
                {
                    /* ハッシュに存在 */
                    if (depth < aList[idx].depth)
                    {
                        /* 自分のほうが浅い場合は更新 */
                        aList.RemoveAt(idx);
                        aList.Insert(idx, n);
                    }

                    return -1;
                }
            }
        }

        void addDeepList(List<diagTbl> dList, diagTbl tbl, int max)
        {
            if (dList.Count == 0)
            {
                /* 最初の登録 */
                dList.Add(tbl);
            } else
            {
                int idx = dList.BinarySearch(tbl, null);
                if (idx < 0)
                {
                    /* ハッシュに存在しない */
                    dList.Insert(~idx, tbl);
                } else
                {
                    /* ハッシュに存在 */
                    dList.Insert(idx, tbl);
                }
            }
        }

        /// <summary>
        /// 定跡が存在するかチェックし、存在すれば評価値と最善手を返します。
        /// </summary>
        private bool TryGetJoseki(Pturn turn, ref ban currentBan, int depth, int pVal, out int bestVal, out kmove[] bestMoveList, CancellationToken token)
        {
            bestVal = 0;
            bestMoveList = null;

            // 現在の局面のハッシュを元に定跡が存在するかチェック
            string strs = sMove.get(currentBan.hash, turn);
            if (strs == null) return false;

            byte oPos, nPos;
            bool nari;
            tw2usiIO.usi2pos(strs.Substring(1), out oPos, out nPos, out nari);

            int val = pVal;
            if (currentBan.getOnBoardKtype(nPos) > ktype.None)
            {
                val += KomaValues.kVal[(int)currentBan.getOnBoardKtype(nPos)] + tw2stval.get(currentBan.getOnBoardKtype(oPos), oPos, nPos, turn);
            } else if (oPos < 0x90)
            {
                val += tw2stval.get(currentBan.getOnBoardKtype(oPos), oPos, nPos, turn);
            }

            ban tmpBan = currentBan; // コピーして動かす
            tmpBan.moveKoma(oPos, nPos, turn, nari, true);

            // ルートからの呼び出し(depth==0)や浅い探索の場合のみ深く読む
            if (depth < 20)
            {
                kmove[] retList;
                bestVal = -think(pturn.aturn(turn), ref tmpBan, out retList, -999999, 999999, val, depth + 1, depth, token);
                bestMoveList = retList;
            } else
            {
                bestMoveList = new kmove[30];
                bestVal = val;
            }

            bestMoveList[depth].set(oPos, nPos, bestVal, 0, nari, turn);
            return true;
        }

        /// <summary>
        /// 駒を動かし、自玉に王手がかかっていないか（合法手か）を確認します。
        /// </summary>
        private bool TryExecuteMoveAndCheck(ref ban tmpBan, kmove move, Pturn turn)
        {
            unsafe
            {
                tmpBan.moveKoma(move.op, move.np, turn, move.nari, true);

                // 王手が掛かったまま（自ら王手されに行く手）は無効
                if (((byte)tmpBan.data[((int)turn << 6) + ban.setOu] != 0xFF) &&
                ((tmpBan.data[tmpBan.data[((int)turn << 6) + ban.setOu] & 0xFF] >> (8 + ((int)pturn.aturn(turn) << 2)) & 0x0F) > 0))
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// 打ち歩詰めかどうかを判定します。
        /// </summary>
        private bool IsUchifuZume(int score, kmove move, kmove[] retList, int mateCheckDepth)
        {
            // 0x91 = 9*9 + ktype.Fuhyou (歩打ち)
            if (score > 5000 && move.op == 0x91 && retList != null && retList.Length > mateCheckDepth)
            {
                return (retList[mateCheckDepth].op == 0 || retList[mateCheckDepth].np == 0);
            }
            return false;
        }

        // =========================================================
        // 反復深化用ヘルパーメソッド
        // =========================================================

        /// <summary>
        /// 現在の探索ルートが、すでに探索済みのルートと同一であるか（重複しているか）を判定します。
        /// </summary>
        private bool IsDuplicateMoveSequence(int deepCnt, int currentWidthCnt)
        {
            for (int prevCnt = 0; prevCnt < currentWidthCnt; prevCnt++)
            {
                bool same = true;
                // kmv[1] からチェック (kmv[0]は直前の手)
                for (int m = 1; deepList[deepCnt][currentWidthCnt].kmv[m].op != 0 && deepList[deepCnt][currentWidthCnt].kmv[m].np != 0; m++)
                {
                    if (deepList[deepCnt][currentWidthCnt].kmv[m].op != deepList[deepCnt][prevCnt].kmv[m].op ||
                        deepList[deepCnt][currentWidthCnt].kmv[m].np != deepList[deepCnt][prevCnt].kmv[m].np)
                    {
                        same = false;
                        break;
                    }
                }
                if (same) return true;
            }
            return false;
        }

        /// <summary>
        /// 単一の局面を展開し、次の一手群を並列評価して結果リストを返します。
        /// </summary>
        private List<diagTbl> ExpandAndEvaluateNode(
            diagTbl baseNode, Pturn turn, int moveSearchDepth, int evalDepthLimit,
            bool adjustTmpVal, Action<kmove[], kmove[], kmove> applyMoveHistory, out bool stopped, CancellationToken token)
        {

            stopped = false;
            List<diagTbl> resultList = new List<diagTbl>();
            int alpha = -999999;
            int beta = 999999;

            // 展開元の親ノード用として 1つ浅い階層のインデックス (moveSearchDepth - 1) を借用
            int safeDepth = Math.Min(moveSearchDepth - 1, MAX_SEARCH_DEPTH - 1);
            //if (safeDepth < 0) safeDepth = 0;

            kmove[] moveList = threadLocalMoveLists.Value[safeDepth];

            (int moveCount, int sp) = getAllMoveList(ref baseNode.ban, turn, moveList);
            int teCnt = 0;

            Parallel.For(0, workMin, id =>
            {
                while (true)
                {
                    if (token.IsCancellationRequested) break;

                    // ロックフリーで次の処理対象インデックスを取得
                    int currentTe = Interlocked.Increment(ref teCnt) - 1;
                    if (currentTe >= moveCount) break;

                    int cnt_local = currentTe + sp;

                    diagTbl tbl = new diagTbl(baseNode.tmpVal, baseNode.ban); // ディープコピー適用済

                    // 王手放置チェック
                    if (!TryExecuteMoveAndCheck(ref tbl.ban, moveList[cnt_local], turn)) continue;

                    kmove[] retList;
                    // ここの think は moveSearchDepth を使用するため、安全に配列が分離される
                    int retVal = -think(pturn.aturn(turn), ref tbl.ban, out retList, -beta, -alpha, moveList[cnt_local].val, moveSearchDepth, evalDepthLimit, token);

                    if (token.IsCancellationRequested) break;

                    // 打ち歩詰めチェック
                    if (IsUchifuZume(retVal, moveList[cnt_local], retList, moveSearchDepth)) continue;

                    tbl.val = retVal;
                    tbl.kmv = new kmove[30]; // 配列を新しく確保して履歴をコピー

                    // 呼び出し元が指定したルールで履歴を引き継ぐ
                    applyMoveHistory(tbl.kmv, baseNode.kmv, moveList[cnt_local]);

                    lock (lockObj)
                    {
                        addDeepList(resultList, tbl, 16);
                        if (tbl.val > alpha)
                        {
                            alpha = tbl.val;
                        }
                    }

                    if (adjustTmpVal)
                    {
                        tbl.tmpVal -= moveList[cnt_local].val;
                    }
                }
            });

            stopped = token.IsCancellationRequested;

            return resultList;
        }

        // =========================================================
        // thinkMove (ルート探索・並列反復深化)
        // =========================================================
        public (List<diagTbl>, int) thinkMove(Pturn turn, ban ban, IReadOnlyList<kmove> history, int depth, int deepMax, int deepsWidth, int mateDepth, int retMax, CancellationToken token, CancellationToken mateToken)
        {
            UpdateDeepWidth(deepsWidth);
            int best = -999999;
            var sw = new System.Diagnostics.Stopwatch();
            List<diagTbl> retMove = new List<diagTbl>();

            if (token == null) Logger.Error("token == null!!");
            if (mateToken == null) Logger.Error("mateToken == null!!");
            if (token.IsCancellationRequested) Logger.Error("token.IsCancellationRequested!!");
            if (mateToken.IsCancellationRequested) Logger.Error("mateToken.IsCancellationRequested!!");

            // 1. 詰み探索
            if (mateDepth > 0)
            {
                Logger.Debug("thinkMateMove=" + mateDepth);
                (kmove[] mateBestMove, int mateRet) = thinkMateMove(turn, ban, mateDepth, token, mateToken);

                if (mateRet < 999)
                {
                    diagTbl retTbl = new diagTbl(mateRet, ban) { kmv = mateBestMove };
                    retMove.Add(retTbl);
                    Logger.Debug("ENDMATE MV[" + mateRet + "]:" + (mateBestMove[0].op + 0x11).ToString("X2") + "-" + (mateBestMove[0].np + 0x11).ToString("X2"));
                    return (retMove, 99999);
                }
            }

            tnum = 0;
            tw2stval.tmpChk(ban);

            unsafe
            {
                // 2. 定跡チェック (共通メソッド利用)
                if (TryGetJoseki(turn, ref ban, 0, 0, out int josekiVal, out kmove[] josekiMoveList, token))
                {
                    string str = "";
                    for (int i = 0; josekiMoveList[i].op > 0 || josekiMoveList[i].np > 0; i++)
                    {
                        str += ":" + (josekiMoveList[i].op + 0x11).ToString("X2") + "-" + (josekiMoveList[i].np + 0x11).ToString("X2");
                    }
                    Logger.Debug("JOSEKI MV[" + josekiVal + "]" + str);

                    diagTbl retTbl = new diagTbl(josekiVal, ban) { kmv = josekiMoveList };
                    retMove.Add(retTbl);
                    Logger.Debug("ENDJOSEKI MV[" + josekiVal + "]:" + (josekiMoveList[0].op + 0x11).ToString("X2") + "-" + (josekiMoveList[0].np + 0x11).ToString("X2"));
                    return (retMove, josekiVal);
                }

                // 3. ルートノードの全手生成
                sw.Restart();

                // ルート用のスレッドローカル配列を取得（ロック不要）
                kmove[] moveList = threadLocalMoveLists.Value[0];
                (int moveCount, int sp) = getAllMoveList(ref ban, turn, moveList);

                // 探索深さの調整
                if (moveCount > 200 && deepMax > 0) deepMax = 0;
                if (moveCount > 150 && depth > 5) depth = 5;
                if (moveCount > 100 && depth > 6) depth = 6;

                Logger.Debug($"tenum = {moveCount}/ depMax = {depth}/ workMin = {workMin}/depth = {depth}/deepMax = {deepMax}/deepsWidth = {deepsWidth}/mateDepth = {mateDepth}/retMax = {retMax}");

                int teCnt = 0;
                int alpha = -999999;
                int beta = 999999;
                kmove[] bestmove = null;

                // 4. 第一階層の並列探索
                Parallel.For(0, workMin, id =>
                {
                    while (true)
                    {
                        if (token.IsCancellationRequested) { Logger.Error("CANSEL!!INTERRUPT!!"); break; }

                        // ロックフリーなインデックス取得
                        int currentTe = Interlocked.Increment(ref teCnt) - 1;
                        if (currentTe >= moveCount) break;

                        int cnt_local = currentTe + sp;

                        diagTbl tbl = new diagTbl(moveList[cnt_local].val, ban);

                        // 千日手・同一局面回避用の評価値ペナルティ
                        for (int i = history.Count - 2; i >= 0 && i > history.Count - 6; i -= 2)
                        {
                            if (moveList[cnt_local].op == history[i].op && moveList[cnt_local].np == history[i].np)
                            {
                                moveList[cnt_local].val -= 500;
                            }
                        }

                        // 歩の進行ボーナス等（元のロジック維持）
                        if (moveList[cnt_local].op > 0x90 && (moveList[cnt_local].op & 0x0F) == (int)ktype.Fuhyou)
                        {
                            if (((tbl.ban.data[moveList[cnt_local].np] >> (8 + ((int)turn << 2)) & 0x0F) >= (tbl.ban.data[moveList[cnt_local].np] >> (8 + (pturn.aturn((int)turn) << 2)) & 0x0F)))
                            {
                                for (int k = 0; k < 2; k++)
                                {
                                    if (((tbl.ban.data[(pturn.aturn((int)turn) << 6) + ban.setHi] >> ((k & 3) << 3) & 0xF0) == (moveList[cnt_local].np & 0xF0)) &&
                                        (pturn.dy(turn, moveList[cnt_local].np, (byte)(tbl.ban.data[(pturn.aturn((int)turn) << 6) + ban.setHi] >> ((k & 3) << 3))) < 0))
                                    {
                                        moveList[cnt_local].val += 500;
                                    }
                                }
                            }
                        }

                        // 共通メソッドで駒移動と王手チェック
                        if (!TryExecuteMoveAndCheck(ref tbl.ban, moveList[cnt_local], turn))
                        {
                            continue; // 王手放置はスキップ
                        }

                        kmove[] retList;
                        int retVal = -think(pturn.aturn(turn), ref tbl.ban, out retList, -beta, -alpha, moveList[cnt_local].val, 1, depth, token);
                        if (token.IsCancellationRequested) break;

                        retList[0] = moveList[cnt_local];

                        // 共通メソッドで打ち歩詰めチェック
                        if (IsUchifuZume(retVal, moveList[cnt_local], retList, 2)) continue;

                        tbl.val = retVal;
                        tbl.kmv = retList;

                        lock (lockObj)
                        {
                            if (tbl.val > -5000) addDeepList(deepList[0], tbl, 16);
                            if (retVal > best)
                            {
                                best = retVal;
                                bestmove = retList;
                                if (best > alpha && _deepWidth < 1)
                                {
                                    alpha = best;
                                }
                            }
                        }
                    }
                });

                if (token.IsCancellationRequested) { Logger.Error("CANSEL!!CANSEL!!"); }
                if (mateToken.IsCancellationRequested)
                {
                    Logger.Error("CANSEL!!MATEINTERRUPT!!");
                }

                sw.Stop();
                Logger.Debug($"ROOT: Time = {sw.Elapsed} , TeCount = {tnum}");

                // 中断時や反復深化を行わない場合はここでリターン
                // ルートノードの手数が少ない場合や評価値が極端に悪い/良い場合も反復深化せずにリターン
                if (token.IsCancellationRequested || deepMax < 1 || _deepWidth < 1 || deepList[0].Count <= retMax || best < -5000 || best > 5000)
                {
                    if (deepList[0].Count > retMax) deepList[0].RemoveRange(retMax, deepList[0].Count - retMax);
                    Logger.Debug("ENDROOT !!");
                    return (deepList[0], best);
                }

                // 5. 反復深化 (Iterative Deepening) ループ
                Pturn tmpTurn = turn;
                List<diagTbl> resList = new List<diagTbl>();

                // 足切多重反復深化
                for (int deepCnt = 0; deepCnt < deepMax; deepCnt++)
                {
                    tmpTurn = pturn.aturn(tmpTurn);

                    Logger.Debug($"DEEPENING {deepCnt + 1} / WIDTH {_deepWidth} / CANDIDATES {deepList[deepCnt].Count} / BEST {best}");
                    for (int WidthCnt = 0; WidthCnt < deepList[deepCnt].Count && (WidthCnt < _deepWidth || (resList.Count > 0 && resList[0].val < -5000)); WidthCnt++)
                    {
                        // 1. 同一進行の枝刈り
                        if (IsDuplicateMoveSequence(deepCnt, WidthCnt))
                        {
                            _deepWidth++;
                            continue;
                        }

                        // 2. 現在のノードを展開して評価
                        List<diagTbl> tmpList = ExpandAndEvaluateNode(
                            baseNode: deepList[deepCnt][WidthCnt],
                            turn: tmpTurn,
                            moveSearchDepth: 2 + deepCnt,
                            evalDepthLimit: 1 + depth + deepCnt,
                            adjustTmpVal: deepMax > 1,
                            applyMoveHistory: (targetKmv, sourceKmv, currentMove) =>
                            {
                                for (int i = 0; i < deepCnt + 1; i++) targetKmv[i] = sourceKmv[i];
                                targetKmv[deepCnt + 1] = currentMove;
                            },
                            out bool isStopped, token
                        );

                        if (isStopped)
                        {
                            if (deepList[0].Count > retMax) deepList[0].RemoveRange(retMax, deepList[0].Count - retMax);
                            Logger.Debug("ENDINTERRUPT MV[" + best + "]:" + (bestmove[0].op + 0x11).ToString("X2") + "-" + (bestmove[0].np + 0x11).ToString("X2"));
                            return (deepList[0], best);
                        }

                        Pturn tmpTurn2 = pturn.aturn(tmpTurn);

                        // deepMax == 1 の場合（一番浅い探索）は履歴を引き継いで終了
                        if (deepMax == 1)
                        {
                            if (tmpList.Count > 0)
                            {
                                tmpList[0].val = tmpList[0].tmpVal - tmpList[0].val;

                                string debugStr = "";
                                for (int j = 0; tmpList[0].kmv[j].op > 0 || tmpList[0].kmv[j].np > 0; j++)
                                {
                                    debugStr += $"{(tmpList[0].kmv[j].op + 0x11):X2}-{(tmpList[0].kmv[j].np + 0x11):X2}:{tmpList[0].kmv[j].val},{tmpList[0].kmv[j].aval}/";
                                }
                                Logger.Debug($"think-deep[0][{WidthCnt}]{tmpList[0].tmpVal}/{tmpList[0].val} : {debugStr}");

                                addDeepList(resList, tmpList[0], 16);
                            }
                            continue;
                        }

                        // すでに詰み(5000以上)が見えているルートは深掘りしない
                        if (tmpList.Count > 0 && tmpList[0].val > 5000) continue;

                        // 3. もう一段深く読む（上位4手のみ）
                        for (int cnt_local2 = 0; cnt_local2 < 4 && cnt_local2 < tmpList.Count; cnt_local2++)
                        {

                            List<diagTbl> tmpList2 = ExpandAndEvaluateNode(
                                baseNode: tmpList[cnt_local2],
                                turn: tmpTurn2,
                                moveSearchDepth: 3 + deepCnt,
                                evalDepthLimit: 2 + depth + deepCnt,
                                adjustTmpVal: false,
                                applyMoveHistory: (targetKmv, sourceKmv, currentMove) =>
                                {
                                    // 元の実装の特殊なインデックス割り当てを再現
                                    targetKmv[0] = sourceKmv[0];
                                    targetKmv[1] = sourceKmv[1];
                                    targetKmv[deepCnt + 2] = currentMove;
                                },
                                out isStopped, token
                            );

                            if (isStopped)
                            {
                                if (deepList[0].Count > retMax) deepList[0].RemoveRange(retMax, deepList[0].Count - retMax);
                                Logger.Debug("ENDINTERRUPT MV[" + best + "]:" + (bestmove[0].op + 0x11).ToString("X2") + "-" + (bestmove[0].np + 0x11).ToString("X2"));
                                return (deepList[0], best);
                            }

                            for (int i = 0; i < 4 && i < tmpList2.Count; i++)
                            {
                                tmpList2[i].val = tmpList2[i].tmpVal + tmpList2[i].val; // 評価値の補正
                            }

                            // 各リストの一番高い手を登録
                            if (tmpList2.Count > 0 && tmpList2[0].val < 5000)
                            {
                                lock (lockObj)
                                {
                                    addDeepList(resList, tmpList2[0], 16);
                                }
                            }
                        } // 深掘りループ終了

                        if (resList.Count > 0)
                        {
                            // もう一段の一番低い手を登録
                            addDeepList(retMove, resList[resList.Count - 1], 16);
                        }
                    } // 幅ループ終了

                    if (deepMax == 1)
                    {
                        if ((token.IsCancellationRequested || _deepWidth < 1) && resList.Count < retMax)
                        {
                            if (deepList[0].Count > retMax) deepList[0].RemoveRange(retMax, deepList[0].Count - retMax);
                            Logger.Debug("ENDINTERRUPT MV[" + best + "]:" + (bestmove[0].op + 0x11).ToString("X2") + "-" + (bestmove[0].np + 0x11).ToString("X2"));
                            return (deepList[0], best);
                        }

                        if (resList.Count > retMax) resList.RemoveRange(retMax, resList.Count - retMax);
                        Logger.Debug("ENDDEEP MV[" + (resList.Count > 0 ? resList[0].val : best) + "]:" + (bestmove[0].op + 0x11).ToString("X2") + "-" + (bestmove[0].np + 0x11).ToString("X2"));
                        return (resList, resList.Count > 0 ? resList[0].val : best);
                    }

                    // デバッグ出力
                    for (int i = 0; i < retMove.Count; i++)
                    {
                        string debugStr = "";
                        for (int j = 0; retMove[i].kmv[j].op > 0 || retMove[i].kmv[j].np > 0; j++)
                        {
                            debugStr += $"{(retMove[i].kmv[j].op + 0x11):X2}-{(retMove[i].kmv[j].np + 0x11):X2}:{retMove[i].kmv[j].val},{retMove[i].kmv[j].aval}/";
                        }
                        Logger.Debug($"DEEP[{deepCnt + 1}][{i}]{retMove[i].val} : {debugStr}");
                    }

                    if (retMove.Count > 0)
                    {
                        best = retMove[0].val;
                    }

                    break; // 最初のループで抜ける構造（元コード準拠）
                }
            }
            Logger.Debug("ENDDEEP !!");
            return (retMove, best);
        }

        // =========================================================
        // think (アルファベータ探索)
        // =========================================================
        public int think(Pturn turn, ref ban currentBan, out kmove[] bestMoveList, int alpha, int beta, int pVal, int depth, int depMax, CancellationToken token)
        {
            int val = -pVal;
            bestMoveList = null;
            int best = -999999;
            ulong bestHash = 0;

            if (token.IsCancellationRequested)
            {
                bestMoveList = new kmove[30];
                return 0;
            }

            unsafe
            {
                // 相手の王を既に王手している場合は評価値を高くして早く詰みを見つける
                //if (((byte)currentBan.data[((int)turn << 6) + ban.setOu] != 0xFF) &&
                //    ((currentBan.data[currentBan.data[((int)turn << 6) + ban.setOu] & 0xFF] >> (8 + ((int)pturn.aturn(turn) << 2)) & 0x0F) > 0))
                //{
                //    val += 99999;
                //}

                // 1. 定跡チェック (共通メソッド利用)
                if (TryGetJoseki(turn, ref currentBan, depth, val, out int josekiBestVal, out kmove[] josekiMoveList, token))
                {
                    bestMoveList = josekiMoveList;
                    return josekiBestVal;
                }

                // スレッドローカルから深度に応じた配列を取得
                int safeDepth = Math.Min(depth, MAX_SEARCH_DEPTH - 1);
                kmove[] moveList = threadLocalMoveLists.Value[safeDepth];

                // 王手による一手延長判定
                bool isCheck = ((byte)currentBan.data[((int)turn << 6) + ban.setOu] != 0xFF) &&
                               ((currentBan.data[currentBan.data[((int)turn << 6) + ban.setOu] & 0xFF] >> (8 + ((int)pturn.aturn(turn) << 2)) & 0x0F) > 0);

                if (depth < depMax || (isCheck && depth < depMax + 1))
                {
                    (int vla, int sp) = getAllMoveList(ref currentBan, turn, moveList);
                    for (int cnt = sp; cnt < vla + sp; cnt++)
                    {
                        ban tmp_ban = currentBan;

                        // 共通メソッドで駒移動と王手チェック
                        if (!TryExecuteMoveAndCheck(ref tmp_ban, moveList[cnt], turn))
                        {
                            if (bestMoveList == null)
                            {
                                bestMoveList = new kmove[30];
                                bestMoveList[depth] = moveList[cnt];
                                best = -999999 + depth * 10000 + moveList[cnt].val;
                            }
                            continue;
                        }

                        kmove[] retList;
                        int retVal = -think(pturn.aturn(turn), ref tmp_ban, out retList, -beta, -alpha, moveList[cnt].val - pVal, depth + 1, depMax, token);

                        // 共通メソッドで打ち歩詰めチェック
                        if (IsUchifuZume(retVal, moveList[cnt], retList, depth + 2)) continue;

                        if (retVal > best)
                        {
                            best = retVal;
                            bestMoveList = retList;
                            bestMoveList[depth] = moveList[cnt];
                            bestHash = tmp_ban.hash;

                            if (best > alpha) alpha = best;

                            if (best >= beta)
                            {
                                if (depth < 2)
                                {
                                    lock (lockObj_hash) addHash(tmp_ban.hash, depth, best, bestMoveList);
                                }
                                return best;
                            }
                        }
                    }
                } else
                {
                    // 深さ制限到達時の評価
                    (int vla, int sp) = getBestMove(ref currentBan, turn, moveList);
                    moveList[sp].val >>= 1;
                    moveList[sp].aval >>= 1;
                    best = val + moveList[sp].val - moveList[sp].aval;

                    bestMoveList = new kmove[30];
                    bestMoveList[depth] = moveList[sp];

                    Interlocked.Increment(ref tnum);
                }
            }

            return best;
        }


    }
}
