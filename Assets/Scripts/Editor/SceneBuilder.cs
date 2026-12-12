// =============================================================
// メインシーンを自動で組み立てる（メニュー「凄六 > メインシーンを作る」）
//
// 最初の1回だけ使う想定（企画書 12.3）。作ったあとは、シーン上の配置・色・文字の大きさなどを
// エディタで直接直してよい。もう一度実行するとシーンは作り直されるので、手で直した配置は消える。
// 設定データ（Assets/GameData の GameSettings・VisualTheme）は、すでにあれば作り直さない。
// =============================================================
using System.Collections.Generic;
using System.IO;
using Sugoroku.View;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Sugoroku.EditorTools
{
    public static class SceneBuilder
    {
        private const string DataDir = "Assets/GameData";
        private const string ScenePath = "Assets/Scenes/Main.unity";

        private static Font _font;
        private static Sprite _uiSprite;

        private static readonly Color PanelColor = new Color(0.08f, 0.1f, 0.12f, 0.92f);
        private static readonly Color BarColor = new Color(0f, 0f, 0f, 0.55f);
        private static readonly Color ButtonColor = new Color(0.95f, 0.95f, 0.95f);
        private static readonly Color TextDark = new Color(0.12f, 0.12f, 0.12f);

        [MenuItem("凄六/メインシーンを作る")]
        public static void BuildFromMenu()
        {
            if (File.Exists(ScenePath) &&
                !EditorUtility.DisplayDialog("凄六",
                    "Main シーンはすでにあります。作り直すと、シーン上で手で直した配置は消えます。\n" +
                    "（Assets/GameData の設定データは消えません）\n\n作り直しますか？",
                    "作り直す", "やめる"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
            EditorUtility.DisplayDialog("凄六", "Assets/Scenes/Main.unity を作りました。Play で遊べます。", "OK");
        }

        /// <summary>コマンドラインからも呼べる（-executeMethod Sugoroku.EditorTools.SceneBuilder.Build）。</summary>
        public static void Build()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            var settings = LoadOrCreate<GameSettingsAsset>(DataDir + "/GameSettings.asset");
            var theme = LoadOrCreate<VisualTheme>(DataDir + "/VisualTheme.asset");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // ---- カメラ・光・盤面 ----
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.position = new Vector3(0, 0, -10);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = theme.backgroundColor;
            camGo.AddComponent<AudioListener>();
            var camCtrl = camGo.AddComponent<CameraController>();

            var lightGo = new GameObject("Global Light 2D");
            var light = lightGo.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global;
            light.intensity = 1f;

            var boardGo = new GameObject("Board");
            var board = boardGo.AddComponent<BoardView>();
            board.theme = theme;

            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();

            // ---- 画面（UI） ----
            var canvasGo = new GameObject("Canvas", typeof(RectTransform));
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            canvasGo.AddComponent<FontApplier>();
            var flow = canvasGo.AddComponent<ScreenFlow>();

            var controllerGo = new GameObject("GameController");
            var ctrl = controllerGo.AddComponent<GameController>();
            ctrl.settings = settings;
            ctrl.theme = theme;
            ctrl.board = board;
            ctrl.cameraController = camCtrl;
            ctrl.screens = flow;
            ctrl.mainCamera = cam;

            var root = canvasGo.transform;
            flow.titleScreen = BuildTitle(root, flow);
            flow.menuScreen = BuildMenu(root, flow);
            flow.setupScreen = BuildSetup(root, flow, ctrl);
            flow.settingsScreen = BuildTextScreen(root, flow, "SettingsScreen", Texts.MenuSettings, Texts.SettingsBody);
            flow.rulesScreen = BuildTextScreen(root, flow, "RulesScreen", Texts.MenuRules, Texts.RulesBody);
            var hud = BuildGameScreen(root, ctrl, camCtrl, out var gameScreen);
            flow.gameScreen = gameScreen;
            flow.resultScreen = BuildResult(root, ctrl, hud);
            ctrl.hud = hud;

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings();
            AssetDatabase.SaveAssets();
        }

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void AddToBuildSettings()
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            list.RemoveAll(s => s.path == ScenePath);
            list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        // =========================================================
        // 各画面
        // =========================================================

        private static GameObject BuildTitle(Transform parent, ScreenFlow flow)
        {
            var screen = FullPanel("TitleScreen", parent, PanelColor);
            var title = Label("Title", screen, Texts.Title, 84, TextAnchor.MiddleCenter, Color.white);
            Place(title.rectTransform, new Vector2(0.5f, 0.6f), new Vector2(1600, 200));
            var play = MakeButton("PlayButton", screen, Texts.Play, new Vector2(420, 110), 48);
            Place((RectTransform)play.transform, new Vector2(0.5f, 0.3f), new Vector2(420, 110));
            On(play, flow.ShowMenu);
            return screen.gameObject;
        }

        private static GameObject BuildMenu(Transform parent, ScreenFlow flow)
        {
            var screen = FullPanel("MenuScreen", parent, PanelColor);
            var list = Column("Buttons", screen, new Vector2(0.5f, 0.5f), new Vector2(520, 520), 24);
            On(MakeButton("StartButton", list, Texts.MenuStart, new Vector2(520, 100), 40), flow.ShowSetup);
            On(MakeButton("SettingsButton", list, Texts.MenuSettings, new Vector2(520, 100), 40), flow.ShowSettings);
            On(MakeButton("RulesButton", list, Texts.MenuRules, new Vector2(520, 100), 40), flow.ShowRules);
            On(MakeButton("QuitButton", list, Texts.MenuQuit, new Vector2(520, 100), 40), flow.Quit);
            return screen.gameObject;
        }

        private static GameObject BuildSetup(Transform parent, ScreenFlow flow, GameController ctrl)
        {
            var screen = FullPanel("SetupScreen", parent, PanelColor);
            var title = Label("Title", screen, Texts.SetupTitle, 56, TextAnchor.MiddleCenter, Color.white);
            Place(title.rectTransform, new Vector2(0.5f, 0.78f), new Vector2(1000, 120));
            var row = Row("PlayerButtons", screen, new Vector2(0.5f, 0.5f), new Vector2(1000, 140), 40);
            for (int n = 2; n <= 4; n++)
            {
                var b = MakeButton($"Players{n}", row, Texts.PlayerCount(n), new Vector2(280, 140), 48);
                UnityEventTools.AddIntPersistentListener(b.onClick, new UnityAction<int>(ctrl.StartGame), n);
            }
            var back = MakeButton("BackButton", screen, Texts.Back, new Vector2(300, 90), 36);
            Place((RectTransform)back.transform, new Vector2(0.5f, 0.2f), new Vector2(300, 90));
            On(back, flow.ShowMenu);
            return screen.gameObject;
        }

        private static GameObject BuildTextScreen(Transform parent, ScreenFlow flow, string name, string title, string body)
        {
            var screen = FullPanel(name, parent, PanelColor);
            var t = Label("Title", screen, title, 56, TextAnchor.MiddleCenter, Color.white);
            Place(t.rectTransform, new Vector2(0.5f, 0.9f), new Vector2(1000, 100));
            var b = Label("Body", screen, body, 30, TextAnchor.UpperLeft, Color.white);
            Place(b.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(1500, 700));
            var back = MakeButton("BackButton", screen, Texts.Back, new Vector2(300, 90), 36);
            Place((RectTransform)back.transform, new Vector2(0.5f, 0.08f), new Vector2(300, 90));
            On(back, flow.ShowMenu);
            return screen.gameObject;
        }

        private static GameHud BuildGameScreen(Transform parent, GameController ctrl, CameraController camCtrl, out GameObject screenGo)
        {
            // 盤面をクリックできるように、画面全体には背景を置かない
            var screen = Rect("GameScreen", parent);
            Stretch(screen);
            screenGo = screen.gameObject;
            var hud = screenGo.AddComponent<GameHud>();

            // 上のバー
            var bar = Panel("TopBar", screen, BarColor);
            bar.rectTransform.anchorMin = new Vector2(0, 1);
            bar.rectTransform.anchorMax = new Vector2(1, 1);
            bar.rectTransform.pivot = new Vector2(0.5f, 1);
            bar.rectTransform.sizeDelta = new Vector2(0, 90);
            bar.rectTransform.anchoredPosition = Vector2.zero;
            camCtrl.topCover = bar.rectTransform; // カメラが、このバーの下に注目点を隠さないようにする

            hud.statusColor = Panel("PlayerColor", bar.rectTransform, Color.white);
            Place(hud.statusColor.rectTransform, new Vector2(0, 0.5f), new Vector2(50, 50), new Vector2(0, 0.5f), new Vector2(24, 0));
            hud.statusText = Label("Status", bar.rectTransform, "", 40, TextAnchor.MiddleLeft, Color.white);
            Place(hud.statusText.rectTransform, new Vector2(0, 0.5f), new Vector2(1100, 80), new Vector2(0, 0.5f), new Vector2(95, 0));

            var overview = MakeButton("OverviewButton", bar.rectTransform, Texts.Overview, new Vector2(300, 66), 28);
            Place((RectTransform)overview.transform, new Vector2(1, 0.5f), new Vector2(300, 66), new Vector2(1, 0.5f), new Vector2(-20, 0));
            On(overview, ctrl.ToggleOverview);

            // お知らせ
            var msgBg = Panel("MessageBox", screen, new Color(0, 0, 0, 0.35f));
            Place(msgBg.rectTransform, new Vector2(0, 1), new Vector2(900, 170), new Vector2(0, 1), new Vector2(20, -105));
            msgBg.raycastTarget = false;
            hud.messageText = Label("Message", msgBg.rectTransform, "", 24, TextAnchor.UpperLeft, Color.white);
            Stretch(hud.messageText.rectTransform, 12);

            // ヒント
            hud.hintText = Label("Hint", screen, "", 28, TextAnchor.MiddleCenter, Color.white);
            Place(hud.hintText.rectTransform, new Vector2(0.5f, 0), new Vector2(1400, 50), new Vector2(0.5f, 0), new Vector2(0, 245));
            hud.hintText.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2, -2);

            // ---- 作成フェーズ ----
            var build = Rect("BuildPanel", screen);
            Stretch(build);
            hud.buildPanel = build.gameObject;

            var handBg = Panel("HandBar", build, BarColor);
            handBg.rectTransform.anchorMin = new Vector2(0, 0);
            handBg.rectTransform.anchorMax = new Vector2(1, 0);
            handBg.rectTransform.pivot = new Vector2(0.5f, 0);
            handBg.rectTransform.sizeDelta = new Vector2(0, 230);
            handBg.rectTransform.anchoredPosition = Vector2.zero;
            camCtrl.bottomCover = handBg.rectTransform; // 同じく、手札のバーの下に隠さないようにする

            var hand = Row("Hand", handBg.rectTransform, new Vector2(0, 0.5f), new Vector2(1400, 210), 12, new Vector2(0, 0.5f), new Vector2(20, 0));
            hand.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
            for (int i = 0; i < 8; i++) hud.handSlots.Add(MakeHandSlot(hand, i, ctrl));

            var side = Column("BuildButtons", handBg.rectTransform, new Vector2(1, 0.5f), new Vector2(300, 200), 16, new Vector2(1, 0.5f), new Vector2(-20, 0));
            hud.rotateButton = MakeButton("RotateButton", side, Texts.Rotate, new Vector2(300, 90), 32);
            On(hud.rotateButton, ctrl.Rotate);
            hud.passButton = MakeButton("PassButton", side, Texts.Pass, new Vector2(300, 90), 32);
            On(hud.passButton, ctrl.PassTurn);

            // ---- すごろくフェーズ ----
            var sugo = Rect("SugorokuPanel", screen);
            Stretch(sugo);
            hud.sugorokuPanel = sugo.gameObject;

            hud.rollButton = MakeButton("RollButton", sugo, Texts.Roll, new Vector2(440, 110), 36);
            Place((RectTransform)hud.rollButton.transform, new Vector2(1, 0), new Vector2(440, 110), new Vector2(1, 0), new Vector2(-30, 30));
            On(hud.rollButton, ctrl.RollDice);

            hud.diceText = Label("Dice", sugo, "", 56, TextAnchor.MiddleRight, Color.white);
            Place(hud.diceText.rectTransform, new Vector2(1, 0), new Vector2(440, 90), new Vector2(1, 0), new Vector2(-30, 150));
            hud.diceText.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(3, -3);

            var choices = Row("ChoicePanel", sugo, new Vector2(0.5f, 0), new Vector2(900, 100), 20, new Vector2(0.5f, 0), new Vector2(0, 30));
            hud.choicePanel = choices.gameObject;
            for (int i = 0; i < 4; i++)
            {
                var b = MakeButton($"Choice{i + 1}", choices, Texts.Choice(i), new Vector2(200, 100), 36);
                UnityEventTools.AddIntPersistentListener(b.onClick, new UnityAction<int>(ctrl.ChooseBranch), i);
                hud.choiceButtons.Add(b);
            }
            choices.gameObject.SetActive(false);
            sugo.gameObject.SetActive(false);

            return hud;
        }

        private static HandSlot MakeHandSlot(Transform parent, int index, GameController ctrl)
        {
            var rt = Rect($"Slot{index + 1}", parent);
            rt.sizeDelta = new Vector2(160, 200);
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = 160;
            le.preferredHeight = 200;
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = _uiSprite;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.2f, 0.2f, 0.22f);
            var button = rt.gameObject.AddComponent<Button>();
            UnityEventTools.AddIntPersistentListener(button.onClick, new UnityAction<int>(ctrl.SelectHand), index);

            var frame = Panel("SelectedFrame", rt, new Color(1f, 0.85f, 0.1f));
            frame.sprite = _uiSprite;
            frame.type = Image.Type.Sliced;
            Stretch(frame.rectTransform, -6);
            frame.raycastTarget = false;
            frame.transform.SetAsFirstSibling();

            var inner = Panel("Inner", rt, new Color(0.2f, 0.2f, 0.22f));
            Stretch(inner.rectTransform, 4);
            inner.raycastTarget = false;

            var card = Panel("Card", rt, Color.white);
            // 回転の中心がカードの真ん中になるように、pivot は中央にする
            Place(card.rectTransform, new Vector2(0.5f, 1), new Vector2(120, 120), new Vector2(0.5f, 0.5f), new Vector2(0, -74));
            card.preserveAspect = true;
            card.raycastTarget = false;

            var label = Label("Label", rt, "", 20, TextAnchor.MiddleCenter, Color.white);
            Place(label.rectTransform, new Vector2(0.5f, 0), new Vector2(156, 56), new Vector2(0.5f, 0), new Vector2(0, 4));

            var slot = rt.gameObject.AddComponent<HandSlot>();
            slot.button = button;
            slot.cardImage = card;
            slot.selectedFrame = frame.gameObject;
            slot.label = label;
            return slot;
        }

        private static GameObject BuildResult(Transform parent, GameController ctrl, GameHud hud)
        {
            var screen = FullPanel("ResultScreen", parent, new Color(0, 0, 0, 0.6f));
            var box = Panel("Box", screen, PanelColor);
            Place(box.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(900, 700));
            var title = Label("Title", box.rectTransform, Texts.ResultTitle, 64, TextAnchor.MiddleCenter, Color.white);
            Place(title.rectTransform, new Vector2(0.5f, 1), new Vector2(800, 120), new Vector2(0.5f, 1), new Vector2(0, -30));
            hud.resultText = Label("Ranking", box.rectTransform, "", 48, TextAnchor.UpperCenter, Color.white);
            Place(hud.resultText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(800, 320), new Vector2(0.5f, 0.5f), new Vector2(0, 20));
            var row = Row("Buttons", box.rectTransform, new Vector2(0.5f, 0), new Vector2(800, 100), 40, new Vector2(0.5f, 0), new Vector2(0, 40));
            On(MakeButton("AgainButton", row, Texts.Again, new Vector2(320, 100), 36), ctrl.Restart);
            On(MakeButton("MenuButton", row, Texts.ToMenu, new Vector2(320, 100), 36), ctrl.BackToMenu);
            screen.gameObject.SetActive(false);
            return screen.gameObject;
        }

        // =========================================================
        // UI を作る道具
        // =========================================================

        private static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static void Stretch(RectTransform rt, float inset = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
        }

        private static void Place(RectTransform rt, Vector2 anchor, Vector2 size) =>
            Place(rt, anchor, size, new Vector2(0.5f, 0.5f), Vector2.zero);

        private static void Place(RectTransform rt, Vector2 anchor, Vector2 size, Vector2 pivot, Vector2 pos)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
        }

        private static Image Panel(string name, Transform parent, Color color)
        {
            var rt = Rect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            return img;
        }

        private static RectTransform FullPanel(string name, Transform parent, Color color)
        {
            var img = Panel(name, parent, color);
            Stretch(img.rectTransform);
            return img.rectTransform;
        }

        private static Text Label(string name, Transform parent, string text, int size, TextAnchor align, Color color)
        {
            var rt = Rect(name, parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = _font;
            t.text = text;
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        private static Button MakeButton(string name, Transform parent, string label, Vector2 size, int fontSize)
        {
            var rt = Rect(name, parent);
            rt.sizeDelta = size;
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = size.x;
            le.preferredHeight = size.y;
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = _uiSprite;
            img.type = Image.Type.Sliced;
            img.color = ButtonColor;
            var b = rt.gameObject.AddComponent<Button>();
            var t = Label("Text", rt, label, fontSize, TextAnchor.MiddleCenter, TextDark);
            Stretch(t.rectTransform);
            return b;
        }

        private static RectTransform Row(string name, Transform parent, Vector2 anchor, Vector2 size, float spacing) =>
            Row(name, parent, anchor, size, spacing, new Vector2(0.5f, 0.5f), Vector2.zero);

        private static RectTransform Row(string name, Transform parent, Vector2 anchor, Vector2 size, float spacing, Vector2 pivot, Vector2 pos)
        {
            var rt = Rect(name, parent);
            Place(rt, anchor, size, pivot, pos);
            var g = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            g.spacing = spacing;
            g.childAlignment = TextAnchor.MiddleCenter;
            g.childControlWidth = false;
            g.childControlHeight = false;
            g.childForceExpandWidth = false;
            g.childForceExpandHeight = false;
            return rt;
        }

        private static RectTransform Column(string name, Transform parent, Vector2 anchor, Vector2 size, float spacing) =>
            Column(name, parent, anchor, size, spacing, new Vector2(0.5f, 0.5f), Vector2.zero);

        private static RectTransform Column(string name, Transform parent, Vector2 anchor, Vector2 size, float spacing, Vector2 pivot, Vector2 pos)
        {
            var rt = Rect(name, parent);
            Place(rt, anchor, size, pivot, pos);
            var g = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            g.spacing = spacing;
            g.childAlignment = TextAnchor.MiddleCenter;
            g.childControlWidth = false;
            g.childControlHeight = false;
            g.childForceExpandWidth = false;
            g.childForceExpandHeight = false;
            return rt;
        }

        private static void On(Button b, UnityAction action) => UnityEventTools.AddPersistentListener(b.onClick, action);
    }
}
