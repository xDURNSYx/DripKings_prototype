using UnityEngine;
using UnityEngine.InputSystem;

namespace DripKings.MVP
{
    /// <summary>
    /// Visual/audio readout for actual e-brake and lateral slip, no arcade drift button.
    /// Procedural prototype audio; use licensed engine/tire assets for production.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class RaceHandlingFeedback : MonoBehaviour
    {
        private Rigidbody carBody;
        private TrailRenderer leftSkid;
        private TrailRenderer rightSkid;
        private ParticleSystem leftSmoke;
        private ParticleSystem rightSmoke;
        private AudioSource engine;
        private AudioSource tires;
        private AudioClip engineClip;
        private AudioClip tireClip;
        private Material trackMaterial;
        private float currentSpeed;
        private float currentSlide;
        private bool handbrakeActive;
        private bool sliding;

        public static bool IsSlide(float speed, float lateralSpeed, bool emergencyBrake)
            => emergencyBrake && speed > 3.5f && lateralSpeed > 0.45f;

        private void Awake()
        {
            carBody = GetComponent<Rigidbody>();
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            trackMaterial = new Material(shader);
            trackMaterial.color = new Color(0.08f, 0.07f, 0.12f, 0.83f);

            leftSkid = CreateTrack("Left tire marks", -0.73f);
            rightSkid = CreateTrack("Right tire marks", 0.73f);
            leftSmoke = CreateTireSmoke("Left tire smoke", -0.73f);
            rightSmoke = CreateTireSmoke("Right tire smoke", 0.73f);

            engineClip = GenerateEngineTone();
            tireClip = GenerateTireNoise();
            engine = gameObject.AddComponent<AudioSource>();
            engine.clip = engineClip;
            engine.loop = true;
            engine.spatialBlend = 0.15f;
            engine.volume = 0.18f;
            engine.Play();

            tires = gameObject.AddComponent<AudioSource>();
            tires.clip = tireClip;
            tires.loop = true;
            tires.spatialBlend = 0.15f;
            tires.volume = 0f;
            tires.Play();
        }

        private TrailRenderer CreateTrack(string label, float side)
        {
            var wheel = new GameObject(label);
            wheel.transform.SetParent(transform, false);
            wheel.transform.localPosition = new Vector3(side, -0.86f, -1.28f);
            var trail = wheel.AddComponent<TrailRenderer>();
            trail.time = 5f;
            trail.minVertexDistance = 0.12f;
            trail.startWidth = 0.20f;
            trail.endWidth = 0.14f;
            trail.material = trackMaterial;
            trail.emitting = false;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return trail;
        }

        private ParticleSystem CreateTireSmoke(string label, float side)
        {
            var wheel = new GameObject(label);
            wheel.transform.SetParent(transform, false);
            wheel.transform.localPosition = new Vector3(side, -0.63f, -1.28f);
            var particle = wheel.AddComponent<ParticleSystem>();
            particle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particle.main;
            main.loop = true;
            main.startLifetime = .60f;
            main.startSpeed = .50f;
            main.startSize = new ParticleSystem.MinMaxCurve(.17f, .36f);
            main.startColor = new Color(0.80f, 0.78f, 0.82f, .42f);
            main.maxParticles = 70;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = particle.emission;
            emission.rateOverTime = 28f;
            var shape = particle.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = .12f;
            return particle;
        }

        private void Update()
        {
            if (!DripKingsMenuController.IsGameplayActive)
            {
                SetSkid(false);
                if (engine != null) engine.volume = 0f;
                if (tires != null) tires.volume = 0f;
                return;
            }

            Vector3 velocity = Vector3.ProjectOnPlane(carBody.linearVelocity, Vector3.up);
            currentSpeed = velocity.magnitude;
            currentSlide = Mathf.Abs(Vector3.Dot(velocity, transform.right));
            handbrakeActive = Keyboard.current != null && Keyboard.current.spaceKey.isPressed;
            sliding = IsSlide(currentSpeed, currentSlide, handbrakeActive);

            // Feedback depends on velocity: holding Space while stopped is silent.
            SetSkid(sliding);
            engine.volume = Mathf.Lerp(engine.volume, .12f + Mathf.Clamp01(currentSpeed / 30f) * .25f,
                Time.unscaledDeltaTime * 5f);
            engine.pitch = .65f + Mathf.Clamp01(currentSpeed / 30f) * 1.35f;
            tires.volume = Mathf.Lerp(tires.volume,
                sliding ? Mathf.Clamp01(.20f + currentSlide * .08f) * .48f : 0f,
                Time.unscaledDeltaTime * 8f);
        }

        private void SetSkid(bool active)
        {
            if (leftSkid != null) leftSkid.emitting = active;
            if (rightSkid != null) rightSkid.emitting = active;
            if (active)
            {
                if (!leftSmoke.isPlaying) leftSmoke.Play();
                if (!rightSmoke.isPlaying) rightSmoke.Play();
            }
            else
            {
                if (leftSmoke != null && leftSmoke.isPlaying) leftSmoke.Stop();
                if (rightSmoke != null && rightSmoke.isPlaying) rightSmoke.Stop();
            }
        }

        private void OnGUI()
        {
            if (!DripKingsMenuController.IsGameplayActive) return;
            string message = sliding ? "SLIDING / TIRE SKID" : handbrakeActive ? "E-BRAKE ACTIVE" : "SPACE = E-BRAKE";
            GUIStyle style = new GUIStyle(GUI.skin.box)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            style.normal.textColor = sliding ? new Color32(255, 161, 65, 255) : Color.white;
            GUI.Box(new Rect(Screen.width - 240, Screen.height - 175, 223, 37), message, style);
        }

        private static AudioClip GenerateEngineTone()
        {
            const int sampleRate = 22050;
            float[] pcm = new float[sampleRate];
            for (int i = 0; i < pcm.Length; i++)
            {
                float t = i / (float)sampleRate;
                float baseTone = Mathf.Sin(t * Mathf.PI * 2 * 55f);
                float harmonic = Mathf.Sin(t * Mathf.PI * 2 * 110f);
                pcm[i] = (baseTone * .65f + harmonic * .35f) * .25f;
            }
            AudioClip clip = AudioClip.Create("DK Prototype Engine Hum", sampleRate, 1, sampleRate, false);
            clip.SetData(pcm, 0);
            return clip;
        }

        private static AudioClip GenerateTireNoise()
        {
            const int sampleRate = 22050;
            float[] pcm = new float[sampleRate];
            var rng = new System.Random(291);
            float last = 0f;
            for (int i = 0; i < pcm.Length; i++)
            {
                // Filtered noise is a temporary squeal indicator, not final tire audio.
                float noise = ((float)rng.NextDouble() * 2f - 1f);
                last = Mathf.Lerp(last, noise, .16f);
                pcm[i] = Mathf.Clamp(last * .50f, -.9f, .9f);
            }
            AudioClip clip = AudioClip.Create("DK Prototype Tire Skid", sampleRate, 1, sampleRate, false);
            clip.SetData(pcm, 0);
            return clip;
        }

        private void OnDestroy()
        {
            if (engineClip != null) Destroy(engineClip);
            if (tireClip != null) Destroy(tireClip);
            if (trackMaterial != null) Destroy(trackMaterial);
        }
    }
}
