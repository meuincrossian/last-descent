using System.Collections;
using System.Collections.Generic;
using AncientDungeon;
using LastDescent.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace LastDescent.FX
{
    /// <summary>
    /// Performs <see cref="FXEvents.Tremor"/>: repeated decaying camera shakes, falling dust above
    /// the camera and a brief flicker of every Light2D (FlickerLight2D lights via their boost).
    /// </summary>
    public class DungeonTremor : MonoBehaviour
    {
        [SerializeField, Min(0.05f)] private float _shakeInterval = 0.25f;
        [SerializeField, Min(0f)] private float _dustHeight = 5f;
        [SerializeField, Min(1)] private int _dustBursts = 3;
        [SerializeField, Range(0f, 1f)] private float _minLightFactor = 0.35f;

        private readonly List<Light2D> _lights = new();
        private readonly Dictionary<Light2D, float> _baseIntensity = new();
        private Coroutine _routine;

        private void OnEnable() => FXEvents.TremorRequested += Play;
        private void OnDisable()
        {
            FXEvents.TremorRequested -= Play;
            StopAndRestore();
        }

        /// <summary>Start a tremor (restarts if one is running).</summary>
        public void Play(float strength, float seconds)
        {
            StopAndRestore();
            _routine = StartCoroutine(Run(strength, seconds));
        }

        private IEnumerator Run(float strength, float seconds)
        {
            CacheLights();
            float start = Time.unscaledTime, nextShake = 0f, nextDust = 0f;
            float dustEvery = seconds / _dustBursts;
            while (Time.unscaledTime - start < seconds)
            {
                float t = (Time.unscaledTime - start) / seconds;
                float decay = 1f - t;
                Vector2 cam = Camera.main ? (Vector2)Camera.main.transform.position : Vector2.zero;

                if (Time.unscaledTime >= nextShake)
                {
                    GameEvents.RaiseShake(cam, strength * decay);
                    nextShake = Time.unscaledTime + _shakeInterval;
                }
                if (Time.unscaledTime >= nextDust)
                {
                    FXEvents.Spawn(FXType.DustFall, cam + Vector2.up * _dustHeight + Vector2.right * Random.Range(-4f, 4f));
                    nextDust = Time.unscaledTime + dustEvery;
                }

                float flicker = Mathf.Lerp(1f, Mathf.Lerp(_minLightFactor, 1f, Mathf.PerlinNoise(Time.unscaledTime * 18f, 0.3f)), decay);
                SetLightFactor(flicker);
                yield return null;
            }
            StopAndRestore();
        }

        private void CacheLights()
        {
            _lights.Clear();
            _baseIntensity.Clear();
            foreach (var l in FindObjectsByType<Light2D>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                _lights.Add(l);
                _baseIntensity[l] = l.intensity;
            }
        }

        private void SetLightFactor(float factor)
        {
            foreach (var l in _lights)
            {
                if (!l) continue;
                if (l.TryGetComponent(out FlickerLight2D flicker)) flicker.boost = factor;
                else l.intensity = _baseIntensity[l] * factor;
            }
        }

        private void StopAndRestore()
        {
            if (_routine != null) { StopCoroutine(_routine); _routine = null; }
            SetLightFactor(1f);
        }
    }
}
