// =============================================================
// 盤面の表示
//
// ルール側（Board）の状態を、SpriteRenderer で画面に並べるだけのクラス。
// 座標：半マス1つ = 0.5 ユニット、カード1枚（1マス）= 1 ユニット。
// =============================================================
using System.Collections.Generic;
using Sugoroku.Core;
using UnityEngine;

namespace Sugoroku.View
{
    public sealed class BoardView : MonoBehaviour
    {
        public VisualTheme theme;

        [Header("重なり順（大きいほど手前）")]
        public int gridOrder = -10;
        public int cardOrder = 0;
        public int starOrder = 5;
        public int ghostOrder = 10;
        public int markerOrder = 15;
        public int pieceOrder = 20;

        [Tooltip("カメラがこれより引いたら背景のマス目を消す（描く量が増えすぎないように）")]
        public float gridHideSize = 25f;

        private Game _game;
        private Transform _root;
        private SpriteRenderer _grid;
        private float _gridTile = 1f;
        private SpriteRenderer _ghost;
        private readonly Dictionary<Int2, GameObject> _stars = new Dictionary<Int2, GameObject>();
        private readonly List<Transform> _pieces = new List<Transform>();
        private readonly List<SpriteRenderer> _markers = new List<SpriteRenderer>();

        public const float HalfCell = 0.5f;

        // ---------- 座標の変換 ----------

        /// <summary>カードの位置（左下の半マス）→ カードの中心のワールド座標。</summary>
        public static Vector3 OriginToCenter(Int2 origin) => new Vector3(origin.X * HalfCell + HalfCell, origin.Y * HalfCell + HalfCell, 0);

        /// <summary>ワールド座標 → その点を中心にカードを置くときの位置（左下の半マス）。</summary>
        public static Int2 WorldToOrigin(Vector3 world) =>
            new Int2(Mathf.RoundToInt(world.x / HalfCell - 1), Mathf.RoundToInt(world.y / HalfCell - 1));

        private static Vector2 CellCenter(Int2 c) => new Vector2(c.X * HalfCell + HalfCell / 2, c.Y * HalfCell + HalfCell / 2);
        private static Vector2 DirVec(Dir d) { var v = d.ToVec(); return new Vector2(v.X, v.Y); }

        /// <summary>出入り口の位置（辺の真ん中）。</summary>
        public static Vector3 SegmentPoint(Segment s) => CellCenter(s.Cell) + DirVec(s.Dir) * (HalfCell / 2);

        private static Vector2 EndPoint(RoadEnd end)
        {
            var sum = Vector2.zero;
            foreach (var s in end.Segments) sum += (Vector2)SegmentPoint(s);
            return sum / end.Segments.Length;
        }

        /// <summary>道（またはスタート）の上で駒を置く位置。</summary>
        public Vector3 NodePosition(Node node)
        {
            if (node.Kind == NodeKind.Start)
                return OriginToCenter(_game.Board.StartOrigins[node.StartOwner]);

            var a = EndPoint(node.Ends[0]);
            var b = EndPoint(node.Ends[1]);
            var da = -DirVec(node.Ends[0].Dir);
            var db = -DirVec(node.Ends[1].Dir);
            float den = da.x * db.y - da.y * db.x;
            Vector2 control;
            if (Mathf.Abs(den) < 1e-5f) control = (a + b) * 0.5f;
            else
            {
                var w = b - a;
                control = a + da * ((w.x * db.y - w.y * db.x) / den);
            }
            return 0.25f * a + 0.5f * control + 0.25f * b;
        }

        public Vector3 GoalPosition => OriginToCenter(_game.Board.GoalOrigin);

        // ---------- 作り直し ----------

        public void Init(Game game)
        {
            _game = game;
            if (_root != null) Destroy(_root.gameObject);
            _root = new GameObject("BoardContent").transform;
            _root.SetParent(transform, false);
            _stars.Clear();
            _pieces.Clear();
            _markers.Clear();

            // 背景のマス目。カメラに映っている範囲だけ並べる（LateUpdate で追いかける）
            _grid = MakeSprite("Grid", theme.GridTileSprite, Vector3.zero, 1f, gridOrder, Color.white);
            _grid.drawMode = SpriteDrawMode.Tiled;
            _gridTile = theme.GridTileSprite.bounds.size.x;
            _grid.transform.localScale = Vector3.one / _gridTile;

            var board = game.Board;
            MakeSprite("Goal", theme.GoalSprite, OriginToCenter(board.GoalOrigin), 1f, cardOrder, Color.white);
            for (int p = 0; p < board.StartOrigins.Count; p++)
                MakeSprite($"Start{p + 1}", theme.StartSprite, OriginToCenter(board.StartOrigins[p]), 1f, cardOrder, theme.PlayerColor(p));

            foreach (var s in board.Stars)
            {
                var pos = (Vector3)CellCenter(s);
                _stars[s] = MakeSprite("Star", theme.StarSprite, pos, 0.5f, starOrder, Color.white).gameObject;
            }

            foreach (var c in board.Cards) AddCard(c);

            for (int p = 0; p < game.Players.Count; p++)
            {
                var piece = MakeSprite($"Piece{p + 1}", theme.PieceSprite, Vector3.zero, 0.32f, pieceOrder + p, theme.PlayerColor(p));
                _pieces.Add(piece.transform);
                piece.transform.position = PieceSlot(p, NodePosition(board.GetNode(board.StartNodeIds[p])));
                piece.gameObject.SetActive(false); // すごろくフェーズで出す
            }

            _ghost = MakeSprite("Ghost", theme.CardSprite(CardType.Straight), Vector3.zero, 1f, ghostOrder, Color.white);
            _ghost.gameObject.SetActive(false);
        }

        public void AddCard(PlacedCard card)
        {
            var sr = MakeSprite($"Card{card.Id}_{card.Type}", theme.CardSprite(card.Type), Vector3.zero, 1f, cardOrder, Color.white);
            Fit(sr, card.Origin, card.Rotation, card.StretchCells);
        }

        /// <summary>カードの画像を、回転と伸び縮み（ゴール前の長さ調節）に合わせて置く。</summary>
        private static void Fit(SpriteRenderer sr, Int2 origin, int rotation, List<Int2> stretch)
        {
            int minX = origin.X, minY = origin.Y, maxX = origin.X + 1, maxY = origin.Y + 1;
            if (stretch != null)
                foreach (var c in stretch)
                {
                    minX = Mathf.Min(minX, c.X); minY = Mathf.Min(minY, c.Y);
                    maxX = Mathf.Max(maxX, c.X); maxY = Mathf.Max(maxY, c.Y);
                }
            float worldW = (maxX - minX + 1) * HalfCell;
            float worldH = (maxY - minY + 1) * HalfCell;
            var center = new Vector3(minX * HalfCell + worldW / 2, minY * HalfCell + worldH / 2, 0);

            // 画像は回転0の向きで描かれているので、回転が奇数なら縦横を入れ替える
            bool odd = rotation % 2 == 1;
            float localW = odd ? worldH : worldW;
            float localH = odd ? worldW : worldH;

            var t = sr.transform;
            t.position = center;
            t.rotation = Quaternion.Euler(0, 0, rotation * 90f);

            var size = sr.sprite.bounds.size;
            if (sr.sprite.border != Vector4.zero)
            {
                // 9スライス：枠の太さを保ったまま伸ばす
                sr.drawMode = SpriteDrawMode.Sliced;
                t.localScale = new Vector3(1f / size.x, 1f / size.y, 1f);
                sr.size = new Vector2(localW * size.x, localH * size.y);
            }
            else
            {
                sr.drawMode = SpriteDrawMode.Simple;
                t.localScale = new Vector3(localW / size.x, localH / size.y, 1f);
            }
        }

        public void RemoveStar(Int2 cell)
        {
            if (_stars.TryGetValue(cell, out var go))
            {
                Destroy(go);
                _stars.Remove(cell);
            }
        }

        // ---------- 置く前のプレビュー ----------

        public void ShowGhost(CardType type, int rotation, Int2 origin, bool placeable)
        {
            _ghost.sprite = theme.CardSprite(type);
            Fit(_ghost, origin, rotation, null);
            _ghost.color = placeable ? theme.placeableColor : theme.notPlaceableColor;
            _ghost.gameObject.SetActive(true);
        }

        public void HideGhost()
        {
            if (_ghost != null) _ghost.gameObject.SetActive(false);
        }

        // ---------- 印 ----------

        public void ShowMarkers(IList<Vector3> positions, Color color, float size)
        {
            while (_markers.Count < positions.Count)
                _markers.Add(MakeSprite("Marker", theme.MarkerSprite, Vector3.zero, size, markerOrder, color));
            for (int i = 0; i < _markers.Count; i++)
            {
                bool on = i < positions.Count;
                _markers[i].gameObject.SetActive(on);
                if (!on) continue;
                _markers[i].transform.position = positions[i];
                _markers[i].color = color;
                var s = _markers[i].sprite.bounds.size.x;
                _markers[i].transform.localScale = Vector3.one * (size / s);
            }
        }

        public void HideMarkers() => ShowMarkers(new List<Vector3>(), Color.white, 0.3f);

        // ---------- 駒 ----------

        public void ShowPieces(bool on)
        {
            foreach (var p in _pieces) p.gameObject.SetActive(on);
        }

        public Transform Piece(int player) => _pieces[player];

        /// <summary>同じ場所に複数の駒がいても重ならないように、少しずらす。</summary>
        public Vector3 PieceSlot(int player, Vector3 basePos)
        {
            var offsets = new[] { new Vector3(-0.12f, 0.12f), new Vector3(0.12f, 0.12f), new Vector3(-0.12f, -0.12f), new Vector3(0.12f, -0.12f) };
            return basePos + offsets[player % offsets.Length];
        }

        private void LateUpdate()
        {
            var cam = Camera.main;
            if (_grid == null || cam == null) return;
            float h = cam.orthographicSize;
            bool show = h <= gridHideSize;
            _grid.gameObject.SetActive(show);
            if (!show) return;
            // 映っている範囲＋1マスの余白。1マス単位にそろえて、マス目がずれないようにする
            float w = h * cam.aspect;
            var p = cam.transform.position;
            _grid.transform.position = new Vector3(Mathf.Round(p.x), Mathf.Round(p.y), 0);
            // 枚数を偶数にすると、マス目の線が整数の座標（カードの境目）に来る
            _grid.size = new Vector2(Mathf.Ceil(w) * 2 + 4, Mathf.Ceil(h) * 2 + 4) * _gridTile;
        }

        // ---------- 範囲 ----------

        /// <summary>置かれているもの全体が入る範囲（全体表示に使う）。</summary>
        public Bounds ContentBounds()
        {
            _game.Board.GetBounds(out var min, out var max);
            var a = new Vector3(min.X * HalfCell, min.Y * HalfCell);
            var b = new Vector3((max.X + 1) * HalfCell, (max.Y + 1) * HalfCell);
            var bounds = new Bounds((a + b) / 2, b - a);
            return bounds;
        }

        // ---------- 道具 ----------

        private SpriteRenderer MakeSprite(string name, Sprite sprite, Vector3 pos, float sizeUnits, int order, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            sr.color = color;
            float w = Mathf.Max(sprite.bounds.size.x, 1e-4f);
            go.transform.localScale = Vector3.one * (sizeUnits / w);
            return sr;
        }
    }
}
