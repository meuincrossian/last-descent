using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>Sword, dagger: hits everything hostile in an arc in front of the player.</summary>
    [CreateAssetMenu(menuName = "LastDescent/Player/Melee Weapon", fileName = "Melee_")]
    public class MeleeWeaponDefinition : WeaponDefinition
    {
        [Header("Melee")]
        [SerializeField, Range(10f, 360f)] private float _arcDegrees = 110f;
        [Tooltip("Pooled slash visual spawned on every machine (optional).")]
        [SerializeField] private GameObject _slashFx;

        /// <summary>Width of the swing in degrees.</summary>
        public float ArcDegrees => _arcDegrees;
        /// <summary>Slash visual prefab.</summary>
        public GameObject SlashFx => _slashFx;

        /// <inheritdoc/>
        public override bool IsRanged => false;

        /// <inheritdoc/>
        public override Weapon CreateRuntime() => new MeleeWeapon(this);
    }
}
