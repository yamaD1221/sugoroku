// 画面（UI）の部品。配置や見た目はシーン上でエディタから直接直せる。
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Sugoroku.View
{
    /// <summary>画面（タイトル・メニューなど）の切り替え。</summary>
    public sealed class ScreenFlow : MonoBehaviour
    {
        public GameObject titleScreen;
        public GameObject menuScreen;
        public GameObject setupScreen;
        public GameObject settingsScreen;
        public GameObject rulesScreen;
        public GameObject gameScreen;
        public GameObject resultScreen;

        private void Start() => ShowTitle();

        private void ShowOnly(GameObject target)
        {
            foreach (var s in new[] { titleScreen, menuScreen, setupScreen, settingsScreen, rulesScreen, gameScreen, resultScreen })
                if (s != null) s.SetActive(s == target);
        }

        public void ShowTitle() => ShowOnly(titleScreen);
        public void ShowMenu() => ShowOnly(menuScreen);
        public void ShowSetup() => ShowOnly(setupScreen);
        public void ShowSettings() => ShowOnly(settingsScreen);
        public void ShowRules() => ShowOnly(rulesScreen);
        public void ShowGame() => ShowOnly(gameScreen);

        /// <summary>結果は、ゲーム画面の上に重ねて出す。</summary>
        public void ShowResult()
        {
            ShowOnly(gameScreen);
            if (resultScreen != null) resultScreen.SetActive(true);
        }

        public void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
