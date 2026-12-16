using UnityEngine;

namespace PlongeeVR
{
    /// <summary>Tuyau souple entre l'épaule du plongeur et un accessoire tenu en main.</summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    [DefaultExecutionOrder(20)]
    public class FlexibleHose : MonoBehaviour
    {
        public DiverBody body;
        public Vector3 shoulderOffset = new Vector3(0.13f, -0.14f, 0.05f);
        public Transform end;
        public float radius = 0.014f;
        public float ridge = 0.0025f;
        public float stiffness = 0.22f;
        public Color color = new Color(0.09f, 0.09f, 0.10f);

        const int Rings = 56, Sides = 8;
        Mesh mesh;
        readonly Vector3[] vertices = new Vector3[Rings * Sides];
        readonly Vector3[] normals = new Vector3[Rings * Sides];

        void Awake()
        {
            var triangles = new int[(Rings - 1) * Sides * 6];
            var colors = new Color[vertices.Length];
            for (int i = 0; i < colors.Length; i++) colors[i] = new Color(color.r, color.g, color.b, 0f);
            int t = 0;
            for (int r = 0; r < Rings - 1; r++)
                for (int s = 0; s < Sides; s++)
                {
                    int a = r * Sides + s, b = r * Sides + (s + 1) % Sides;
                    triangles[t++] = a; triangles[t++] = b; triangles[t++] = a + Sides;
                    triangles[t++] = b; triangles[t++] = b + Sides; triangles[t++] = a + Sides;
                }
            mesh = new Mesh { name = "Tuyau" };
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
            Quaternion torso = body.transform.rotation;
            Vector3 p0 = body.transform.position + torso * shoulderOffset;
            Vector3 p3 = end.position;
            float reach = Mathf.Max(stiffness, Vector3.Distance(p0, p3) * 0.4f);
            Vector3 p1 = p0 + torso * new Vector3(Mathf.Sign(shoulderOffset.x) * 0.15f, -1f, 0.3f).normalized * reach;
            Vector3 p2 = p3 - end.forward * reach * 0.8f;

            transform.SetPositionAndRotation(p0, Quaternion.identity);
            for (int r = 0; r < Rings; r++)
            {
                float u = r / (float)(Rings - 1), k = 1f - u;
                Vector3 p = k * k * k * p0 + 3f * k * k * u * p1 + 3f * k * u * u * p2 + u * u * u * p3;
                Vector3 d = (k * k * (p1 - p0) + 2f * k * u * (p2 - p1) + u * u * (p3 - p2)).normalized;
                Vector3 side = Vector3.Cross(d, torso * Vector3.right).normalized;
                Vector3 other = Vector3.Cross(d, side);
                float size = radius + ((r & 1) == 0 ? ridge : -ridge);
                for (int s = 0; s < Sides; s++)
                {
                    float a = s * Mathf.PI * 2f / Sides;
                    Vector3 n = side * Mathf.Cos(a) + other * Mathf.Sin(a);
                    vertices[r * Sides + s] = p - p0 + n * size;
                    normals[r * Sides + s] = n;
                }
            }
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.RecalculateBounds();
        }
    }
}
