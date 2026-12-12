// =============================================================
// カメラ操作（企画書 8章）
//   ・ドラッグ（左・右・中ボタン）で移動、ホイールで拡大縮小
//   ・全体表示の切り替え
//   ・ドラッグしなかったクリックは LeftClicked / RightClicked で知らせる
//   ・画面の上下を覆う UI（上のバー・手札のバー）を避けて、見える部分の真ん中に映す
// =============================================================
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Sugoroku.View
{
    [RequireComponent(typeof(Camera))]
    public sealed class CameraController : MonoBehaviour
    {
        [Tooltip("いちばん寄ったときの大きさ（画面の縦の半分に映るユニット数）")]
        public float minSize = 2f;
        [Tooltip("いちばん引いたときの大きさ")]
        public float maxSize = 40f;
        [Tooltip("ふだんの大きさ")]
        public float normalSize = 5f;
        [Tooltip("ホイール1目盛りの拡大率")]
        public float zoomStep = 1.15f;
        [Tooltip("これ以上マウスが動いたらドラッグとみなす（ピクセル）")]
        public float dragThreshold = 8f;
        [Tooltip("指定した場所へ移動する速さ")]
        public float moveSpeed = 6f;

        [Header("盤面を覆う UI（空なら覆うものなしとして扱う）")]
        [Tooltip("画面の上を覆う UI（上のバー）。注目する場所や全体表示が、この下に隠れないようにする。")]
        public RectTransform topCover;
        [Tooltip("画面の下を覆う UI（手札のバー）。非表示のときは無視する。")]
        public RectTransform bottomCover;

        /// <summary>このフレームに、ドラッグせずに左クリックが終わった。</summary>
        public bool LeftClicked { get; private set; }
        /// <summary>このフレームに、ドラッグせずに右クリックが終わった。</summary>
        public bool RightClicked { get; private set; }
        public bool IsOverview { get; private set; }

        private Camera _cam;
        private bool _pressing;
        private bool _dragging;
        private int _button;
        private Vector2 _pressPos;
        private Vector3 _grabWorld;
        private Vector3? _targetPos;
        private float? _targetSize;
        private Vector3 _savedPos;
        private float _savedSize;
        private Bounds _content = new Bounds(Vector3.zero, Vector3.one * 10);
        private readonly Vector3[] _corners = new Vector3[4];

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            _cam.orthographic = true;
        }

        public Vector3 MouseWorld()
        {
            var m = Mouse.current;
            if (m == null) return Vector3.zero;
            return ScreenToWorld(m.position.ReadValue());
        }

        private Vector3 ScreenToWorld(Vector2 screen)
        {
            var p = _cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -_cam.transform.position.z));
            p.z = 0;
            return p;
        }

        public static bool PointerOverUi() =>
            EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        private ButtonControl ButtonOf(Mouse m, int b) => b == 0 ? m.leftButton : b == 1 ? m.rightButton : m.middleButton;

        private void Update()
        {
            LeftClicked = false;
            RightClicked = false;
            var m = Mouse.current;
            if (m == null) return;

            bool overUi = PointerOverUi();
            var pos = m.position.ReadValue();

            if (!_pressing)
            {
                if (!overUi)
                {
                    for (int b = 0; b < 3; b++)
                    {
                        if (!ButtonOf(m, b).wasPressedThisFrame) continue;
                        _pressing = true;
                        _dragging = false;
                        _button = b;
                        _pressPos = pos;
                        _grabWorld = ScreenToWorld(pos);
                        break;
                    }
                }
            }
            else
            {
                if (!_dragging && (pos - _pressPos).magnitude > dragThreshold)
                {
                    _dragging = true;
                    _targetPos = null;
                }
                if (_dragging)
                {
                    // つかんだ点がマウスの下に来るように動かす
                    var now = ScreenToWorld(pos);
                    transform.position += _grabWorld - now;
                }
                if (ButtonOf(m, _button).wasReleasedThisFrame)
                {
                    if (!_dragging)
                    {
                        if (_button == 0) LeftClicked = true;
                        else if (_button == 1) RightClicked = true;
                    }
                    _pressing = false;
                    _dragging = false;
                }
            }

            float scroll = m.scroll.ReadValue().y;
            if (!overUi && Mathf.Abs(scroll) > 0.01f)
            {
                var before = ScreenToWorld(pos);
                float size = _cam.orthographicSize * (scroll > 0 ? 1f / zoomStep : zoomStep);
                _cam.orthographicSize = Mathf.Clamp(size, minSize, maxSize);
                _targetSize = null;
                // マウスの下の点がずれないように
                transform.position += before - ScreenToWorld(pos);
                IsOverview = false;
            }

            float k = 1f - Mathf.Exp(-moveSpeed * Time.unscaledDeltaTime);
            if (_targetPos.HasValue)
            {
                // 注目する点が、UI に覆われていない部分の真ん中に来るように、カメラを少しずらす
                float offsetY = VisibleCenterOffsetY(_cam.orthographicSize);
                var target = new Vector3(_targetPos.Value.x, _targetPos.Value.y - offsetY, transform.position.z);
                transform.position = Vector3.Lerp(transform.position, target, k);
                if ((transform.position - target).sqrMagnitude < 1e-4f) _targetPos = null;
            }
            if (_targetSize.HasValue)
            {
                _cam.orthographicSize = Mathf.Lerp(_cam.orthographicSize, _targetSize.Value, k);
                if (Mathf.Abs(_cam.orthographicSize - _targetSize.Value) < 1e-3f) _targetSize = null;
            }
        }

        public void SetContentBounds(Bounds b) => _content = b;

        /// <summary>その場所へなめらかに移動する。</summary>
        public void FocusOn(Vector3 world, bool normalZoom = false)
        {
            _targetPos = world;
            if (normalZoom) _targetSize = normalSize;
            IsOverview = false;
        }

        /// <summary>すぐにその場所へ移動する。</summary>
        public void JumpTo(Vector3 world, float size)
        {
            transform.position = new Vector3(world.x, world.y - VisibleCenterOffsetY(size), transform.position.z);
            _cam.orthographicSize = size;
            _targetPos = null;
            _targetSize = null;
        }

        // ---------- 盤面を覆う UI ----------

        /// <summary>上下の UI が覆っている高さ（ピクセル）。</summary>
        private void CoveredPixels(out float top, out float bottom)
        {
            float h = _cam.pixelHeight;
            top = 0f;
            bottom = 0f;
            var corners = _corners;
            if (topCover != null && topCover.gameObject.activeInHierarchy)
            {
                // Screen Space - Overlay のキャンバスでは、ワールド座標がそのまま画面のピクセル座標になる
                topCover.GetWorldCorners(corners);
                top = Mathf.Clamp(h - Mathf.Min(corners[0].y, corners[2].y), 0f, h);
            }
            if (bottomCover != null && bottomCover.gameObject.activeInHierarchy)
            {
                bottomCover.GetWorldCorners(corners);
                bottom = Mathf.Clamp(Mathf.Max(corners[0].y, corners[2].y), 0f, h);
            }
        }

        /// <summary>画面の高さのうち、UI に覆われていない割合。</summary>
        private float VisibleHeightRatio()
        {
            float h = Mathf.Max(_cam.pixelHeight, 1);
            CoveredPixels(out float top, out float bottom);
            return Mathf.Clamp01((h - top - bottom) / h);
        }

        /// <summary>
        /// 見える部分の真ん中が、画面の真ん中からどれだけ上にずれているか（ワールド単位）。
        /// 下の UI が大きいほど、見える部分の真ん中は上にずれる。
        /// </summary>
        private float VisibleCenterOffsetY(float orthoSize)
        {
            float h = Mathf.Max(_cam.pixelHeight, 1);
            CoveredPixels(out float top, out float bottom);
            float centerPx = (bottom + (h - top)) * 0.5f;
            return (centerPx - h * 0.5f) * (2f * orthoSize / h);
        }

        /// <summary>全体表示と、元の表示を切り替える（ボタン用）。</summary>
        public void ToggleOverview()
        {
            if (!IsOverview)
            {
                // 戻ったときに同じ場所を映せるよう、カメラの位置ではなく「見える部分の真ん中」を覚える
                _savedSize = _cam.orthographicSize;
                _savedPos = transform.position + Vector3.up * VisibleCenterOffsetY(_savedSize);
                float aspect = Mathf.Max(_cam.aspect, 0.1f);
                // 縦は UI に覆われていない部分だけに収める
                float visible = Mathf.Max(VisibleHeightRatio(), 0.2f);
                float size = Mathf.Max(_content.size.y / 2f / visible, _content.size.x / 2f / aspect) + 1.5f;
                _targetPos = _content.center;
                _targetSize = Mathf.Clamp(size, minSize, maxSize);
                IsOverview = true;
            }
            else
            {
                _targetPos = _savedPos;
                _targetSize = _savedSize;
                IsOverview = false;
            }
        }
    }
}
