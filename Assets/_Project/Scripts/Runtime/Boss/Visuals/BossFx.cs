using System.Collections;
using LastDescent.Core;
using LastDescent.FX;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace LastDescent.Boss
{
    /// <summary>
    /// Local (non-networked) boss effects: telegraphs, shockwaves, roar and the death sequence.
    /// The <see cref="Guardian"/> calls these from client RPCs, so every machine plays them.
    /// </summary>
    public class BossFx : MonoBehaviour
    {
        [SerializeField] private CircleTelegraph _circleTelegraph;
        [SerializeField] private LineTelegraph _lineTelegraph;
        [SerializeField] private ShockwaveFx _shockwave;
        [SerializeField] private ShockwaveFx _bigBurst;
        [SerializeField] private Light2D _glow;
        [SerializeField] private Color _roarColor = new(0.85f, 0.2f, 0.35f, 0.9f);
        [SerializeField] private Color _deathColor = new(0.8f, 0.5f, 1f, 1f);

        /// <summary>Red circle marker.</summary>
        public void Circle(Vector2 center, float radius, float seconds)
        {
            var t = PoolRegistry.Get(_circleTelegraph, center, Quaternion.identity);
            if (t) t.Play(center, radius, seconds);
            FXEvents.PixelFxRadius(PixelFxId.MagicCircleCast, center, radius);
        }

        /// <summary>Red dash lane marker.</summary>
        public void Line(Vector2 from, Vector2 to, float width, float seconds)
        {
            var t = PoolRegistry.Get(_lineTelegraph, from, Quaternion.identity);
            if (t) t.Play(from, to, width, seconds);
        }

        /// <summary>Impact ring + pixel-art ground slam + shake.</summary>
        public void Impact(Vector2 position, float radius, float shake)
        {
            FXEvents.PixelFxRadius(PixelFxId.GroundSlam, position, radius);
            // Big hits crack the floor; small ones (charge end) are a heavy landing.
            FXEvents.PixelFxRadius(radius >= 2.5f ? PixelFxId.Quake : PixelFxId.HeavyLanding, position, Mathf.Max(1.5f, radius));
            var fx = PoolRegistry.Get(_shockwave, position, Quaternion.identity);
            if (fx) fx.Play(position, radius);
            if (shake > 0f) GameEvents.RaiseShake(position, shake);
        }

        /// <summary>Big purple burst (pylon break, death).</summary>
        public void Burst(Vector2 position, float radius, Color tint = default)
        {
            var fx = PoolRegistry.Get(_bigBurst ? _bigBurst : _shockwave, position, Quaternion.identity);
            if (fx) fx.Play(position, radius, tint);
        }

        /// <summary>Intro / phase-change roar: red ring, burst, shake, glow spike.</summary>
        public void Roar(Vector2 position, float strength)
        {
            var fx = PoolRegistry.Get(_shockwave, position, Quaternion.identity);
            if (fx) fx.Play(position, 7f, _roarColor);
            Burst(position, 3f, _roarColor);
            FXEvents.PixelFxRadius(PixelFxId.DarkExplosion, position, 3f);
            GameEvents.RaiseShake(position, strength);
            if (_glow) StartCoroutine(GlowSpike(2.5f, 0.6f));
        }

        /// <summary>Staggered bursts and shakes over <paramref name="seconds"/>, ending with a big flash.</summary>
        public void Death(Vector2 position, float seconds)
        {
            StartCoroutine(DeathRoutine(position, Mathf.Max(0.5f, seconds)));
        }

        private IEnumerator DeathRoutine(Vector2 position, float seconds)
        {
            const int bursts = 5;
            float step = seconds * 0.8f / bursts;
            for (int i = 0; i < bursts; i++)
            {
                Vector2 offset = Random.insideUnitCircle * 1.5f;
                Burst(position + offset, 1.5f + i * 0.4f, _deathColor);
                GameEvents.RaiseShake(position, 0.3f + 0.12f * i);
                yield return new WaitForSeconds(step);
            }
            Burst(position, 6f, Color.white);
            FXEvents.PixelFxRadius(PixelFxId.DarkExplosion, position, 6f);
            FXEvents.PixelFxRadius(PixelFxId.DissolveBurn, position, 2f);
            FXEvents.PixelFxRadius(PixelFxId.Quake, position, 7f);
            Impact(position, 9f, 1f);
            if (_glow) yield return GlowSpike(4f, seconds * 0.2f);
            if (_glow) _glow.enabled = false;
        }

        private IEnumerator GlowSpike(float multiplier, float seconds)
        {
            float baseIntensity = _glow.intensity;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                _glow.intensity = baseIntensity * Mathf.Lerp(multiplier, 1f, t / seconds);
                yield return null;
            }
            _glow.intensity = baseIntensity;
        }
    }
}
