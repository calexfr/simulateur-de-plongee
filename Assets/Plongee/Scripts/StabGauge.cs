using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace PlongeeVR
{
    /// <summary>
    /// Jauge de stab de Simudive, à gauche du champ de vision : air dans le gilet, flottabilité et vitesse verticale.
    /// La barre part du trait blanc (équilibre) : vers le haut je monte, vers le bas je coule, verte quand je suis équilibré.
    /// </summary>
    public class StabGauge : MonoBehaviour
    {
        const float Pixel = 0.0045f;         // un pixel de la jauge de Simudive, en mètres
        const float Distance = 1.6f;         // comme les messages : même effort de mise au point
        const float YawDegrees = -25f, PitchDegrees = 3f;
        const float FullScaleKg = 5f, BalancedKg = 0.6f;
        const float Width = 16f, Height = 84f;
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly Color Dark = new Color(0f, 0f, 0f, 0.5f);
        static readonly Color Green = new Color(0.24f, 0.86f, 0.52f), Yellow = new Color(1f, 0.82f, 0.40f), Blue = new Color(0.31f, 0.66f, 1f);

        DiverController diver;
        DiveSession session;
        MaterialPropertyBlock block;
        GameObject root;
        Renderer bar;
        TMP_Text volume, details;
        string up, down;
        float textTimer;
        readonly List<Mesh> meshes = new();

        /// <summary>Construit la jauge avec la matière et la police des messages d'aide.</summary>
        public void Build(DiverController owner, DiveSession dive, DiveNotice style)
        {
            diver = owner;
            session = dive;
            block = new MaterialPropertyBlock();
            root = new GameObject("Jauge de stab");
            root.transform.SetParent(transform, false);
            Quaternion aim = Quaternion.Euler(PitchDegrees, YawDegrees, 0f);
            root.transform.localPosition = aim * Vector3.forward * Distance;
            root.transform.localRotation = aim; // face à l'œil

            Material material = style.panel.sharedMaterial;
            Shape("Bord", 0f, Width + 2f, Height + 2f, 9f, new Color(0.30f, 0.40f, 0.48f, 0.5f), material, 1);
            Shape("Fond", 0f, Width, Height, 8f, new Color(0f, 0.02f, 0.04f, 0.85f), material, 2);
            bar = Shape("Flottabilité", 0f, Width - 4f, 1f, 0f, Green, material, 3);
            Shape("Équilibre", 0f, Width, 2f, 0f, Color.white, material, 4);
            Shape("Fond volume", 59f, 46f, 20f, 5f, Dark, material, 1);
            Shape("Fond flottabilité", -66f, 66f, 33f, 5f, Dark, material, 1);
            volume = Label("Volume", style.message, 59f, 13f);
            details = Label("Détails", style.message, -66f, 12f);
            bool arrows = volume.font.HasCharacter('↑', true, true) && volume.font.HasCharacter('↓', true, true);
            up = arrows ? "↑ " : "monte ";
            down = arrows ? "↓ " : "coule ";
        }

        Renderer Shape(string label, float y, float width, float height, float radius, Color color, Material material, int order)
        {
            var mesh = RoundedRectangle(width * Pixel, height * Pixel, radius * Pixel);
            meshes.Add(mesh);
            var go = new GameObject(label);
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = new Vector3(0f, y * Pixel, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var shape = go.AddComponent<MeshRenderer>();
            shape.sharedMaterial = material;
            shape.sortingOrder = order;
            Paint(shape, color);
            return shape;
        }

        TMP_Text Label(string label, TMP_Text style, float y, float pixels)
        {
            TMP_Text text = Instantiate(style, root.transform);
            text.name = label;
            text.transform.localPosition = new Vector3(0f, y * Pixel, 0f);
            text.transform.localRotation = Quaternion.identity;
            text.rectTransform.sizeDelta = new Vector2(0.4f, 0.2f);
            text.fontSize = pixels * Pixel * 10f;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.alpha = 1f;
            text.text = "";
            text.GetComponent<Renderer>().sortingOrder = 5;
            return text;
        }

        void Paint(Renderer shape, Color color)
        {
            block.SetColor(ColorId, color);
            shape.SetPropertyBlock(block);
        }

        void LateUpdate()
        {
            if (root == null) return;
            bool show = diver.Active && !session.Ended;
            if (root.activeSelf != show) root.SetActive(show);
            if (!show) return;

            // Sans la respiration, comme Simudive : la barre montre l'effet du gilet, pas chaque inspiration.
            float kg = diver.State.NetBuoyancyKg(diver.Depth, 0f);
            float half = Mathf.Clamp(kg / FullScaleKg, -1f, 1f) * (Height * 0.5f - 2f);
            bar.transform.localScale = new Vector3(1f, Mathf.Max(0.01f, Mathf.Abs(half)), 1f);
            bar.transform.localPosition = new Vector3(0f, half * 0.5f * Pixel, 0f);
            Paint(bar, Mathf.Abs(kg) < BalancedKg ? Green : kg > 0f ? Yellow : Blue);

            textTimer -= Time.deltaTime;
            if (textTimer > 0f) return;
            textTimer = 0.2f;
            volume.SetText("{0:1} L", diver.State.BcdLitres(diver.Depth));
            float tenths = Mathf.Round(Mathf.Abs(kg) * 10f) / 10f, rate = diver.AscentRate;
            string speed = Mathf.Abs(rate) < 0.5f ? "stable" : (rate > 0f ? up : down) + Mathf.RoundToInt(Mathf.Abs(rate)) + " m/min";
            details.text = (kg >= 0f ? "+" : "-") + tenths.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',') + " kg\n" + speed;
        }

        void OnDestroy()
        {
            foreach (var mesh in meshes) Destroy(mesh);
        }

        static Mesh RoundedRectangle(float width, float height, float radius)
        {
            const int Steps = 6;
            var vertices = new List<Vector3> { Vector3.zero };
            float x = width * 0.5f - radius, y = height * 0.5f - radius;
            for (int corner = 0; corner < 4; corner++)
                for (int i = 0; i <= Steps; i++)
                {
                    float a = (corner + i / (float)Steps) * Mathf.PI * 0.5f;
                    float cx = corner == 0 || corner == 3 ? x : -x, cy = corner < 2 ? y : -y;
                    vertices.Add(new Vector3(cx + Mathf.Cos(a) * radius, cy + Mathf.Sin(a) * radius, 0f));
                }
            int count = vertices.Count - 1;
            var triangles = new int[count * 3];
            for (int i = 0; i < count; i++)
            {
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = 1 + (i + 1) % count; // sens horaire : visible depuis l'œil
                triangles[i * 3 + 2] = 1 + i;
            }
            var colors = new Color[vertices.Count];
            System.Array.Fill(colors, Color.white);
            var normals = new Vector3[vertices.Count];
            System.Array.Fill(normals, Vector3.back);
            var mesh = new Mesh { name = "Jauge de stab" };
            mesh.SetVertices(vertices);
            mesh.colors = colors;
            mesh.normals = normals;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
