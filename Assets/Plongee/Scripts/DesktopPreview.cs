using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace PlongeeVR
{
    /// <summary>Sans casque (essai sur ordinateur) : souris pour regarder (clic droit), mains placées devant la caméra.</summary>
    [DefaultExecutionOrder(-20)]
    public class DesktopPreview : MonoBehaviour
    {
        public Transform head, leftHand, rightHand, leftGlove, rightGlove;
        public float yaw, pitch;
        float lift;

        void Update()
        {
            if (XRSettings.isDeviceActive) return;
            var mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.isPressed)
            {
                Vector2 d = mouse.delta.ReadValue() * 0.12f;
                yaw += d.x;
                pitch = Mathf.Clamp(pitch - d.y, -85f, 85f);
            }
            head.localRotation = Quaternion.Euler(pitch, yaw, 0f);
            // Avant-bras droit levé, écran de l'ordinateur face aux yeux ; l'inflateur est dans la main gauche.
            Place(rightHand, rightGlove, new Vector3(0f, -0.13f, 0.40f), Quaternion.LookRotation(new Vector3(-1f, 0.05f, 0.1f), new Vector3(0f, 0.45f, -0.9f)));
            // Maj : lever l'inflateur à hauteur d'épaule pour purger.
            bool raised = Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed;
            lift = Mathf.MoveTowards(lift, raised ? 0.40f : 0f, Time.deltaTime * 0.8f);
            Place(leftHand, leftGlove, new Vector3(-0.23f, -0.50f + lift, 0.47f), Quaternion.LookRotation(new Vector3(0.35f, 0.45f, 1f), new Vector3(-0.45f, 0.85f, 0f)));
        }

        void Place(Transform hand, Transform glove, Vector3 offset, Quaternion gloveRotation)
        {
            hand.SetPositionAndRotation(head.TransformPoint(offset), head.rotation * gloveRotation * Quaternion.Inverse(glove.localRotation));
        }
    }
}
