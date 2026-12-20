using TMPro;
using UnityEngine;
using UnityEngine.XR;

namespace PlongeeVR
{
    /// <summary>
    /// Ordinateur du poignet droit : mêmes infos, calculs et alarmes que l'ordinateur de Simudive.
    /// Profondeur | max — durée | sans palier, palier ou palier de sécurité — pression | infos qui défilent.
    /// Les alertes d'origine du jeu restent prioritaires ; celles de Simudive s'y ajoutent.
    /// </summary>
    public class DiveComputer : MonoBehaviour
    {
        public DiverController diver;
        public TMP_Text depthText, maxText, timeText, secondsText, noDecoLabel, noDecoText, tankText, ttrText, statusText;
        [Tooltip("Barres mises à l'échelle en X, pivot à gauche.")]
        public Renderer ascentBar, nitrogenBar, tankBar, alertBand;
        public AudioSource beeper;

        /// <summary>Rotation autour de l'avant-bras, vers l'intérieur du poignet : l'écran se lit manette tenue pouce en haut.</summary>
        public const float InwardDegrees = 120f;

        const float SafetyStopSeconds = 180f;
        const float SoloMaxAscentRate = 12f;
        const float ShownAscentRate = 1.5f;  // au-delà, la ligne du bas affiche la vitesse de remontée
        const float FlashSeconds = 5f, FieldSeconds = 4f;
        const float FullBarScale = 0.078f / 0.038f; // la barre du haut prend toute la largeur, comme sur Simudive
        static readonly int ColorId = Shader.PropertyToID("_BaseColor");
        static readonly Color White = new Color(0.93f, 0.95f, 0.95f);
        static readonly Color Mint = new Color(0.30f, 0.90f, 0.70f);
        static readonly Color Green = new Color(0.24f, 0.86f, 0.52f);
        static readonly Color Yellow = new Color(1f, 0.82f, 0.40f);
        static readonly Color Blue = new Color(0.23f, 0.53f, 1f);
        static readonly Color Red = new Color(1f, 0.16f, 0.12f);
        static readonly Color Violet = new Color(0.84f, 0.23f, 0.84f);
        static readonly Color SafetyGreen = new Color(0.05f, 0.45f, 0.2f);
        static readonly Color Amber = new Color(0.70f, 0.45f, 0f);

        MaterialPropertyBlock block;
        TMP_Text fieldLabel;
        float refreshTimer, beepTimer, consumption, safetyLeft = SafetyStopSeconds;
        string flashText;
        Color flashColor;
        float flashUntil;
        int flashLevel;
        // Alarmes de Simudive déjà données pendant cette plongée (une seule fois chacune).
        bool saidDepth, saidHalf, saidReserve, saidTurn, saidTime, saidDeco, saidTwoMinutes, saidAscentTime;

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

        void Awake()
        {
            block = new MaterialPropertyBlock();
            FitLayout();
            Quaternion inward = Quaternion.AngleAxis(InwardDegrees, Vector3.forward);
            transform.localPosition = inward * transform.localPosition;
            transform.localRotation = inward * transform.localRotation;
        }

        /// <summary>Adapte l'écran d'origine aux infos plus longues de Simudive : une ligne par champ, réduite si besoin.</summary>
        public void FitLayout()
        {
            var label = transform.Find("Titre TTR");
            if (label != null)
            {
                fieldLabel = label.GetComponent<TMP_Text>();
                fieldLabel.textWrappingMode = TextWrappingModes.NoWrap;
                label.localPosition += Vector3.left * 0.005f;
            }
            noDecoLabel.textWrappingMode = TextWrappingModes.NoWrap;
            maxText.transform.localPosition += Vector3.down * 0.002f;
            foreach (var text in new[] { depthText, maxText, timeText, noDecoText, tankText, ttrText, statusText })
            {
                text.textWrappingMode = TextWrappingModes.NoWrap;
                text.fontSizeMax = text.fontSize;
                text.fontSizeMin = text.fontSize * 0.5f;
                text.enableAutoSizing = true;
            }
            nitrogenBar.enabled = false;
        }

        public void ResetDive()
        {
            safetyLeft = SafetyStopSeconds;
            consumption = 0f;
            flashUntil = 0f;
            saidDepth = saidHalf = saidReserve = saidTurn = saidTime = saidDeco = saidTwoMinutes = saidAscentTime = false;
        }

        /// <summary>Vitesse de remontée maximale : celle de Simudive quand le DP a lancé la plongée.</summary>
        static float MaxAscentRate(DiveSettings s, float depth)
            => s.MaxDepth <= 0f ? SoloMaxAscentRate : depth > 50f ? 20f : depth > 30f ? 15f : depth > 10f ? 10f : 5f;

        void Update()
        {
            InSafetyZone = diver.Active && diver.MaxDepth > 10f && !diver.Deco.InDeco && diver.Depth >= 2.5f && diver.Depth <= 6.5f;
            if (InSafetyZone) safetyLeft = Mathf.Max(0f, safetyLeft - Time.deltaTime);

            // Consommation lissée sur environ 30 s, en bar par minute.
            float now = diver.SurfaceLitresPerMinute * DiverState.AmbientBar(diver.Depth) / diver.State.Settings.TankLitres;
            consumption = consumption <= 0f ? now : Mathf.Lerp(consumption, now, 1f - Mathf.Exp(-Time.deltaTime / 30f));

            beepTimer -= Time.deltaTime;
            refreshTimer -= Time.deltaTime;
            if (refreshTimer > 0f) return;
            refreshTimer = 0.2f;
            Refresh();
        }

        void Refresh()
        {
            DiveSettings s = diver.State.Settings;
            DecoModel deco = diver.Deco;
            float bar = diver.State.TankBar, depth = diver.Depth, limit = MaxAscentRate(s, depth);
            bool ascending = diver.AscentRate > ShownAscentRate && depth > 0.3f;
            TooFast = diver.AscentRate > limit && depth > 1f;
            StopDepth = deco.FirstStopDepth;
            NoDecoMinutes = Mathf.FloorToInt((float)deco.NoStop);
            MinutesToReserve = Mathf.Clamp(Mathf.FloorToInt((bar - s.ReserveBar) / Mathf.Max(consumption, 0.1f)), 0, 99);
            bool tooDeep = depth > s.ModMetres;

            // Ligne 1 : profondeur et profondeur maximale
            depthText.SetText("{0:1}<size=45%>m</size>", depth);
            depthText.color = tooDeep || (s.MaxDepth > 0f && depth >= s.MaxDepth) ? Red : White;
            maxText.SetText("{0:1}<size=55%>m</size>", diver.MaxDepth);

            // Ligne 2 : durée, puis palier obligatoire, palier de sécurité ou temps sans palier
            int seconds = Mathf.FloorToInt(diver.DiveSeconds);
            timeText.SetText("{0}:", seconds / 60);
            secondsText.SetText("{0:00}", seconds % 60);
            if (StopDepth > 0)
            {
                noDecoLabel.SetText("DECO\n{0}m", StopDepth);
                noDecoText.SetText("{0}'", deco.FirstStopMinutes);
                noDecoText.color = Yellow;
            }
            else if (InSafetyZone)
            {
                noDecoLabel.text = "SAFE\nSTOP";
                if (safetyLeft > 0f) noDecoText.SetText("{0}:{1:00}", Mathf.FloorToInt(safetyLeft / 60f), Mathf.FloorToInt(safetyLeft % 60f));
                else noDecoText.text = "OK";
                noDecoText.color = Green;
            }
            else
            {
                noDecoLabel.text = "NO\nDECO";
                noDecoText.SetText("{0}'", NoDecoMinutes);
                noDecoText.color = White;
            }

            // Ligne 3 : pression, puis vitesse de remontée ou infos qui défilent
            tankText.SetText("{0:0}", bar);
            tankText.color = bar <= s.ReserveBar ? Red : White;
            float half = s.HalfBar > 0f ? s.HalfBar : 100f, ratio = diver.AscentRate / limit;
            Color rateColor = ratio > 1f ? Red : ratio > 0.8f ? Yellow : Green;
            if (ascending)
            {
                Field("M/MIN");
                ttrText.SetText("{0:0}", diver.AscentRate);
                ttrText.color = rateColor;
            }
            else ShowField(s, deco, depth);

            // Barres : vitesse de remontée, sinon saturation ; puis pression
            SetBar(ascentBar, FullBarScale * Mathf.Clamp01(ascending ? ratio : (float)deco.GfSurface / 100f), ascending ? rateColor : Violet);
            SetBar(tankBar, Mathf.Clamp01(bar / s.StartBar), bar > (s.StartBar + half) / 2f ? Blue : bar > half ? Green : bar > s.ReserveBar ? Yellow : Red);

            SimudiveAlarms(s, deco, bar);
            ShowMessage(s, deco, bar, depth, tooDeep);
        }

        /// <summary>Les infos que l'on fait défiler d'un clic dans Simudive passent ici toutes seules.</summary>
        void ShowField(DiveSettings s, DecoModel deco, float depth)
        {
            ttrText.color = White;
            switch (Mathf.FloorToInt(Time.time / FieldSeconds) % 6)
            {
                case 0: Field("TTR"); ttrText.SetText("{0}'", MinutesToReserve); break;
                case 1: Field("GF"); ttrText.SetText("{0:0}/{1:0}", s.GfLow * 100f, s.GfHigh * 100f); break;
                case 2: Field("GF\nNOW"); ttrText.SetText("{0:0}/{1:0}", (float)deco.GfNow, (float)deco.GfSurface); break;
                case 3: Field("L/MIN"); ttrText.SetText("{0:0}", diver.SurfaceLitresPerMinute); break;
                case 4: Field("PPO2"); ttrText.SetText("<size=85%>{0:2}</size>", s.O2 * (float)deco.Ambient(depth)); break;
                default: Field("TEMP"); ttrText.SetText("{0:0}°", s.WaterCelsius); break;
            }
        }

        void Field(string label)
        {
            if (fieldLabel != null && fieldLabel.text != label) fieldLabel.text = label;
        }

        /// <summary>Alarmes de Simudive : un message de 5 secondes, une seule fois par plongée.</summary>
        void SimudiveAlarms(DiveSettings s, DecoModel deco, float bar)
        {
            if (!diver.Active) return;
            float seconds = diver.DiveSeconds;
            Once(ref saidDepth, s.MaxDepth > 0f && diver.Depth >= s.MaxDepth, "PROF. MAX ATTEINTE", Amber, 2);
            Once(ref saidHalf, s.HalfBar > 0f && bar <= s.HalfBar, "MI-PRESSION", Amber, 2);
            Once(ref saidReserve, s.MaxDepth > 0f && bar <= s.ReserveBar, "RÉSERVE BLOC", Red, 2);
            Once(ref saidTurn, s.MaxMinutes > 0f && seconds >= s.MaxMinutes * 30f, "DEMI-TOUR", Amber, 2);
            Once(ref saidTime, s.MaxMinutes > 0f && seconds >= s.MaxMinutes * 60f, "DURÉE ATTEINTE", Amber, 2);
            Once(ref saidDeco, deco.InDeco, "DÉBUT DÉCO", Amber, 2);
            Once(ref saidTwoMinutes, !deco.InDeco && deco.NoStop <= 2.0 && diver.Depth > 3f, "NO DECO 2 MIN", Amber, 2);
            Once(ref saidAscentTime, s.MaxAscentMinutes > 0f && deco.TimeToSurface > s.MaxAscentMinutes, "DTR > MAX", Amber, 2);
        }

        void Once(ref bool said, bool condition, string text, Color color, int level)
        {
            if (said || !condition || Time.time < flashUntil) return; // une alarme à la fois, la suivante attend son tour
            said = true;
            flashText = text;
            flashColor = color;
            flashLevel = level;
            flashUntil = Time.time + FlashSeconds;
            beepTimer = 0f;
        }

        void ShowMessage(DiveSettings s, DecoModel deco, float bar, float depth, bool tooDeep)
        {
            if (bar <= 0f) Alert("PANNE D'AIR", Red, true, 3);
            else if (TooFast) Alert("REMONTÉE TROP RAPIDE", Red, true, 3);
            else if (StopDepth > 0 && depth < StopDepth - 0.3f) Alert($"REDESCENDRE À {StopDepth} m", Red, true, 3);
            else if (tooDeep) Alert("PROF. LIMITE !", Red, true, 3);
            else if (Time.time < flashUntil) Alert(flashText, flashColor, true, flashLevel);
            else if (bar <= s.ReserveBar) Alert("RÉSERVE : REMONTER", Red, false, 2);
            else if (InSafetyZone && safetyLeft > 0f)
                Alert($"PALIER SÉCURITÉ  {Mathf.FloorToInt(safetyLeft / 60f)}:{Mathf.FloorToInt(safetyLeft % 60f):00}", SafetyGreen, false, 1);
            else
            {
                AlertText = "";
                AlertLevel = 0;
                alertBand.enabled = false;
                statusText.color = Mint;
                if (deco.InDeco) statusText.SetText("DTR {0:0} min     GILET {1:1} L", Mathf.Ceil((float)deco.TimeToSurface), diver.State.BcdLitres(depth));
                else statusText.SetText(s.O2 > 0.215f ? "NITROX {0:0}%     GILET {1:1} L" : "AIR {0:0}%     GILET {1:1} L", s.O2 * 100f, diver.State.BcdLitres(depth));
            }
        }

        void SetBar(Renderer bar, float scale, Color color)
        {
            Vector3 size = bar.transform.localScale;
            size.x = Mathf.Max(scale, 0.001f);
            bar.transform.localScale = size;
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
