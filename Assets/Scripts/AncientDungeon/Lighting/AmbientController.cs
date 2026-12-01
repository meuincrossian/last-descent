using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace AncientDungeon
{
    /// <summary>Global Light2D that fades to the ambient level of the room the player is in.</summary>
    [RequireComponent(typeof(Light2D))]
    public class AmbientController : MonoBehaviour
    {
        public static AmbientController Instance { get; private set; }

        public float corridorAmbient = 0.55f;
        public float fadeSpeed = 1.5f;

        Light2D _light;
        float _target;
        Color _baseColor, _targetColor;
        RoomController _current;

        void Awake()
        {
            Instance = this;
            _light = GetComponent<Light2D>();
            _target = _light.intensity;
            _baseColor = _targetColor = _light.color;
        }

        public void Enter(RoomController room)
        {
            _current = room;
            _target = room.ambient;
            _targetColor = room.tintAmbient ? room.ambientColor : _baseColor;
        }

        public void Exit(RoomController room)
        {
            if (_current != room) return;
            _current = null;
            _target = corridorAmbient;
            _targetColor = _baseColor;
        }

        void Update()
        {
            float step = fadeSpeed * Time.deltaTime;
            _light.intensity = Mathf.MoveTowards(_light.intensity, _target, step);
            _light.color = Vector4.MoveTowards(_light.color, _targetColor, step);
        }
    }
}
