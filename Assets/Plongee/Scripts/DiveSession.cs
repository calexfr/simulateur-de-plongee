using TMPro;
using UnityEngine;

namespace PlongeeVR
{
    /// <summary>Déroulé d'une plongée : fondu d'entrée, retour en surface, panne d'air, nouvelle plongée.</summary>
    public class DiveSession : MonoBehaviour
    {
        public DiverController diver;
        public DiveComputer computer;
        public Renderer fader;
        public TMP_Text message;

        const float BreathHoldSeconds = 25f;
        const float SurfaceDepth = 0.4f;
        static readonly int ColorId = Shader.PropertyToID("_Color");

        MaterialPropertyBlock block;
        float fade = 1f, fadeTarget, noAirTimer, surfaceTimer;
        bool ended;

        public bool Ended => ended;
        /// <summary>Numéro de la plongée lancée par le directeur de plongée ; 0 en solo.</summary>
        public int DpSession { get; private set; }
        /// <summary>Titre et conseil de l'écran de fin, vides pendant la plongée.</summary>
        public string EndTitle { get; private set; } = "";
        public string EndAdvice { get; private set; } = "";

        void Awake()
        {
            block = new MaterialPropertyBlock();
            message.text = "";
            ApplyFade();
        }

        void Update()
        {
            UpdateFade();

            if (diver.Controls.Restart.WasPressedThisFrame() && ended) { Restart(); return; }
            if (ended) return;

            noAirTimer = diver.State.TankBar <= 0f ? noAirTimer + Time.deltaTime : 0f;
            if (noAirTimer > 0f) fadeTarget = Mathf.Clamp01(noAirTimer / BreathHoldSeconds) * 0.7f;
            if (noAirTimer > BreathHoldSeconds) { End("Panne d'air", "Surveille ta pression : remonte à 50 bar."); return; }

            bool atSurface = diver.Depth < SurfaceDepth && diver.DiveSeconds > 20f;
            surfaceTimer = atSurface ? surfaceTimer + Time.deltaTime : 0f;
            if (surfaceTimer > 3f)
            {
                int stop = diver.Deco.FirstStopDepth;
                End("Retour en surface", stop > 0 ? $"Attention : palier à {stop} m non effectué !" : "Belle plongée !");
            }
        }

        /// <summary>
        /// Consignes de la console, répétées chaque seconde. Une nouvelle plongée du DP applique ses réglages et
        /// ramène le plongeur au départ ; ensuite seules les variables modifiables en plongée suivent.
        /// </summary>
        public void Apply(DpOrders orders)
        {
            if (orders.phase != "dive") return;
            if (orders.session != DpSession)
            {
                DpSession = orders.session;
                diver.Settings = orders.ToSettings();
                Restart();
            }
            else diver.Settings.RestingLitresPerMinute = orders.ToSettings().RestingLitresPerMinute;
        }

        void End(string title, string advice)
        {
            ended = true;
            EndTitle = title;
            EndAdvice = advice;
            diver.Active = false;
            fadeTarget = 0.85f;
            int minutes = Mathf.FloorToInt(diver.DiveSeconds / 60f), seconds = Mathf.FloorToInt(diver.DiveSeconds % 60f);
            message.text = $"<size=150%><b>{title}</b></size>\n{advice}\n\n"
                + $"Durée {minutes:00}:{seconds:00}   Max {diver.MaxDepth:0.0} m   Reste {diver.State.TankBar:0} bar\n\n"
                + "<color=#7FE7FF>Bouton B : nouvelle plongée</color>";
        }

        void Restart()
        {
            ended = false;
            EndTitle = EndAdvice = "";
            noAirTimer = surfaceTimer = 0f;
            message.text = "";
            fade = 1f;
            fadeTarget = 0f;
            diver.ResetDive();
            computer.ResetDive();
        }

        void UpdateFade()
        {
            if (Mathf.Approximately(fade, fadeTarget)) return;
            fade = Mathf.MoveTowards(fade, fadeTarget, Time.deltaTime * 0.6f);
            ApplyFade();
        }

        void ApplyFade()
        {
            block.SetColor(ColorId, new Color(0f, 0.015f, 0.03f, fade));
            fader.SetPropertyBlock(block);
            fader.enabled = fade > 0.001f;
        }
    }
}
