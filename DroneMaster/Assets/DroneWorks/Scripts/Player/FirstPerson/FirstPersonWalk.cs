using UnityEngine;
using UnityEngine.InputSystem;

namespace DroneMaster.HQWalkthrough
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class FirstPersonWalk : MonoBehaviour
    {
        public Transform eyes;
        [Min(0f)] public float walkSpeed = 3.2f;
        [Min(0f)] public float lookSensitivity = .105f;

        private CharacterController body;
        private float pitch;
        private float verticalSpeed;
        private bool captured;
        private bool skipLook;

        private void Awake()
        {
            body = GetComponent<CharacterController>();
            if (!eyes) eyes = GetComponentInChildren<Camera>()?.transform;
            if (!eyes || eyes == transform)
            {
                Debug.LogError("FirstPersonWalk requires a child camera for the view.", this);
                enabled = false;
                return;
            }
            pitch = Mathf.DeltaAngle(0f, eyes.localEulerAngles.x);
        }

        private bool ConsoleOpen => fieldConsole && fieldConsole.activeInHierarchy;

        private void Start()
        {
            if (!ConsoleOpen) Capture(true);
        }

        private void OnEnable()
        {
            if (!ConsoleOpen) Capture(Application.isFocused || Application.isBatchMode);
        }
        private void OnDisable() => Capture(false);

        private void OnApplicationFocus(bool focused)
        {
            if (!focused && !Application.isBatchMode) Capture(false);
        }

        private int resumedFrame = -1;

        public void ResumeControl()
        {
            resumedFrame = Time.frameCount;
            Capture(true);
        }

        private void LateUpdate()
        {
            // Escape can release the Game view pointer after the console has closed.
            if (!captured || ConsoleOpen || (!Application.isFocused && !Application.isBatchMode)) return;
            if (Cursor.lockState != CursorLockMode.Locked) Cursor.lockState = CursorLockMode.Locked;
            if (Cursor.visible) Cursor.visible = false;
        }

        private void Capture(bool active)
        {
            captured = active;
            skipLook = true;
            Cursor.lockState = active ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !active;
        }

        [SerializeField] private GameObject fieldConsole;

        private void Update()
        {
            if (ConsoleOpen)
            {
                // The dashboard or active CCTV now owns the cursor.
                captured = false;
                return;
            }
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (!captured)
            {
                if (mouse != null && mouse.leftButton.wasPressedThisFrame) Capture(true);
                return;
            }
            if (Time.frameCount != resumedFrame && !skipLook && keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                Capture(false);
                return;
            }

            // Locking the pointer can generate a large synthetic mouse delta.
            if (!skipLook && mouse != null)
            {
                Vector2 delta = mouse.delta.ReadValue() * lookSensitivity;
                transform.Rotate(0f, delta.x, 0f, Space.World);
                pitch = Mathf.Clamp(pitch - delta.y, -85f, 85f);
                eyes.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }
            skipLook = false;

            Vector3 direction = Vector3.zero;
            if (keyboard != null)
            {
                if (keyboard.wKey.isPressed) direction.z++;
                if (keyboard.sKey.isPressed) direction.z--;
                if (keyboard.dKey.isPressed) direction.x++;
                if (keyboard.aKey.isPressed) direction.x--;
            }
            Vector3 velocity = transform.TransformDirection(direction.normalized) * walkSpeed;
            verticalSpeed = body.isGrounded ? -2f : verticalSpeed + Physics.gravity.y * Time.deltaTime;
            velocity.y = verticalSpeed;
            body.Move(velocity * Time.deltaTime);
        }
    }
}
