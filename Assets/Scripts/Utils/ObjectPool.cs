using System.Collections.Generic;
using UnityEngine;

namespace SlingPuck
{
    /// <summary>
    /// Generic object pool over PRE-PLACED instances only: the pool is built
    /// from an array of objects that already exist in the scene (wired in the
    /// Inspector via the owning component). It never creates or removes
    /// anything at runtime. Get() on an exhausted pool logs an error and
    /// returns null — pools are sized to the documented worst case so this
    /// never happens in play.
    /// </summary>
    public class ObjectPool<T> where T : Component
    {
        readonly T[] _all;
        readonly Queue<T> _free = new Queue<T>();

        /// <summary>Build the pool from pre-placed instances. Null entries are skipped (and logged).</summary>
        public ObjectPool(T[] preplaced)
        {
            _all = preplaced ?? new T[0];
            foreach (var inst in _all)
            {
                if (inst == null)
                {
                    Debug.LogError("ObjectPool<" + typeof(T).Name + ">: a pre-placed instance is missing — wire all pool objects in the Inspector.");
                    continue;
                }
                inst.gameObject.SetActive(false);
                _free.Enqueue(inst);
            }
        }

        public int Capacity => _all.Length;
        public int FreeCount => _free.Count;

        /// <summary>Hand out a free instance, or null (with an error) when the pool is exhausted.</summary>
        public T Get()
        {
            if (_free.Count == 0)
            {
                Debug.LogError("ObjectPool<" + typeof(T).Name + ">: pool exhausted (capacity " + _all.Length + ") — size the pool to the worst case in the scene.");
                return null;
            }
            T inst = _free.Dequeue();
            inst.gameObject.SetActive(true);
            return inst;
        }

        public void Release(T inst)
        {
            if (inst == null) return;
            inst.gameObject.SetActive(false);
            _free.Enqueue(inst);
        }

        public void ReleaseAll()
        {
            foreach (var inst in _all)
                if (inst != null && inst.gameObject.activeSelf) Release(inst);
        }
    }

    /// <summary>Pool of one-shot ParticleSystems (gate bursts, win confetti, dust). Pre-placed under the FxPool transform in the scene.</summary>
    public class ParticlePool
    {
        readonly ObjectPool<ParticleSystem> _pool;

        /// <summary>Build the pool from pre-placed ParticleSystems (14 bursts = documented worst case: 7 live impact bursts + 1 gate + 5 confetti, +1 spare).</summary>
        public ParticlePool(ParticleSystem[] preplaced)
        {
            _pool = new ObjectPool<ParticleSystem>(preplaced);
        }

        public void Burst(Vector3 position, Color color, float size = 1f)
        {
            var ps = _pool.Get();
            if (ps == null) return;
            ps.transform.position = position;
            var main = ps.main;
            main.startColor = color;
            main.startSizeMultiplier = size;
            ps.Clear();
            ps.Play();
            // Return to the pool when the burst finishes.
            ps.GetComponent<ParticleReturner>()?.Arm(this, ps);
        }

        public void Release(ParticleSystem ps) => _pool.Release(ps);
    }
}
