using UnityEngine;
using UnityEngine.XR;

namespace PlongeeVR
{
    /// <summary>Le plongeur : palmage, brasse, gilet, lampe, air et décompression. La surface est à y = 0.</summary>
    [RequireComponent(typeof(CharacterController))]
    [DefaultExecutionOrder(-10)]
    public class DiverController : MonoBehaviour
    {
        [Header("Références")]
        public Transform head;
        public Transform leftHand;
        public Transform rightHand;
        [Tooltip("Point de départ et direction du faisceau : la tête de la lampe tenue dans la main droite.")]
        public Transform lamp;
        [Tooltip("Verre de la lampe, visible allumé quand la lampe éclaire.")]
        public Renderer lampGlow;
        public AudioSource inflateAudio;

        [Header("Nage")]
        public float finForce = 85f;
        public float armForce = 45f;
        [Tooltip("Désactivé : on tourne avec la tête et le corps, plus simple pour un débutant.")]
        public bool stickTurn = false;
        public float snapTurnDegrees = 30f;

        [Header("Départ")]
        [Tooltip("Réglage du gilet au départ : 0 = équilibre exact, négatif = légèrement lourd (kg).")]
        public float startTrimKg = 0f;

        [Header("Zone de plongée (x, z)")]
        public Vector2 areaMin = new Vector2(-24f, -118f);
        public Vector2 areaMax = new Vector2(42f, 118f);

        const float EffectiveMass = 150f;
        const float EffortLitresPerMinute = 22f;
        const float HighestHead = -0.15f;
        // Aide à la stabilisation de Simudive : près de l'équilibre, le plongeur compense tout seul et se cale.
        const float AidKg = 0.6f, AidDamping = 150f, AidBreath = 0.4f;
        // Près de la surface, on purge en vidant aussi ses poumons, pour s'immerger.
        const float ExhaleLitres = 1.2f, ExhaleDepth = 3f;

        public DiveInput Controls { get; private set; }
        /// <summary>Réglages de la prochaine plongée : jeu solo par défaut, ou ceux du directeur de plongée.</summary>
        public DiveSettings Settings { get; set; } = new DiveSettings();
        public DiverState State { get; private set; }
        public DecoModel Deco { get; private set; }
        public float Depth { get; private set; }
        public float MaxDepth { get; private set; }
        public float DiveSeconds { get; private set; }
        /// <summary>Vitesse verticale lissée, en m/min (positive = remontée).</summary>
        public float AscentRate { get; private set; }
        public float Effort { get; private set; }
        public float LungLitres { get; set; }
        public float SurfaceLitresPerMinute => Settings.RestingLitresPerMinute + EffortLitresPerMinute * Effort;
        public bool LampOn { get; private set; }
        /// <summary>Vrai pendant que le gilet évacue de l'air.</summary>
        public bool Venting { get; private set; }
        /// <summary>Vrai pendant que l'inflateur gonfle le gilet.</summary>
        public bool Inflating { get; private set; }
        /// <summary>Débit de purge, de 0 à 1, selon la hauteur de l'inflateur (réglé par Inflator).</summary>
        public float PurgeEfficiency { get; set; } = 1f;
        /// <summary>Aide à la stabilisation voulue par le plongeur ; le DP peut aussi la couper (Settings.StabAid).</summary>
        public bool StabAid { get; set; } = true;
        public Vector3 Velocity { get; private set; }
        /// <summary>
        /// Vrai au départ : le plongeur est tenu à sa profondeur, seule sa respiration le fait légèrement bouger
        /// (comme un moniteur qui tient son élève). Dès qu'il palme, nage ou touche l'inflateur, la physique reprend.
        /// </summary>
        public bool HoldingStart { get; private set; }
        /// <summary>Faux : le plongeur ne consomme plus, ne bouge plus (écran de fin).</summary>
        public bool Active { get; set; } = true;

        CharacterController body;
        Vector3 startPosition;
        Quaternion startRotation;
        Vector3 lastLeft, lastRight, leftVelocity, rightVelocity;
        bool turnReady = true;
        float hapticTimer, holdY, planTimer, purgeHeld, exhaled;

        void Awake()
        {
            body = GetComponent<CharacterController>();
            Controls = new DiveInput();
            startPosition = transform.position;
            startRotation = transform.rotation;
            ResetDive();
        }

        void OnDestroy() => Controls?.Dispose();

        /// <summary>Déplace le plongeur sans passer par la physique (pour s'écarter d'un binôme au départ).</summary>
        public void Nudge(Vector3 offset)
        {
            body.enabled = false;
            transform.position += offset;
            body.enabled = true;
        }

        public void ResetDive()
        {
            body.enabled = false;
            transform.SetPositionAndRotation(startPosition, startRotation);
            body.enabled = true;
            State = new DiverState(Settings);
            Deco = new DecoModel(Settings);
            Depth = MaxDepth = Mathf.Max(0f, -startPosition.y);
            // Gilet en équilibre à la profondeur de départ ; près de la surface cet équilibre est instable
            // (l'air se dilate en montant) : le plongeur est donc tenu à sa profondeur jusqu'à son premier geste.
            State.TrimNeutral(Depth, startTrimKg);
            Deco.Plan(Depth);
            HoldingStart = true;
            holdY = transform.position.y;
            DiveSeconds = AscentRate = Effort = purgeHeld = exhaled = 0f;
            Velocity = Vector3.zero;
            lastLeft = leftHand.localPosition;
            lastRight = rightHand.localPosition;
            Active = true;
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;

            body.center = transform.InverseTransformPoint(head.position) + Vector3.down * 0.15f;
            UpdateTurn();
            if (Controls.Lamp.WasPressedThisFrame()) LampOn = !LampOn;
            if (lampGlow != null && lampGlow.enabled != LampOn) lampGlow.enabled = LampOn;
            if (!Active)
            {
                SetInflateSound(false);
                Venting = Inflating = false;
                return;
            }

            UpdateBcd(dt);
            Vector3 force = SwimForce(dt);
            if (HoldingStart && (Controls.Fins.ReadValue<Vector2>().magnitude > 0.12f || Controls.Inflate.IsPressed() || Controls.Deflate.IsPressed() || Effort > 0.15f))
                HoldingStart = false;
            if (HoldingStart)
                // Tenu à la profondeur de départ, avec le petit balancement de la respiration.
                force += Vector3.up * ((holdY + LungLitres * 0.08f - transform.position.y) * 60f - Velocity.y * 40f);
            else
                force += Vector3.up * Lift(force.y, dt);
            // Le courant emporte le plongeur : l'eau freine son mouvement par rapport à elle, pas au fond.
            force += Drag(HoldingStart ? Velocity : Velocity - Settings.Current);
            Velocity += force / EffectiveMass * dt;
            Move(dt);

            State.VentOverpressure(Depth);
            State.Breathe(SurfaceLitresPerMinute, Depth, dt);
            Deco.Step(Depth, dt / 60.0);
            planTimer -= dt;
            if (planTimer <= 0f) { planTimer = 1f; Deco.Plan(Depth); }
            DiveSeconds += dt;
        }

        /// <summary>Poussée verticale, en newtons, aide à la stabilisation comprise ; swim = poussée verticale des palmes et des bras.</summary>
        float Lift(float swim, float dt)
        {
            bool emptying = Controls.Deflate.IsPressed() && Depth < ExhaleDepth && State.TankBar > 0f;
            exhaled = Mathf.Lerp(exhaled, emptying ? ExhaleLitres : 0f, 1f - Mathf.Exp(-dt / (emptying ? 0.8f : 1.5f)));
            if (!StabAid || !Settings.StabAid || Depth < 0.5f || exhaled > 0.1f)
                return State.NetBuoyancyKg(Depth, LungLitres - exhaled) * 9.81f;

            float kg = State.NetBuoyancyKg(Depth, 0f), off = Mathf.Abs(kg);
            float lift = (Mathf.Sign(kg) * Mathf.Max(0f, off - AidKg) + Settings.WaterDensity * LungLitres * AidBreath) * 9.81f;
            // L'amortissement s'efface quand on palme vers le haut ou le bas : il ne doit pas retenir le plongeur.
            float still = 1f - Mathf.Clamp01(Mathf.Abs(swim) / 30f);
            return lift - AidDamping * Mathf.Max(0f, 1f - off / AidKg) * still * Velocity.y;
        }

        Vector3 SwimForce(float dt)
        {
            Vector2 stick = Vector2.ClampMagnitude(Controls.Fins.ReadValue<Vector2>(), 1f);
            if (stick.magnitude < 0.12f) stick = Vector2.zero;
            float forward = stick.y > 0f ? stick.y : stick.y * 0.4f;
            Vector3 force = head.forward * (forward * finForce) + head.right * (stick.x * finForce * 0.35f);

            Vector3 arms = Stroke(leftHand, ref lastLeft, ref leftVelocity, Controls.GripLeft.ReadValue<float>(), dt)
                         + Stroke(rightHand, ref lastRight, ref rightVelocity, Controls.GripRight.ReadValue<float>(), dt);
            force += arms;

            float target = Mathf.Clamp01(stick.magnitude * 0.8f + arms.magnitude / 160f);
            Effort = Mathf.MoveTowards(Effort, target, dt * (target > Effort ? 0.25f : 0.08f));
            return force;
        }

        /// <summary>Brasse : poignée serrée, tirer l'eau vers l'arrière pousse le plongeur vers l'avant.</summary>
        Vector3 Stroke(Transform hand, ref Vector3 last, ref Vector3 smoothed, float grip, float dt)
        {
            Vector3 raw = (hand.localPosition - last) / dt;
            last = hand.localPosition;
            smoothed = Vector3.Lerp(smoothed, Vector3.ClampMagnitude(raw, 3f), 1f - Mathf.Exp(-18f * dt));
            if (grip < 0.5f || smoothed.magnitude < 0.25f) return Vector3.zero;
            return -(hand.parent.rotation * smoothed) * armForce;
        }

        static Vector3 Drag(Vector3 v)
        {
            float speed = v.magnitude;
            float horizontal = 12f + 102f * speed;
            float vertical = 18f + 230f * speed;
            return -new Vector3(v.x * horizontal, v.y * vertical, v.z * horizontal);
        }

        void Move(float dt)
        {
            float before = head.position.y;
            body.Move(Velocity * dt);

            Vector3 overshoot = Vector3.zero;
            Vector3 h = head.position;
            overshoot.y = Mathf.Min(0f, HighestHead - h.y);
            overshoot.x = Mathf.Clamp(h.x, areaMin.x, areaMax.x) - h.x;
            overshoot.z = Mathf.Clamp(h.z, areaMin.y, areaMax.y) - h.z;
            if (overshoot != Vector3.zero) body.Move(overshoot);

            // Limites de la zone et surface : on annule seulement la vitesse qui pousse contre elles.
            if (overshoot.x != 0f || overshoot.z != 0f || overshoot.y != 0f)
                Velocity = new Vector3(overshoot.x != 0f ? 0f : Velocity.x, overshoot.y != 0f ? Mathf.Min(0f, Velocity.y) : Velocity.y, overshoot.z != 0f ? 0f : Velocity.z);
            Velocity = Vector3.ClampMagnitude(Velocity, 2.5f);
            Depth = Mathf.Max(0f, -head.position.y);
            MaxDepth = Mathf.Max(MaxDepth, Depth);
            float rate = (head.position.y - before) / dt * 60f;
            AscentRate = Mathf.Lerp(AscentRate, rate, 1f - Mathf.Exp(-1.2f * dt));
        }

        // Contre la roche, on garde la vitesse le long de la paroi : le plongeur glisse au lieu de rester collé.
        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            float into = Vector3.Dot(Velocity, hit.normal);
            if (into < 0f) Velocity -= hit.normal * (into * 1.05f);
            // Posé sur un fond presque plat sans palmer : le sable freine, on ne glisse pas vers le bord du tombant.
            if (hit.normal.y > 0.55f && Controls.Fins.ReadValue<Vector2>().magnitude < 0.12f)
            {
                float keep = Mathf.Exp(-Time.deltaTime * 8f);
                Velocity = new Vector3(Velocity.x * keep, Velocity.y, Velocity.z * keep);
            }
        }

        void UpdateTurn()
        {
            if (!stickTurn) return;
            float x = Controls.Turn.ReadValue<Vector2>().x;
            if (Mathf.Abs(x) < 0.3f) turnReady = true;
            else if (turnReady && Mathf.Abs(x) > 0.7f)
            {
                turnReady = false;
                transform.RotateAround(head.position, Vector3.up, Mathf.Sign(x) * snapTurnDegrees);
            }
        }

        void UpdateBcd(float dt)
        {
            bool inflating = Controls.Inflate.IsPressed() && State.Inflate(Depth, dt);
            purgeHeld = Controls.Deflate.IsPressed() ? purgeHeld + dt : 0f;
            bool deflating = !inflating && Controls.Deflate.IsPressed() && State.Deflate(Depth, dt * PurgeEfficiency, purgeHeld);
            Venting = deflating;
            Inflating = inflating;
            SetInflateSound(inflating || deflating);
            if (inflateAudio != null)
            {
                inflateAudio.pitch = inflating ? 1f : 0.7f;
                inflateAudio.volume = inflating ? 0.3f : 0.3f * Mathf.Lerp(0.15f, 1f, PurgeEfficiency);
            }

            hapticTimer -= dt;
            if ((inflating || deflating) && hapticTimer <= 0f)
            {
                hapticTimer = 0.1f;
                Vibrate(XRNode.LeftHand, inflating ? 0.35f : 0.18f * PurgeEfficiency, 0.1f);
            }
        }

        void SetInflateSound(bool on)
        {
            if (inflateAudio == null || inflateAudio.isPlaying == on) return;
            if (on) inflateAudio.Play(); else inflateAudio.Stop();
        }

        public static void Vibrate(XRNode node, float amplitude, float seconds)
        {
            var device = InputDevices.GetDeviceAtXRNode(node);
            if (device.isValid) device.SendHapticImpulse(0u, amplitude, seconds);
        }
    }
}
