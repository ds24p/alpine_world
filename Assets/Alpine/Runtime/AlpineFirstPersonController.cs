using UnityEngine;
using UnityEngine.InputSystem;
namespace Alpine
{
    [RequireComponent(typeof(CharacterController))]
    public class AlpineFirstPersonController : MonoBehaviour
    {
        public InputActionAsset inputActions;
        public Transform view;
        public float walkingSpeed = 3, mouseSensitivity = .12f, gravity = -20;
        CharacterController body;
        InputActionAsset actions;
        InputAction move, look;
        float pitch, verticalSpeed;
        void OnEnable()
        {
            body = GetComponent<CharacterController>();
            actions = Instantiate(inputActions);
            move = actions.FindAction("Player/Move", true); look = actions.FindAction("Player/Look", true);
            move.Enable(); look.Enable();
            Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
        }
        void OnDisable()
        {
            if (actions != null) { actions.Disable(); Destroy(actions); }
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        }
        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
                return;
            }
            Vector2 delta = look.ReadValue<Vector2>() * mouseSensitivity;
            pitch = Mathf.Clamp(pitch - delta.y, -85, 85);
            view.localRotation = Quaternion.Euler(pitch, 0, 0);
            transform.Rotate(0, delta.x, 0);
            Vector2 input = Vector2.ClampMagnitude(move.ReadValue<Vector2>(), 1);
            if (body.isGrounded && verticalSpeed < 0) verticalSpeed = -2;
            verticalSpeed += gravity * Time.deltaTime;
            body.Move(((transform.right * input.x + transform.forward * input.y) * walkingSpeed + Vector3.up * verticalSpeed) * Time.deltaTime);
        }
    }
}
