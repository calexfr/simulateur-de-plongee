using System;

namespace PlongeeVR
{
    /// <summary>
    /// Modèle de désaturation Bühlmann ZH-L16C (azote, plongée à l'air).
    /// Usage ludique uniquement : ne jamais s'en servir pour une vraie plongée.
    /// </summary>
    public sealed class DecoModel
    {
        const double SurfaceBar = 1.0;
        const double WaterVapour = 0.0627;
        const double N2Fraction = 0.79;

        static readonly double[] HalfTimes = { 5.0, 8.0, 12.5, 18.5, 27.0, 38.3, 54.3, 77.0, 109.0, 146.0, 187.0, 239.0, 305.0, 390.0, 498.0, 635.0 };
        static readonly double[] A = { 1.1696, 1.0, 0.8618, 0.7562, 0.62, 0.5043, 0.441, 0.4, 0.375, 0.35, 0.3295, 0.3065, 0.2835, 0.261, 0.248, 0.2327 };
        static readonly double[] B = { 0.5578, 0.6514, 0.7222, 0.7825, 0.8126, 0.8434, 0.8693, 0.8910, 0.9092, 0.9222, 0.9319, 0.9403, 0.9477, 0.9544, 0.9602, 0.9653 };

        readonly double[] tissues = new double[16];
        readonly double gradientFactor;

        public DecoModel(double gradientFactor = 0.85)
        {
            this.gradientFactor = gradientFactor;
            Reset();
        }

        static double Inspired(double ambientBar) => (ambientBar - WaterVapour) * N2Fraction;

        public void Reset()
        {
            for (int i = 0; i < tissues.Length; i++) tissues[i] = Inspired(SurfaceBar);
        }

        public void Step(double ambientBar, double minutes)
        {
            double inspired = Inspired(ambientBar);
            for (int i = 0; i < tissues.Length; i++)
                tissues[i] += (inspired - tissues[i]) * (1.0 - Math.Pow(2.0, -minutes / HalfTimes[i]));
        }

        /// <summary>Temps restant sans palier à cette pression, en minutes (99 au maximum).</summary>
        public double NoStopMinutes(double ambientBar)
        {
            double inspired = Inspired(ambientBar);
            double best = 99.0;
            for (int i = 0; i < tissues.Length; i++)
            {
                double limit = SurfaceBar + gradientFactor * (A[i] + SurfaceBar / B[i] - SurfaceBar);
                if (tissues[i] >= limit) return 0.0;
                if (inspired <= limit) continue;
                double t = -HalfTimes[i] * Math.Log((inspired - limit) / (inspired - tissues[i]), 2.0);
                if (t < best) best = t;
            }
            return best;
        }

        /// <summary>Profondeur du prochain palier en mètres, arrondie aux 3 m (0 = aucun palier).</summary>
        public int StopDepth()
        {
            double ceiling = 0.0;
            for (int i = 0; i < tissues.Length; i++)
            {
                double tolerated = (tissues[i] - A[i] * gradientFactor) / (gradientFactor / B[i] + 1.0 - gradientFactor);
                ceiling = Math.Max(ceiling, (tolerated - SurfaceBar) * 10.0);
            }
            return ceiling <= 0.001 ? 0 : (int)Math.Ceiling(ceiling / 3.0) * 3;
        }
    }
}
