// =============================================================
// ゲームの操作と表示をつなぐ
//
// プレイヤーの操作を「命令」としてルール側（Game）に渡し、
// Game から届いたイベントを見て、盤面（BoardView）と画面（GameHud）を更新する。
// =============================================================
using System.Collections;
using System.Collections.Generic;
using Sugoroku.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Sugoroku.View
{
    public sealed class GameController : MonoBehaviour
    {
        [Header("設定データ")]
        public GameSettingsAsset settings;
        public VisualTheme theme;

        [Header("シーン上の部品")]
        public BoardView board;
        public CameraController cameraController;
        public GameHud hud;
        public ScreenFlow screens;
        public Camera mainCamera;

        private Game _game;
        private int _playerCount = 2;
        private int _selected;
        private int _rotation;
        private Int2? _hoverOrigin;
        private int _hoverKey = -1;
        private PlaceResult _hoverResult;
        private bool _busy;
        private bool _handDirty = true;
        private readonly Queue<(int player, Vector3 pos)> _moves = new Queue<(int, Vector3)>();
        private readonly List<string> _messages = new List<string>();
        private readonly List<Vector3> _choicePositions = new List<Vector3>();

        private void Awake()
        {
            if (mainCamera != null && theme != null) mainCamera.backgroundColor = theme.backgroundColor;
        }

        // =========================================================
        // 画面のボタンから呼ばれる
        // =========================================================

        public void StartGame(int playerCount)
        {
            _playerCount = playerCount;
            _game = new Game(settings.ToConfig(), playerCount, System.Environment.TickCount);
            _game.CardPlaced += c => board.AddCard(c);
            _game.CardDrawn += (p, t) => Say(Texts.Drew(p, t));
            _game.StarTaken += (p, cell) => { board.RemoveStar(cell); Say(Texts.TookStar(p, _game.Config.StarReward)); };
            _game.RoadCompleted += p => Say(Texts.Completed(p));
            _game.PhaseChanged += OnPhaseChanged;
            _game.PieceMoved += OnPieceMoved;
            _game.PlayerGoaled += p => Say(Texts.Goaled(p));
            _game.DiceRolled += (p, n) => { if (hud.diceText != null) hud.diceText.text = Texts.Dice(n); };

            board.Init(_game);
            board.HideMarkers();
            _selected = 0;
            _rotation = 0;
            _hoverOrigin = null;
            _hoverKey = -1;
            _busy = false;
            _moves.Clear();
            _messages.Clear();
            if (hud.diceText != null) hud.diceText.text = "";

            screens.ShowGame();
            cameraController.SetContentBounds(board.ContentBounds());
            cameraController.JumpTo(TurnFocus(), cameraController.normalSize);
            Say(Texts.BuildHelp);
            _handDirty = true;
            RefreshHud();
        }

        public void Restart() => StartGame(_playerCount);

        public void BackToMenu()
        {
            _game = null;
            screens.ShowMenu();
        }

        public void SelectHand(int index)
        {
            if (_game == null || _game.Phase != Phase.Build) return;
            if (index < 0 || index >= _game.Players[_game.CurrentPlayer].Hand.Count) return;
            _selected = index;
            _hoverKey = -1;
            _handDirty = true;
        }

        public void Rotate()
        {
            _rotation = (_rotation + 1) % 4;
            _hoverKey = -1;
            _handDirty = true;
        }

        public void PassTurn()
        {
            if (_game == null || _game.Phase != Phase.Build) return;
            int me = _game.CurrentPlayer;
            if (_game.Pass())
            {
                Say(Texts.Passed(me));
                AfterBuildTurn();
            }
            else
            {
                Say(Texts.CannotPass);
            }
        }

        public void ToggleOverview()
        {
            if (_game != null) cameraController.SetContentBounds(board.ContentBounds());
            cameraController.ToggleOverview();
        }

        public void RollDice()
        {
            if (_game == null || _game.Phase != Phase.Sugoroku || _busy || _game.PendingChoices.Count > 0) return;
            _game.RollDice();
            StartCoroutine(PlayMoves());
        }

        public void ChooseBranch(int index)
        {
            if (_game == null || _busy || index >= _game.PendingChoices.Count) return;
            board.HideMarkers();
            _game.ChooseBranch(index);
            StartCoroutine(PlayMoves());
        }

        // =========================================================
        // 毎フレーム
        // =========================================================

        private void Update()
        {
            if (_game == null || screens.resultScreen != null && screens.resultScreen.activeSelf) return;

            var kb = Keyboard.current;
            if (kb != null && kb.tabKey.wasPressedThisFrame) ToggleOverview();

            if (_game.Phase == Phase.Build) UpdateBuild(kb);
            else if (_game.Phase == Phase.Sugoroku) UpdateSugoroku(kb);
        }

        private void UpdateBuild(Keyboard kb)
        {
            if (kb != null)
            {
                if (kb.rKey.wasPressedThisFrame) Rotate();
                for (int i = 0; i < 9; i++)
                    if (kb[Key.Digit1 + i].wasPressedThisFrame) SelectHand(i);
            }
            if (cameraController.RightClicked) Rotate();

            var hand = _game.Players[_game.CurrentPlayer].Hand;
            if (_selected >= hand.Count) _selected = 0;

            if (CameraController.PointerOverUi())
            {
                board.HideGhost();
                _hoverOrigin = null;
            }
            else
            {
                var origin = BoardView.WorldToOrigin(cameraController.MouseWorld());
                int key = origin.GetHashCode() * 31 + _rotation * 7 + _selected;
                if (_hoverKey != key || _hoverOrigin != origin)
                {
                    // 判定は重いので、位置・向き・手札が変わったときだけ行う
                    _hoverKey = key;
                    _hoverOrigin = origin;
                    _hoverResult = _game.CheckPlacement(_selected, _rotation, origin);
                    board.ShowGhost(hand[_selected], _rotation, origin, _hoverResult == PlaceResult.Ok);
                    SetHint(_hoverResult == PlaceResult.Overlap ? "" : Texts.Reason(_hoverResult));
                }

                if (cameraController.LeftClicked && _hoverOrigin.HasValue)
                {
                    var r = _game.PlaceCard(_selected, _rotation, _hoverOrigin.Value);
                    if (r == PlaceResult.Ok) AfterBuildTurn();
                    else Say(Texts.Reason(r));
                }
            }

            if (_handDirty) RefreshHud();
        }

        private void AfterBuildTurn()
        {
            _selected = 0;
            _hoverKey = -1;
            _handDirty = true;
            cameraController.SetContentBounds(board.ContentBounds());
            if (_game.Phase == Phase.Build)
                cameraController.FocusOn(TurnFocus());
            RefreshHud();
        }

        private void UpdateSugoroku(Keyboard kb)
        {
            if (_busy) return;
            if (_game.PendingChoices.Count > 0)
            {
                if (cameraController.LeftClicked)
                {
                    var mouse = cameraController.MouseWorld();
                    for (int i = 0; i < _choicePositions.Count; i++)
                        if (Vector3.Distance(mouse, _choicePositions[i]) < 0.35f) { ChooseBranch(i); return; }
                }
                return;
            }
            if (kb != null && kb.spaceKey.wasPressedThisFrame) RollDice();
        }

        // =========================================================
        // イベント
        // =========================================================

        private void OnPhaseChanged(Phase phase)
        {
            if (phase == Phase.Sugoroku)
            {
                Say(Texts.SugorokuStarts);
                board.HideGhost();
                board.HideMarkers();
                board.ShowPieces(true);
            }
        }

        private void OnPieceMoved(int player, MoveOption opt)
        {
            var basePos = opt.IsGoal ? board.GoalPosition : board.NodePosition(_game.Board.GetNode(opt.Node));
            _moves.Enqueue((player, board.PieceSlot(player, basePos)));
        }

        /// <summary>たまった駒の動きを、1マスずつ順番に見せる。</summary>
        private IEnumerator PlayMoves()
        {
            _busy = true;
            RefreshHud();
            while (_moves.Count > 0)
            {
                var (player, target) = _moves.Dequeue();
                var piece = board.Piece(player);
                var from = piece.position;
                cameraController.FocusOn(target);
                float t = 0;
                float dur = Mathf.Max(0.01f, theme.pieceStepSeconds);
                while (t < 1)
                {
                    t += Time.deltaTime / dur;
                    piece.position = Vector3.Lerp(from, target, Mathf.SmoothStep(0, 1, t));
                    yield return null;
                }
                piece.position = target;
            }
            _busy = false;

            if (_game.Phase == Phase.Finished)
            {
                ShowResult();
                yield break;
            }

            if (_game.PendingChoices.Count > 0) ShowChoices();
            else board.HideMarkers();
            RefreshHud();
        }

        private void ShowChoices()
        {
            _choicePositions.Clear();
            foreach (var opt in _game.PendingChoices)
                _choicePositions.Add(opt.IsGoal ? board.GoalPosition : board.NodePosition(_game.Board.GetNode(opt.Node)));
            board.ShowMarkers(_choicePositions, theme.PlayerColor(_game.CurrentPlayer), 0.45f);
            Say(Texts.ChooseBranch);
        }

        private void ShowResult()
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < _game.Ranking.Count; i++) sb.AppendLine(Texts.Rank(i + 1, _game.Ranking[i]));
            if (hud.resultText != null) hud.resultText.text = sb.ToString();
            screens.ShowResult();
        }

        // =========================================================
        // 表示の更新
        // =========================================================

        /// <summary>手番の人の、ゴールに一番近い先端（なければスタート）。</summary>
        private Vector3 TurnFocus()
        {
            int me = _game.CurrentPlayer;
            var best = BoardView.OriginToCenter(_game.Board.StartOrigins[me]);
            int bestD = int.MaxValue;
            foreach (var tip in BuildRules.Tips(_game.Board, me))
                foreach (var s in _game.Board.GetEnd(tip).Segments)
                {
                    int d = Int2.Manhattan(s.Outside, _game.Board.GoalOrigin);
                    if (d < bestD) { bestD = d; best = BoardView.SegmentPoint(s); }
                }
            return best;
        }

        private void RefreshHud()
        {
            if (_game == null) return;
            int me = _game.CurrentPlayer;
            bool build = _game.Phase == Phase.Build;
            bool sugoroku = _game.Phase == Phase.Sugoroku;

            if (hud.statusText != null)
                hud.statusText.text = build ? Texts.BuildStatus(me) : sugoroku ? Texts.SugorokuStatus(me) : Texts.ResultTitle;
            if (hud.statusColor != null) hud.statusColor.color = theme.PlayerColor(me);
            if (hud.buildPanel != null) hud.buildPanel.SetActive(build);
            if (hud.sugorokuPanel != null) hud.sugorokuPanel.SetActive(sugoroku);

            if (build)
            {
                var hand = _game.Players[me].Hand;
                for (int i = 0; i < hud.handSlots.Count; i++)
                {
                    var slot = hud.handSlots[i];
                    bool on = i < hand.Count;
                    slot.gameObject.SetActive(on);
                    if (!on) continue;
                    slot.cardImage.sprite = theme.CardSprite(hand[i]);
                    bool sel = i == _selected;
                    slot.cardImage.rectTransform.localEulerAngles = new Vector3(0, 0, sel ? _rotation * 90 : 0);
                    if (slot.selectedFrame != null) slot.selectedFrame.SetActive(sel);
                    if (slot.label != null) slot.label.text = $"{i + 1}. {hand[i].DisplayName()}";
                }

                // 伸ばせる先端に印を出す
                var marks = new List<Vector3>();
                foreach (var tip in BuildRules.Tips(_game.Board, me))
                    foreach (var s in _game.Board.GetEnd(tip).Segments)
                        if (_game.Board.IsFree(s.Outside)) marks.Add(BoardView.SegmentPoint(s));
                board.ShowMarkers(marks, theme.PlayerColor(me), 0.25f);
                _handDirty = false;
            }

            if (sugoroku)
            {
                bool waitingChoice = _game.PendingChoices.Count > 0;
                if (hud.rollButton != null) hud.rollButton.interactable = !_busy && !waitingChoice;
                if (hud.choicePanel != null) hud.choicePanel.SetActive(!_busy && waitingChoice);
                for (int i = 0; i < hud.choiceButtons.Count; i++)
                    hud.choiceButtons[i].gameObject.SetActive(waitingChoice && i < _game.PendingChoices.Count);
                if (!_busy && !waitingChoice) SetHint(Texts.SugorokuHelp);
                if (!_busy && !waitingChoice) cameraController.FocusOn(board.Piece(me).position);
            }

            if (hud.messageText != null)
                hud.messageText.text = string.Join("\n", _messages);
        }

        private void Say(string message)
        {
            _messages.Add(message);
            while (_messages.Count > 4) _messages.RemoveAt(0);
            if (hud != null && hud.messageText != null) hud.messageText.text = string.Join("\n", _messages);
        }

        private void SetHint(string hint)
        {
            if (hud.hintText != null) hud.hintText.text = hint;
        }
    }
}
