// =============================================================
// ゲームの調整用の数字（Inspector で編集する）
//
// ここで変えた値が、ゲーム開始時にルール側（GameConfig）へ渡される（企画書 12.3）。
// =============================================================
using System.Collections.Generic;
using Sugoroku.Core;
using UnityEngine;

namespace Sugoroku.View
{
    [CreateAssetMenu(menuName = "凄六/ゲームの設定", fileName = "GameSettings")]
    public sealed class GameSettingsAsset : ScriptableObject
    {
        [Header("盤面（単位は半マス。2 = 1マス）")]
        [Tooltip("[仮] スタートからゴールまでの距離")]
        public int goalDistance = 20;
        [Tooltip("[仮] スタートどうしの横の間隔（偶数）")]
        public int startSpacing = 6;
        [Tooltip("[仮] ★の位置。ゴールを (0,0) とした半マス座標")]
        public List<Vector2Int> stars = new List<Vector2Int> { new Vector2Int(-6, -8), new Vector2Int(6, -8), new Vector2Int(0, -6) };

        [Header("カード")]
        public List<CardType> initialHand = new List<CardType> { CardType.Curve, CardType.Curve, CardType.Straight };
        [Tooltip("[仮] ★を取ったときにもらえるカード")]
        public CardType starReward = CardType.Cross;

        [Header("引くカードの確率（企画書 5.4）")]
        [Range(0, 1)] public float sameGroup = 0.75f;
        [Range(0, 1)] public float otherGroup = 0.20f;
        [Range(0, 1)] public float cross = 0.05f;
        [Tooltip("各グループの中で2本道が出る割合")]
        [Range(0, 1)] public float doubleRatio = 0.25f;

        [Header("そのほか")]
        public int diceMax = 6;
        [Tooltip("[仮] 道が完成した人は、作成フェーズの残りの手番を飛ばす")]
        public bool skipCompletedPlayers = true;

        public GameConfig ToConfig()
        {
            var c = new GameConfig
            {
                GoalDistance = goalDistance,
                StartSpacing = startSpacing,
                InitialHand = new List<CardType>(initialHand),
                StarReward = starReward,
                DiceMax = diceMax,
                SkipCompletedPlayers = skipCompletedPlayers,
                Draw = new DrawTable { SameGroup = sameGroup, OtherGroup = otherGroup, Cross = cross, DoubleRatio = doubleRatio },
                Stars = new List<Int2>(),
            };
            foreach (var s in stars) c.Stars.Add(new Int2(s.x, s.y));
            return c;
        }
    }
}
