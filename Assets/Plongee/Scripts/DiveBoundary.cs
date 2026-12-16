using UnityEngine;
using UnityEngine.XR;

namespace PlongeeVR
{
    /// <summary>Rend visible la limite de la zone : un filet apparaît à l'approche, puis un message invite à faire demi-tour.</summary>
    [DefaultExecutionOrder(5)]
    public class DiveBoundary : MonoBehaviour
    {
        public DiverController diver;
        public DiveNotice notice;
        [Tooltip("Filet des bords gauche/droite (x) puis avant/arrière (z).")]
        public Renderer netX, netZ;
        public float netDistance = 9f;
        public float messageDistance = 2.5f;

        const string Message = "<b>Limite de la zone</b>\n<size=90%><color=#FFA040>Fais demi-tour</color></size>";
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        MaterialPropertyBlock block;
        bool warned;

        void Awake() => block = new MaterialPropertyBlock();

        void LateUpdate()
        {
            Vector3 head = diver.head.position, look = diver.head.forward;
            float dx = Nearest(head.x, diver.areaMin.x, diver.areaMax.x, out float limitX, out float outX);
            float dz = Nearest(head.z, diver.areaMin.y, diver.areaMax.y, out float limitZ, out float outZ);

            Place(netX, new Vector3(limitX + outX * 0.6f, head.y, head.z), Quaternion.Euler(0f, 90f, 0f), dx);
            Place(netZ, new Vector3(head.x, head.y, limitZ + outZ * 0.6f), Quaternion.identity, dz);

            // Le message disparaît dès que le plongeur se détourne de la limite.
            bool facing = (dx < messageDistance && look.x * outX > 0.1f) || (dz < messageDistance && look.z * outZ > 0.1f);
            bool show = facing && diver.Active;
            if (show)
            {
                notice.Request(Message, 1);
                if (!warned)
                {
                    DiverController.Vibrate(XRNode.LeftHand, 0.4f, 0.25f);
                    DiverController.Vibrate(XRNode.RightHand, 0.4f, 0.25f);
                }
            }
            warned = show;
        }

        static float Nearest(float value, float min, float max, out float limit, out float outward)
        {
            bool low = value - min < max - value;
            limit = low ? min : max;
            outward = low ? -1f : 1f;
            return Mathf.Max(0f, low ? value - min : max - value);
        }

        void Place(Renderer net, Vector3 position, Quaternion rotation, float distance)
        {
            float alpha = Mathf.Clamp01(1f - distance / netDistance);
            net.enabled = alpha > 0.01f;
            if (!net.enabled) return;
            net.transform.SetPositionAndRotation(position, rotation);
            block.SetFloat(AlphaId, alpha);
            net.SetPropertyBlock(block);
        }
    }
}
