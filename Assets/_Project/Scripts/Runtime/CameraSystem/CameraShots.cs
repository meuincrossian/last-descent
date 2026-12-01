using System;
using LastDescent.Core;
using UnityEngine;

namespace LastDescent.CameraSystem
{
    /// <summary>
    /// Static entry points for cutscene camera shots. Any feature can call these without a
    /// reference to the camera rig; <see cref="CameraDirector"/> (in the CameraRig prefab) performs them.
    /// Calls with no director in the scene are ignored. Times are real seconds (unaffected by hit-stop).
    /// </summary>
    public static class CameraShots
    {
        /// <summary>Raised by <see cref="Focus"/>. Args: target, hold seconds, blend seconds.</summary>
        public static event Action<Transform, float, float> FocusRequested;
        /// <summary>Raised by <see cref="FocusAt"/>. Args: world position, hold seconds, blend seconds.</summary>
        public static event Action<Vector2, float, float> FocusAtRequested;
        /// <summary>Raised by <see cref="Cancel"/>.</summary>
        public static event Action CancelRequested;
        /// <summary>Raised by the director when a shot starts.</summary>
        public static event Action ShotStarted;
        /// <summary>Raised by the director when the camera is back on the player.</summary>
        public static event Action ShotEnded;

        /// <summary>True while a cutscene shot is on screen.</summary>
        public static bool IsPlaying { get; private set; }

        /// <summary>Blend to <paramref name="target"/>, hold, then blend back to the player.</summary>
        public static void Focus(Transform target, float hold = 1.5f, float blend = 0.6f)
        {
            if (target) FocusRequested?.Invoke(target, Mathf.Max(0f, hold), Mathf.Max(0f, blend));
        }

        /// <summary>Same as <see cref="Focus"/> but on a fixed world point.</summary>
        public static void FocusAt(Vector2 position, float hold = 1.5f, float blend = 0.6f) =>
            FocusAtRequested?.Invoke(position, Mathf.Max(0f, hold), Mathf.Max(0f, blend));

        /// <summary>Cut the current shot short and return to the player.</summary>
        public static void Cancel() => CancelRequested?.Invoke();

        /// <summary>Preset: a gate slams shut (role split, room lock). Quick look + heavy shake.</summary>
        public static void GateSlam(Vector2 gatePosition)
        {
            FocusAt(gatePosition, 0.8f, 0.35f);
            GameEvents.RaiseShake(gatePosition, 0.8f);
        }

        /// <summary>Preset: boss intro. Slow push to the boss and a long hold.</summary>
        public static void BossIntro(Transform boss) => Focus(boss, 2.5f, 1.2f);

        /// <summary>Preset: the four seal shards assemble into the Ancient Seal.</summary>
        public static void SealAssembly(Vector2 position) => FocusAt(position, 2f, 0.8f);

        /// <summary>Director only: report shot state.</summary>
        internal static void SetPlaying(bool playing)
        {
            if (IsPlaying == playing) return;
            IsPlaying = playing;
            (playing ? ShotStarted : ShotEnded)?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            FocusRequested = null; FocusAtRequested = null; CancelRequested = null;
            ShotStarted = null; ShotEnded = null; IsPlaying = false;
        }
    }
}
