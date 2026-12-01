using UnityEngine;

namespace AncientDungeon
{
    /// <summary>Starts a looping Animator at a random point so neighbouring torches don't flicker in sync.</summary>
    [RequireComponent(typeof(Animator))]
    public class AnimatorRandomStart : MonoBehaviour
    {
        [Range(0f, 0.3f)] public float speedVariation = 0.15f;

        void Start()
        {
            var a = GetComponent<Animator>();
            a.Play(0, 0, Random.value);
            a.speed = 1f + Random.Range(-speedVariation, speedVariation);
        }
    }
}
