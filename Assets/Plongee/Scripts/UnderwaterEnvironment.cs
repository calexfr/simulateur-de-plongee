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
        static readonly int EyeShadowId = Shader.PropertyToID("_DiveEyeShadow");

        float eyeShadow, targetTurbidity;

        /// <summary>Visibilité voulue par le directeur de plongée, en mètres ; l'eau change en quelques secondes.</summary>
        public void SetVisibility(float metres)
            => targetTurbidity = Mathf.Clamp(Mathf.Pow(35f / Mathf.Max(1f, metres), 0.45f), 0.4f, 3f);

        void LateUpdate()
        {
            if (Application.isPlaying && targetTurbidity > 0f) turbidity = Mathf.MoveTowards(turbidity, targetTurbidity, Time.deltaTime * 0.3f);
            Apply();
        }
        void OnEnable() => Apply();
        void OnValidate() => Apply();

        public void Apply()
        {
            if (causticTexture != null) Shader.SetGlobalTexture(CausticId, causticTexture);
            Color w = waterColor.linear;
            Shader.SetGlobalVector(WaterId, new Vector4(w.r, w.g, w.b, turbidity));
            if (diver != null && diver.head != null) Shader.SetGlobalFloat(DepthId, Mathf.Max(0f, -diver.head.position.y));
            // Dans une grotte, l'ombre gagne aussi ce qui entoure le plongeur (transition douce en entrant et en sortant).
            float target = Application.isPlaying && diver != null && diver.head != null ? 1f - CaveLight.At(diver.head.position) : 0f;
            eyeShadow = Application.isPlaying ? Mathf.MoveTowards(eyeShadow, target, Time.deltaTime * 1.5f) : 0f;
            Shader.SetGlobalFloat(EyeShadowId, eyeShadow);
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
