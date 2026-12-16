using UnityEngine;

namespace PlongeeVR
{
    /// <summary>N'affiche plus coraux et herbiers au-delà de la visibilité : l'eau les masque déjà.</summary>
    [RequireComponent(typeof(Camera))]
    public class DecorCulling : MonoBehaviour
    {
        const int DecorLayer = 30;
        public float distance = 25f;

        void OnEnable()
        {
            var cam = GetComponent<Camera>();
            var distances = new float[32];
            distances[DecorLayer] = distance;
            cam.layerCullDistances = distances;
        }
    }
}
