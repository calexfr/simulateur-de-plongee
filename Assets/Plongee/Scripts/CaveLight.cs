using System.Collections.Generic;
using UnityEngine;

namespace PlongeeVR
{
    /// <summary>
    /// Lumière du jour à l'intérieur d'une grotte (arche, cheminée), le long de son axe.
    /// UnderwaterEnvironment s'en sert pour assombrir ce qui entoure les yeux du plongeur :
    /// son équipement, les particules et la brume, qui sinon resteraient éclairés comme en pleine eau.
    /// </summary>
    public class CaveLight : MonoBehaviour
    {
        [Tooltip("Points de l'axe de la grotte, dans le monde.")]
        public Vector3[] axis;
        [Tooltip("Part de la lumière du jour à chaque point (1 = pleine eau, 0 = noir).")]
        public float[] light;
        [Tooltip("Rayon intérieur de la grotte autour de l'axe.")]
        public float radius = 2f;

        static readonly List<CaveLight> All = new();

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        /// <summary>Lumière du jour à cet endroit : 1 hors des grottes.</summary>
        public static float At(Vector3 p)
        {
            float result = 1f;
            foreach (var cave in All) result = Mathf.Min(result, cave.Sample(p));
            return result;
        }

        float Sample(Vector3 p)
        {
            if (axis == null || light == null || axis.Length < 2 || light.Length != axis.Length) return 1f;
            float best = float.MaxValue, value = 1f;
            for (int i = 0; i < axis.Length - 1; i++)
            {
                Vector3 a = axis[i], ab = axis[i + 1] - a;
                float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
                float d = Vector3.Distance(p, a + ab * t);
                if (d < best) { best = d; value = Mathf.Lerp(light[i], light[i + 1], t); }
            }
            // Hors de la grotte, la lumière revient progressivement.
            return Mathf.Lerp(value, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(radius - 0.3f, radius + 1.2f, best)));
        }
    }
}
