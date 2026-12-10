using UnityEngine;

namespace SlingPuck
{
    /// <summary>
    /// One puck: flat cylinder with real 3D physics (Rigidbody + low-friction
    /// Physics Material, rotation frozen except around Y so it slides flat).
    /// Reports gate crossings and impacts to the core via GameEvents; the
    /// puck itself never decides scores or wins.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Puck : MonoBehaviour
    {
        public int Id { get; private set; }
        public PlayerSide HomeSide { get; private set; }
        public int LastShotBy { get; private set; } = -1;
        public Vector3 Velocity => _rb != null ? _rb.linearVelocity : Vector3.zero;
        public bool IsResting => _rb != null && _rb.linearVelocity.magnitude < GameManager.Instance.puckConfig.restVelocity;
        /// <summary>True while the player is dragging this puck (kinematic hold).</summary>
        public bool IsHeld => _kinematicHeld;
        public bool IsOffBoard
        {
            get
            {
                var p = transform.position;
                var c = GameManager.Instance.boardConfig;
                return p.y < -1f || Mathf.Abs(p.x) > c.boardLength * 0.5f + 1.5f || Mathf.Abs(p.z) > c.boardWidth * 0.5f + 1.5f;
            }
        }

        Rigidbody _rb;
        TrailRenderer _trail;
        Board _board;
        float _prevX;
        bool _kinematicHeld;

        [Header("Materials (wired by SceneBuilder)")]
        public Material blackMaterial;
        public Material whiteMaterial;

        [Header("Visual (wired in the Puck prefab — see ARCHITECTURE.md §7)")]
        [Tooltip("Child holding the MeshFilter/MeshRenderer (\"Visual\"). Squash/stretch scales ONLY this child, never the root — the Rigidbody + BoxCollider on the root are never touched by the cosmetic animation.")]
        public Transform visual;

        // Squash/stretch spring (cosmetic only): factors multiply the visual's
        // base scale; they decay back to 1 every frame. Launch stretches the
        // puck along its travel direction; hard impacts squash it flat.
        Vector3 _baseVisualScale = Vector3.one;
        Vector3 _squashFactors = Vector3.one;
        bool _baseCaptured;

        void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _trail = GetComponent<TrailRenderer>();
            EnsureVisual();
        }

        void EnsureRefs()
        {
            // Awake does not run for objects instantiated in edit mode
            // (screenshot staging), so fetch lazily.
            if (_rb == null) _rb = GetComponent<Rigidbody>();
            if (_trail == null) _trail = GetComponent<TrailRenderer>();
            EnsureVisual();
        }

        void EnsureVisual()
        {
            if (visual == null)
            {
                var rend = GetComponentInChildren<MeshRenderer>();
                if (rend != null) visual = rend.transform;
                else Debug.LogError("Puck: no Visual child with a MeshRenderer — the Puck prefab must hold the mesh on a \"Visual\" child (see ARCHITECTURE.md §7).");
            }
            if (visual != null && !_baseCaptured)
            {
                _baseVisualScale = visual.localScale;
                _baseCaptured = true;
            }
        }

        public void Setup(int id, PlayerSide homeSide, Vector3 spawnPos)
        {
            EnsureRefs();
            Id = id;
            HomeSide = homeSide;
            LastShotBy = -1;
            transform.position = spawnPos;
            transform.rotation = Quaternion.identity;
            _prevX = spawnPos.x;
            var rend = visual != null ? visual.GetComponent<Renderer>() : GetComponent<Renderer>();
            if (rend != null) rend.material = homeSide == PlayerSide.Player1 ? blackMaterial : whiteMaterial;
            _squashFactors = Vector3.one;
            ApplySquash();
            var cfg = GameManager.Instance.puckConfig;
            _rb.mass = cfg.mass;
            _rb.linearDamping = cfg.drag;
            _rb.angularDamping = cfg.angularDrag;
            // Rotation FULLY frozen (Phase 4 QA, 2026-12-09): the puck is a
            // round disc visually but its collider is a 0.75 x 0.28 x 0.75
            // BOX, and Y rotation used to be free. A yawed box's corner
            // reaches 0.375*(cos+sin) = 0.53 in z at 45 deg — past the
            // gate-post inner edge (gate half-width 0.575 minus post radius
            // 0.09 = 0.485) — so a straight centre gate shot with a yawed
            // puck bounced off the post instead of crossing (proven by
            // SuddenDeathProbe: 0-deg shot crosses, 45-deg shot rebounds at
            // x=-0.44 with -5.5 u/s). Yaw is invisible on a round disc, so
            // the bounce looked like a phantom deflection. Freezing Y keeps
            // the box axis-aligned: gate clearance is always 0.375 < 0.485.
            // NOTE: position Y is deliberately NOT frozen (Phase 4 QA,
            // 2026-12-09): freezing Y made deep puck-puck overlaps
            // unresolvable — for two flat boxes the minimum-penetration axis
            // is Y, which the freeze blocks, so pucks rested interpenetrated
            // (0.19 apart in a 60-shot stress run). With Y free the solver
            // pushes overlapping pucks up and they settle back down; a puck
            // that still comes to rest stacked on another is corrected by
            // GameManager (snap to a free spot on its half, see FixedUpdate).
            _rb.constraints = RigidbodyConstraints.FreezeRotation;
            SetTrail(false);
        }

        void Update()
        {
            // Squash/stretch spring: decay back to the rest shape. Cosmetic
            // only — this touches the Visual child's scale, never the
            // Rigidbody or the collider on the root.
            if (visual == null || _squashFactors == Vector3.one) return;
            float k = 1f - Mathf.Exp(-8f * Time.deltaTime);
            _squashFactors = Vector3.Lerp(_squashFactors, Vector3.one, k);
            if ((_squashFactors - Vector3.one).sqrMagnitude < 0.0001f) _squashFactors = Vector3.one;
            ApplySquash();
        }

        void ApplySquash()
        {
            if (visual == null) return;
            visual.localScale = Vector3.Scale(_baseVisualScale, _squashFactors);
        }

        /// <summary>Stretch along a travel direction (called on launch).</summary>
        void Stretch(Vector3 velocity)
        {
            if (visual == null || velocity.sqrMagnitude < 0.01f) return;
            // Face the Visual's local Z along the travel direction (world
            // rotation — the root may have spun around Y).
            float yaw = Mathf.Atan2(velocity.x, velocity.z) * Mathf.Rad2Deg;
            visual.rotation = Quaternion.Euler(0f, yaw, 0f);
            _squashFactors = new Vector3(0.85f, 1.1f, 1.3f);
            ApplySquash();
        }

        /// <summary>Squash flat on a hard impact (called from OnCollisionEnter).</summary>
        void Squash()
        {
            if (visual == null) return;
            _squashFactors = new Vector3(1.18f, 0.65f, 1.18f);
            ApplySquash();
        }

        void FixedUpdate()
        {
            // Gate crossing: X sign flipped while inside the gate slot.
            float x = transform.position.x;
            if (Mathf.Sign(x) != Mathf.Sign(_prevX) && _prevX != 0f)
            {
                float z = transform.position.z;
                if (Mathf.Abs(z) < GameManager.Instance.boardConfig.gateWidth * 0.5f)
                {
                    PlayerSide entered = x > 0f ? PlayerSide.Player2 : PlayerSide.Player1;
                    GameManager.Instance.NotifyGateCrossed(this, entered);
                }
            }
            _prevX = x;
            if (_trail != null) _trail.emitting = _rb.linearVelocity.magnitude > 1.5f;

            // Puck-pop cap (polish, 2026-12-10): in hard pile-ups the solver
            // ejects an overlapping puck upward to y≈1.40. Real pucks slide
            // flat and cannot fly; cap the rise to just over one puck
            // thickness above rest so overlaps can still separate (the solver
            // needs the Y axis for flat boxes) and then settle. Anything that
            // still rests high is handled by GameManager's stacked-snap.
            float maxY = GameManager.Instance.board.PuckRestY() + 0.30f;
            if (transform.position.y > maxY)
            {
                var p = transform.position;
                p.y = maxY;
                transform.position = p;
                var v = _rb.linearVelocity;
                if (v.y > 0f) { v.y = 0f; _rb.linearVelocity = v; }
            }
        }

        void OnCollisionEnter(Collision collision)
        {
            float strength = collision.relativeVelocity.magnitude;
            float threshold = GameManager.Instance.puckConfig.impactSoundThreshold;
            if (strength > threshold)
            {
                Squash();
                Vector3 pos = collision.contacts.Length > 0 ? collision.contacts[0].point : transform.position;
                GameEvents.RaisePuckImpacted(pos, Mathf.Clamp01(strength / 10f));
            }
        }

        /// <summary>Called only by GameManager.ApplyShot (the command pipeline).</summary>
        public void Launch(Vector3 velocity, int playerIndex)
        {
            LastShotBy = playerIndex;
            ReleaseHold();
            _rb.linearVelocity = velocity;
            _rb.angularVelocity = Vector3.zero;
            Stretch(velocity);
            SetTrail(true);
        }

        /// <summary>While the player drags the puck, physics holds it still.</summary>
        public void HoldAt(Vector3 pos)
        {
            EnsureRefs();
            _kinematicHeld = true;
            _rb.isKinematic = true;
            _rb.linearVelocity = Vector3.zero;
            transform.position = pos;
        }

        public void ReleaseHold()
        {
            if (!_kinematicHeld) return;
            _kinematicHeld = false;
            _rb.isKinematic = false;
        }

        public void Teleport(Vector3 pos)
        {
            EnsureRefs();
            ReleaseHold();
            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
            transform.position = pos;
            // A teleport fully resets the puck's state: rotation included.
            // (Pre-fix, yaw survived Teleport, so a puck that had spun
            // during a rally kept its yaw after a respawn/clear-lane move
            // and could clip the gate posts — see the FreezeRotation note
            // in Setup.)
            transform.rotation = Quaternion.identity;
            _prevX = pos.x;
        }

        public void Respawn(Vector3 pos)
        {
            Teleport(pos);
            SetTrail(false);
        }

        void SetTrail(bool on)
        {
            if (_trail != null) { _trail.enabled = on; _trail.Clear(); }
        }
    }
}
