using UnityEngine;

namespace PlongeeVR
{
    /// <summary>Cycle respiratoire : sons du détendeur, bulles, et « poumon-ballast » qui fait légèrement monter et descendre.</summary>
    public class Breathing : MonoBehaviour
    {
        public DiverController diver;
        public AudioSource source;
        public AudioClip inhale;
        public AudioClip exhale;
        public ParticleSystem bubbles;

        const float TidalLitres = 0.8f;
        // Parts du cycle : inspiration, pause, expiration, pause.
        const float InhaleEnd = 0.32f, HoldEnd = 0.42f, ExhaleEnd = 0.88f;

        float phase;
        int stage = -1;

        /// <summary>Nombre d'expirations depuis le lancement : la page web fait partir des bulles à chaque changement.</summary>
        public int Exhales { get; private set; }

        void Update()
        {
            if (!diver.Active || diver.State.TankBar <= 0f)
            {
                // Plus d'air : les poumons se vident lentement, plus aucun son de détendeur.
                diver.LungLitres = Mathf.MoveTowards(diver.LungLitres, -TidalLitres * 0.5f, Time.deltaTime * 0.2f);
                stage = -1;
                phase = 0f;
                return;
            }

            float period = Mathf.Lerp(5.5f, 3f, diver.Effort) * Mathf.Lerp(1f, 0.6f, diver.Settings.Breathless);
            phase = Mathf.Repeat(phase + Time.deltaTime / period, 1f);

            float fill;
            int current;
            if (phase < InhaleEnd) { fill = Mathf.SmoothStep(0f, 1f, phase / InhaleEnd); current = 0; }
            else if (phase < HoldEnd) { fill = 1f; current = 1; }
            else if (phase < ExhaleEnd) { fill = Mathf.SmoothStep(1f, 0f, (phase - HoldEnd) / (ExhaleEnd - HoldEnd)); current = 2; }
            else { fill = 0f; current = 3; }
            diver.LungLitres = (fill - 0.5f) * TidalLitres;

            if (current == stage) return;
            stage = current;
            if (stage == 0) Play(inhale, 0.55f);
            else if (stage == 2)
            {
                Play(exhale, 0.5f);
                Exhales++;
                bubbles.Emit(Random.Range(16, 24));
            }
        }

        void Play(AudioClip clip, float volume)
        {
            source.pitch = Random.Range(0.96f, 1.04f) + diver.Effort * 0.12f;
            source.PlayOneShot(clip, volume);
        }
    }
}
