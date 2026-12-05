// =============================================================
// カードを置いたあとに引く1枚の確率（企画書 5.4）
//
//   同じグループ 75% / もう一方のグループ 20% / X字 5%
//   各グループの中では 2本道 25%、1本道 75%
//   X字を置いたあと（またはパスで引くとき）は、通常の4種類に均等＋X字
//
// 数字は GameConfig 経由で変えられる。合計が1でなくても、比率として扱う。
// =============================================================
using System;
using System.Collections.Generic;

namespace Sugoroku.Core
{
    [Serializable]
    public sealed class DrawTable
    {
        /// <summary>置いたカードと同じグループが出る割合。</summary>
        public float SameGroup = 0.75f;
        /// <summary>もう一方のグループが出る割合。</summary>
        public float OtherGroup = 0.20f;
        /// <summary>X字（2本道のクロス）が出る割合。</summary>
        public float Cross = 0.05f;
        /// <summary>各グループの中で2本道が出る割合。</summary>
        public float DoubleRatio = 0.25f;

        /// <summary>
        /// 各カードが出る確率（合計1）。placed は今置いたカード。null ならパスで引く場合。
        /// </summary>
        public Dictionary<CardType, double> Probabilities(CardType? placed)
        {
            var w = new Dictionary<CardType, double>();
            foreach (var t in CardTypeUtil.All) w[t] = 0;

            var group = placed.HasValue ? placed.Value.Group() : CardGroup.None;
            if (group == CardGroup.None)
            {
                double each = (SameGroup + OtherGroup) / 4.0;
                w[CardType.Straight] = w[CardType.Curve] = w[CardType.DoubleStraight] = w[CardType.DoubleCurve] = each;
            }
            else
            {
                var other = group == CardGroup.Curve ? CardGroup.Straight : CardGroup.Curve;
                AddGroup(w, group, SameGroup);
                AddGroup(w, other, OtherGroup);
            }
            w[CardType.Cross] = Cross;

            double total = 0;
            foreach (var v in w.Values) total += v;
            var result = new Dictionary<CardType, double>();
            foreach (var kv in w) result[kv.Key] = total > 0 ? kv.Value / total : 0;
            return result;
        }

        private void AddGroup(Dictionary<CardType, double> w, CardGroup g, double share)
        {
            var single = g == CardGroup.Curve ? CardType.Curve : CardType.Straight;
            var dbl = g == CardGroup.Curve ? CardType.DoubleCurve : CardType.DoubleStraight;
            w[single] += share * (1 - DoubleRatio);
            w[dbl] += share * DoubleRatio;
        }

        public CardType Draw(CardType? placed, Random rng)
        {
            var probs = Probabilities(placed);
            double r = rng.NextDouble();
            double acc = 0;
            foreach (var t in CardTypeUtil.All)
            {
                acc += probs[t];
                if (r < acc) return t;
            }
            return CardTypeUtil.All[CardTypeUtil.All.Length - 1];
        }
    }
}
