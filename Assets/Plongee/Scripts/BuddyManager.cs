using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlongeeVR
{
    /// <summary>
    /// Les autres plongeurs : un avatar simple par casque entendu sur le réseau.
    /// Les paquets arrivent par DiveTelemetry (directement d'un casque ou relayés par le serveur).
    /// </summary>
    public class BuddyManager : MonoBehaviour
    {
        [Tooltip("Avatar inactif copié pour chaque binôme.")]
        public RemoteDiver template;
        [Tooltip("Tête du joueur : pour la distance et l'orientation des étiquettes.")]
        public Transform viewer;
        [Tooltip("Secondes sans nouvelles avant de faire disparaître un binôme.")]
        public float timeout = 6f;
        [Tooltip("Le joueur de ce casque : on l'écarte s'il démarre dans un binôme.")]
        public DiverController self;

        string ownId = "";
        float lastDiveSeconds;
        bool separated;

        readonly Dictionary<string, RemoteDiver> divers = new();
        readonly List<string> expired = new();

        [Serializable]
        public class Packet
        {
            public string type, id, name;
            public int seq, breaths, alertLevel;
            public float x, y, z, fx, fy, fz, effort, depth;
            public bool venting, lamp, active, ended;
        }

        public int Count => divers.Count;

        public void Handle(string json, string ownId)
        {
            if (json.IndexOf("\"diver\"", StringComparison.Ordinal) < 0) return;
            Packet p;
            try { p = JsonUtility.FromJson<Packet>(json); }
            catch (Exception) { return; }
            this.ownId = ownId ?? "";
            if (p == null || p.type != "diver" || string.IsNullOrEmpty(p.id) || p.id == ownId) return;

            if (!divers.TryGetValue(p.id, out var d))
            {
                d = Instantiate(template, transform);
                d.name = "Binôme " + p.id;
                d.gameObject.SetActive(true);
                d.Setup(p.id, viewer);
                divers[p.id] = d;
            }
            d.Apply(p);
        }

        void Update()
        {
            SeparateAtStart();
            expired.Clear();
            foreach (var pair in divers)
                if (Time.unscaledTime - pair.Value.LastSeen > timeout) expired.Add(pair.Key);
            foreach (var key in expired)
            {
                Destroy(divers[key].gameObject);
                divers.Remove(key);
            }
        }

        /// <summary>
        /// Tous les casques démarrent au même point : deux joueurs se retrouveraient l'un dans l'autre.
        /// Au début de la plongée, celui dont le code est le plus grand s'écarte de 1,5 m sur sa droite.
        /// </summary>
        void SeparateAtStart()
        {
            if (self == null || viewer == null) return;
            if (self.DiveSeconds < lastDiveSeconds) separated = false; // nouvelle plongée
            lastDiveSeconds = self.DiveSeconds;
            if (separated || self.DiveSeconds > 20f) return;
            foreach (var pair in divers)
            {
                if (string.CompareOrdinal(ownId, pair.Key) <= 0) continue;
                Vector3 gap = viewer.position - pair.Value.TargetPosition;
                gap.y = 0f;
                if (gap.magnitude > 1.2f) continue;
                Vector3 side = Vector3.Cross(Vector3.up, viewer.forward);
                side.y = 0f;
                self.Nudge((side.sqrMagnitude > 0.01f ? side.normalized : Vector3.right) * 1.5f);
                separated = true;
                return;
            }
        }
    }
}
