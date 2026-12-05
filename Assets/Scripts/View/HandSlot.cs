// 画面（UI）の部品。配置や見た目はシーン上でエディタから直接直せる。
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Sugoroku.View
{
    /// <summary>手札1枚ぶんのボタン。</summary>
    public sealed class HandSlot : MonoBehaviour
    {
        public Button button;
        public Image cardImage;
        [Tooltip("選んでいるときに表示する枠")]
        public GameObject selectedFrame;
        public Text label;
    }
}
