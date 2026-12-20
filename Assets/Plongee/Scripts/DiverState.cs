using System;

namespace PlongeeVR
{
    /// <summary>Physique du plongeur : pression, air de la bouteille, gilet et flottabilité. Sans dépendance à Unity.</summary>
    public sealed class DiverState
    {
        public const float BcdMaxLitres = 16f;
        const float AirKgPerLitre = 0.00122f;
        const float InflateLitresPerSecond = 1.6f;
        // Purge douce par petites touches, qui accélère quand on garde le bouton enfoncé (comme dans Simudive).
        const float DeflateLitresPerSecond = 0.6f, DeflateMaxLitresPerSecond = 2.0f;
        const float DeflateGentleSeconds = 0.5f, DeflateRampSeconds = 1.5f;

        /// <summary>Réglages de cette plongée : ceux du jeu solo, ou ceux du directeur de plongée.</summary>
        public DiveSettings Settings { get; }
        public float TankBar { get; private set; }
        /// <summary>Gaz contenu dans le gilet, en litres ramenés à la pression de surface.</summary>
        public float BcdSurfaceLitres { get; private set; }

        public DiverState(DiveSettings settings = null)
        {
            Settings = settings ?? new DiveSettings();
            TankBar = Settings.StartBar;
        }

        public static float AmbientBar(float depth) => 1f + Math.Max(0f, depth) / 10f;
        public float BcdLitres(float depth) => BcdSurfaceLitres / AmbientBar(depth);

        /// <summary>Volume de la combinaison : le néoprène s'écrase, l'étanche est en partie regonflée par le plongeur.</summary>
        float SuitLitres(float depth)
        {
            float squeezed = 1f / AmbientBar(depth);
            return Settings.SuitLitres * (Settings.DrySuit ? 0.5f + 0.5f * squeezed : squeezed);
        }

        /// <summary>Flottabilité nette en kg (positive = monte).</summary>
        public float NetBuoyancyKg(float depth, float lungLitres)
        {
            float airMass = TankBar * Settings.TankLitres * AirKgPerLitre;
            return Settings.WaterDensity * (SuitLitres(depth) + BcdLitres(depth) + lungLitres) - airMass + Settings.FixedKg;
        }

        /// <summary>Retire de la bouteille l'air respiré. Le même volume pulmonaire coûte plus cher en profondeur.</summary>
        public void Breathe(float surfaceLitresPerMinute, float depth, float seconds)
            => Take(surfaceLitresPerMinute * AmbientBar(depth) * seconds / 60f);

        public bool Inflate(float depth, float seconds)
        {
            if (TankBar <= 0f || BcdLitres(depth) >= BcdMaxLitres) return false;
            float gas = InflateLitresPerSecond * AmbientBar(depth) * seconds;
            BcdSurfaceLitres += gas;
            Take(gas);
            return true;
        }

        /// <summary>Purge le gilet ; heldSeconds = durée d'appui sur le bouton.</summary>
        public bool Deflate(float depth, float seconds, float heldSeconds = 0f)
        {
            if (BcdSurfaceLitres <= 0f) return false;
            float ramp = Math.Min(1f, Math.Max(0f, (heldSeconds - DeflateGentleSeconds) / DeflateRampSeconds));
            float rate = DeflateLitresPerSecond + (DeflateMaxLitresPerSecond - DeflateLitresPerSecond) * ramp;
            BcdSurfaceLitres = Math.Max(0f, BcdSurfaceLitres - rate * AmbientBar(depth) * seconds);
            return true;
        }

        /// <summary>À la remontée l'air du gilet se dilate : la soupape évacue le surplus.</summary>
        public void VentOverpressure(float depth)
            => BcdSurfaceLitres = Math.Min(BcdSurfaceLitres, BcdMaxLitres * AmbientBar(depth));

        /// <summary>Règle le gilet pour être en équilibre à cette profondeur ; biasKg négatif = très légèrement lourd.</summary>
        public void TrimNeutral(float depth, float biasKg = 0f)
        {
            BcdSurfaceLitres = 0f;
            float litres = Math.Max(0f, -NetBuoyancyKg(depth, 0f) + biasKg) / Settings.WaterDensity;
            BcdSurfaceLitres = Math.Min(litres, BcdMaxLitres) * AmbientBar(depth);
        }

        public void Refill() => TankBar = Settings.StartBar;

        void Take(float surfaceLitres) => TankBar = Math.Max(0f, TankBar - surfaceLitres / Settings.TankLitres);
    }
}
