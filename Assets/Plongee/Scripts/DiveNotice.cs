using TMPro;
using UnityEngine;

namespace PlongeeVR
{
    /// <summary>Petit panneau d'aide devant le plongeur. Chaque script redemande son message à chaque image tant qu'il est utile.</summary>
    [DefaultExecutionOrder(30)]
    public class DiveNotice : MonoBehaviour
    {
        public TMP_Text message;
        public Renderer panel;

        static readonly int ColorId = Shader.PropertyToID("_Color");
        MaterialPropertyBlock block;
        string requested;
        int requestedPriority = int.MinValue;
        float alpha;

        void Awake()
        {
            block = new MaterialPropertyBlock();
            Apply();
        }

        public void Request(string text, int priority)
        {
            if (priority < requestedPriority) return;
            requested = text;
            requestedPriority = priority;
        }

        void LateUpdate()
        {
            bool show = requested != null;
            if (show && message.text != requested) message.text = requested;
            alpha = Mathf.MoveTowards(alpha, show ? 1f : 0f, Time.deltaTime * 3f);
            requested = null;
            requestedPriority = int.MinValue;
            Apply();
        }

        void Apply()
        {
            message.alpha = alpha;
            panel.enabled = alpha > 0.01f;
            block.SetColor(ColorId, new Color(0.01f, 0.03f, 0.05f, alpha * 0.85f));
            panel.SetPropertyBlock(block);
        }
    }
}
