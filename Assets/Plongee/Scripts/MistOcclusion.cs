using System.Collections.Generic;
using UnityEngine;

namespace PlongeeVR
{
    /// <summary>
    /// Les voiles de brume sont de grands panneaux qui flottent autour du plongeur pour donner de la profondeur à l'eau.
    /// Quand l'un d'eux se trouve derrière la roche (dans la falaise, sous le plateau), on ne devrait jamais le voir ;
    /// mais par une ouverture (cheminée, arche) un bout du panneau apparaissait comme une surface claire dans le noir.
    /// Un voile caché par la roche s'efface donc en douceur, et réapparaît quand il redevient visible.
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    public class MistOcclusion : MonoBehaviour
    {
        public Transform viewer;
        [Tooltip("Vitesse d'apparition et de disparition d'un voile (par seconde).")]
        public float fadeSpeed = 1.5f;

        ParticleSystem system;
        ParticleSystem.Particle[] particles;
        readonly Dictionary<uint, float> visibility = new();
        readonly HashSet<uint> alive = new();
        readonly List<uint> stale = new();
        float baseAlpha;

        void Awake()
        {
            system = GetComponent<ParticleSystem>();
            particles = new ParticleSystem.Particle[system.main.maxParticles];
            baseAlpha = system.main.startColor.color.a;
        }

        void LateUpdate()
        {
            if (viewer == null) return;
            int n = system.GetParticles(particles);
            Vector3 eye = viewer.position;
            alive.Clear();
            for (int i = 0; i < n; i++)
            {
                var p = particles[i];
                uint id = p.randomSeed;
                alive.Add(id);
                Vector3 to = p.position - eye;
                bool hidden = Physics.Raycast(eye, to, to.magnitude, ~0, QueryTriggerInteraction.Ignore);
                if (!visibility.TryGetValue(id, out float v)) v = hidden ? 0f : 1f;
                v = Mathf.MoveTowards(v, hidden ? 0f : 1f, Time.deltaTime * fadeSpeed);
                visibility[id] = v;
                Color c = p.startColor;
                c.a = baseAlpha * v;
                p.startColor = c;
                particles[i] = p;
            }
            system.SetParticles(particles, n);

            stale.Clear();
            foreach (var id in visibility.Keys) if (!alive.Contains(id)) stale.Add(id);
            foreach (var id in stale) visibility.Remove(id);
        }
    }
}
