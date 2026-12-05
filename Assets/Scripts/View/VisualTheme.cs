// =============================================================
// 見た目の設定（画像・色）
//
// ・各欄に画像（Sprite）をドラッグすると、その画像が使われる。
// ・欄が空なら、プログラムで描いた仮の画像が使われる。
//
// 画像の決まり（企画書 12.2）
//   ・カードは「回転0 = 下の辺から道が入る向き」で描く。回転はプログラムが行う。
//   ・出入り口は各辺の 1/4 と 3/4 の位置。1本道はその両方をまとめた太さ、2本道は1か所ずつ。
//   ・正方形で、背景は透明でも不透明でもよい。大きさは自由（自動で1マスに合わせる）。
//   ・ゴール前で伸び縮みするカードを崩れずに見せたいときは、
//     Sprite Editor で Border（9スライスの枠）を設定する。設定がなければ全体を引き伸ばす。
// =============================================================
using Sugoroku.Core;
using UnityEngine;

namespace Sugoroku.View
{
    [CreateAssetMenu(menuName = "凄六/見た目の設定", fileName = "VisualTheme")]
    public sealed class VisualTheme : ScriptableObject
    {
        [Header("カード（空なら仮の画像）")]
        public Sprite straight;
        public Sprite curve;
        public Sprite doubleStraight;
        public Sprite doubleCurve;
        public Sprite cross;

        [Header("盤面（空なら仮の画像）")]
        [Tooltip("スタート。プレイヤーの色で塗られるので、白っぽい画像がおすすめ")]
        public Sprite start;
        public Sprite goal;
        public Sprite star;
        [Tooltip("盤面の背景に敷き詰める1マス分の画像")]
        public Sprite gridTile;

        [Header("駒・印（空なら仮の画像）")]
        [Tooltip("駒。プレイヤーの色で塗られるので、白っぽい画像がおすすめ")]
        public Sprite piece;
        [Tooltip("伸ばせる先端や、分岐の選択肢に出す印")]
        public Sprite marker;

        [Header("色")]
        public Color backgroundColor = new Color(0.16f, 0.34f, 0.22f);
        public Color[] playerColors =
        {
            new Color(0.9f, 0.25f, 0.25f),
            new Color(0.25f, 0.5f, 0.95f),
            new Color(0.25f, 0.8f, 0.35f),
            new Color(0.85f, 0.45f, 0.95f),
        };
        public Color placeableColor = new Color(0.5f, 1f, 0.5f, 0.75f);
        public Color notPlaceableColor = new Color(1f, 0.35f, 0.35f, 0.6f);

        [Header("駒の動き")]
        [Tooltip("1マス進むのにかける秒数")]
        public float pieceStepSeconds = 0.2f;

        public Sprite CardSprite(CardType type)
        {
            Sprite s;
            switch (type)
            {
                case CardType.Straight: s = straight; break;
                case CardType.Curve: s = curve; break;
                case CardType.DoubleStraight: s = doubleStraight; break;
                case CardType.DoubleCurve: s = doubleCurve; break;
                default: s = cross; break;
            }
            return s != null ? s : PlaceholderArt.Card(type);
        }

        public Sprite StartSprite => start != null ? start : PlaceholderArt.Start();
        public Sprite GoalSprite => goal != null ? goal : PlaceholderArt.Goal();
        public Sprite StarSprite => star != null ? star : PlaceholderArt.Star();
        public Sprite GridTileSprite => gridTile != null ? gridTile : PlaceholderArt.GridTile();
        public Sprite PieceSprite => piece != null ? piece : PlaceholderArt.Piece();
        public Sprite MarkerSprite => marker != null ? marker : PlaceholderArt.Marker();

        public Color PlayerColor(int player) =>
            playerColors != null && playerColors.Length > 0 ? playerColors[player % playerColors.Length] : Color.white;
    }
}
