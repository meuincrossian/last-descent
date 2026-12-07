using LastDescent.Core;
using TMPro;
using UnityEngine;

namespace LastDescent.UI
{
    /// <summary>
    /// Applies the player's text-size option (<see cref="PlayerOptions.TextScale"/>) to one TMP label, live.
    /// Above 100% the label auto-sizes between its base size and base × scale, so it grows only as far as its rect
    /// allows and never spills out of a fixed layout (it never gets smaller than the base size).
    /// Usage: <c>ScaledText.Attach(label);</c> right after the label's font size is set.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ScaledText : MonoBehaviour
    {
        private TMP_Text _text;
        private float _base;

        /// <summary>Make <paramref name="text"/> follow the text-size option; its current font size counts as 100%.</summary>
        public static void Attach(TMP_Text text)
        {
            var scaled = text.gameObject.AddComponent<ScaledText>();
            scaled._text = text;
            scaled._base = text.fontSize;
            scaled.Apply();
        }

        private void OnEnable()
        {
            PlayerOptions.Changed += Apply;
            Apply();
        }

        private void OnDisable() => PlayerOptions.Changed -= Apply;

        private void Apply()
        {
            if (!_text) return; // OnEnable runs inside AddComponent, before Attach sets the label
            float scale = Mathf.Clamp(PlayerOptions.TextScale, 1f, 1.5f);
            _text.enableAutoSizing = scale > 1f;
            _text.fontSizeMin = _base;
            _text.fontSizeMax = _base * scale;
            if (scale <= 1f) _text.fontSize = _base;
        }
    }
}
