using UnityEngine;
using System.Collections.Generic;

namespace AUV.Simulation
{
    [RequireComponent(typeof(ParticleSystem))]
    public class PlumeParticleSystem : MonoBehaviour
    {
        [Header("烟囱引用")]
        public HydrothermalVent vent;

        [Header("核心粒子系统 - 黑烟")]
        public int coreParticleCount = 5000;
        public float coreParticleLifetime = 12f;
        public float coreStartSizeMin = 0.3f;
        public float coreStartSizeMax = 1.2f;
        public Gradient coreColorOverLifetime;
        public AnimationCurve coreSizeOverLifetime;
        public AnimationCurve coreAlphaOverLifetime;
        public float coreEmissionRateBase = 200f;
        public float coreEmissionRateEruption = 800f;

        [Header("羽流粒子系统 - 浑浊扩散")]
        public int plumeParticleCount = 8000;
        public float plumeParticleLifetime = 25f;
        public float plumeStartSizeMin = 0.8f;
        public float plumeStartSizeMax = 3.0f;
        public Gradient plumeColorOverLifetime;
        public AnimationCurve plumeSizeOverLifetime;
        public AnimationCurve plumeAlphaOverLifetime;
        public float plumeEmissionRateBase = 100f;
        public float plumeEmissionRateEruption = 400f;

        [Header("矿物颗粒系统 - 沉淀粒子")]
        public int mineralParticleCount = 3000;
        public float mineralParticleLifetime = 20f;
        public float mineralStartSizeMin = 0.05f;
        public float mineralStartSizeMax = 0.2f;
        public Gradient mineralColorOverLifetime;
        public AnimationCurve mineralSizeOverLifetime;
        public float mineralEmissionRateBase = 80f;
        public float mineralEmissionRateEruption = 300f;
        public float mineralSettlingSpeed = 0.02f;

        [Header("热辉光系统 - 温度可视化")]
        public int heatGlowParticleCount = 2000;
        public float heatGlowLifetime = 8f;
        public float heatGlowSizeMin = 1.5f;
        public float heatGlowSizeMax = 5.0f;
        public Gradient heatGlowColorOverLifetime;
        public AnimationCurve heatGlowAlphaOverLifetime;
        public float heatGlowEmissionRate = 50f;

        [Header("气泡系统")]
        public int bubbleParticleCount = 1500;
        public float bubbleLifetime = 6f;
        public float bubbleSizeMin = 0.02f;
        public float bubbleSizeMax = 0.15f;
        public float bubbleRiseSpeed = 0.5f;
        public float bubbleWobbleAmplitude = 0.3f;
        public float bubbleWobbleFrequency = 2f;
        public float bubbleEmissionRate = 40f;

        [Header("物理力参数")]
        public float buoyancyForce = 2.0f;
        public float turbulenceStrength = 0.5f;
        public float turbulenceFrequency = 0.8f;
        public float lateralDrag = 0.3f;
        public Vector3 currentForce = new Vector3(0.05f, 0f, 0.02f);

        [Header("渲染")]
        public ParticleSystemBlendMode blendMode = ParticleSystemBlendMode.Additive;
        public Material coreParticleMaterial;
        public Material plumeParticleMaterial;
        public Material mineralParticleMaterial;
        public Material heatGlowMaterial;
        public Material bubbleMaterial;

        private ParticleSystem coreSystem;
        private ParticleSystem plumeSystem;
        private ParticleSystem mineralSystem;
        private ParticleSystem heatGlowSystem;
        private ParticleSystem bubbleSystem;

        private List<ParticleSystem.Particle> coreParticles;
        private List<ParticleSystem.Particle> plumeParticles;
        private List<ParticleSystem.Particle> mineralParticles;
        private List<ParticleSystem.Particle> heatGlowParticles;
        private List<ParticleSystem.Particle> bubbleParticles;

        private void Start()
        {
            if (vent == null)
            {
                vent = GetComponentInParent<HydrothermalVent>();
            }

            InitializeGradients();
            InitializeCurves();
            CreateAllParticleSystems();
        }

        private void InitializeGradients()
        {
            coreColorOverLifetime = new Gradient();
            coreColorOverLifetime.SetKeys(
                new GradientColorKey[]
                {
                    new GradientColorKey(new Color(0.02f, 0.02f, 0.02f, 1f), 0f),
                    new GradientColorKey(new Color(0.05f, 0.04f, 0.03f, 1f), 0.3f),
                    new GradientColorKey(new Color(0.12f, 0.08f, 0.05f, 1f), 0.6f),
                    new GradientColorKey(new Color(0.2f, 0.15f, 0.1f, 1f), 0.85f),
                    new GradientColorKey(new Color(0.3f, 0.25f, 0.2f, 1f), 1f),
                },
                new GradientAlphaKey[]
                {
                    new GradientAlphaKey(0.95f, 0f),
                    new GradientAlphaKey(0.85f, 0.2f),
                    new GradientAlphaKey(0.6f, 0.5f),
                    new GradientAlphaKey(0.3f, 0.8f),
                    new GradientAlphaKey(0f, 1f),
                }
            );

            plumeColorOverLifetime = new Gradient();
            plumeColorOverLifetime.SetKeys(
                new GradientColorKey[]
                {
                    new GradientColorKey(new Color(0.15f, 0.1f, 0.08f, 1f), 0f),
                    new GradientColorKey(new Color(0.2f, 0.15f, 0.12f, 1f), 0.3f),
                    new GradientColorKey(new Color(0.25f, 0.22f, 0.18f, 1f), 0.6f),
                    new GradientColorKey(new Color(0.28f, 0.25f, 0.22f, 1f), 1f),
                },
                new GradientAlphaKey[]
                {
                    new GradientAlphaKey(0.7f, 0f),
                    new GradientAlphaKey(0.5f, 0.3f),
                    new GradientAlphaKey(0.25f, 0.7f),
                    new GradientAlphaKey(0f, 1f),
                }
            );

            mineralColorOverLifetime = new Gradient();
            mineralColorOverLifetime.SetKeys(
                new GradientColorKey[]
                {
                    new GradientColorKey(new Color(0.08f, 0.06f, 0.04f, 1f), 0f),
                    new GradientColorKey(new Color(0.15f, 0.1f, 0.06f, 1f), 0.5f),
                    new GradientColorKey(new Color(0.3f, 0.25f, 0.15f, 1f), 1f),
                },
                new GradientAlphaKey[]
                {
                    new GradientAlphaKey(0.8f, 0f),
                    new GradientAlphaKey(0.5f, 0.5f),
                    new GradientAlphaKey(0.1f, 1f),
                }
            );

            heatGlowColorOverLifetime = new Gradient();
            heatGlowColorOverLifetime.SetKeys(
                new GradientColorKey[]
                {
                    new GradientColorKey(new Color(1f, 0.3f, 0.05f, 1f), 0f),
                    new GradientColorKey(new Color(0.8f, 0.15f, 0.02f, 1f), 0.4f),
                    new GradientColorKey(new Color(0.3f, 0.08f, 0.02f, 1f), 0.8f),
                    new GradientColorKey(new Color(0.05f, 0.02f, 0.01f, 1f), 1f),
                },
                new GradientAlphaKey[]
                {
                    new GradientAlphaKey(0.4f, 0f),
                    new GradientAlphaKey(0.2f, 0.5f),
                    new GradientAlphaKey(0.05f, 0.8f),
                    new GradientAlphaKey(0f, 1f),
                }
            );
        }

        private void InitializeCurves()
        {
            coreSizeOverLifetime = new AnimationCurve(
                new Keyframe(0f, 0.3f),
                new Keyframe(0.1f, 0.8f),
                new Keyframe(0.4f, 1f),
                new Keyframe(0.7f, 1.2f),
                new Keyframe(1f, 0.5f)
            );

            coreAlphaOverLifetime = new AnimationCurve(
                new Keyframe(0f, 0.95f),
                new Keyframe(0.2f, 0.85f),
                new Keyframe(0.6f, 0.5f),
                new Keyframe(1f, 0f)
            );

            plumeSizeOverLifetime = new AnimationCurve(
                new Keyframe(0f, 0.5f),
                new Keyframe(0.2f, 1f),
                new Keyframe(0.5f, 2f),
                new Keyframe(0.8f, 3f),
                new Keyframe(1f, 4f)
            );

            plumeAlphaOverLifetime = new AnimationCurve(
                new Keyframe(0f, 0.6f),
                new Keyframe(0.3f, 0.4f),
                new Keyframe(0.7f, 0.15f),
                new Keyframe(1f, 0f)
            );

            mineralSizeOverLifetime = new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(0.5f, 0.8f),
                new Keyframe(1f, 0.5f)
            );

            heatGlowAlphaOverLifetime = new AnimationCurve(
                new Keyframe(0f, 0.35f),
                new Keyframe(0.3f, 0.2f),
                new Keyframe(0.7f, 0.05f),
                new Keyframe(1f, 0f)
            );
        }

        private void CreateAllParticleSystems()
        {
            coreSystem = CreateSubSystem("CorePlume", coreParticleCount, coreParticleLifetime,
                coreStartSizeMin, coreStartSizeMax, coreColorOverLifetime,
                coreSizeOverLifetime, coreAlphaOverLifetime, coreParticleMaterial);

            plumeSystem = CreateSubSystem("PlumeDiffuse", plumeParticleCount, plumeParticleLifetime,
                plumeStartSizeMin, plumeStartSizeMax, plumeColorOverLifetime,
                plumeSizeOverLifetime, plumeAlphaOverLifetime, plumeParticleMaterial);

            mineralSystem = CreateSubSystem("MineralPrecipitate", mineralParticleCount, mineralParticleLifetime,
                mineralStartSizeMin, mineralStartSizeMax, mineralColorOverLifetime,
                mineralSizeOverLifetime, null, mineralParticleMaterial);

            heatGlowSystem = CreateSubSystem("HeatGlow", heatGlowParticleCount, heatGlowLifetime,
                heatGlowSizeMin, heatGlowSizeMax, heatGlowColorOverLifetime,
                null, heatGlowAlphaOverLifetime, heatGlowMaterial);

            bubbleSystem = CreateBubbleSystem();

            coreParticles = new List<ParticleSystem.Particle>(coreParticleCount);
            plumeParticles = new List<ParticleSystem.Particle>(plumeParticleCount);
            mineralParticles = new List<ParticleSystem.Particle>(mineralParticleCount);
            heatGlowParticles = new List<ParticleSystem.Particle>(heatGlowParticleCount);
            bubbleParticles = new List<ParticleSystem.Particle>(bubbleParticleCount);
        }

        private ParticleSystem CreateSubSystem(string name, int maxParticles, float lifetime,
            float sizeMin, float sizeMax, Gradient colorOverLifetime,
            AnimationCurve sizeOverLifetime, AnimationCurve alphaOverLifetime,
            Material material)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(transform);
            obj.transform.localPosition = Vector3.zero;

            ParticleSystem ps = obj.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.maxParticles = maxParticles;
            main.startLifetime = lifetime;
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startSpeed = 0f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0f;
            main.playOnAwake = true;
            main.scalingMode = ParticleSystemScalingMode.Local;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.enabled = true;

            if (colorOverLifetime != null)
            {
                var colorModule = ps.colorOverLifetime;
                colorModule.enabled = true;
                colorModule.color = new ParticleSystem.MinMaxGradient(colorOverLifetime);
            }

            if (sizeOverLifetime != null)
            {
                var sizeModule = ps.sizeOverLifetime;
                sizeModule.enabled = true;
                sizeModule.size = new ParticleSystem.MinMaxCurve(1f, sizeOverLifetime);
            }

            if (alphaOverLifetime != null && colorOverLifetime == null)
            {
                var colorModule = ps.colorOverLifetime;
                colorModule.enabled = true;
                Gradient grad = new Gradient();
                grad.SetKeys(
                    new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) }
                );
                colorModule.color = new ParticleSystem.MinMaxGradient(grad);
            }

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 15f;
            shape.radius = vent != null ? vent.ventDiameter * 0.5f : 0.15f;
            shape.length = 1f;
            shape.rotation = Vector3.zero;

            var velocityOverLifetime = ps.velocityOverLifetime;
            velocityOverLifetime.enabled = true;
            velocityOverLifetime.space = ParticleSystemSimulationSpace.World;

            var noiseModule = ps.noise;
            noiseModule.enabled = true;
            noiseModule.strength = turbulenceStrength;
            noiseModule.frequency = turbulenceFrequency;
            noiseModule.octaveCount = 2;

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.alignment = ParticleSystemAlignmentMode.View;
            if (material != null) renderer.material = material;

            return ps;
        }

        private ParticleSystem CreateBubbleSystem()
        {
            GameObject obj = new GameObject("Bubbles");
            obj.transform.SetParent(transform);
            obj.transform.localPosition = Vector3.zero;

            ParticleSystem ps = obj.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.maxParticles = bubbleParticleCount;
            main.startLifetime = bubbleLifetime;
            main.startSize = new ParticleSystem.MinMaxCurve(bubbleSizeMin, bubbleSizeMax);
            main.startSpeed = bubbleRiseSpeed;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -0.05f;
            main.startColor = new Color(0.6f, 0.8f, 1f, 0.4f);

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.enabled = true;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 25f;
            shape.radius = vent != null ? vent.ventDiameter * 0.5f : 0.15f;

            var noiseModule = ps.noise;
            noiseModule.enabled = true;
            noiseModule.strength = bubbleWobbleAmplitude;
            noiseModule.frequency = bubbleWobbleFrequency;

            var colorModule = ps.colorOverLifetime;
            colorModule.enabled = true;
            Gradient bubbleGrad = new Gradient();
            bubbleGrad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(new Color(0.7f, 0.85f, 1f), 0f), new GradientColorKey(new Color(0.5f, 0.7f, 0.9f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0.5f, 0f), new GradientAlphaKey(0.3f, 0.7f), new GradientAlphaKey(0f, 1f) }
            );
            colorModule.color = new ParticleSystem.MinMaxGradient(bubbleGrad);

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            if (bubbleMaterial != null) renderer.material = bubbleMaterial;

            return ps;
        }

        private void Update()
        {
            if (vent == null) return;

            UpdateEmissionRates();
            UpdateParticlePhysics();
        }

        private void UpdateEmissionRates()
        {
            float intensity = vent.CurrentIntensity;
            bool erupting = vent.IsErupting;
            float t = erupting ? 1f : 0f;

            float coreEmission = Mathf.Lerp(coreEmissionRateBase, coreEmissionRateEruption, t) * intensity;
            float plumeEmission = Mathf.Lerp(plumeEmissionRateBase, plumeEmissionRateEruption, t) * intensity;
            float mineralEmission = Mathf.Lerp(mineralEmissionRateBase, mineralEmissionRateEruption, t) * intensity;
            float glowEmission = heatGlowEmissionRate * intensity;
            float bubbleEmission = bubbleEmissionRate * intensity;

            SetEmissionRate(coreSystem, coreEmission);
            SetEmissionRate(plumeSystem, plumeEmission);
            SetEmissionRate(mineralSystem, mineralEmission);
            SetEmissionRate(heatGlowSystem, glowEmission);
            SetEmissionRate(bubbleSystem, bubbleEmission);

            UpdateConeShape(coreSystem, vent.ventDiameter * 0.5f * intensity, vent.CurrentExitVelocity);
            UpdateConeShape(plumeSystem, vent.ventDiameter * 0.8f * intensity, vent.CurrentExitVelocity * 0.5f);
            UpdateConeShape(mineralSystem, vent.ventDiameter * 0.3f * intensity, vent.CurrentExitVelocity * 0.7f);
            UpdateConeShape(heatGlowSystem, vent.ventDiameter * 1.0f * intensity, vent.CurrentExitVelocity * 0.3f);
            UpdateConeShape(bubbleSystem, vent.ventDiameter * 0.6f * intensity, bubbleRiseSpeed);
        }

        private void SetEmissionRate(ParticleSystem ps, float rate)
        {
            if (ps == null) return;
            var emission = ps.emission;
            emission.rateOverTime = rate;
        }

        private void UpdateConeShape(ParticleSystem ps, float radius, float speed)
        {
            if (ps == null) return;
            var shape = ps.shape;
            shape.radius = radius;

            var main = ps.main;
            main.startSpeed = speed;
        }

        private void UpdateParticlePhysics()
        {
            ApplyForcesToSystem(coreSystem, coreParticles, buoyancyForce, true);
            ApplyForcesToSystem(plumeSystem, plumeParticles, buoyancyForce * 0.6f, true);
            ApplyMineralForces();
            ApplyForcesToSystem(heatGlowSystem, heatGlowParticles, buoyancyForce * 0.4f, false);
            ApplyBubbleForces();
        }

        private void ApplyForcesToSystem(ParticleSystem ps, List<ParticleSystem.Particle> particles,
            float upForce, bool applyCurrent)
        {
            if (ps == null) return;

            int count = ps.GetParticles(particles.ToArray());
            if (count == 0) return;

            particles.Clear();
            particles.AddRange(new ParticleSystem.Particle[count]);
            ps.GetParticles(particles.ToArray());

            var tempArray = particles.ToArray();

            for (int i = 0; i < count; i++)
            {
                Vector3 pos = tempArray[i].position;
                float lifetimeRatio = 1f - (tempArray[i].remainingLifetime / tempArray[i].startLifetime);

                float heightAboveVent = 0f;
                if (vent != null)
                {
                    heightAboveVent = Vector3.Dot(pos - vent.VentPosition, vent.VentDirection);
                    heightAboveVent = Mathf.Max(0f, heightAboveVent);
                }

                Vector3 force = Vector3.up * upForce;

                if (vent != null)
                {
                    float velocityAtHeight = vent.GetVelocityAtHeight(heightAboveVent);
                    force += vent.VentDirection * velocityAtHeight * 0.5f * (1f - lifetimeRatio);
                }

                float turbulence = turbulenceStrength * (1f + Mathf.Sin(Time.time * turbulenceFrequency + i * 0.1f));
                force += new Vector3(
                    Mathf.PerlinNoise(pos.x * 0.1f, Time.time * 0.5f) - 0.5f,
                    0f,
                    Mathf.PerlinNoise(pos.z * 0.1f, Time.time * 0.5f + 100f) - 0.5f
                ) * turbulence;

                if (applyCurrent)
                {
                    force += currentForce;
                }

                float radialDamping = 1f - lateralDrag * Time.deltaTime;
                Vector3 currentVel = tempArray[i].velocity;
                currentVel.x *= radialDamping;
                currentVel.z *= radialDamping;
                currentVel += force * Time.deltaTime;

                tempArray[i].velocity = currentVel;
            }

            ps.SetParticles(tempArray, count);
        }

        private void ApplyMineralForces()
        {
            if (mineralSystem == null) return;

            int count = mineralSystem.GetParticles(mineralParticles.ToArray());
            if (count == 0) return;

            var tempArray = mineralParticles.ToArray();
            mineralSystem.GetParticles(tempArray);

            for (int i = 0; i < count; i++)
            {
                float lifetimeRatio = 1f - (tempArray[i].remainingLifetime / tempArray[i].startLifetime);

                Vector3 gravityEffect = Vector3.down * mineralSettlingSpeed * lifetimeRatio;
                Vector3 buoyancy = Vector3.up * buoyancyForce * 0.3f * (1f - lifetimeRatio);

                tempArray[i].velocity += (gravityEffect + buoyancy + currentForce * 0.5f) * Time.deltaTime;
            }

            mineralSystem.SetParticles(tempArray, count);
        }

        private void ApplyBubbleForces()
        {
            if (bubbleSystem == null) return;

            int count = bubbleSystem.GetParticles(bubbleParticles.ToArray());
            if (count == 0) return;

            var tempArray = bubbleParticles.ToArray();
            bubbleSystem.GetParticles(tempArray);

            for (int i = 0; i < count; i++)
            {
                Vector3 pos = tempArray[i].position;
                float wobble = Mathf.Sin(Time.time * bubbleWobbleFrequency + i * 1.7f) * bubbleWobbleAmplitude;
                Vector3 lateralForce = new Vector3(wobble, 0f, Mathf.Cos(Time.time * bubbleWobbleFrequency + i * 2.3f) * wobble * 0.5f);

                tempArray[i].velocity += (Vector3.up * bubbleRiseSpeed * 0.1f + lateralForce) * Time.deltaTime;
            }

            bubbleSystem.SetParticles(tempArray, count);
        }

        private void LateUpdate()
        {
            AlignToVent();
        }

        private void AlignToVent()
        {
            if (vent == null || vent.ventOrifice == null) return;

            transform.position = vent.VentPosition;
            transform.rotation = Quaternion.LookRotation(vent.VentDirection);
        }
    }
}
