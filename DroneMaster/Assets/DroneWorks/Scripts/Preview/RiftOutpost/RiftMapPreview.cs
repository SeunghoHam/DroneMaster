using DroneMaster.HQWalkthrough;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RiftOutpost
{
    // Inspection only. Neither the level prefabs nor the gameplay scenes depend on this rig.
    public sealed class RiftMapPreview : MonoBehaviour
    {
        [SerializeField] Transform overview;
        [SerializeField] Transform deckStart;
        [SerializeField] Transform surveyCamera;
        [SerializeField] FirstPersonWalk walker;
        [SerializeField, Min(1)] float speed = 14f;

        bool captured;
        bool skipLook;
        float yaw;
        float pitch;

        void OnEnable() => ShowOverview();
        void OnDisable()
        {
            if (walker) walker.gameObject.SetActive(false);
            if (surveyCamera) surveyCamera.gameObject.SetActive(false);
            Capture(false);
        }

        void ShowOverview()
        {
            walker.gameObject.SetActive(false);
            surveyCamera.gameObject.SetActive(true);
            if (overview) surveyCamera.SetPositionAndRotation(overview.position, overview.rotation);
            var angles = surveyCamera.eulerAngles;
            yaw = angles.y;
            pitch = Mathf.DeltaAngle(0f, angles.x);
            Capture(Application.isFocused || Application.isBatchMode);
        }

        void WalkOnDeck()
        {
            if (!deckStart) return;
            Capture(false);
            surveyCamera.gameObject.SetActive(false);
            walker.gameObject.SetActive(false);
            walker.transform.SetPositionAndRotation(deckStart.position, deckStart.rotation);
            walker.gameObject.SetActive(true);
        }

        void Capture(bool value)
        {
            captured = value;
            skipLook = true;
            Cursor.lockState = value ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !value;
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused && captured) Capture(false);
        }

        [SerializeField] private GameObject fieldConsole;

        void Update()
        {
            if (fieldConsole && fieldConsole.activeInHierarchy)
            {
                if (captured) Capture(false);
                return;
            }
            var keys = Keyboard.current;
            if (keys != null && keys.f1Key.wasPressedThisFrame) { ShowOverview(); return; }
            if (keys != null && keys.f2Key.wasPressedThisFrame) { WalkOnDeck(); return; }
            if (!surveyCamera.gameObject.activeSelf) return; // FirstPersonWalk owns deck input.

            var mouse = Mouse.current;
            if (!captured)
            {
                if (mouse != null && mouse.leftButton.wasPressedThisFrame) Capture(true);
                return;
            }
            if (keys != null && keys.escapeKey.wasPressedThisFrame) { Capture(false); return; }
            if (!skipLook && mouse != null)
            {
                Vector2 delta = mouse.delta.ReadValue() * walker.lookSensitivity;
                yaw += delta.x;
                pitch = Mathf.Clamp(pitch - delta.y, -89f, 89f);
                surveyCamera.rotation = Quaternion.Euler(pitch, yaw, 0);
            }
            skipLook = false;
            if (keys == null) return;
            Vector3 move = surveyCamera.forward * (keys.wKey.ReadValue() - keys.sKey.ReadValue())
                         + surveyCamera.right * (keys.dKey.ReadValue() - keys.aKey.ReadValue())
                         + Vector3.up * (keys.eKey.ReadValue() - keys.qKey.ReadValue());
            float rate = keys.leftShiftKey.isPressed ? 3f : 1f;
            surveyCamera.position += Vector3.ClampMagnitude(move, 1f) * (rate * speed * Time.deltaTime);
        }
    }
}
