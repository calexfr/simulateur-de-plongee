using UnityEngine;

namespace PlongeeVR
{
    /// <summary>
    /// Inflateur du gilet tenu dans la main droite. L'air monte : la purge n'est efficace que si l'embout
    /// est au moins à hauteur d'épaule. Trop bas, il ne s'échappe que quelques bulles et un conseil s'affiche.
    /// </summary>
    [DefaultExecutionOrder(25)]
    public class Inflator : MonoBehaviour
    {
        public DiverController diver;
        public DiverBody body;
        public DiveNotice notice;
        public Transform inflateButton, deflateButton;
        [Tooltip("Flèche qui indique de lever l'inflateur.")]
        public Transform raiseArrow;
        public ParticleSystem purgeBubbles;
        public float travel = 0.005f;

        [Header("Hauteur de l'embout par rapport à l'épaule (m)")]
        public float fullHeight = -0.04f;
        public float lowHeight = -0.16f;
        [Range(0f, 1f), Tooltip("Débit restant quand l'inflateur est trop bas.")]
        public float lowEfficiency = 0.06f;

        const float NoticeDelay = 0.35f;
        const float NoticeHold = 2.5f;
        const string Message = "<b>Lève l'inflateur</b>\n<size=78%><color=#FFA040>à hauteur d'épaule pour vider la stab</color></size>";

        Vector3 inflateRest, deflateRest;
        float bubbleTimer, lowTime, noticeLeft;

        void Start()
        {
            inflateRest = inflateButton.localPosition;
            deflateRest = deflateButton.localPosition;
            raiseArrow.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            float height = deflateButton.position.y - body.ShoulderHeight;
            float raised = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(lowHeight, fullHeight, height));
            diver.PurgeEfficiency = Mathf.Lerp(lowEfficiency, 1f, raised);

            bool purging = diver.Active && diver.Controls.Deflate.IsPressed();
            Press(inflateButton, inflateRest, diver.Controls.Inflate.IsPressed());
            Press(deflateButton, deflateRest, purging);
            UpdateAdvice(purging, raised);

            bubbleTimer -= Time.deltaTime;
            if (!diver.Venting || bubbleTimer > 0f) return;
            bool strong = raised > 0.5f;
            bubbleTimer = strong ? 0.06f : 0.4f;
            purgeBubbles.Emit(strong ? 3 : 1);
        }

        void UpdateAdvice(bool purging, float raised)
        {
            lowTime = purging && raised < 0.5f && diver.State.BcdSurfaceLitres > 0f ? lowTime + Time.deltaTime : 0f;
            if (lowTime > NoticeDelay) noticeLeft = NoticeHold;
            else if (raised >= 0.5f || !diver.Active) noticeLeft = 0f;
            else noticeLeft -= Time.deltaTime;

            bool show = noticeLeft > 0f;
            if (show) notice.Request(Message, 2);
            if (raiseArrow.gameObject.activeSelf != show) raiseArrow.gameObject.SetActive(show);
            if (show)
                raiseArrow.SetPositionAndRotation(
                    deflateButton.position + Vector3.up * (0.07f + Mathf.PingPong(Time.time * 0.12f, 0.05f)),
                    Quaternion.LookRotation(Vector3.ProjectOnPlane(deflateButton.position - diver.head.position, Vector3.up)));
        }

        // Chaque bouton s'enfonce selon son propre axe vertical local.
        void Press(Transform button, Vector3 rest, bool pressed)
        {
            Vector3 target = pressed ? rest - button.localRotation * Vector3.up * travel : rest;
            button.localPosition = Vector3.MoveTowards(button.localPosition, target, Time.deltaTime * 0.06f);
        }
    }
}
