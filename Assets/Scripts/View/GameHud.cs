// 画面（UI）の部品。配置や見た目はシーン上でエディタから直接直せる。
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Sugoroku.View
{
    /// <summary>ゲーム中の画面の部品一式。</summary>
    public sealed class GameHud : MonoBehaviour
    {
        [Header("上の表示")]
        public Text statusText;
        public Image statusColor;
        public Text messageText;
        public Text hintText;

        [Header("作成フェーズ")]
        public GameObject buildPanel;
        public List<HandSlot> handSlots = new List<HandSlot>();
        public Button rotateButton;
        public Button passButton;

        [Header("すごろくフェーズ")]
        public GameObject sugorokuPanel;
        public Button rollButton;
        public Text diceText;
        public GameObject choicePanel;
        public List<Button> choiceButtons = new List<Button>();

        [Header("結果")]
        public Text resultText;
    }
}
