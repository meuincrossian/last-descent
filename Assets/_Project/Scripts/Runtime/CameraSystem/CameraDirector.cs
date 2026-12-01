using System.Collections;
using Unity.Cinemachine;
using UnityEngine;

namespace LastDescent.CameraSystem
{
    /// <summary>
    /// Plays cutscene shots requested through <see cref="CameraShots"/>: raises a second,
    /// high-priority CinemachineCamera onto the target and lets the brain blend in and out.
    /// </summary>
    public class CameraDirector : MonoBehaviour
    {
        [SerializeField] private CinemachineBrain _brain;
        [SerializeField] private CinemachineCamera _focusCamera;
        [Tooltip("Helper transform used for FocusAt (fixed world points).")]
        [SerializeField] private Transform _anchor;
        [SerializeField] private int _activePriority = 100;
        [SerializeField] private int _idlePriority = -10;
        [SerializeField] private CinemachineBlendDefinition.Styles _blendStyle = CinemachineBlendDefinition.Styles.EaseInOut;

        private CinemachineBlendDefinition _defaultBlend;
        private Coroutine _shot;

        private void Awake()
        {
            if (_brain) _defaultBlend = _brain.DefaultBlend;
            if (_focusCamera) _focusCamera.Priority = _idlePriority;
        }

        private void OnEnable()
        {
            CameraShots.FocusRequested += Play;
            CameraShots.FocusAtRequested += PlayAt;
            CameraShots.CancelRequested += Cancel;
        }

        private void OnDisable()
        {
            CameraShots.FocusRequested -= Play;
            CameraShots.FocusAtRequested -= PlayAt;
            CameraShots.CancelRequested -= Cancel;
            Cancel();
        }

        /// <summary>Focus on a moving target.</summary>
        public void Play(Transform target, float hold, float blend)
        {
            if (!_focusCamera || !target) return;
            if (_shot != null) StopCoroutine(_shot);
            _shot = StartCoroutine(Shot(target, hold, blend));
        }

        /// <summary>Focus on a fixed world point.</summary>
        public void PlayAt(Vector2 position, float hold, float blend)
        {
            if (!_anchor) _anchor = new GameObject("Focus Anchor").transform;
            _anchor.position = position;
            Play(_anchor, hold, blend);
        }

        /// <summary>Return to gameplay immediately (with the default blend).</summary>
        public void Cancel()
        {
            if (_shot != null) { StopCoroutine(_shot); _shot = null; }
            if (_focusCamera) _focusCamera.Priority = _idlePriority;
            if (_brain) _brain.DefaultBlend = _defaultBlend;
            CameraShots.SetPlaying(false);
        }

        private IEnumerator Shot(Transform target, float hold, float blend)
        {
            CameraShots.SetPlaying(true);
            if (_brain) _brain.DefaultBlend = new CinemachineBlendDefinition(_blendStyle, blend);
            _focusCamera.Target.TrackingTarget = target;
            _focusCamera.ForceCameraPosition(new Vector3(target.position.x, target.position.y, -10f), Quaternion.identity);
            _focusCamera.Priority = _activePriority;

            yield return new WaitForSecondsRealtime(blend + hold);
            _focusCamera.Priority = _idlePriority;
            yield return new WaitForSecondsRealtime(blend);

            if (_brain) _brain.DefaultBlend = _defaultBlend;
            _shot = null;
            CameraShots.SetPlaying(false);
        }
    }
}
