using System;
using UnityEngine;

namespace LastDescent.Enemies
{
    /// <summary>Timer-driven spawning (corridor pressure, boss pylons).</summary>
    [Serializable]
    public class TrickleSettings
    {
        [Tooltip("Enemies to send in total (-1 = endless until stopped).")]
        public int TotalCount = 12;
        [Min(0f)] public float StartDelay = 3f;
        [Tooltip("Seconds between bursts at the start…")]
        [Min(0.1f)] public float StartInterval = 8f;
        [Tooltip("…ramping linearly to this by the last enemy (ignored when endless).")]
        [Min(0.1f)] public float EndInterval = 4f;
        [Min(1)] public int MinBurst = 1;
        [Min(1)] public int MaxBurst = 2;
        [Tooltip("Never more than this many alive from this pillar.")]
        [Min(1)] public int MaxAlive = 5;
    }
}
