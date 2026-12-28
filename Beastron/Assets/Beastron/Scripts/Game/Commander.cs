using UnityEngine;
using UnityEngine.InputSystem;

namespace Beastron.Game
{
    /// <summary>
    /// The player on the battlefield: a hologram that walks anywhere (W A S D, Shift to run) and looks around with the mouse, seen through its own eyes.
    /// Nothing touches it and it touches nothing. Units are placed from the tablet it carries (<see cref="Hud"/>), which also decides when the mouse looks around.
    /// </summary>
    public class Commander : MonoBehaviour
    {
        public Camera eye;
        [Tooltip("Metres per second, walking and running.")]
        public float walk = 7f, run = 15f;
        [Tooltip("Degrees per unit of mouse movement.")]
        public float sensitivity = 0.12f;
        [Tooltip("How far past the edge of the field it may go, in metres.")]
        public float margin = 8f;
        /// <summary>Set by the tablet: the mouse turns the head.</summary>
        public bool look;

        float yaw, pitch;

        void Start() { yaw = transform.eulerAngles.y; }

        void Update()
        {
            var keys = Keyboard.current; var mouse = Mouse.current; float dt = Time.unscaledDeltaTime;
            if (look && mouse != null)
            {
                Vector2 d = mouse.delta.ReadValue();
                yaw = Mathf.Repeat(yaw + d.x * sensitivity, 360f); pitch = Mathf.Clamp(pitch - d.y * sensitivity, -80f, 80f);
            }
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (eye != null) eye.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            if (keys == null) return;
            Vector3 way = Vector3.zero;
            if (keys.wKey.isPressed) way += Vector3.forward; if (keys.sKey.isPressed) way += Vector3.back;
            if (keys.dKey.isPressed) way += Vector3.right; if (keys.aKey.isPressed) way += Vector3.left;
            if (way == Vector3.zero) return;
            Vector3 p = transform.position + transform.rotation * way.normalized * ((keys.leftShiftKey.isPressed ? run : walk) * dt); p.y = 0f;
            p.x = Mathf.Clamp(p.x, -Arena.HalfWidth - margin, Arena.HalfWidth + margin); p.z = Mathf.Clamp(p.z, -Arena.HalfLength - margin, Arena.HalfLength + margin);
            transform.position = p;
        }
    }
}
