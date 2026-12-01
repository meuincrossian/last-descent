using System.Collections.Generic;
using PrimeTween;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace LastDescent.Flow
{
    /// <summary>
    /// Local visual in the boss vestibule: three light beams (one per shard colour) grow from their origins
    /// and converge on the boss gate, then flash. The director opens the gate when it ends.
    /// </summary>
    public class ResonanceFX : MonoBehaviour
    {
        [SerializeField] private Transform[] _origins = new Transform[3];
        [SerializeField] private Transform _gate;
        [SerializeField] private Material _beamMaterial;
        [SerializeField] private Light2D _gateLight;
        [SerializeField, Min(0.01f)] private float _beamWidth = 0.25f;

        private readonly List<LineRenderer> _beams = new();

        /// <summary>Play over <paramref name="seconds"/> with one colour per beam.</summary>
        public void Play(IReadOnlyList<Color> colors, float seconds)
        {
            if (!_gate) return;
            Vector3 target = _gate.position + Vector3.up * 1.5f;
            for (int i = 0; i < _origins.Length; i++)
            {
                if (!_origins[i]) continue;
                var beam = Beam(i);
                var color = i < colors.Count ? colors[i] : Color.white;
                beam.startColor = color;
                beam.endColor = new Color(color.r, color.g, color.b, 0.6f);
                Vector3 from = _origins[i].position;
                beam.SetPosition(0, from);
                beam.SetPosition(1, from);
                beam.enabled = true;
                var b = beam;
                Tween.Custom(0f, 1f, seconds * 0.7f, t => { if (b) b.SetPosition(1, Vector3.Lerp(from, target, t)); }, Ease.InOutSine);
                Tween.Custom(_beamWidth * 0.3f, _beamWidth, seconds * 0.7f, w => { if (b) b.widthMultiplier = w; });
            }

            Sequence.Create()
                .ChainDelay(seconds * 0.7f)
                .ChainCallback(Flash)
                .ChainDelay(seconds * 0.3f + 0.4f)
                .ChainCallback(FadeOut);
        }

        private void Flash()
        {
            if (!_gateLight) return;
            _gateLight.enabled = true;
            Tween.Custom(0f, 4f, 0.25f, v => { if (_gateLight) _gateLight.intensity = v; }, Ease.OutQuad, 2, CycleMode.Yoyo);
        }

        private void FadeOut()
        {
            foreach (var b in _beams)
            {
                if (!b) continue;
                var beam = b;
                Tween.Custom(beam.widthMultiplier, 0f, 0.5f, w => { if (beam) beam.widthMultiplier = w; })
                    .OnComplete(() => { if (beam) beam.enabled = false; });
            }
        }

        private LineRenderer Beam(int i)
        {
            while (_beams.Count <= i)
            {
                var go = new GameObject($"Beam{_beams.Count}");
                go.transform.SetParent(transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = true;
                lr.positionCount = 2;
                lr.sharedMaterial = _beamMaterial;
                lr.sortingLayerName = Core.Layers.SortFX;
                lr.numCapVertices = 4;
                lr.enabled = false;
                _beams.Add(lr);
            }
            return _beams[i];
        }

        /// <summary>Builder use.</summary>
        public void EditorSet(Transform[] origins, Transform gate) { _origins = origins; _gate = gate; }
    }
}
