using TMPro;
using UnityEngine;

namespace PlongeeVR
{
    /// <summary>
    /// Un autre plongeur, vu dans le casque : corps simple allongé derrière sa tête, palmes qui battent,
    /// bulles à chaque expiration, et une étiquette avec son nom et sa distance.
    /// L'origine de l'objet est la tête du plongeur distant.
    /// </summary>
    public class RemoteDiver : MonoBehaviour
    {
        public Transform head;
        public Transform legLeft, legRight;
        public Renderer vest;
        public ParticleSystem bubbles;
        public TMP_Text label;
        [Tooltip("Verre de la lampe du binôme, visible quand il l'allume.")]
        public Renderer lampGlow;

        /// <summary>Mêmes couleurs, dans le même ordre, que la page de suivi.</summary>
        public static readonly Color[] Palette =
        {
            new Color32(0xFF, 0xB0, 0x20, 0xFF), new Color32(0x3D, 0xDC, 0x97, 0xFF), new Color32(0xFF, 0x5C, 0x8A, 0xFF),
            new Color32(0x5C, 0xC8, 0xFF, 0xFF), new Color32(0xC5, 0x8C, 0xFF, 0xFF), new Color32(0xFF, 0xE1, 0x4D, 0xFF),
        };

        public float LastSeen { get; private set; }
        /// <summary>Dernière position reçue de la tête du binôme.</summary>
        public Vector3 TargetPosition => target;

        const float PacketInterval = 0.2f;
        [Tooltip("Rotation maximale de la tête par rapport au corps, de chaque côté (en degrés).")]
        public float maxNeckYaw = 85f;
        [Tooltip("Vitesse à laquelle le corps rattrape la tête : plus petit = plus de retard.")]
        public float bodyFollow = 1.6f;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        Transform viewer;
        string id, displayName;
        Color color;
        int lastSeq = -1, lastBreaths = -1;
        bool placed;
        Vector3 target, velocity, forward = Vector3.forward;
        float effort, kick, labelTimer, headYaw, bodyYaw;
        bool yawReady;

        public static int ColorIndex(string id)
        {
            if (int.TryParse(id, System.Globalization.NumberStyles.HexNumber, null, out int n)) return n % Palette.Length;
            return 0;
        }

        public void Setup(string diverId, Transform viewerHead)
        {
            id = diverId;
            viewer = viewerHead;
            displayName = "Casque " + id;
            color = Palette[ColorIndex(id)];
            var block = new MaterialPropertyBlock();
            block.SetColor(BaseColorId, color);
            vest.SetPropertyBlock(block);
            label.color = Color.Lerp(color, Color.white, 0.35f);
        }

        public void Apply(BuddyManager.Packet p)
        {
            if (!string.IsNullOrEmpty(p.name)) displayName = p.name;
            // Le même paquet arrive deux fois (direct et relayé) : on ne garde que le plus récent.
            if (lastSeq >= 0 && p.seq <= lastSeq && lastSeq - p.seq < 100) return;
            lastSeq = p.seq;
            LastSeen = Time.unscaledTime;

            var position = new Vector3(p.x, p.y, p.z);
            if (!placed)
            {
                placed = true;
                transform.position = target = position;
                velocity = Vector3.zero;
            }
            else
            {
                velocity = Vector3.Lerp(velocity, (position - target) / PacketInterval, 0.5f);
                target = position;
            }
            var f = new Vector3(p.fx, p.fy, p.fz);
            if (f.sqrMagnitude > 0.01f) forward = f.normalized;
            effort = p.active ? p.effort : 0f;
            if (lampGlow != null) lampGlow.enabled = p.lamp;

            if (lastBreaths >= 0 && p.breaths > lastBreaths && p.active) bubbles.Emit(Random.Range(14, 22));
            lastBreaths = p.breaths;
        }

        void Update()
        {
            float dt = Time.deltaTime;

            // Position : on prolonge le dernier mouvement entre deux paquets, puis on lisse.
            float since = Mathf.Min(Time.unscaledTime - LastSeen, 0.4f);
            Vector3 goal = target + velocity * since;
            transform.position = Vector3.Lerp(transform.position, goal, 1f - Mathf.Exp(-dt * 8f));

            // La tête suit aussitôt le regard ; le corps la rattrape avec un temps de retard naturel.
            // Au-delà de maxNeckYaw (on ne tourne pas la tête de plus de 180° en tout), le corps est entraîné.
            Vector3 flat = new Vector3(forward.x, 0f, forward.z);
            float pitch = Mathf.Asin(Mathf.Clamp(forward.y, -1f, 1f)) * Mathf.Rad2Deg;
            if (flat.sqrMagnitude > 0.0004f)
            {
                float lookYaw = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
                if (!yawReady) { headYaw = bodyYaw = lookYaw; yawReady = true; }
                headYaw = Mathf.LerpAngle(headYaw, lookYaw, 1f - Mathf.Exp(-dt * 12f));
            }
            bodyYaw = Mathf.LerpAngle(bodyYaw, headYaw, 1f - Mathf.Exp(-dt * bodyFollow));
            float neck = Mathf.DeltaAngle(bodyYaw, headYaw);
            if (Mathf.Abs(neck) > maxNeckYaw)
            {
                bodyYaw = headYaw - Mathf.Sign(neck) * maxNeckYaw;
                neck = Mathf.Sign(neck) * maxNeckYaw;
            }
            Quaternion bodyGoal = Quaternion.Euler(-pitch * 0.35f, bodyYaw, 0f);
            transform.rotation = Quaternion.Slerp(transform.rotation, bodyGoal, 1f - Mathf.Exp(-dt * 10f));
            head.localRotation = Quaternion.Euler(-pitch * 0.65f, neck, 0f);

            kick += dt * (2f + effort * 6f);
            float a = Mathf.Sin(kick) * (6f + effort * 24f);
            legLeft.localRotation = Quaternion.Euler(a, 0f, 0f);
            legRight.localRotation = Quaternion.Euler(-a, 0f, 0f);

            if (viewer == null) return;
            float distance = Vector3.Distance(viewer.position, transform.position);
            labelTimer -= dt;
            if (labelTimer <= 0f)
            {
                labelTimer = 0.25f;
                label.text = $"{displayName}\n<size=80%>{distance:0.0} m</size>";
            }
            // L'étiquette fait face au joueur et grandit avec la distance pour rester lisible.
            Transform t = label.transform;
            t.rotation = Quaternion.LookRotation(t.position - viewer.position, Vector3.up);
            t.localScale = Vector3.one * Mathf.Clamp(distance / 5f, 0.5f, 3f);
            t.position = transform.position + Vector3.up * (0.35f + 0.12f * t.localScale.x);
        }
    }
}
