using UnityEngine;

namespace PlongeeVR
{
    /// <summary>Bras en néoprène de l'épaule au poignet : coude calculé (cinématique inverse), manche déformée à chaque image.</summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    [DefaultExecutionOrder(20)]
    public class DiverArm : MonoBehaviour
    {
        public DiverBody body;
        [Tooltip("Racine du gant : +Z vers les doigts, +Y vers le dos de la main.")]
        public Transform glove;
        public Transform wristBone;
        [Tooltip("Repère posé sur l'avant-bras, près du poignet (ordinateur de plongée).")]
        public Transform wristMount;
        public bool left;
        public Color suit = new Color(0.055f, 0.06f, 0.07f);
        public Color panel = new Color(0.02f, 0.30f, 0.38f);

        const float UpperLength = 0.29f, ForeLength = 0.26f;
        /// Distance poignet-ordinateur, égale au décalage local de l'ordinateur dans son support.
        const float MountDistance = 0.06f;
        const int Rings = 26, Sides = 18;
        // Rayon de la manche : épaule, biceps, coude, avant-bras, poignet.
        static readonly float[] Radii = { 0.070f, 0.062f, 0.053f, 0.048f, 0.049f, 0.044f, 0.039f };

        Mesh mesh;
        readonly Vector3[] vertices = new Vector3[Rings * Sides + 1];
        readonly Vector3[] normals = new Vector3[Rings * Sides + 1];
        readonly Vector3[] centres = new Vector3[Rings], directions = new Vector3[Rings], tops = new Vector3[Rings];

        void Awake()
        {
            var colors = new Color[vertices.Length];
            var triangles = new int[(Rings - 1) * Sides * 6 + Sides * 3];
            int t = 0;
            for (int r = 0; r < Rings; r++)
                for (int s = 0; s < Sides; s++)
                {
                    float u = r / (float)(Rings - 1);
                    // Bande colorée sur le dessus du bras, manchette plus claire au poignet.
                    bool stripe = s <= 1 || s == Sides - 1;
                    Color c = u > 0.955f ? suit * 2.6f : stripe && u < 0.80f ? panel : suit;
                    colors[r * Sides + s] = new Color(c.r, c.g, c.b, 0f);
                    if (r == Rings - 1) continue;
                    int a = r * Sides + s, b = r * Sides + (s + 1) % Sides;
                    triangles[t++] = a; triangles[t++] = a + Sides; triangles[t++] = b;
                    triangles[t++] = b; triangles[t++] = a + Sides; triangles[t++] = b + Sides;
                }
            int cap = Rings * Sides;
            colors[cap] = new Color(suit.r, suit.g, suit.b, 0f);
            for (int s = 0; s < Sides; s++) { triangles[t++] = cap; triangles[t++] = s; triangles[t++] = (s + 1) % Sides; }

            mesh = new Mesh { name = left ? "Bras gauche" : "Bras droit" };
            mesh.MarkDynamic();
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.colors = colors;
            mesh.triangles = triangles;
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        void OnDestroy() => Destroy(mesh);

        void LateUpdate()
        {
            float side = left ? -1f : 1f;
            Quaternion torso = body.transform.rotation;
            Vector3 shoulder = body.transform.position + torso * new Vector3(side * 0.180f, -0.110f, -0.05f);
            Vector3 wrist = wristBone.position;
            // Le coude se place dans le prolongement de la main, avec une préférence pour le bas et l'extérieur.
            Vector3 natural = torso * new Vector3(side * 0.55f, -0.85f, -0.3f);
            Vector3 behindHand = (wrist - glove.forward * ForeLength - Vector3.Lerp(shoulder, wrist, 0.5f)) / ForeLength;
            Vector3 elbow = SolveElbow(shoulder, wrist, natural * 0.6f + behindHand);

            Vector3 upper = (elbow - shoulder).normalized, fore = (wrist - elbow).normalized;
            // Le poignet plie, mais la manche reste presque droite : au plus 30° d'écart avec l'avant-bras.
            Vector3 axis = Vector3.RotateTowards(fore, Vector3.Slerp(fore, glove.forward, 0.6f).normalized, 30f * Mathf.Deg2Rad, 0f);
            Vector3 back = Vector3.ProjectOnPlane(glove.up, axis).normalized;

            float upperLength = Vector3.Distance(shoulder, elbow), foreLength = Vector3.Distance(elbow, wrist);
            Vector3 bend = (upper + fore).normalized;
            Vector3 shoulderUp = Vector3.ProjectOnPlane(torso * new Vector3(side, 0.6f, 0f), upper).normalized;

            transform.SetPositionAndRotation(shoulder, Quaternion.identity);
            for (int r = 0; r < Rings; r++)
            {
                float u = r / (float)(Rings - 1);
                Vector3 p, d;
                if (u < 0.5f) Hermite(shoulder, elbow, upper * upperLength, bend * upperLength, u * 2f, out p, out d);
                else Hermite(elbow, wrist + glove.forward * 0.012f, bend * foreLength, axis * foreLength, u * 2f - 1f, out p, out d);
                centres[r] = p;
                directions[r] = d;
                // Repère transporté le long du bras, sans vrille.
                tops[r] = r == 0 ? Vector3.ProjectOnPlane(shoulderUp, d).normalized
                    : Vector3.ProjectOnPlane(Quaternion.FromToRotation(directions[r - 1], d) * tops[r - 1], d).normalized;
            }

            // La rotation du poignet se répartit progressivement sur l'avant-bras.
            float twist = Vector3.SignedAngle(tops[Rings - 1], Vector3.ProjectOnPlane(back, directions[Rings - 1]), directions[Rings - 1]);
            for (int r = 0; r < Rings; r++)
            {
                float u = r / (float)(Rings - 1);
                Vector3 p = centres[r], d = directions[r];
                Vector3 top = Quaternion.AngleAxis(twist * Mathf.SmoothStep(0f, 1f, u), d) * tops[r];
                Vector3 across = Vector3.Cross(top, d);
                float radius = Radius(u);
                for (int s = 0; s < Sides; s++)
                {
                    float a = s * Mathf.PI * 2f / Sides;
                    Vector3 n = top * Mathf.Cos(a) + across * Mathf.Sin(a);
                    vertices[r * Sides + s] = p - shoulder + n * radius;
                    normals[r * Sides + s] = n;
                }
            }
            if (wristMount != null)
            {
                // Posé sur la courbe réelle de la manche, pour que l'ordinateur ne soit jamais recouvert.
                float u = 1f - MountDistance / foreLength;
                Hermite(elbow, wrist + glove.forward * 0.012f, bend * foreLength, axis * foreLength, u, out Vector3 p, out Vector3 d);
                wristMount.SetPositionAndRotation(p + d * MountDistance, Quaternion.LookRotation(d, Vector3.ProjectOnPlane(back, d)));
            }
            vertices[Rings * Sides] = -upper * 0.04f;
            normals[Rings * Sides] = -upper;
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.RecalculateBounds();
        }

        static Vector3 SolveElbow(Vector3 shoulder, Vector3 wrist, Vector3 pole)
        {
            Vector3 reach = wrist - shoulder;
            float distance = Mathf.Max(reach.magnitude, 0.05f);
            Vector3 direction = reach / distance;
            // Bras plus long que la moyenne : on l'allonge légèrement plutôt que de le détacher de la main.
            float scale = Mathf.Max(1f, distance / ((UpperLength + ForeLength) * 0.985f));
            float a = UpperLength * scale, b = ForeLength * scale;
            float along = Mathf.Clamp((a * a - b * b + distance * distance) / (2f * distance), -a, a);
            float height = Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
            return shoulder + direction * along + Vector3.ProjectOnPlane(pole, direction).normalized * height;
        }

        static void Hermite(Vector3 a, Vector3 b, Vector3 ta, Vector3 tb, float t, out Vector3 point, out Vector3 tangent)
        {
            float t2 = t * t, t3 = t2 * t;
            point = (2f * t3 - 3f * t2 + 1f) * a + (t3 - 2f * t2 + t) * ta + (3f * t2 - 2f * t3) * b + (t3 - t2) * tb;
            tangent = ((6f * t2 - 6f * t) * a + (3f * t2 - 4f * t + 1f) * ta + (6f * t - 6f * t2) * b + (3f * t2 - 2f * t) * tb).normalized;
        }

        static float Radius(float u)
        {
            float x = u * (Radii.Length - 1);
            int i = Mathf.Min((int)x, Radii.Length - 2);
            return Mathf.Lerp(Radii[i], Radii[i + 1], x - i);
        }
    }
}
