// =============================================================
// ゲームの設定値（調整用の数字はすべてここに集める）
//
// 後で Unity 側に ScriptableObject を用意し、Inspector から編集した値を
// この GameConfig に詰めて Game に渡す想定（企画書 12.3）。
// [仮] の値は企画でまだ決まっていないもの。
// =============================================================
using System;
using System.Collections.Generic;

namespace Sugoroku.Core
{
    [Serializable]
    public sealed class GameConfig
    {
        /// <summary>[仮] スタートからゴールまでの距離（半マス単位のマンハッタン距離）。20 = 10マス。</summary>
        public int GoalDistance = 20;

        /// <summary>[仮] スタートどうしの横の間隔（半マス単位、偶数）。6 = 3マス。</summary>
        public int StartSpacing = 6;

        /// <summary>最初の手札（企画書 6.1）。</summary>
        public List<CardType> InitialHand = new List<CardType> { CardType.Curve, CardType.Curve, CardType.Straight };

        /// <summary>引くカードの確率。</summary>
        public DrawTable Draw = new DrawTable();

        /// <summary>[仮] ★の位置。ゴールの位置を (0,0) とした半マス座標。</summary>
        public List<Int2> Stars = new List<Int2> { new Int2(-6, -8), new Int2(6, -8), new Int2(0, -6) };

        /// <summary>[仮] ★を取ったときにもらえるカード（ルーレットの中身は未定）。</summary>
        public CardType StarReward = CardType.Cross;

        /// <summary>サイコロの最大の目（1〜この値）。</summary>
        public int DiceMax = 6;

        /// <summary>[仮] 道が完成した人は、作成フェーズの残りの手番を飛ばす。</summary>
        public bool SkipCompletedPlayers = true;

        /// <summary>
        /// プレイヤー人数に合わせてスタートの位置を決める（ゴールが (0,0)）。
        /// 全員のゴールまでの距離が同じになるように、ゴールの下側に斜めに並べる（企画書 4章）。
        /// </summary>
        public List<Int2> StartOrigins(int playerCount)
        {
            var result = new List<Int2>();
            int half = StartSpacing / 2;
            for (int i = 0; i < playerCount; i++)
            {
                int x = (2 * i - (playerCount - 1)) * half;
                int y = -(GoalDistance - Math.Abs(x));
                result.Add(new Int2(x, y));
            }
            return result;
        }
    }
}
