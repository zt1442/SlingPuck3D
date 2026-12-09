using UnityEngine;

namespace SlingPuck
{
    /// <summary>
    /// Game camera: a fixed high angled view of the whole board (like the
    /// product photo), with a subtle drift toward the action and a small
    /// trauma-based shake on hard shots and gate crossings.
    /// </summary>
    public class CameraRig : MonoBehaviour
    {
        public float followStrength = 0.12f;
        public float shakeDecay = 1.6f;

        Camera _cam;
        Vector3 _basePos;
        float _trauma;
        Vector3 _lookTarget;

        void Awake()
        {
            _cam = GetComponent<Camera>();
            _basePos = transform.position;
            _lookTarget = Vector3.zero;
        }

        void OnEnable()
        {
            GameEvents.ShotFired += OnShotFired;
            GameEvents.GateCrossed += OnGateCrossed;
        }

        void OnDisable()
        {
            GameEvents.ShotFired -= OnShotFired;
            GameEvents.GateCrossed -= OnGateCrossed;
        }

        void OnShotFired(ShotCommand cmd)
        {
            if (cmd.power > 0.75f) AddShake(0.25f * cmd.power);
        }

        void OnGateCrossed(Vector3 pos, PlayerSide entered) => AddShake(0.18f);

        public void AddShake(float amount) => _trauma = Mathf.Min(1f, _trauma + amount);

        void LateUpdate()
        {
            // Drift the look target toward the fastest moving puck.
            Vector3 focus = Vector3.zero;
            float bestSpeed = 2f;
            var gm = GameManager.Instance;
            if (gm != null && gm.Phase == GamePhase.Playing)
            {
                foreach (var puck in gm.Pucks)
                {
                    if (puck == null) continue;
                    float s = puck.Velocity.magnitude;
                    if (s > bestSpeed) { bestSpeed = s; focus = puck.transform.position; }
                }
            }
            _lookTarget = Vector3.Lerp(_lookTarget, focus * followStrength, Time.deltaTime * 2f);

            _trauma = Mathf.Max(0f, _trauma - shakeDecay * Time.deltaTime);
            float shake = _trauma * _trauma;
            Vector3 offset = new Vector3(
                (Mathf.PerlinNoise(Time.time * 31f, 0f) - 0.5f) * 0.3f * shake,
                (Mathf.PerlinNoise(0f, Time.time * 29f) - 0.5f) * 0.3f * shake,
                0f);
            Vector3 pos = _basePos + offset;
            transform.position = pos;
            transform.rotation = Quaternion.LookRotation((_lookTarget - pos).normalized, Vector3.up);
        }
    }
}
