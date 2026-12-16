using UnityEngine;

namespace PlongeeVR
{
    /// <summary>Alimente les shaders sous-marins : couleur de l'eau, visibilité, caustiques et lampe.</summary>
    [ExecuteAlways]
    public class UnderwaterEnvironment : MonoBehaviour
    {
        public Texture2D causticTexture;
        public Light sun;
        public DiverController diver;
        public Transform waterSurface;
        [ColorUsage(false)] public Color waterColor = new Color(0.10f, 0.50f, 0.62f);
        [Range(0.4f, 3f), Tooltip("1 = eau claire (environ 35 m de visibilité), 1.35 = environ 18 m. Plus haut = plus trouble.")]
        public float turbidity = 1.35f;

        static readonly int CausticId = Shader.PropertyToID("_DiveCausticTex");
        static readonly int WaterId = Shader.PropertyToID("_DiveWater");
        static readonly int DepthId = Shader.PropertyToID("_DiveEyeDepth");
        static readonly int SunId = Shader.PropertyToID("_DiveSunDir");
        static readonly int LampPosId = Shader.PropertyToID("_DiveLampPos");
        static readonly int LampDirId = Shader.PropertyToID("_DiveLampDir");

        void LateUpdate() => Apply();
        void OnEnable() => Apply();
        void OnValidate() => Apply();

        public void Apply()
        {
            if (causticTexture != null) Shader.SetGlobalTexture(CausticId, causticTexture);
            Color w = waterColor.linear;
            Shader.SetGlobalVector(WaterId, new Vector4(w.r, w.g, w.b, turbidity));
            if (diver != null && diver.head != null) Shader.SetGlobalFloat(DepthId, Mathf.Max(0f, -diver.head.position.y));
            Shader.SetGlobalVector(SunId, sun != null ? -sun.transform.forward : Vector3.up);

            bool lampOn = Application.isPlaying && diver != null && diver.LampOn && diver.lamp != null;
            if (lampOn)
            {
                Vector3 p = diver.lamp.position;
                Shader.SetGlobalVector(LampPosId, new Vector4(p.x, p.y, p.z, 1f));
                Shader.SetGlobalVector(LampDirId, diver.lamp.forward);
            }
            else Shader.SetGlobalVector(LampPosId, Vector4.zero);

            if (Application.isPlaying && diver != null && waterSurface != null)
                waterSurface.position = new Vector3(diver.head.position.x, 0f, diver.head.position.z);
        }
    }
}
