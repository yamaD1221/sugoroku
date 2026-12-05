// =============================================================
// 仮の画像（プログラムで描く）
//
// VisualTheme の画像の欄が空のときだけ使われる。
// 本物の画像を用意したら、VisualTheme の欄にドラッグするだけで置き換わる（企画書 12.1）。
// カードの道はカードの形の定義（CardShapes）から描くので、形を変えると絵も自動で変わる。
// =============================================================
using System;
using System.Collections.Generic;
using Sugoroku.Core;
using UnityEngine;

namespace Sugoroku.View
{
    public static class PlaceholderArt
    {
        /// <summary>仮の画像の一辺のピクセル数。1マス = 1ユニットになるように作る。</summary>
        public const int Size = 128;

        /// <summary>1本道の太さ（マスの幅に対する割合）。2本道2本とすき間を合わせた太さと同じ。</summary>
        public const float WideRoad = 0.7f;
        /// <summary>2本道の1本の太さ。</summary>
        public const float NarrowRoad = 0.2f;

        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        private static readonly Color RoadColor = new Color(1f, 0.88f, 0.1f);
        private static readonly Color CardColor = Color.white;
        private static readonly Color EdgeColor = new Color(0.25f, 0.25f, 0.25f);

        public static Sprite Card(CardType type) => Get("card_" + type, () => DrawCard(type));
        public static Sprite Start() => Get("start", DrawStart);
        public static Sprite Goal() => Get("goal", DrawGoal);
        public static Sprite Star() => Get("star", DrawStar);
        public static Sprite Piece() => Get("piece", DrawPiece);
        public static Sprite Marker() => Get("marker", DrawMarker);
        public static Sprite GridTile() => Get("grid", DrawGrid);

        private static Sprite Get(string key, Func<Sprite> make)
        {
            if (Cache.TryGetValue(key, out var s) && s != null) return s;
            s = make();
            s.name = "placeholder_" + key;
            Cache[key] = s;
            return s;
        }

        private static Sprite ToSprite(Color[] px, int size, SpriteMeshType mesh = SpriteMeshType.FullRect)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size, 0, mesh);
        }

        // ---------- カード ----------

        private static Sprite DrawCard(CardType type)
        {
            var px = Fill(CardColor);
            Border(px, EdgeColor, 2);
            foreach (var lane in CardShapes.Get(type, 0))
            {
                float width = lane.EndA.Length == 2 ? WideRoad : NarrowRoad;
                var path = LanePath(lane.EndA, lane.EndB);
                Stroke(px, path, width, RoadColor);
            }
            return ToSprite(px, Size);
        }

        /// <summary>道の中心線（マスの左下を(0,0)、右上を(1,1)とする座標）。</summary>
        public static List<Vector2> LanePath(Segment[] a, Segment[] b)
        {
            var pa = EndPoint(a);
            var pb = EndPoint(b);
            var da = -DirVec(a[0].Dir);
            var db = -DirVec(b[0].Dir);
            var control = Intersect(pa, da, pb, db) ?? (pa + pb) * 0.5f;

            var pts = new List<Vector2>();
            const int n = 40;
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                pts.Add((1 - t) * (1 - t) * pa + 2 * (1 - t) * t * control + t * t * pb);
            }
            return pts;
        }

        private static Vector2 EndPoint(Segment[] segs)
        {
            var sum = Vector2.zero;
            foreach (var s in segs)
                sum += new Vector2(s.Cell.X * 0.5f + 0.25f, s.Cell.Y * 0.5f + 0.25f) + DirVec(s.Dir) * 0.25f;
            return sum / segs.Length;
        }

        private static Vector2 DirVec(Dir d)
        {
            var v = d.ToVec();
            return new Vector2(v.X, v.Y);
        }

        private static Vector2? Intersect(Vector2 p, Vector2 d, Vector2 q, Vector2 e)
        {
            float den = d.x * e.y - d.y * e.x;
            if (Mathf.Abs(den) < 1e-5f) return null;
            var w = q - p;
            float t = (w.x * e.y - w.y * e.x) / den;
            return p + d * t;
        }

        // ---------- そのほか ----------

        private static Sprite DrawStart()
        {
            // 色はプレイヤーの色で塗るので、白黒で描く
            var px = Fill(new Color(0.75f, 0.75f, 0.75f));
            Border(px, new Color(0.3f, 0.3f, 0.3f), 4);
            Stroke(px, new List<Vector2> { new Vector2(0.5f, 0), new Vector2(0.5f, 1) }, WideRoad, Color.white);
            Stroke(px, new List<Vector2> { new Vector2(0, 0.5f), new Vector2(1, 0.5f) }, WideRoad, Color.white);
            Disc(px, new Vector2(0.5f, 0.5f), 0.22f, new Color(0.45f, 0.45f, 0.45f));
            return ToSprite(px, Size);
        }

        private static Sprite DrawGoal()
        {
            var px = new Color[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                    px[y * Size + x] = ((x / 16 + y / 16) % 2 == 0) ? new Color(0.1f, 0.1f, 0.1f) : Color.white;
            Border(px, new Color(0.9f, 0.2f, 0.2f), 6);
            return ToSprite(px, Size);
        }

        private static Sprite DrawStar()
        {
            var px = Fill(Color.clear);
            var poly = new List<Vector2>();
            for (int i = 0; i < 10; i++)
            {
                float r = i % 2 == 0 ? 0.48f : 0.2f;
                float a = Mathf.PI / 2 + i * Mathf.PI / 5;
                poly.Add(new Vector2(0.5f + r * Mathf.Cos(a), 0.5f + r * Mathf.Sin(a)));
            }
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                    if (InPolygon(new Vector2((x + 0.5f) / Size, (y + 0.5f) / Size), poly))
                        px[y * Size + x] = new Color(1f, 0.6f, 0.05f);
            return ToSprite(px, Size, SpriteMeshType.Tight);
        }

        private static Sprite DrawPiece()
        {
            var px = Fill(Color.clear);
            Disc(px, new Vector2(0.5f, 0.5f), 0.48f, new Color(0.15f, 0.15f, 0.15f));
            Disc(px, new Vector2(0.5f, 0.5f), 0.4f, Color.white);
            return ToSprite(px, Size, SpriteMeshType.Tight);
        }

        private static Sprite DrawMarker()
        {
            var px = Fill(Color.clear);
            Disc(px, new Vector2(0.5f, 0.5f), 0.48f, Color.white);
            Disc(px, new Vector2(0.5f, 0.5f), 0.3f, Color.clear);
            return ToSprite(px, Size, SpriteMeshType.Tight);
        }

        private static Sprite DrawGrid()
        {
            const int s = 64;
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    bool full = x == 0 || y == 0;
                    bool half = x == s / 2 || y == s / 2;
                    px[y * s + x] = full ? new Color(1, 1, 1, 0.18f) : half ? new Color(1, 1, 1, 0.06f) : Color.clear;
                }
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), s, 0, SpriteMeshType.FullRect);
        }

        // ---------- 描画の道具 ----------

        private static Color[] Fill(Color c)
        {
            var px = new Color[Size * Size];
            for (int i = 0; i < px.Length; i++) px[i] = c;
            return px;
        }

        private static void Border(Color[] px, Color c, int w)
        {
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                    if (x < w || y < w || x >= Size - w || y >= Size - w) px[y * Size + x] = c;
        }

        private static void Disc(Color[] px, Vector2 center, float r, Color c)
        {
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                    if (Vector2.Distance(new Vector2((x + 0.5f) / Size, (y + 0.5f) / Size), center) <= r)
                        px[y * Size + x] = c;
        }

        /// <summary>折れ線に沿って太さ width の線を引く。</summary>
        private static void Stroke(Color[] px, List<Vector2> path, float width, Color c)
        {
            float half = width * 0.5f;
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    var p = new Vector2((x + 0.5f) / Size, (y + 0.5f) / Size);
                    for (int i = 0; i + 1 < path.Count; i++)
                    {
                        if (DistToSegment(p, path[i], path[i + 1]) <= half)
                        {
                            px[y * Size + x] = c;
                            break;
                        }
                    }
                }
        }

        private static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
            return Vector2.Distance(p, a + ab * t);
        }

        private static bool InPolygon(Vector2 p, List<Vector2> poly)
        {
            bool inside = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
                if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                    p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                    inside = !inside;
            return inside;
        }
    }
}
