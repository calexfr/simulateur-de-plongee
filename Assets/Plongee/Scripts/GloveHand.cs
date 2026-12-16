using System.Collections.Generic;
using UnityEngine;

namespace PlongeeVR
{
    /// <summary>Plie les doigts du gant selon la poignée et la gâchette.</summary>
    public class GloveHand : MonoBehaviour
    {
        public DiverController diver;
        public bool left;
        public float curlDegrees = 62f;
        [Range(0f, 1f), Tooltip("Pliure minimale, quand la main tient un objet.")]
        public float minimumCurl = 0.18f;

        readonly List<(Transform bone, Quaternion rest, bool index, float amount)> joints = new List<(Transform, Quaternion, bool, float)>();
        float grip, trigger;

        void Start()
        {
            foreach (var bone in GetComponentsInChildren<Transform>())
            {
                string n = bone.name;
                bool index = n.Contains("Index");
                if (!index && !n.Contains("Middle") && !n.Contains("Ring") && !n.Contains("Little")) continue;
                float amount = n.Contains("Proximal") ? 0.9f : n.Contains("Intermediate") ? 1f : n.Contains("Distal") ? 0.7f : 0f;
                if (amount > 0f) joints.Add((bone, bone.localRotation, index, amount));
            }
        }

        void Update()
        {
            var controls = diver.Controls;
            float blend = 1f - Mathf.Exp(-14f * Time.deltaTime);
            grip = Mathf.Lerp(grip, (left ? controls.GripLeft : controls.GripRight).ReadValue<float>(), blend);
            trigger = Mathf.Lerp(trigger, (left ? controls.TriggerLeft : controls.TriggerRight).ReadValue<float>(), blend);
            foreach (var (bone, rest, index, amount) in joints)
            {
                float curl = Mathf.Lerp(minimumCurl, 1f, index ? trigger : grip);
                bone.localRotation = rest * Quaternion.Euler(curl * amount * curlDegrees, 0f, 0f);
            }
        }
    }
}
