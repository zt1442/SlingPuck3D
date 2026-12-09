using UnityEngine;

namespace SlingPuck
{
    /// <summary>
    /// Local human player: mouse / touch input translated into ShotCommands.
    /// Press a RESTING puck on your half, drag it back toward your own band,
    /// release to fire. Pull further = more power; pull diagonally = aim.
    /// This controller only produces commands — GameManager validates and
    /// applies them. One instance per side (playerIndex 0 or 1).
    /// </summary>
    public class SlingController : MonoBehaviour, IPlayerController
    {
        public int playerIndex; // set in the Inspector (0 = Player1, 1 = Player2)
        public int PlayerIndex => playerIndex;
        public PlayerSide Side => (PlayerSide)playerIndex;
        public bool IsHuman => true;

        [Header("Scene refs (wired by SceneBuilder)")]
        public LineRenderer aimGuide;
        public CameraRig cameraRig;

        GameManager _gm;
        Board _board;
        Camera _cam;
        Puck _dragged;
        Vector3 _restPos;
        Vector3 _pullPos;
        bool _dragging;
        bool _initialized;

        public void Initialize(GameManager gameManager, int seed)
        {
            _gm = gameManager;
            _board = gameManager.board;
            _cam = Camera.main;
            _initialized = true;
        }

        public void Tick(float deltaTime)
        {
            if (!_initialized || !enabled) return;
            if (_gm.Phase != GamePhase.Playing) { CancelDrag(); return; }
            HandleMouse();
            HandleTouch();
        }

        public void OnRoundStarted() => CancelDrag();
        public void OnRoundEnded() => CancelDrag();

        void HandleMouse()
        {
            if (Input.GetMouseButtonDown(0)) TryGrab(Input.mousePosition);
            else if (Input.GetMouseButton(0) && _dragging) DragTo(Input.mousePosition);
            else if (Input.GetMouseButtonUp(0) && _dragging) Release();
        }

        void HandleTouch()
        {
            if (Input.touchCount == 0) return;
            var t = Input.GetTouch(0);
            if (t.phase == TouchPhase.Began) TryGrab(t.position);
            else if ((t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary) && _dragging) DragTo(t.position);
            else if ((t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) && _dragging) Release();
        }

        void TryGrab(Vector2 screenPos)
        {
            if (_dragging || _gm.Phase != GamePhase.Playing) return;
            var ray = _cam.ScreenPointToRay(screenPos);
            if (!Physics.Raycast(ray, out RaycastHit hit, 50f)) return;
            var puck = hit.collider.GetComponent<Puck>();
            if (puck == null || !puck.IsResting) return;
            if (_board.HalfOf(puck.transform.position) != Side) return;

            _dragged = puck;
            _restPos = puck.transform.position;
            _pullPos = _restPos;
            _dragging = true;
            _dragged.HoldAt(_restPos);
            UpdateAimVisuals();
        }

        void DragTo(Vector2 screenPos)
        {
            // Total input path: a drag can only exist after a successful
            // grab, but never assume it — a failed grab (raycast hit a
            // moving puck, or one on the wrong half) leaves _dragged null,
            // and dereferencing it here threw NullReferenceException in
            // QA harness runs 6 and 9 (intermittent: depends on which puck
            // the end-on camera ray hits first). No drag, no-op.
            if (!_dragging || _dragged == null) return;
            if (!_board.ScreenToBoard(screenPos, _cam, out Vector3 boardPos)) return;

            // Clamp the pull: inside your own half, within max pull of the rest spot.
            var cfg = _gm.boardConfig;
            Vector3 offset = boardPos - _restPos;
            offset.y = 0f;
            if (offset.magnitude > cfg.maxPullDistance)
                offset = offset.normalized * cfg.maxPullDistance;
            Vector3 clamped = _restPos + offset;
            float edge = _board.HalfLength - cfg.puckRadius - 0.1f;
            float halfEdge = _board.HalfWidth - cfg.puckRadius - 0.1f;
            clamped.x = Mathf.Clamp(clamped.x, -edge, edge);
            clamped.z = Mathf.Clamp(clamped.z, -halfEdge, halfEdge);
            // Never cross the centre line while dragging.
            if (Side == PlayerSide.Player1) clamped.x = Mathf.Min(clamped.x, -cfg.puckRadius - 0.05f);
            else clamped.x = Mathf.Max(clamped.x, cfg.puckRadius + 0.05f);

            _pullPos = clamped;
            _dragged.HoldAt(_pullPos);
            _board.BandFor(Side).ShowPull(_pullPos);
            UpdateAimVisuals();
        }

        void Release()
        {
            // No drag in progress (e.g. a failed grab): nothing to release.
            if (!_dragging) return;
            var cfg = _gm.boardConfig;
            float pull = Vector3.Distance(_restPos, _pullPos);
            _board.BandFor(Side).Release();
            HideAimVisuals();
            _dragging = false;

            if (_dragged == null) return;
            if (pull < cfg.minPullToFire)
            {
                // Too short: cancelled shot, puck slides back to its rest spot.
                _dragged.Teleport(_restPos);
                _dragged = null;
                return;
            }

            Vector3 dir = (_restPos - _pullPos);
            dir.y = 0f;
            dir.Normalize();
            var cmd = new ShotCommand(_dragged.Id, dir, pull / cfg.maxPullDistance, Time.time, playerIndex);
            _dragged = null;
            _gm.SubmitCommand(cmd);
        }

        void CancelDrag()
        {
            if (!_dragging) return;
            _dragging = false;
            HideAimVisuals();
            _board.BandFor(Side).Release();
            if (_dragged != null) { _dragged.Teleport(_restPos); _dragged = null; }
        }

        void UpdateAimVisuals()
        {
            if (aimGuide == null) return;
            Vector3 dir = (_restPos - _pullPos); dir.y = 0f;
            float pull = dir.magnitude;
            if (pull < 0.05f) { HideAimVisuals(); return; }
            dir.Normalize();
            float power = pull / _gm.boardConfig.maxPullDistance;
            Vector3 from = _restPos; from.y = 0.15f;
            Vector3 to = from + dir * (1.2f + power * 2.6f);
            aimGuide.positionCount = 2;
            aimGuide.SetPosition(0, from);
            aimGuide.SetPosition(1, to);
            aimGuide.enabled = true;
            UIManager.Instance?.SetPower(power);
        }

        void HideAimVisuals()
        {
            if (aimGuide != null) aimGuide.enabled = false;
            UIManager.Instance?.SetPower(0f);
        }

        // ------------------------------------------------------------------
        // Editor / screenshot staging: show an aim guide without input.
        // Uses GameManager.Instance so it also works in edit mode.
        // ------------------------------------------------------------------
        public void DebugShowAim(Puck puck, Vector3 pullOffset, float power)
        {
            if (puck == null) return;
            var gm = GameManager.Instance;
            var board = gm.board;
            _restPos = puck.transform.position;
            _pullPos = _restPos + pullOffset;
            puck.HoldAt(_pullPos);
            var band = board.BandFor(Side);
            band.ShowPull(_pullPos);
            band.Refresh();
            Vector3 dir = (_restPos - _pullPos); dir.y = 0f; dir.Normalize();
            if (aimGuide != null)
            {
                Vector3 from = _restPos; from.y = 0.15f;
                aimGuide.positionCount = 2;
                aimGuide.SetPosition(0, from);
                aimGuide.SetPosition(1, from + dir * (1.2f + power * 2.6f));
                aimGuide.enabled = true;
            }
            UIManager.Instance?.SetPower(power);
        }
    }
}
