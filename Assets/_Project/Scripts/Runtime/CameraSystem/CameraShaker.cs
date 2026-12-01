using LastDescent.Core;
using Unity.Cinemachine;
using UnityEngine;

namespace LastDescent.CameraSystem
{
    /// <summary>
    /// Turns <see cref="GameEvents.ShakeRequested"/> into Cinemachine impulses.
    /// Strength (0..1) is attenuated by the distance between the source and the camera.
    /// Needs a <see cref="CinemachineImpulseListener"/> on the CinemachineCameras.
    /// </summary>
    [RequireComponent(typeof(CinemachineImpulseSource))]
    public class CameraShaker : MonoBehaviour
    {
        [SerializeField] private CinemachineImpulseSource _source;
        [Tooltip("Where distance is measured from (usually the Main Camera).")]
        [SerializeField] private Transform _listener;
        [Tooltip("Impulse force at strength 1 and distance 0.")]
        [SerializeField, Min(0f)] private float _maxForce = 0.5f;
        [Tooltip("Shakes farther than this (units) are not felt.")]
        [SerializeField, Min(0f)] private float _falloffRadius = 16f;
        [Tooltip("Attenuated strengths below this are ignored.")]
        [SerializeField, Range(0f, 1f)] private float _minStrength = 0.02f;

        private void Reset() => _source = GetComponent<CinemachineImpulseSource>();

        private void Awake()
        {
            if (!_source) _source = GetComponent<CinemachineImpulseSource>();
        }

        private void OnEnable() => GameEvents.ShakeRequested += OnShake;
        private void OnDisable() => GameEvents.ShakeRequested -= OnShake;

        private void OnShake(Vector2 position, float strength)
        {
            var listener = _listener ? _listener : (Camera.main ? Camera.main.transform : transform);
            float distance = Vector2.Distance(position, listener.position);
            float felt = ShakeMath.Attenuate(strength, distance, _falloffRadius);
            if (felt < _minStrength || !_source) return;

            Vector2 direction = Random.insideUnitCircle.normalized;
            if (direction == Vector2.zero) direction = Vector2.down;
            _source.GenerateImpulseWithVelocity(direction * ShakeMath.Force(felt, _maxForce));
        }
    }
}
