using TacoWin2_BanInfo;
using TacoWin2_SMV;

namespace TacoWin2
{
    partial class tw2ai
    {
        // 最深
        public (int, int) getBestMove(ref ban ban, Pturn turn, kmove[] kmv)
        {
            int startPoint = 100;
            int kCnt = 0;
            //emove emv;
            unsafe
            {
                // 敵の次移動ポイントを計算
                getEnemyMoveList(ref ban, (int)turn, out emove emv);

                // 王将
                if ((byte)ban.data[((int)turn << 6) + ban.setOu] != 0xFF)
                {
                    getEachMoveList(ref ban, (byte)ban.data[((int)turn << 6) + ban.setOu] & 0xFF, turn, emv, kmv, ref kCnt, ref startPoint);
                }

                // 歩兵
                for (int i = 0; i < 9; i++)
                {
                    if ((ban.data[((int)turn << 6) + ban.setFu + (i >> 2)] >> ((i & 3) << 3) & 0xFF) != 0xFF)
                    {
                        getEachMoveList(ref ban, (byte)(ban.data[((int)turn << 6) + ban.setFu + (i >> 2)] >> ((i & 3) << 3)), turn, emv, kmv, ref kCnt, ref startPoint);
                    }
                }

                // 香車
                for (int i = 0; i < 4; i++)
                {
                    if ((ban.data[((int)turn << 6) + ban.setKyo] >> ((i & 3) << 3) & 0xFF) != 0xFF)
                    {
                        if ((ban.data[ban.data[((int)turn << 6) + ban.setKyo] >> ((i & 3) << 3) & 0xFF] & (pturn.aturn((int)turn) << 4) + 8) > 0)
                        { //敵の効きがある
                            getEachMoveList(ref ban, (byte)(ban.data[((int)turn << 6) + ban.setKyo] >> ((i & 3) << 3)), turn, emv, kmv, ref kCnt, ref startPoint);
                        } else
                        {
                            getEachMoveListKyousya(ref ban, (byte)(ban.data[((int)turn << 6) + ban.setKyo] >> ((i & 3) << 3)), turn, emv.val[0], kmv, ref kCnt, ref startPoint);
                        }
                    }
                }

                // 桂馬
                for (int i = 0; i < 4; i++)
                {
                    if ((ban.data[((int)turn << 6) + ban.setKei] >> ((i & 3) << 3) & 0xFF) != 0xFF)
                    {
                        getEachMoveList(ref ban, (byte)(ban.data[((int)turn << 6) + ban.setKei] >> ((i & 3) << 3)), turn, emv, kmv, ref kCnt, ref startPoint);
                    }
                }

                // 銀将
                for (int i = 0; i < 4; i++)
                {
                    if ((ban.data[((int)turn << 6) + ban.setGin] >> ((i & 3) << 3) & 0xFF) != 0xFF)
                    {
                        getEachMoveList(ref ban, (byte)(ban.data[((int)turn << 6) + ban.setGin] >> ((i & 3) << 3)), turn, emv, kmv, ref kCnt, ref startPoint);
                    }
                }

                // 飛車
                for (int i = 0; i < 2; i++)
                {
                    if ((ban.data[((int)turn << 6) + ban.setHi] >> ((i & 3) << 3) & 0xFF) != 0xFF)
                    {
                        getEachMoveList(ref ban, (byte)(ban.data[((int)turn << 6) + ban.setHi] >> ((i & 3) << 3)), turn, emv, kmv, ref kCnt, ref startPoint);
                    }
                }

                // 角行
                for (int i = 0; i < 2; i++)
                {
                    if ((ban.data[((int)turn << 6) + ban.setKa] >> ((i & 3) << 3) & 0xFF) != 0xFF)
                    {
                        getEachMoveList(ref ban, (byte)(ban.data[((int)turn << 6) + ban.setKa] >> ((i & 3) << 3)), turn, emv, kmv, ref kCnt, ref startPoint);
                    }
                }

                // 金将
                for (int i = 0; i < 4; i++)
                {
                    if ((ban.data[((int)turn << 6) + ban.setKin] >> ((i & 3) << 3) & 0xFF) != 0xFF)
                    {
                        getEachMoveList(ref ban, (byte)(ban.data[((int)turn << 6) + ban.setKin] >> ((i & 3) << 3)), turn, emv, kmv, ref kCnt, ref startPoint);
                    }
                }

                // 成駒
                for (int i = 0, j = 0; j < ban.data[((int)turn << 6) + ban.setNaNum] && i < 28; i++)
                {
                    if ((ban.data[((int)turn << 6) + ban.setNa + (i >> 2)] >> ((i & 3) << 3) & 0xFF) != 0xFF)
                    {
                        getEachMoveList(ref ban, (byte)(ban.data[((int)turn << 6) + ban.setNa + (i >> 2)] >> ((i & 3) << 3)), turn, emv, kmv, ref kCnt, ref startPoint);
                        j++;
                    }
                }

            }

            return (kCnt, startPoint);
        }

        // type 0:全検索 1:駒打ち(無駄に取られる場所)省略 2: 1+駒打ち(効きに駒がない)省略 3;駒打ち全省略  
        public (int, int) getAllMoveList(ref ban ban, Pturn turn, kmove[] kmv, int type = 0)
        {
            int startPoint = 100;
            int kCnt = 0;
            ///emove emv;
            unsafe
            {
                // 敵の次移動ポイントを計算
                getEnemyMoveList(ref ban, (int)turn, out emove emv);

                // 駒移動

                // 王将
                if ((byte)ban.data[((int)turn << 6) + ban.setOu] != 0xFF)
                {
                    getEachMoveList(ref ban, (byte)ban.data[((int)turn << 6) + ban.setOu], turn, emv, kmv, ref kCnt, ref startPoint);
                }

                // 歩兵
                for (int i = 0; i < 9; i++)
                {
                    if ((ban.data[((int)turn << 6) + ban.setFu + (i >> 2)] >> ((i & 3) << 3) & 0xFF) != 0xFF)
                    {
                        //DebugForm.instance.addMsg("aList:" + (ban.data[((int)turn << 6) + ban.setFu + (i >> 2)] >> ((i & 3) << 3) & 0xFF).ToString("X2"));
                        getEachMoveList(ref ban, (byte)(ban.data[((int)turn << 6) + ban.setFu + (i >> 2)] >> ((i & 3) << 3)), turn, emv, kmv, ref kCnt, ref startPoint);
                    }
                }

                // 香車
                for (int i = 0; i < 4; i++)
                {
                    if ((ban.data[((int)turn << 6) + ban.setKyo] >> ((i & 3) << 3) & 0xFF) != 0xFF)
                    {
                        if ((ban.data[ban.data[((int)turn << 6) + ban.setKyo] >> ((i & 3) << 3) & 0xFF] & (pturn.aturn((int)turn) << 4) + 8) > 0)
                        { //敵の効きがある
                            getEachMoveList(ref ban, (byte)(ban.data[((int)turn << 6) + ban.setKyo] >> ((i & 3) << 3)), turn, emv, kmv, ref kCnt, ref startPoint);
                        } else
                        {
                            getEachMoveListKyousya(ref ban, (byte)(ban.data[((int)turn << 6) + ban.setKyo] >> ((i & 3) << 3)), turn, emv.val[0], kmv, ref kCnt, ref startPoint);
                        }
                    }
                }

                // 桂馬
                for (int i = 0; i < 4; i++)
                {
                    if ((ban.data[((int)turn << 6) + ban.setKei] >> ((i & 3) << 3) & 0xFF) != 0xFF)
                    {
                        getEachMoveList(ref ban, (byte)(ban.data[((int)turn << 6) + ban.setKei] >> ((i & 3) << 3)), turn, emv, kmv, ref kCnt, ref startPoint);
                    }
                }

                // 銀将
                for (int i = 0; i < 4; i++)
                {
                    if ((ban.data[((int)turn << 6) + ban.setGin] >> ((i & 3) << 3) & 0xFF) != 0xFF)
                    {
                        getEachMoveList(ref ban, (byte)(ban.data[((int)turn << 6) + ban.setGin] >> ((i & 3) << 3)), turn, emv, kmv, ref kCnt, ref startPoint);
                    }
                }

                // 飛車
                for (int i = 0; i < 2; i++)
                {
                    if ((ban.data[((int)turn << 6) + ban.setHi] >> ((i & 3) << 3) & 0xFF) != 0xFF)
                    {
                        getEachMoveList(ref ban, (byte)(ban.data[((int)turn << 6) + ban.setHi] >> ((i & 3) << 3)), turn, emv, kmv, ref kCnt, ref startPoint);
                    }
                }

                // 角行
                for (int i = 0; i < 2; i++)
                {
                    if ((ban.data[((int)turn << 6) + ban.setKa] >> ((i & 3) << 3) & 0xFF) != 0xFF)
                    {
                        getEachMoveList(ref ban, (byte)(ban.data[((int)turn << 6) + ban.setKa] >> ((i & 3) << 3)), turn, emv, kmv, ref kCnt, ref startPoint);
                    }
                }

                // 金将
                for (int i = 0; i < 4; i++)
                {
                    if ((ban.data[((int)turn << 6) + ban.setKin] >> ((i & 3) << 3) & 0xFF) != 0xFF)
                    {
                        getEachMoveList(ref ban, (byte)(ban.data[((int)turn << 6) + ban.setKin] >> ((i & 3) << 3)), turn, emv, kmv, ref kCnt, ref startPoint);
                    }
                }

                // 成駒
                for (int i = 0, j = 0; j < ban.data[((int)turn << 6) + ban.setNaNum] && i < 28; i++)
                {
                    if ((ban.data[((int)turn << 6) + ban.setNa + (i >> 2)] >> ((i & 3) << 3) & 0xFF) != 0xFF)
                    {
                        getEachMoveList(ref ban, (byte)(ban.data[((int)turn << 6) + ban.setNa + (i >> 2)] >> ((i & 3) << 3)), turn, emv, kmv, ref kCnt, ref startPoint);
                        j++;
                    }
                }

                // 駒打ち
                if (type < 3)
                {
                    for (int i = 1; i < 8; i++)
                    {
                        if (ban.data[((int)turn << 6) + ban.hand + i] > 0)
                        {
                            getEachMoveList(ref ban, (byte)(0x90 + i), turn, emv, kmv, ref kCnt, ref startPoint, type);
                        }
                    }
                }
            }

            return (kCnt, startPoint);
        }

        public unsafe struct emove
        {
            public fixed int pos[2];
            public fixed int val[2];
        }

        // 敵の次移動ポイントを計算
        void getEnemyMoveList(ref ban ban, int turn, out emove emv)
        {

            emv = new emove();
            return;
            //int cnt = 0;
            //unsafe {
            //    // 王将
            //    if ((ban.putOusyou[turn] != 0xFF) && (ban.moveable[pturn.aturn(turn) * 81 + ban.putOusyou[turn]] > 0)) {
            //        emv.pos[cnt] = ban.putOusyou[turn];
            //        emv.val[cnt++] = kVal[(int)ktype.Ousyou];
            //        if (cnt > 1) return;
            //    }
            //
            //    // 飛車
            //    for (int i = 0; i < 2; i++) {
            //        if ((ban.putHisya[turn * 2 + i] != 0xFF) && (ban.moveable[pturn.aturn(turn) * 81 + ban.putHisya[turn * 2 + i]] > 0)) {
            //            emv.pos[cnt] = ban.putHisya[turn * 2 + i];
            //            emv.val[cnt++] = kVal[(int)ktype.Hisya];
            //            if (cnt > 1) return;
            //        }
            //    }
            //
            //    // 角行
            //    for (int i = 0; i < 2; i++) {
            //        if ((ban.putKakugyou[(int)turn * 2 + i] != 0xFF) && (ban.moveable[pturn.aturn(turn) * 81 + ban.putKakugyou[turn * 2 + i]] > 0)) {
            //            emv.pos[cnt] = ban.putKakugyou[turn * 2 + i];
            //            emv.val[cnt++] = kVal[(int)ktype.Kakugyou];
            //            if (cnt > 1) return;
            //        }
            //    }
            //
            //    // 金将
            //    for (int i = 0; i < 4; i++) {
            //        if ((ban.putKinsyou[(int)turn * 4 + i] != 0xFF) && (ban.moveable[pturn.aturn(turn) * 81 + ban.putKinsyou[(int)turn * 4 + i]] > 0)) {
            //            emv.pos[cnt] = ban.putKinsyou[(int)turn * 4 + i];
            //            emv.val[cnt++] = kVal[(int)ktype.Kinsyou];
            //            if (cnt > 1) return;
            //        }
            //    }
            //
            //    // 銀将
            //    for (int i = 0; i < 4; i++) {
            //        if ((ban.putGinsyou[(int)turn * 4 + i] != 0xFF) && (ban.moveable[pturn.aturn(turn) * 81 + ban.putGinsyou[(int)turn * 4 + i]] > 0)) {
            //            emv.pos[cnt] = ban.putGinsyou[(int)turn * 4 + i];
            //            emv.val[cnt++] = kVal[(int)ktype.Ginsyou];
            //            if (cnt > 1) return;
            //        }
            //    }
            //
            //}


        }

        //public void getEachMoveListDepth(ref ban ban, int oPos, Pturn turn, kmove[] kmv, ref int kCnt, ref int startPoint) {
        //    unsafe {
        //        for (int i = 0; i < 9; i++) {
        //
        //            // 二歩は打てない
        //            if (((oPos % 9) == (int)ktype.Fuhyou) && (ban.putFuhyou[(int)turn * 9 + i] < 9)) {
        //                continue;
        //
        //            }
        //            for (int j = 0; j < 9; j++) {
        //                // 1段目には打てない
        //                if ((((oPos % 9) == (int)ktype.Fuhyou) || ((oPos % 9) == (int)ktype.Kyousha)) && (pturn.psX(turn, j) > 7)) {
        //                    continue;
        //                    // 2段目には打てない
        //                } else if (((oPos % 9) == (int)ktype.Keima) && (pturn.psX(turn, j) > 6)) {
        //                    continue;
        //                }
        //                // 駒があると打てない
        //                if (ban.onBoard[i * 9 + j] > 0) {
        //                    continue;
        //                }
        //
        //                kmv[startPoint + kCnt++].set(oPos, i * 9 + j, 0, false, turn);
        //            }
        //        }
        //    }
        //}

        //香車専用移動リスト作成
        public void getEachMoveListKyousya(ref ban ban, byte oPos, Pturn turn, int eVal, kmove[] kmv, ref int kCnt, ref int startPoint)
        {
            unsafe
            {
                for (int i = 1; i < 9; ++i)
                {
                    byte nPos = pturn.mv(turn, oPos, 0x00 + i);
                    if ((nPos > 0x90) || ((nPos & 0x0F) > 8)) return;
                    if ((ban.getOnBoardKtype(nPos) > ktype.None) || (pturn.psY(turn, nPos & 0x0F) > 5))
                    {
                        getEachMovePos(ref ban, oPos, i, turn, eVal, kmv, ref kCnt, ref startPoint);
                    }
                    if (ban.getOnBoardKtype(nPos) > ktype.None) return;
                }
            }
        }

        public void getEachMoveList(ref ban ban, int oPos, Pturn turn, emove emv, kmove[] kmv, ref int kCnt, ref int startPoint, int type = 0)
        {
            unsafe
            {
                int cnt = 0;
                if (emv.pos[0] == oPos) cnt = 1;

                if (oPos > 0x90)
                { // (oPos / 9) == 9 駒打ち
                    for (byte i = 0; i < 9; i++)
                    {

                        // 二歩は打てない
                        if (((oPos & 0x0F) == (int)ktype.Fuhyou) && (ban.data[((int)turn << 6) + ban.setFu + (i >> 2)] >> ((i & 3) << 3) & 0xFF) != 0xFF)
                        {
                            continue;
                        }
                        for (byte j = 0; j < 9; j++)
                        {
                            // 1段目には打てない
                            if ((((oPos & 0x0F) == (int)ktype.Fuhyou) || ((oPos & 0x0F) == (int)ktype.Kyousha)) && (pturn.psX(turn, j) > 7))
                            {
                                continue;
                                // 2段目には打てない
                            } else if (((oPos & 0x0F) == (int)ktype.Keima) && (pturn.psX(turn, j) > 6))
                            {
                                continue;
                            }
                            // 駒があると打てない
                            if (ban.getOnBoardKtype((i << 4) + j) > ktype.None)
                            {
                                continue;
                            }

                            int val = tw2acval.ptGet(ref ban, (ktype)(oPos & 0x0F), (byte)((i << 4) + j), turn);

                            // 歩飛角以外の駒で、移動先に敵味方の駒がない場合、価値を低くする
                            switch (oPos & 0x0F)
                            {
                                case (int)ktype.Kyousha:
                                    int kret = 0;
                                    for (int k = 1; k < 9; k++)
                                    {
                                        int ny = pturn.mvY(turn, j, k);
                                        if ((ny < 0) || (ny > 8)) break;
                                        if (ban.getOnBoardKtype((i << 4) + ny) > ktype.None)
                                        {
                                            kret = 1;
                                            break;
                                        }
                                    }
                                    if (kret == 0) val -= 500;
                                    break;

                                case (int)ktype.Keima:
                                    if ((chkMoveable(ref ban, (byte)((i << 4) + j), 0x12, turn) < 1) && (chkMoveable(ref ban, (byte)((i << 4) + j), -0x10 + 0x02, turn) < 1)) val -= 500;
                                    break;

                                case (int)ktype.Ginsyou:
                                    if ((chkMoveable(ref ban, (byte)((i << 4) + j), 0x10 + 0x01, turn) < 1) && (chkMoveable(ref ban, (byte)((i << 4) + j), 0x00 + 0x01, turn) < 1) &&
                                        (chkMoveable(ref ban, (byte)((i << 4) + j), -0x10 + 0x01, turn) < 1) && (chkMoveable(ref ban, (byte)((i << 4) + j), 0x10 - 0x01, turn) < 1) && (chkMoveable(ref ban, (byte)((i << 4) + j), -0x10 - 0x01, turn) < 1)) val -= 500;
                                    break;

                                case (int)ktype.Kinsyou:
                                    if ((chkMoveable(ref ban, (byte)((i << 4) + j), 0x10 + 0x01, turn) < 1) && (chkMoveable(ref ban, (byte)((i << 4) + j), 0x00 + 0x01, turn) < 1) && (chkMoveable(ref ban, (byte)((i << 4) + j), -0x10 + 0x01, turn) < 1) &&
                                         (chkMoveable(ref ban, (byte)((i << 4) + j), 0x10 + 0x00, turn) < 1) && (chkMoveable(ref ban, (byte)((i << 4) + j), -0x10 + 0x00, turn) < 1) && (chkMoveable(ref ban, (byte)((i << 4) + j), 0x00 - 0x10, turn) < 1)) val -= 500;
                                    break;

                                default:
                                    break;
                            }

                            if ((ban.data[(i << 4) + j] >> (8 + ((int)turn << 2)) & 0x0F) == 0)
                            {
                                //敵の効きのみある所には打たない
                                if (((oPos & 0x0F) != (int)ktype.Fuhyou) && ((ban.data[(i << 4) + j] >> (8 + ((int)pturn.aturn(turn) << 2)) & 0x0F) > 0))
                                {
                                    val -= 200;
                                }
                                val -= KomaValues.kpVal[oPos & 0x0F, 1];
                            } else
                            {
                                val -= KomaValues.kpVal[oPos & 0x0F, 0];
                            }

                            if ((pturn.psX(turn, j) < 7) && ((ban.data[(i << 4) + j] >> (8 + ((int)turn << 2)) & 0x0F) >= (ban.data[(i << 4) + j] >> (8 + (pturn.aturn((int)turn) << 2)) & 0x0F))
                                && (ban.getOnBoardPturn(pturn.mv(turn, (byte)((i << 4) + j), 0x01)) == pturn.aturn(turn)))
                            {
                                if ((ban.getOnBoardKtype(pturn.mv(turn, (byte)((i << 4) + j), 0x01)) == ktype.Kakugyou) || (ban.getOnBoardKtype(pturn.mv(turn, (byte)((i << 4) + j), 0x01)) == ktype.Keima))
                                {
                                    val += 200;
                                }
                            }

                            // リストに追加
                            if (-emv.val[0] + val > kmv[startPoint].val)
                            {
                                kmv[--startPoint].set((byte)oPos, (byte)((i << 4) + j), val, emv.val[0], false, turn);
                                kCnt++;
                            } else
                            {
                                kmv[startPoint + kCnt++].set((byte)oPos, (byte)((i << 4) + j), val, emv.val[0], false, turn);
                            }

                            //if (((ban.data[(i << 4) + j] & ((int)turn << 4) + 8) == 0)) {
                            //    // リストに追加
                            //    if (-emv.val[0] - 100 > kmv[startPoint].val) {
                            //        kmv[--startPoint].set((byte)oPos, (byte)((i << 4) + j), -100, emv.val[0], false, turn);
                            //        kCnt++;
                            //    } else {
                            //        kmv[startPoint + kCnt++].set((byte)oPos, (byte)((i << 4) + j), -100, emv.val[0], false, turn);
                            //    }
                            //} else {
                            //    // リストに追加
                            //    if (-emv.val[0] - 20 > kmv[startPoint].val) {
                            //        kmv[--startPoint].set((byte)oPos, (byte)((i << 4) + j), -20, emv.val[0], false, turn);
                            //        kCnt++;
                            //    } else {
                            //        kmv[startPoint + kCnt++].set((byte)oPos, (byte)((i << 4) + j), -20, emv.val[0], false, turn);
                            //    }
                            //}

                        }
                    }
                } else
                {  // 駒移動

                    switch (ban.getOnBoardKtype(oPos))
                    {
                        case ktype.Fuhyou:
                            getEachMovePos(ref ban, (byte)oPos, 0x00 + 0x01, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint);
                            break;

                        case ktype.Kyousha:
                            for (int i = 1; getEachMovePos(ref ban, (byte)oPos, 0x00 + i, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint) < 1; i++) ;
                            break;

                        case ktype.Keima:
                            getEachMovePos(ref ban, (byte)oPos, 0x10 + 0x02, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint);
                            getEachMovePos(ref ban, (byte)oPos, -0x10 + 0x02, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint);
                            break;

                        case ktype.Ginsyou:
                            getEachMovePos(ref ban, (byte)oPos, 0x10 + 0x01, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint);
                            getEachMovePos(ref ban, (byte)oPos, 0x00 + 0x01, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint);
                            getEachMovePos(ref ban, (byte)oPos, -0x10 + 0x01, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint);
                            getEachMovePos(ref ban, (byte)oPos, 0x10 - 0x01, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint);
                            getEachMovePos(ref ban, (byte)oPos, -0x10 - 0x01, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint);
                            break;

                        case ktype.Hisya:
                            for (int i = 1; getEachMovePos(ref ban, (byte)oPos, 0x00 + i, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint) < 1; i++) ;
                            for (int i = 1; getEachMovePos(ref ban, (byte)oPos, 0x00 - i, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint) < 1; i++) ;
                            for (int i = 1; getEachMovePos(ref ban, (byte)oPos, i << 4, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint) < 1; i++) ;
                            for (int i = 1; getEachMovePos(ref ban, (byte)oPos, -(i << 4), turn, emv.val[cnt], kmv, ref kCnt, ref startPoint) < 1; i++) ;
                            break;

                        case ktype.Kakugyou:
                            for (int i = 1; getEachMovePos(ref ban, (byte)oPos, (i << 4) + i, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint) < 1; i++) ;
                            for (int i = 1; getEachMovePos(ref ban, (byte)oPos, (i << 4) - i, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint) < 1; i++) ;
                            for (int i = 1; getEachMovePos(ref ban, (byte)oPos, -(i << 4) + i, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint) < 1; i++) ;
                            for (int i = 1; getEachMovePos(ref ban, (byte)oPos, -(i << 4) - i, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint) < 1; i++) ;
                            break;

                        case ktype.Kinsyou:
                        case ktype.Tokin:
                        case ktype.Narikyou:
                        case ktype.Narikei:
                        case ktype.Narigin:
                            getEachMovePos(ref ban, (byte)oPos, 0x10 + 0x01, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint);
                            getEachMovePos(ref ban, (byte)oPos, 0x00 + 0x01, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint);
                            getEachMovePos(ref ban, (byte)oPos, -0x10 + 0x01, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint);
                            getEachMovePos(ref ban, (byte)oPos, 0x10 + 0x00, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint);
                            getEachMovePos(ref ban, (byte)oPos, -0x10 + 0x00, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint);
                            getEachMovePos(ref ban, (byte)oPos, 0x00 - 0x01, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint);
                            break;

                        case ktype.Ousyou:
                            getEachMovePos(ref ban, (byte)oPos, 0x10 + 0x01, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint);
                            getEachMovePos(ref ban, (byte)oPos, 0x00 + 0x01, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint);
                            getEachMovePos(ref ban, (byte)oPos, -0x10 + 0x01, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint);
                            getEachMovePos(ref ban, (byte)oPos, 0x10 + 0x00, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint);
                            getEachMovePos(ref ban, (byte)oPos, -0x10 + 0x00, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint);
                            getEachMovePos(ref ban, (byte)oPos, 0x10 - 0x01, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint);
                            getEachMovePos(ref ban, (byte)oPos, 0x00 - 0x01, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint);
                            getEachMovePos(ref ban, (byte)oPos, -0x10 - 0x01, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint);
                            break;

                        case ktype.Ryuuou:
                            getEachMovePos(ref ban, (byte)oPos, 0x10 + 0x01, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint);
                            getEachMovePos(ref ban, (byte)oPos, -0x10 + 0x01, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint);
                            getEachMovePos(ref ban, (byte)oPos, 0x10 - 0x01, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint);
                            getEachMovePos(ref ban, (byte)oPos, -0x10 - 0x01, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint);
                            for (int i = 1; getEachMovePos(ref ban, (byte)oPos, 0x00 + i, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint) < 1; i++) ;
                            for (int i = 1; getEachMovePos(ref ban, (byte)oPos, 0x00 - i, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint) < 1; i++) ;
                            for (int i = 1; getEachMovePos(ref ban, (byte)oPos, i << 4, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint) < 1; i++) ;
                            for (int i = 1; getEachMovePos(ref ban, (byte)oPos, -(i << 4), turn, emv.val[cnt], kmv, ref kCnt, ref startPoint) < 1; i++) ;
                            break;

                        case ktype.Ryuuma:
                            getEachMovePos(ref ban, (byte)oPos, 0x00 + 0x01, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint);
                            getEachMovePos(ref ban, (byte)oPos, 0x10 + 0x00, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint);
                            getEachMovePos(ref ban, (byte)oPos, -0x10 + 0x00, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint);
                            getEachMovePos(ref ban, (byte)oPos, 0x00 - 0x01, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint);
                            for (int i = 1; getEachMovePos(ref ban, (byte)oPos, (i << 4) + i, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint) < 1; i++) ;
                            for (int i = 1; getEachMovePos(ref ban, (byte)oPos, (i << 4) - i, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint) < 1; i++) ;
                            for (int i = 1; getEachMovePos(ref ban, (byte)oPos, -(i << 4) + i, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint) < 1; i++) ;
                            for (int i = 1; getEachMovePos(ref ban, (byte)oPos, -(i << 4) - i, turn, emv.val[cnt], kmv, ref kCnt, ref startPoint) < 1; i++) ;
                            break;

                        default:
                            break;
                    }
                }
            }
        }

        /// <summary>
        /// 指定移動先への移動リスト登録
        /// </summary>
        /// <param name="ban"></param>
        /// <param name="oPos"></param>
        /// <param name="mPos"></param>
        /// <param name="turn"></param>
        /// <param name="eVal"></param>
        /// <param name="kmv"></param>
        /// <param name="kCnt"></param>
        /// <param name="startPoint"></param>
        /// <returns>移動可 0 / 移動可(敵駒取り) 1 / 移動不可(味方駒) 2 / 移動不可 3(範囲外)</returns>
        public int getEachMovePos(ref ban ban, byte oPos, int mPos, Pturn turn, int eVal, kmove[] kmv, ref int kCnt, ref int startPoint)
        {
            unsafe
            {
                int val;
                byte nPos = (byte)pturn.mv(turn, oPos, mPos);
                if ((nPos > 0x88) || ((nPos & 0xF) > 0x08)) return 3; // 範囲外(移動できない)
                int sval = tw2stval.get(ban.getOnBoardKtype(oPos), oPos, nPos, turn) + tw2acval.mvGet(ref ban, ban.getOnBoardKtype(oPos), oPos, nPos, turn) + ((int)ban.data[nPos] >> (((int)turn << 2) + 8) & 0x0F) - ((int)ban.data[nPos] >> ((pturn.aturn((int)turn) << 2) + 8) & 0x0F);
                //現在の敵の取得候補より価値が高い場合、自分が取得候補となる
                if (((ban.data[nPos] >> ((pturn.aturn((int)turn) << 2) + 8) & 0x0F) > 0) && (KomaValues.kVal[(int)ban.getOnBoardKtype(oPos)] > eVal))
                {
                    eVal = KomaValues.kVal[(int)ban.getOnBoardKtype(oPos)];
                }
                if (ban.getOnBoardKtype(nPos) > ktype.None)
                { //駒が存在
                    if (ban.getOnBoardPturn(nPos) != turn)
                    {
                        val = KomaValues.kVal[(int)ban.getOnBoardKtype(nPos)] + sval;
                        if ((((pturn.ps(turn, oPos) & 0x0F) > 5) || ((pturn.ps(turn, nPos) & 0x0F) > 5)) && ((int)ban.getOnBoardKtype(oPos) < 7))
                        {

                            // 不成(歩は対象外)
                            if ((ban.getOnBoardKtype((byte)oPos) == ktype.Ginsyou) || ((ban.getOnBoardKtype((byte)oPos) == ktype.Kyousha) && ((pturn.ps(turn, nPos) & 0x0F) < 8)) || ((ban.getOnBoardKtype((byte)oPos) == ktype.Keima) && ((pturn.ps(turn, nPos) & 0x0F) < 7)))
                            {
                                if (val - eVal >= kmv[startPoint].val - kmv[startPoint].aval)
                                {
                                    kmv[--startPoint].set(oPos, nPos, val, eVal, false, turn);
                                    kCnt++;
                                } else
                                {
                                    kmv[startPoint + kCnt++].set(oPos, nPos, val, eVal, false, turn);
                                }
                            }

                            // 成り
                            if (val + 250 - eVal >= kmv[startPoint].val - kmv[startPoint].aval)
                            {
                                kmv[--startPoint].set(oPos, nPos, val + 250, eVal, true, turn);
                                kCnt++;
                            } else
                            {
                                kmv[startPoint + kCnt++].set(oPos, nPos, val + 250, eVal, true, turn);
                            }

                        } else
                        {

                            if (val - eVal >= kmv[startPoint].val - kmv[startPoint].aval)
                            {
                                kmv[--startPoint].set(oPos, nPos, val, eVal, false, turn);
                                kCnt++;
                            } else
                            {
                                kmv[startPoint + kCnt++].set(oPos, nPos, val, eVal, false, turn);
                            }

                        }

                        return 1; // 敵の駒(取れる)
                    } else
                    {
                        return 2; // 味方の駒(取れない)
                    }

                } else
                { //駒がない
                    if ((((pturn.ps(turn, oPos) & 0x0F) > 5) || ((pturn.ps(turn, nPos) & 0x0F) > 5)) && ((int)ban.getOnBoardKtype(oPos) < 7))
                    {

                        // 不成(歩は対象外)
                        if ((ban.getOnBoardKtype(oPos) == ktype.Ginsyou) || ((ban.getOnBoardKtype((byte)oPos) == ktype.Kyousha) && ((pturn.ps(turn, nPos) & 0x0F) < 8)) || ((ban.getOnBoardKtype(oPos) == ktype.Keima) && ((pturn.ps(turn, nPos) & 0x0F) < 7)))
                        {
                            kmv[startPoint + kCnt++].set(oPos, nPos, sval, eVal, false, turn);
                        }
                        // 自分の効きが敵より多い
                        if ((ban.data[nPos] >> (((int)turn << 2) + 8) & 0x0F) > (ban.data[nPos] >> ((pturn.aturn((int)turn) << 2) + 8) & 0x0F))
                        {
                            kmv[startPoint + kCnt++].set(oPos, nPos, 250 + sval, eVal, true, turn); // 成りボーナス
                        } else
                        {
                            kmv[startPoint + kCnt++].set(oPos, nPos, sval, eVal, true, turn);
                        }
                    } else
                    {
                        if (sval - eVal >= kmv[startPoint].val - kmv[startPoint].aval)
                        {
                            kmv[--startPoint].set(oPos, nPos, sval, eVal, false, turn);
                            kCnt++;
                        } else
                        {
                            kmv[startPoint + kCnt++].set(oPos, nPos, sval, eVal, false, turn);
                        }
                    }
                    return 0; // 駒がない
                }
            }
        }

    }
}
