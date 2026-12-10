using UnityEngine;

namespace LastDescent.FX
{
    /// <summary>
    /// One playing pixelfx effect: steps through the sheet's frames on scaled time, then returns itself
    /// to <see cref="PixelFxPlayer"/>'s pool. Created by <see cref="PixelFxPlayer"/>; not meant to be added by hand.
    /// </summary>
    [AddComponentMenu("")]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class PixelFxInstance : MonoBehaviour
    {
        private SpriteRenderer _renderer;
        private PixelFxSheet _sheet;
        private int _frame;
        private float _time;

        private void Awake() => _renderer = GetComponent<SpriteRenderer>();

        internal void Play(PixelFxSheet sheet, Color tint)
        {
            _renderer.color = tint;
            _sheet = sheet;
            _frame = 0;
            _time = 0f;
            _renderer.sprite = sheet.Frames[0];
        }

        private void Update()
        {
            if (_sheet == null) return;
            _time += Time.deltaTime;
            while (_time >= _sheet.Seconds[_frame])
            {
                _time -= _sheet.Seconds[_frame];
                if (++_frame >= _sheet.Frames.Length)
                {
                    _sheet = null;
                    _renderer.sprite = null;
                    PixelFxPlayer.Release(this);
                    return;
                }
            }
            _renderer.sprite = _sheet.Frames[_frame];
        }
    }
}
