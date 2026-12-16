using UnityEngine;

namespace PlongeeVR
{
    /// <summary>Estime la position du buste à partir du casque : sert d'attache aux bras et aux tuyaux.</summary>
    [DefaultExecutionOrder(10)]
    public class DiverBody : MonoBehaviour
    {
        public Transform head, leftHand, rightHand;

        /// <summary>Hauteur des épaules dans le monde.</summary>
        public float ShoulderHeight => transform.position.y - 0.11f;

        float yaw;
        bool ready;

        void LateUpdate()
        {
            // Cap dans le repère du rig : une rotation au stick ne fait pas « traîner » les épaules.
            Transform rig = head.parent;
            Vector3 facing = rig.InverseTransformDirection(head.forward + head.up * Mathf.Clamp(-head.forward.y, -0.9f, 0.9f));
            Vector3 hands = rig.InverseTransformPoint((leftHand.position + rightHand.position) * 0.5f) - rig.InverseTransformPoint(head.position);
            facing.y = hands.y = 0f;
            Vector3 wanted = facing.normalized + Vector3.ClampMagnitude(hands, 0.5f) * 0.8f;
            if (wanted.sqrMagnitude > 0.01f)
            {
                float target = Mathf.Atan2(wanted.x, wanted.z) * Mathf.Rad2Deg;
                yaw = ready ? Mathf.LerpAngle(yaw, target, 1f - Mathf.Exp(-5f * Time.deltaTime)) : target;
                ready = true;
            }
            // Base du cou : reste en place quand on penche la tête.
            transform.SetPositionAndRotation(head.TransformPoint(0f, -0.10f, -0.09f), rig.rotation * Quaternion.Euler(0f, yaw, 0f));
        }
    }
}
