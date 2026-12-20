using System;
using UnityEngine;

namespace PlongeeVR
{
    /// <summary>Réglages d'une plongée. Sans console, ce sont les valeurs d'origine du jeu solo.</summary>
    public sealed class DiveSettings
    {
        // Matériel et plongeur
        public float TankLitres = 12f, StartBar = 200f, ReserveBar = 50f;
        /// <summary>Part fixe de la flottabilité (corps, bloc vide, lest), en kg.</summary>
        public float FixedKg = -3.5f;
        /// <summary>Volume de la combinaison en surface, en litres.</summary>
        public float SuitLitres = 5.5f;
        public bool DrySuit;
        public float WaterDensity = 1f, WaterCelsius = 18f;
        // Gaz et décompression
        public float O2 = 0.21f, MaxPpO2 = 1.4f, ModMetres = 56.6f, GfLow = 0.85f, GfHigh = 0.85f;
        // Plongée prévue par le DP ; 0 = aucune limite annoncée (solo)
        public float MaxDepth, MaxMinutes, HalfBar, MaxAscentMinutes;
        /// <summary>Consommation au repos, en litres par minute ramenés en surface.</summary>
        public float RestingLitresPerMinute = 16f;
        /// <summary>Courant, en m/s dans le repère du site.</summary>
        public Vector3 Current;
        /// <summary>Essoufflement ou panique, de 0 à 1 : la respiration s'accélère.</summary>
        public float Breathless;
        /// <summary>Faux : le DP a coupé l'aide à la stabilisation.</summary>
        public bool StabAid = true;
    }

    /// <summary>Consignes envoyées par la console Simudive à ce casque (paquet UDP « dp », répété chaque seconde).</summary>
    [Serializable]
    public class DpOrders
    {
        public string type, to, phase;
        public int v, session;
        public float profMax, dureeMax, miPression, reserve, dtrMax;
        public float rho, fixe, combiLitres, bloc, pression, fO2, ppo2, pmu, gfL, gfH;
        public bool etanche;
        public float sac, essouf, panique, courant, tEau, visib;
        /// <summary>1 : aide à la stabilisation coupée. Absent des anciennes consoles, donc active par défaut.</summary>
        public int sansAide;
        public int msgId;
        public string msg;

        // Vitesse du courant nul, faible, moyen et fort ; à fond de palmes le plongeur avance à environ 0,85 m/s.
        static readonly float[] CurrentSpeeds = { 0f, 0.12f, 0.25f, 0.45f };

        /// <summary>Renvoie null si le paquet n'est pas une consigne valable pour ce casque.</summary>
        public static DpOrders Parse(string json, string ownId)
        {
            if (json.IndexOf("\"dp\"", StringComparison.Ordinal) < 0) return null;
            DpOrders o;
            try { o = JsonUtility.FromJson<DpOrders>(json); }
            catch (Exception) { return null; }
            if (o == null || o.type != "dp" || o.to != ownId || o.session <= 0) return null;
            // Une valeur absurde rendrait la plongée injouable : on refuse le paquet entier.
            bool sane = o.bloc >= 5f && o.bloc <= 30f && o.pression >= 10f && o.pression <= 300f && o.rho >= 0.95f && o.rho <= 1.1f
                && o.fO2 >= 0.16f && o.fO2 <= 1f && o.gfL > 0f && o.gfL <= 1f && o.gfH > 0f && o.gfH <= 1f
                && o.combiLitres >= 0f && o.combiLitres <= 40f && Mathf.Abs(o.fixe) <= 60f;
            return sane ? o : null;
        }

        /// <summary>Variables que le DP peut changer pendant la plongée.</summary>
        public void ApplyLive(DiveSettings s)
        {
            s.RestingLitresPerMinute = Mathf.Clamp(sac, 8f, 60f);
            s.WaterCelsius = tEau;
            s.StabAid = sansAide == 0;
            s.Current = Vector3.forward * CurrentSpeeds[Mathf.Clamp(Mathf.RoundToInt(courant), 0, CurrentSpeeds.Length - 1)];
            s.Breathless = Mathf.Clamp01(Mathf.Max(essouf, panique * 0.7f) / 100f);
        }

        public DiveSettings ToSettings() => new DiveSettings
        {
            TankLitres = bloc, StartBar = pression, ReserveBar = reserve,
            FixedKg = fixe, SuitLitres = combiLitres, DrySuit = etanche, WaterDensity = rho, WaterCelsius = tEau,
            O2 = fO2, MaxPpO2 = ppo2, ModMetres = pmu, GfLow = gfL, GfHigh = gfH,
            MaxDepth = profMax, MaxMinutes = dureeMax, HalfBar = miPression, MaxAscentMinutes = dtrMax,
            RestingLitresPerMinute = Mathf.Clamp(sac, 8f, 60f),
        };
    }
}
