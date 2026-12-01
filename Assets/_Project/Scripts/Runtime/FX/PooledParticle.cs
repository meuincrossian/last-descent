using LastDescent.Core;
using UnityEngine;

namespace LastDescent.FX
{
    /// <summary>
    /// A one-shot ParticleSystem living in <see cref="PoolRegistry"/>: plays when taken from the
    /// pool and returns itself when the system stops (main.stopAction = Callback).
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    public class PooledParticle : MonoBehaviour, IPooled
    {
        private ParticleSystem _system;
        private Vector3 _baseScale = Vector3.one;

        private void Awake()
        {
            _system = GetComponent<ParticleSystem>();
            _baseScale = transform.localScale;
            var main = _system.main;
            main.stopAction = ParticleSystemStopAction.Callback;
        }

        /// <summary>Uniform size multiplier for the next play.</summary>
        public void SetScale(float scale) => transform.localScale = _baseScale * Mathf.Max(0.05f, scale);

        /// <inheritdoc/>
        public void OnTakenFromPool()
        {
            if (!_system) Awake();
            _system.Clear(true);
            _system.Play(true);
        }

        private void OnParticleSystemStopped() => PoolRegistry.Release(gameObject);
    }
}
