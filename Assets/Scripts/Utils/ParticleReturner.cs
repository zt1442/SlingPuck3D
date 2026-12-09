using UnityEngine;

namespace SlingPuck
{
    /// <summary>Attached to pooled particle prefabs; returns the system to its pool when done.</summary>
    public class ParticleReturner : MonoBehaviour
    {
        ParticlePool _pool;
        ParticleSystem _ps;
        float _timer;

        public void Arm(ParticlePool pool, ParticleSystem ps)
        {
            _pool = pool;
            _ps = ps;
            _timer = ps.main.duration + ps.main.startLifetime.constantMax + 0.2f;
        }

        void Update()
        {
            if (_pool == null || _ps == null) return;
            _timer -= Time.deltaTime;
            if (_timer <= 0f || !_ps.IsAlive())
            {
                var pool = _pool;
                _pool = null;
                pool.Release(_ps);
            }
        }
    }
}
