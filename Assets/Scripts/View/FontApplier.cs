// 画面（UI）の部品。配置や見た目はシーン上でエディタから直接直せる。
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Sugoroku.View
{
    /// <summary>
    /// 日本語を表示できるフォントを、子のテキストすべてに設定する。
    /// font の欄にフォントを入れればそれを使い、空なら Windows の日本語フォントを使う。
    /// </summary>
    public sealed class FontApplier : MonoBehaviour
    {
        public Font font;
        public string[] osFontNames = { "Yu Gothic UI", "Meiryo UI", "Meiryo", "MS Gothic" };

        private void Awake()
        {
            var f = font != null ? font : Font.CreateDynamicFontFromOSFont(osFontNames, 32);
            foreach (var t in GetComponentsInChildren<Text>(true)) t.font = f;
        }
    }
}
