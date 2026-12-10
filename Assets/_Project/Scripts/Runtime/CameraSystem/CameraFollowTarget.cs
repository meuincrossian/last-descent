using LastDescent.Core;
using Unity.Cinemachine;
using UnityEngine;

namespace LastDescent.CameraSystem
{
    /// <summary>
    /// Makes the gameplay CinemachineCamera follow the LOCAL player only: each machine follows its own
    /// character (Attacker's camera on the Attacker, Defender's on the Defender; the bot is never followed).
    /// By default the camera is locked onto the player. Optional "aim lead": a <see cref="CinemachineTargetGroup"/>
    /// with the player (weight 1) and a point pushed ahead in the move direction.
    /// </summary>
    public class CameraFollowTarget : MonoBehaviour
    {
        [SerializeField] private CinemachineCamera _gameplayCamera;
        [SerializeField] private CinemachineTargetGroup _group;
        [SerializeField] private Transform _aimLead;
        [Tooltip("Off = camera locked on the player. On = camera drifts ahead in the move direction.")]
        [SerializeField] private bool _useAimLead;
        [Tooltip("How far ahead of the player the lead point sits (units).")]
        [SerializeField, Min(0f)] private float _leadDistance = 3f;
        [SerializeField, Range(0f, 1f)] private float _leadWeight = 0.3f;
        [SerializeField, Min(0.01f)] private float _leadSmoothTime = 0.35f;

        private Transform _player;
        private Rigidbody2D _body;
        private IPlayerIntent _intent;
        private Object _intentObject;
        private Vector2 _leadOffset;
        private Vector2 _leadVelocity;

        /// <summary>The local player currently followed (null before spawn).</summary>
        public Transform Player => _player;

        private void OnEnable() => GameEvents.LocalPlayerSpawned += Follow;
        private void OnDisable() => GameEvents.LocalPlayerSpawned -= Follow;

        /// <summary>Start following <paramref name="player"/> (also callable directly, e.g. tests or respawn).</summary>
        public void Follow(GameObject player)
        {
            if (!player || !_group || !_gameplayCamera) return;
            _player = player.transform;
            _body = player.GetComponent<Rigidbody2D>();
            _intent = player.GetComponentInChildren<IPlayerIntent>();
            _intentObject = _intent as Object;
            _leadOffset = Vector2.zero;
            _leadVelocity = Vector2.zero;

            if (!_aimLead) _aimLead = new GameObject("Aim Lead").transform;
            _aimLead.position = _player.position;

            _group.Targets.Clear();
            if (_useAimLead)
            {
                _group.AddMember(_player, 1f, 0.5f);
                _group.AddMember(_aimLead, _leadWeight, 0.5f);
            }
            _gameplayCamera.Target.TrackingTarget = _useAimLead ? _group.transform : _player;
            _gameplayCamera.ForceCameraPosition(new Vector3(_player.position.x, _player.position.y, -10f), Quaternion.identity);
        }

        private void LateUpdate()
        {
            if (!_useAimLead) return;
            if (!_player)
            {
                if (_group && _group.Targets.Count > 0) _group.Targets.Clear();
                return;
            }

            Vector2 move = _intentObject ? _intent.Move : Vector2.zero;
            Vector2 velocity = _body ? _body.linearVelocity : Vector2.zero;
            Vector2 target = AimLead.Direction(move, velocity) * _leadDistance;
            _leadOffset = Vector2.SmoothDamp(_leadOffset, target, ref _leadVelocity, _leadSmoothTime);
            _aimLead.position = (Vector2)_player.position + _leadOffset;
        }
    }
}
