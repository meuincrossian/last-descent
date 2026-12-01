using UnityEngine;

namespace AncientDungeon
{
    /// <summary>Smooth camera follow (Pixel Perfect Camera handles the pixel snapping).</summary>
    public class CameraFollow2D : MonoBehaviour
    {
        public Transform target;
        public float smoothTime = 0.12f;
        public Vector2 offset = new(0f, 0.5f);
        Vector3 _vel;

        void LateUpdate()
        {
            if (!target) return;
            var goal = new Vector3(target.position.x + offset.x, target.position.y + offset.y, transform.position.z);
            transform.position = Vector3.SmoothDamp(transform.position, goal, ref _vel, smoothTime);
        }
    }
}
