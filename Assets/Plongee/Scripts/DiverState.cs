using System;

namespace PlongeeVR
{
    /// <summary>Physique du plongeur : pression, air de la bouteille, gilet et flottabilité. Sans dépendance à Unity.</summary>
    public sealed class DiverState
    {
        public const float TankLitres = 12f;
        public const float StartBar = 200f;
        public const float ReserveBar = 50f;
        public const float BcdMaxLitres = 16f;
        const float AirKgPerLitre = 0.00122f;
        const float SuitGasLitres = 5.5f;
        const float LeadKg = 3.5f;
        const float InflateLitresPerSecond = 1.2f;
        const float DeflateLitresPerSecond = 2.0f;

        public float TankBar { get; private set; } = StartBar;
        /// <summary>Gaz contenu dans le gilet, en litres ramenés à la pression de surface.</summary>
        public float BcdSurfaceLitres { get; private set; }

        public static float AmbientBar(float depth) => 1f + Math.Max(0f, depth) / 10f;
        public float BcdLitres(float depth) => BcdSurfaceLitres / AmbientBar(depth);

        /// <summary>Flottabilité nette en kg (positive = monte).</summary>
        public float NetBuoyancyKg(float depth, float lungLitres)
        {
            float suit = SuitGasLitres / AmbientBar(depth);
            float airMass = TankBar * TankLitres * AirKgPerLitre;
            return suit + BcdLitres(depth) + lungLitres - airMass - LeadKg;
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

        public bool Deflate(float depth, float seconds)
        {
            if (BcdSurfaceLitres <= 0f) return false;
            BcdSurfaceLitres = Math.Max(0f, BcdSurfaceLitres - DeflateLitresPerSecond * AmbientBar(depth) * seconds);
            return true;
        }

        /// <summary>À la remontée l'air du gilet se dilate : la soupape évacue le surplus.</summary>
        public void VentOverpressure(float depth)
            => BcdSurfaceLitres = Math.Min(BcdSurfaceLitres, BcdMaxLitres * AmbientBar(depth));

        /// <summary>Règle le gilet pour être en équilibre à cette profondeur ; biasKg négatif = très légèrement lourd.</summary>
        public void TrimNeutral(float depth, float biasKg = 0f)
        {
            BcdSurfaceLitres = 0f;
            BcdSurfaceLitres = Math.Max(0f, -NetBuoyancyKg(depth, 0f) + biasKg) * AmbientBar(depth);
        }

        public void Refill() => TankBar = StartBar;

        void Take(float surfaceLitres) => TankBar = Math.Max(0f, TankBar - surfaceLitres / TankLitres);
    }
}
