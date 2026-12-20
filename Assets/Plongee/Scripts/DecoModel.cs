using System;

namespace PlongeeVR
{
    /// <summary>
    /// Modèle de désaturation Bühlmann ZH-L16C (azote) avec facteurs de gradient : mêmes formules que Simudive.
    /// Usage ludique uniquement : ne jamais s'en servir pour une vraie plongée.
    /// </summary>
    public sealed class DecoModel
    {
        const double SurfaceBar = 1.01325;
        const double WaterVapour = 0.0627;
        const double AirN2AtSurface = 0.7902;
        const double Gravity = 9.80665;
        const int Count = 16;

        static readonly double[] HalfTimes = { 5.0, 8.0, 12.5, 18.5, 27.0, 38.3, 54.3, 77.0, 109.0, 146.0, 187.0, 239.0, 305.0, 390.0, 498.0, 635.0 };
        static readonly double[] A = { 1.1696, 1.0, 0.8618, 0.7562, 0.62, 0.5043, 0.441, 0.4, 0.375, 0.35, 0.3295, 0.3065, 0.2835, 0.261, 0.248, 0.2327 };
        static readonly double[] B = { 0.5578, 0.6514, 0.7222, 0.7825, 0.8126, 0.8434, 0.8693, 0.8910, 0.9092, 0.9222, 0.9319, 0.9403, 0.9477, 0.9544, 0.9602, 0.9653 };

        readonly double[] tissues = new double[Count], planned = new double[Count];
        readonly double n2, gfLow, gfHigh, barPerMetre;
        double anchor;

        /// <summary>Minutes restantes sans palier obligatoire, 99 au maximum.</summary>
        public double NoStop { get; private set; } = 99.0;
        public bool InDeco { get; private set; }
        /// <summary>Profondeur (m) et durée (min) du premier palier ; 0 sans palier.</summary>
        public int FirstStopDepth { get; private set; }
        public int FirstStopMinutes { get; private set; }
        /// <summary>Durée totale de remontée, paliers compris, en minutes.</summary>
        public double TimeToSurface { get; private set; }
        /// <summary>Gradient actuel et gradient si l'on était en surface, en pour cent.</summary>
        public double GfNow { get; private set; }
        public double GfSurface { get; private set; }

        public DecoModel(DiveSettings settings = null)
        {
            settings ??= new DiveSettings();
            n2 = 1.0 - settings.O2;
            gfLow = settings.GfLow;
            gfHigh = settings.GfHigh;
            barPerMetre = settings.WaterDensity * Gravity / 100.0;
            for (int i = 0; i < Count; i++) tissues[i] = (SurfaceBar - WaterVapour) * AirN2AtSurface;
        }

        public double Ambient(double depth) => SurfaceBar + Math.Max(0.0, depth) * barPerMetre;

        public void Step(double depth, double minutes) => Load(tissues, depth, minutes);

        void Load(double[] t, double depth, double minutes)
        {
            double inspired = (Ambient(depth) - WaterVapour) * n2;
            for (int i = 0; i < Count; i++) t[i] += (inspired - t[i]) * (1.0 - Math.Pow(2.0, -minutes / HalfTimes[i]));
        }

        double Ceiling(double[] t, double gf)
        {
            double tolerated = 0.0;
            for (int i = 0; i < Count; i++) tolerated = Math.Max(tolerated, (t[i] - A[i] * gf) / (gf / B[i] - gf + 1.0));
            return (tolerated - SurfaceBar) / barPerMetre;
        }

        double Gradient(double pressure)
        {
            double worst = 0.0;
            for (int i = 0; i < Count; i++) worst = Math.Max(worst, (tissues[i] - pressure) / (A[i] + pressure / B[i] - pressure));
            return worst * 100.0;
        }

        /// <summary>Recalcule temps sans palier, paliers et durée de remontée. Une fois par seconde suffit.</summary>
        public void Plan(double depth)
        {
            double pressure = Ambient(depth), inspired = (pressure - WaterVapour) * n2, best = double.PositiveInfinity;
            GfNow = Gradient(pressure);
            GfSurface = Gradient(SurfaceBar);
            for (int i = 0; i < Count; i++)
            {
                double limit = SurfaceBar * (gfHigh / B[i] - gfHigh + 1.0) + A[i] * gfHigh;
                if (tissues[i] >= limit) { best = 0.0; break; }
                if (inspired > limit) best = Math.Min(best, -HalfTimes[i] * Math.Log((inspired - limit) / (inspired - tissues[i]), 2.0));
            }
            NoStop = Math.Min(99.0, best);
            FirstStopDepth = FirstStopMinutes = 0;
            InDeco = best <= 0.0;
            if (!InDeco)
            {
                TimeToSurface = depth / 10.0;
                anchor = 0.0;
                return;
            }

            Array.Copy(tissues, planned, Count);
            int first = Math.Max(3, (int)Math.Ceiling(Ceiling(planned, gfLow) / 3.0 - 1e-9) * 3);
            anchor = Math.Max(anchor, first);
            double total = 0.0;
            if (depth > first)
            {
                double travel = (depth - first) / 10.0;
                Load(planned, (depth + first) / 2.0, travel);
                total += travel;
            }
            for (int stop = first; stop > 0; stop -= 3)
            {
                int next = stop - 3, minutes = 0;
                double gf = next >= anchor ? gfLow : gfHigh + (gfLow - gfHigh) * next / anchor;
                while (Ceiling(planned, gf) > next + 1e-6 && minutes < 600) { Load(planned, stop, 1.0); minutes++; }
                if (minutes > 0 && FirstStopDepth == 0) { FirstStopDepth = stop; FirstStopMinutes = minutes; }
                total += minutes + 0.3;
                Load(planned, Math.Max(0.0, stop - 1.5), 0.3);
            }
            TimeToSurface = total;
        }
    }
}
