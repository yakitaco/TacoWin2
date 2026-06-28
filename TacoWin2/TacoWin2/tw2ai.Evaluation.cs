using System;
using TacoWin2_BanInfo;
using TacoWin2_SMV;

namespace TacoWin2
{
    partial class tw2ai
    {
        /// <summary>
        /// 指定移動先(mPos)に移動できるかチェック
        /// </summary>
        /// <param name="ban">盤情報</param>
        /// <param name="oPos">現在位置[絶対位置]</param>
        /// <param name="mPos">移動先[自分中心]</param>
        /// <param name="turn">手番</param>
        /// <returns>-1:範囲外/0:駒なし/1:敵駒/2:味方駒</returns>
        public int chkMoveable(ref ban ban, uint oPos, int mPos, Pturn turn)
        {
            unsafe
            {
                byte nPos = (byte)pturn.mv(turn, (byte)oPos, mPos);
                if ((nPos > 0x88) || ((nPos & 0xF) > 0x08)) return -1; // 範囲外(移動できない)
                if (ban.getOnBoardKtype(nPos) > ktype.None)
                {
                    if (ban.getOnBoardPturn(nPos) != turn)
                    {
                        return 1; // 敵の駒(取れる)
                    } else
                    {
                        return 2; // 味方の駒(移動できない)
                    }
                }
            }
            return 0; // 駒がない(移動可能)
        }

        public int chkScore(ref ban ban, Pturn turn)
        {
            unsafe
            {
                int score = 0;

                /* 先手 盤上駒 */
                byte aOuPos = (byte)(ban.data[((int)Pturn.Gote << 6) + ban.setOu] & 0xFF);
                byte nPos;

                // 歩兵
                for (int i = 0; i < 9; i++)
                {
                    if ((ban.data[((int)Pturn.Sente << 6) + ban.setFu + (i >> 2)] >> ((i & 3) << 3) & 0xFF) != 0xFF)
                    {
                        score += KomaValues.kVal[(int)ktype.Fuhyou] + (int)(ban.data[((int)Pturn.Sente << 6) + ban.setFu + (i >> 2)] >> ((i & 3) << 3) & 0x0F);
                    }
                }

                // 香車
                for (int i = 0; i < 4; i++)
                {
                    if ((ban.data[((int)Pturn.Sente << 6) + ban.setKyo] >> ((i & 3) << 3) & 0xFF) != 0xFF)
                    {
                        nPos = (byte)(ban.data[((int)Pturn.Sente << 6) + ban.setKyo] >> ((i & 3) << 3) & 0xFF);
                        score += KomaValues.kVal[(int)ktype.Kyousha] - ((Math.Abs(pturn.dx(turn, aOuPos, nPos)) + Math.Abs(pturn.dy(turn, aOuPos, nPos))) << 2);
                    }
                }

                // 桂馬
                for (int i = 0; i < 4; i++)
                {
                    if ((ban.data[((int)Pturn.Sente << 6) + ban.setKei] >> ((i & 3) << 3) & 0xFF) != 0xFF)
                    {
                        nPos = (byte)(ban.data[((int)Pturn.Sente << 6) + ban.setKei] >> ((i & 3) << 3) & 0xFF);
                        score += KomaValues.kVal[(int)ktype.Keima] - ((Math.Abs(pturn.dx(turn, aOuPos, nPos)) + Math.Abs(pturn.dy(turn, aOuPos, nPos))) << 2);
                    }
                }

                // 銀将
                for (int i = 0; i < 4; i++)
                {
                    if ((ban.data[((int)Pturn.Sente << 6) + ban.setGin] >> ((i & 3) << 3) & 0xFF) != 0xFF)
                    {
                        nPos = (byte)(ban.data[((int)Pturn.Sente << 6) + ban.setGin] >> ((i & 3) << 3) & 0xFF);
                        score += KomaValues.kVal[(int)ktype.Ginsyou] - ((Math.Abs(pturn.dx(turn, aOuPos, nPos)) + Math.Abs(pturn.dy(turn, aOuPos, nPos))) << 2);
                    }
                }

                // 飛車
                for (int i = 0; i < 2; i++)
                {
                    if ((ban.data[((int)Pturn.Sente << 6) + ban.setHi] >> ((i & 3) << 3) & 0xFF) != 0xFF)
                    {
                        nPos = (byte)(ban.data[((int)Pturn.Sente << 6) + ban.setHi] >> ((i & 3) << 3) & 0xFF);
                        score += KomaValues.kVal[(int)ban.getOnBoardKtype(nPos)] - ((Math.Abs(pturn.dx(turn, aOuPos, nPos)) + Math.Abs(pturn.dy(turn, aOuPos, nPos))) << 3);
                    }
                }

                // 角行
                for (int i = 0; i < 2; i++)
                {
                    if ((ban.data[((int)Pturn.Sente << 6) + ban.setKa] >> ((i & 3) << 3) & 0xFF) != 0xFF)
                    {
                        nPos = (byte)(ban.data[((int)Pturn.Sente << 6) + ban.setKa] >> ((i & 3) << 3) & 0xFF);
                        score += KomaValues.kVal[(int)ban.getOnBoardKtype(nPos)] - ((Math.Abs(pturn.dx(turn, aOuPos, nPos)) + Math.Abs(pturn.dy(turn, aOuPos, nPos))) << 3);
                    }
                }

                // 金将
                for (int i = 0; i < 4; i++)
                {
                    if ((ban.data[((int)Pturn.Sente << 6) + ban.setKin] >> ((i & 3) << 3) & 0xFF) != 0xFF)
                    {
                        score += KomaValues.kVal[(int)ktype.Kinsyou];
                    }
                }

                // 成駒
                for (int i = 0, j = 0; j < ban.data[((int)turn << 6) + ban.setNaNum] && i < 28; i++)
                {
                    if ((ban.data[((int)Pturn.Sente << 6) + ban.setNa + (i >> 2)] >> ((i & 3) << 3) & 0xFF) != 0xFF)
                    {
                        nPos = (byte)(ban.data[((int)Pturn.Sente << 6) + ban.setNa] >> ((i & 3) << 3) & 0xFF);
                        score += KomaValues.kVal[(int)ban.getOnBoardKtype(nPos)] - ((Math.Abs(pturn.dx(turn, aOuPos, nPos)) + Math.Abs(pturn.dy(turn, aOuPos, nPos))) << 3);
                        j++;
                    }
                }

                /* 先手 持ち駒 */
                for (int i = 1; i < 8; i++)
                {
                    if (ban.data[((int)Pturn.Sente << 6) + ban.hand + i] > 0)
                    {
                        score += KomaValues.mScore[i, 0] + (int)(ban.data[((int)Pturn.Sente << 6) + ban.hand + i] - 1) * KomaValues.mScore[i, 1];
                    }
                }

                /* 後手 盤上駒 */
                aOuPos = (byte)(ban.data[((int)Pturn.Sente << 6) + ban.setOu] & 0xFF);

                // 歩兵
                for (int i = 0; i < 9; i++)
                {
                    if ((ban.data[((int)Pturn.Gote << 6) + ban.setFu + (i >> 2)] >> ((i & 3) << 3) & 0xFF) != 0xFF)
                    {
                        score -= KomaValues.kVal[(int)ktype.Fuhyou];
                    }
                }

                // 香車
                for (int i = 0; i < 4; i++)
                {
                    if ((ban.data[((int)Pturn.Gote << 6) + ban.setKyo] >> ((i & 3) << 3) & 0xFF) != 0xFF)
                    {
                        nPos = (byte)(ban.data[((int)Pturn.Gote << 6) + ban.setKyo] >> ((i & 3) << 3) & 0xFF);
                        score -= KomaValues.kVal[(int)ktype.Kyousha] - ((Math.Abs(pturn.dx(turn, aOuPos, nPos)) + Math.Abs(pturn.dy(turn, aOuPos, nPos))) << 2);
                    }
                }

                // 桂馬
                for (int i = 0; i < 4; i++)
                {
                    if ((ban.data[((int)Pturn.Gote << 6) + ban.setKei] >> ((i & 3) << 3) & 0xFF) != 0xFF)
                    {
                        nPos = (byte)(ban.data[((int)Pturn.Gote << 6) + ban.setKei] >> ((i & 3) << 3) & 0xFF);
                        score -= KomaValues.kVal[(int)ktype.Keima] - ((Math.Abs(pturn.dx(turn, aOuPos, nPos)) + Math.Abs(pturn.dy(turn, aOuPos, nPos))) << 2);
                    }
                }

                // 銀将
                for (int i = 0; i < 4; i++)
                {
                    if ((ban.data[((int)Pturn.Gote << 6) + ban.setGin] >> ((i & 3) << 3) & 0xFF) != 0xFF)
                    {
                        nPos = (byte)(ban.data[((int)Pturn.Gote << 6) + ban.setGin] >> ((i & 3) << 3) & 0xFF);
                        score -= KomaValues.kVal[(int)ktype.Ginsyou] - ((Math.Abs(pturn.dx(turn, aOuPos, nPos)) + Math.Abs(pturn.dy(turn, aOuPos, nPos))) << 2);
                    }
                }

                // 飛車
                for (int i = 0; i < 2; i++)
                {
                    if ((ban.data[((int)Pturn.Gote << 6) + ban.setHi] >> ((i & 3) << 3) & 0xFF) != 0xFF)
                    {
                        nPos = (byte)(ban.data[((int)Pturn.Gote << 6) + ban.setHi] >> ((i & 3) << 3) & 0xFF);
                        score -= KomaValues.kVal[(int)ban.getOnBoardKtype(nPos)] - ((Math.Abs(pturn.dx(turn, aOuPos, nPos)) + Math.Abs(pturn.dy(turn, aOuPos, nPos))) << 3);
                    }
                }

                // 角行
                for (int i = 0; i < 2; i++)
                {
                    if ((ban.data[((int)Pturn.Gote << 6) + ban.setKa] >> ((i & 3) << 3) & 0xFF) != 0xFF)
                    {
                        nPos = (byte)(ban.data[((int)Pturn.Gote << 6) + ban.setKa] >> ((i & 3) << 3) & 0xFF);
                        score -= KomaValues.kVal[(int)ban.getOnBoardKtype(nPos)] - ((Math.Abs(pturn.dx(turn, aOuPos, nPos)) + Math.Abs(pturn.dy(turn, aOuPos, nPos))) << 3);
                    }
                }

                // 金将
                for (int i = 0; i < 4; i++)
                {
                    if ((ban.data[((int)Pturn.Gote << 6) + ban.setKin] >> ((i & 3) << 3) & 0xFF) != 0xFF)
                    {
                        score -= KomaValues.kVal[(int)ktype.Kinsyou];
                    }
                }

                // 成駒
                for (int i = 0, j = 0; j < ban.data[((int)turn << 6) + ban.setNaNum] && i < 28; i++)
                {
                    if ((ban.data[((int)Pturn.Gote << 6) + ban.setNa + (i >> 2)] >> ((i & 3) << 3) & 0xFF) != 0xFF)
                    {
                        nPos = (byte)(ban.data[((int)Pturn.Gote << 6) + ban.setNa] >> ((i & 3) << 3) & 0xFF);
                        score -= KomaValues.kVal[(int)ban.getOnBoardKtype(nPos)] - ((Math.Abs(pturn.dx(turn, aOuPos, nPos)) + Math.Abs(pturn.dy(turn, aOuPos, nPos))) << 3);
                        j++;
                    }
                }

                /* 後手 持ち駒 */
                for (int i = 1; i < 8; i++)
                {
                    if (ban.data[((int)Pturn.Gote << 6) + ban.hand + i] > 0)
                    {
                        score -= KomaValues.mScore[i, 0] + (int)(ban.data[((int)Pturn.Gote << 6) + ban.hand + i] - 1) * KomaValues.mScore[i, 1];
                    }
                }

                if (turn == Pturn.Sente)
                {
                    return score >> 1;
                } else
                {
                    return -score >> 1;
                }
            }
        }
    }
}
