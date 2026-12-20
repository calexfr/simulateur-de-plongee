using TMPro;
using UnityEngine;
using UnityEngine.XR;

namespace PlongeeVR
{
    /// <summary>
    /// Ordinateur du poignet droit, disposé comme un Mares Quad Ci : trois lignes séparées par des barres colorées.
    /// Profondeur | max — durée | sans palier — pression | temps avant réserve.
    /// </summary>
    public class DiveComputer : MonoBehaviour
    {
        public DiverController diver;
        public TMP_Text depthText, maxText, timeText, secondsText, noDecoLabel, noDecoText, tankText, ttrText, statusText;
        [Tooltip("Barres mises à l'échelle en X, pivot à gauche.")]
        public Renderer ascentBar, nitrogenBar, tankBar, alertBand;
        public AudioSource beeper;

        const float SafetyStopSeconds = 180f;
        const float MaxAscentRate = 12f;
        static readonly int ColorId = Shader.PropertyToID("_BaseColor");
        static readonly Color White = new Color(0.93f, 0.95f, 0.95f);
        static readonly Color Mint = new Color(0.30f, 0.90f, 0.70f);
        static readonly Color Green = new Color(0.35f, 0.85f, 0.25f);
        static readonly Color Yellow = new Color(1f, 0.80f, 0.10f);
        static readonly Color Red = new Color(1f, 0.16f, 0.12f);
        static readonly Color Violet = new Color(0.55f, 0.20f, 0.80f);

        MaterialPropertyBlock block;
        float refreshTimer, beepTimer, consumption, safetyLeft = SafetyStopSeconds;

        // Valeurs affichées, lues aussi par DiveTelemetry pour la page web.
        /// <summary>Consommation lissée, en bar par minute.</summary>
        public float Consumption => consumption;
        public float SafetyLeft => safetyLeft;
        public bool InSafetyZone { get; private set; }
        public int NoDecoMinutes { get; private set; } = 99;
        public int StopDepth { get; private set; }
        public int MinutesToReserve { get; private set; }
        public bool TooFast { get; private set; }
        /// <summary>Message de l'ordinateur ; vide quand tout va bien.</summary>
        public string AlertText { get; private set; } = "";
        /// <summary>0 aucun, 1 information (palier de sécurité), 2 avertissement, 3 danger.</summary>
        public int AlertLevel { get; private set; }

        void Awake() => block = new MaterialPropertyBlock();

        public void ResetDive()
        {
            safetyLeft = SafetyStopSeconds;
            consumption = 0f;
        }

        void Update()
        {
            bool inSafetyZone = diver.Active && diver.MaxDepth > 10f && diver.Depth > 3f && diver.Depth < 6.5f;
            InSafetyZone = inSafetyZone;
            if (inSafetyZone) safetyLeft = Mathf.Max(0f, safetyLeft - Time.deltaTime);

            // Consommation lissée sur environ 30 s, en bar par minute.
            float now = diver.SurfaceLitresPerMinute * DiverState.AmbientBar(diver.Depth) / diver.State.Settings.TankLitres;
            consumption = consumption <= 0f ? now : Mathf.Lerp(consumption, now, 1f - Mathf.Exp(-Time.deltaTime / 30f));

            beepTimer -= Time.deltaTime;
            refreshTimer -= Time.deltaTime;
            if (refreshTimer > 0f) return;
            refreshTimer = 0.2f;
            Refresh(inSafetyZone);
        }

        void Refresh(bool inSafetyZone)
        {
            float bar = diver.State.TankBar;
            DiveSettings settings = diver.State.Settings;
            int stop = diver.Deco.FirstStopDepth;
            int noDeco = Mathf.FloorToInt((float)diver.Deco.NoStop);
            bool tooFast = diver.AscentRate > MaxAscentRate && diver.Depth > 1f;
            NoDecoMinutes = noDeco;
            StopDepth = stop;
            TooFast = tooFast;
            MinutesToReserve = Mathf.Clamp(Mathf.FloorToInt((bar - settings.ReserveBar) / Mathf.Max(consumption, 0.1f)), 0, 99);
            Color tankColor = bar <= settings.ReserveBar ? Red : bar <= (settings.HalfBar > 0f ? settings.HalfBar : 100f) ? Yellow : Green;

            depthText.SetText("{0:1}<size=45%>m</size>", diver.Depth);
            maxText.SetText("{0:1}<size=55%>m</size>", diver.MaxDepth);
            int seconds = Mathf.FloorToInt(diver.DiveSeconds);
            timeText.SetText("{0}:", seconds / 60);
            secondsText.SetText("{0:00}", seconds % 60);
            tankText.SetText("{0:0}", bar);
            tankText.color = bar <= settings.ReserveBar ? Red : White;
            ttrText.SetText("{0}:", MinutesToReserve);

            if (stop > 0)
            {
                noDecoLabel.text = "DECO\nSTOP";
                noDecoText.SetText("{0}<size=50%>m</size>", stop);
                noDecoText.color = Red;
            }
            else
            {
                noDecoLabel.text = "NO\nDECO";
                noDecoText.SetText("{0}", noDeco);
                noDecoText.color = noDeco <= 5 ? Yellow : White;
            }

            float ascent = Mathf.Clamp01(diver.AscentRate / MaxAscentRate);
            SetBar(ascentBar, ascent, tooFast ? Red : Violet);
            float load = stop > 0 ? 1f : 1f - noDeco / 99f;
            SetBar(nitrogenBar, Mathf.Max(0.04f, load), stop > 0 ? Red : noDeco <= 5 ? Yellow : Green);
            SetBar(tankBar, bar / settings.StartBar, tankColor);

            if (bar <= 0f) Alert("PANNE D'AIR", Red, true, 3);
            else if (tooFast) Alert("REMONTÉE TROP RAPIDE", Red, true, 3);
            else if (stop > 0 && diver.Depth < stop - 0.5f) Alert($"REDESCENDRE À {stop} m", Red, true, 3);
            else if (bar <= settings.ReserveBar) Alert("RÉSERVE : REMONTER", Red, false, 2);
            else if (inSafetyZone && safetyLeft > 0f)
                Alert($"PALIER SÉCURITÉ  {Mathf.FloorToInt(safetyLeft / 60f)}:{Mathf.FloorToInt(safetyLeft % 60f):00}", new Color(0.05f, 0.45f, 0.2f), false, 1);
            else
            {
                AlertText = "";
                AlertLevel = 0;
                alertBand.enabled = false;
                statusText.color = Mint;
                statusText.SetText("AIR 21%     GILET {0:1} L", diver.State.BcdLitres(diver.Depth));
            }
        }

        void SetBar(Renderer bar, float fill, Color color)
        {
            Vector3 s = bar.transform.localScale;
            s.x = Mathf.Clamp(fill, 0.001f, 1f);
            bar.transform.localScale = s;
            block.SetColor(ColorId, color);
            bar.SetPropertyBlock(block);
        }

        void Alert(string message, Color color, bool sound, int level)
        {
            AlertText = message;
            AlertLevel = level;
            statusText.text = message;
            statusText.color = Color.white;
            alertBand.enabled = true;
            block.SetColor(ColorId, color);
            alertBand.SetPropertyBlock(block);
            if (!sound || beepTimer > 0f || !diver.Active) return;
            beepTimer = 1.2f;
            beeper.Play();
            DiverController.Vibrate(XRNode.RightHand, 0.6f, 0.15f);
        }
    }
}
