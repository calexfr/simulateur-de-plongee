using UnityEngine;

namespace PlongeeVR
{
    /// <summary>Banc de poissons dessiné par instances GPU (un seul appel de rendu). Ils s'écartent du plongeur.</summary>
    public class FishSchool : MonoBehaviour
    {
        public Mesh mesh;
        public Material material;
        public Transform diver;
        [Range(1, 250)] public int count = 60;
        public float size = 0.25f;
        public Vector3 spread = new Vector3(3f, 1.2f, 3f);
        public float patrolRadius = 9f;
        public float speed = 0.7f;
        public float fleeDistance = 2.2f;
        public int seed = 1;

        Vector3[] positions, headings, offsets;
        float[] phases, scales;
        Matrix4x4[] matrices;
        MaterialPropertyBlock block;

        void Start()
        {
            var random = new System.Random(seed);
            float R() => (float)random.NextDouble();
            positions = new Vector3[count];
            headings = new Vector3[count];
            offsets = new Vector3[count];
            phases = new float[count];
            scales = new float[count];
            matrices = new Matrix4x4[count];
            for (int i = 0; i < count; i++)
            {
                Vector3 p = new Vector3(R() * 2f - 1f, R() * 2f - 1f, R() * 2f - 1f);
                offsets[i] = Vector3.Scale(Vector3.ClampMagnitude(p, 1f), spread);
                phases[i] = R() * Mathf.PI * 2f;
                scales[i] = size * Mathf.Lerp(0.75f, 1.25f, R());
                positions[i] = Centre(0f) + offsets[i];
                headings[i] = Vector3.forward;
            }
            block = new MaterialPropertyBlock();
            block.SetFloatArray("_Phase", phases);
        }

        Vector3 Centre(float t)
        {
            float a = t * speed / patrolRadius + seed * 1.7f;
            return transform.position + new Vector3(Mathf.Cos(a) * patrolRadius, Mathf.Sin(a * 2.3f) * 0.8f, Mathf.Sin(a) * patrolRadius);
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f), t = Time.time;
            Vector3 centre = Centre(t), danger = diver.position;
            float turn = 1f - Mathf.Exp(-3f * dt);
            for (int i = 0; i < count; i++)
            {
                float ph = phases[i];
                Vector3 wobble = new Vector3(Mathf.Sin(t * 0.5f + ph), Mathf.Sin(t * 0.7f + ph * 2f) * 0.5f, Mathf.Cos(t * 0.45f + ph * 1.3f)) * 0.5f;
                Vector3 want = centre + offsets[i] + wobble - positions[i];
                Vector3 velocity = Vector3.ClampMagnitude(want * 0.9f, speed * 2f);
                Vector3 away = positions[i] - danger;
                float distance = away.magnitude;
                if (distance < fleeDistance && distance > 0.01f)
                    velocity += away / distance * ((1f - distance / fleeDistance) * speed * 6f);
                positions[i] += velocity * dt;
                if (velocity.sqrMagnitude > 0.0025f)
                {
                    velocity.y *= 0.5f;
                    headings[i] = Vector3.Slerp(headings[i], velocity.normalized, turn);
                }
                matrices[i] = Matrix4x4.TRS(positions[i], Quaternion.LookRotation(headings[i]), Vector3.one * scales[i]);
            }
            var parameters = new RenderParams(material)
            {
                matProps = block,
                worldBounds = new Bounds(centre, spread * 2f + Vector3.one * (fleeDistance * 2f + 4f))
            };
            Graphics.RenderMeshInstanced(parameters, mesh, 0, matrices, count);
        }
    }
}
