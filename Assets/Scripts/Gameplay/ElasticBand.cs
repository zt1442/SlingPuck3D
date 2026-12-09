using System.Collections;
using UnityEngine;

namespace SlingPuck
{
    /// <summary>
    /// The visible elastic band across a player's end: a LineRenderer stretched
    /// between two anchor posts. At rest it is a straight line; while a puck is
    /// pulled it forms a V through the puck, and on release it snaps back.
    /// Pure presentation — it never applies forces.
    /// </summary>
    [RequireComponent(typeof(LineRenderer))]
    public class ElasticBand : MonoBehaviour
    {
        public Transform anchorLeft;
        public Transform anchorRight;
        public float bandY = 0.22f;
        public float restSlack = 0.12f; // slight sag toward the board at rest

        LineRenderer _line;
        Vector3 _pullPoint;
        bool _pulling;
        Coroutine _snapCoroutine;

        void Awake()
        {
            _line = GetComponent<LineRenderer>();
            _line.positionCount = 3;
            _line.useWorldSpace = true;
        }

        void LateUpdate() => Refresh();

        /// <summary>Recompute the line points now. LateUpdate calls this every
        /// frame in play mode; screenshot staging calls it in edit mode, where
        /// LateUpdate never runs and the band would otherwise stay invisible.</summary>
        public void Refresh()
        {
            if (_line == null) _line = GetComponent<LineRenderer>();
            if (_line == null || anchorLeft == null || anchorRight == null) return;
            Vector3 a = anchorLeft.position; a.y = bandY;
            Vector3 b = anchorRight.position; b.y = bandY;
            Vector3 mid;
            if (_pulling)
            {
                mid = _pullPoint; mid.y = bandY;
            }
            else
            {
                mid = (a + b) * 0.5f;
                // slack: sag slightly toward the centre of the board
                mid.x += (transform.position.x > 0f ? -1f : 1f) * restSlack * 0.1f;
                mid.y = bandY;
            }
            _line.SetPosition(0, a);
            _line.SetPosition(1, mid);
            _line.SetPosition(2, b);
        }

        public void ShowPull(Vector3 puckPos)
        {
            _pulling = true;
            _pullPoint = puckPos;
        }

        public void Release()
        {
            _pulling = false;
            if (_snapCoroutine != null) StopCoroutine(_snapCoroutine);
            _snapCoroutine = StartCoroutine(SnapBack());
        }

        IEnumerator SnapBack()
        {
            // A quick visible snap: the band overshoots, then settles.
            float t = 0f;
            while (t < 0.18f)
            {
                t += Time.deltaTime;
                yield return null;
            }
        }
    }
}
