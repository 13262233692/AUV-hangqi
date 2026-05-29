using UnityEngine;
using System.Collections.Generic;

namespace AUV.Simulation
{
    public class ThermalPlumeSimulator : MonoBehaviour
    {
        [Header("引用")]
        public WaterDensityField densityField;
        public List<HydrothermalVent> vents = new List<HydrothermalVent>();

        [Header("模拟参数")]
        [Tooltip("模拟时间步长 (s)")]
        public float simulationTimestep = 0.1f;
        [Tooltip("每帧最大模拟步数")]
        public int maxStepsPerFrame = 3;
        [Tooltip("羽流采样高度数")]
        public int plumeSampleHeights = 16;
        [Tooltip("羽流径向采样数")]
        public int plumeSampleRadial = 8;

        [Header("环境参数")]
        [Tooltip("背景海流速度 (m/s)")]
        public Vector3 ambientCurrent = new Vector3(0.05f, 0f, 0.02f);
        [Tooltip("海流对羽流的偏转系数")]
        public float currentDeflectionCoeff = 0.3f;

        [Header("Morton-Taylor-Turner 模型参数")]
        [Tooltip("卷吸系数 α")]
        public float alphaEntrainment = 0.12f;
        [Tooltip("虚拟原点修正系数")]
        public float virtualOriginCorrection = 1.0f;

        [Header("可视化调试")]
        public bool drawPlumeEnvelope = true;
        public bool logThermodynamics = false;
        public float logInterval = 2f;

        private float simulationAccumulator;
        private float logTimer;

        public struct PlumeState
        {
            public Vector3 ventPosition;
            public float currentTemperature;
            public float currentSalinity;
            public float currentDensity;
            public float currentVelocity;
            public float riseHeight;
            public bool isActive;
        }

        private List<PlumeState> plumeStates = new List<PlumeState>();

        public IReadOnlyList<PlumeState> PlumeStates => plumeStates;

        private void Start()
        {
            if (densityField == null)
            {
                densityField = FindObjectOfType<WaterDensityField>();
            }

            FindAllVents();
            InitializePlumeStates();
        }

        private void FindAllVents()
        {
            if (vents.Count == 0)
            {
                vents.AddRange(FindObjectsOfType<HydrothermalVent>());
            }
        }

        private void InitializePlumeStates()
        {
            plumeStates.Clear();
            foreach (var vent in vents)
            {
                plumeStates.Add(new PlumeState
                {
                    ventPosition = vent.VentPosition,
                    currentTemperature = vent.ventTemperature,
                    currentSalinity = vent.ventSalinity,
                    currentDensity = 1027.9f,
                    currentVelocity = vent.exitVelocity,
                    riseHeight = 0f,
                    isActive = true
                });
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            simulationAccumulator += dt;
            int steps = 0;

            while (simulationAccumulator >= simulationTimestep && steps < maxStepsPerFrame)
            {
                SimulateStep(simulationTimestep);
                simulationAccumulator -= simulationTimestep;
                steps++;
            }

            if (simulationAccumulator > simulationTimestep * maxStepsPerFrame)
            {
                simulationAccumulator = 0f;
            }

            UpdatePlumeStates();

            if (logThermodynamics)
            {
                logTimer += dt;
                if (logTimer >= logInterval)
                {
                    LogThermodynamicData();
                    logTimer = 0f;
                }
            }
        }

        private void SimulateStep(float dt)
        {
            if (densityField == null) return;

            InjectVentHeat(dt);
            densityField.ApplyBuoyantTransport(dt);
            densityField.DiffuseField(dt);
            ApplyCurrentAdvection(dt);
        }

        private void InjectVentHeat(float dt)
        {
            foreach (var vent in vents)
            {
                if (vent == null || !vent.isActiveAndEnabled) continue;

                Vector3 ventPos = vent.VentPosition;
                float intensity = vent.CurrentIntensity;
                float temperature = vent.CurrentTemperature;
                float salinity = vent.ventSalinity;
                float velocity = vent.CurrentExitVelocity;

                for (int h = 0; h < plumeSampleHeights; h++)
                {
                    float heightFrac = (float)(h + 1) / plumeSampleHeights;
                    float height = heightFrac * vent.maxPlumeRiseHeight;

                    float tempAtHeight = vent.GetTemperatureAtHeight(height);
                    float salAtHeight = vent.GetSalinityAtHeight(height);
                    float radius = vent.GetPlumeRadiusAtHeight(height);

                    float tempDelta = (tempAtHeight - densityField.baseTemperature) * dt * 0.1f;
                    float salDelta = (salAtHeight - densityField.baseSalinity) * dt * 0.1f;

                    Vector3 plumeCenter = ventPos + vent.VentDirection * height;

                    Vector3 deflection = ambientCurrent * currentDeflectionCoeff * height;
                    plumeCenter += deflection;

                    densityField.AddHeatAtWorld(plumeCenter, radius, tempDelta, salDelta);
                }
            }
        }

        private void ApplyCurrentAdvection(float dt)
        {
            if (ambientCurrent.sqrMagnitude < 1e-8f) return;

            for (int i = 0; i < vents.Count; i++)
            {
                var vent = vents[i];
                if (vent == null) continue;

                Vector3 ventPos = vent.VentPosition;

                for (int h = 0; h < plumeSampleHeights; h++)
                {
                    float heightFrac = (float)(h + 1) / plumeSampleHeights;
                    float height = heightFrac * vent.maxPlumeRiseHeight;
                    float radius = vent.GetPlumeRadiusAtHeight(height);

                    Vector3 sourcePos = ventPos + vent.VentDirection * height;
                    Vector3 displacedPos = sourcePos + ambientCurrent * dt * currentDeflectionCoeff * height;

                    float temp = densityField.GetTemperatureAtWorld(sourcePos);
                    float sal = densityField.GetSalinityAtWorld(sourcePos);

                    float tempDelta = (temp - densityField.baseTemperature) * dt * 0.3f;
                    float salDelta = (sal - densityField.baseSalinity) * dt * 0.3f;

                    if (Mathf.Abs(tempDelta) > 0.01f || Mathf.Abs(salDelta) > 0.001f)
                    {
                        densityField.AddHeatAtWorld(displacedPos, radius * 0.5f, tempDelta, salDelta);
                    }
                }
            }
        }

        private void UpdatePlumeStates()
        {
            for (int i = 0; i < vents.Count && i < plumeStates.Count; i++)
            {
                var vent = vents[i];
                if (vent == null) continue;

                var state = plumeStates[i];
                state.ventPosition = vent.VentPosition;
                state.currentTemperature = vent.CurrentTemperature;
                state.currentSalinity = vent.ventSalinity * vent.CurrentIntensity;
                state.currentVelocity = vent.CurrentExitVelocity;
                state.currentDensity = densityField.GetDensityAtWorld(vent.VentPosition);
                state.isActive = vent.isActiveAndEnabled;
                plumeStates[i] = state;
            }
        }

        public float GetNetBuoyancyAtPosition(Vector3 worldPos, float auvDisplacement, float auvMass)
        {
            return densityField.GetBuoyancyForceAtWorld(worldPos, auvDisplacement, auvMass);
        }

        public float GetTemperatureAtPosition(Vector3 worldPos)
        {
            return densityField.GetTemperatureAtWorld(worldPos);
        }

        public float GetDensityAtPosition(Vector3 worldPos)
        {
            return densityField.GetDensityAtWorld(worldPos);
        }

        public float GetDensityAnomalyAtPosition(Vector3 worldPos)
        {
            return densityField.GetDensityAnomalyAtWorld(worldPos);
        }

        private void LogThermodynamicData()
        {
            for (int i = 0; i < vents.Count; i++)
            {
                var vent = vents[i];
                if (vent == null) continue;

                var state = plumeStates[i];
                Debug.Log(
                    $"[ThermalPlume] Vent {i}: " +
                    $"T_vent={state.currentTemperature:F1}°C " +
                    $"S_vent={state.currentSalinity:F1}PSU " +
                    $"ρ_local={state.currentDensity:F2}kg/m³ " +
                    $"v_exit={state.currentVelocity:F2}m/s " +
                    $"Intensity={vent.CurrentIntensity:F2}");
            }
        }

        public void AddVent(HydrothermalVent vent)
        {
            if (!vents.Contains(vent))
            {
                vents.Add(vent);
                plumeStates.Add(new PlumeState
                {
                    ventPosition = vent.VentPosition,
                    currentTemperature = vent.ventTemperature,
                    currentSalinity = vent.ventSalinity,
                    currentDensity = 1027.9f,
                    currentVelocity = vent.exitVelocity,
                    riseHeight = 0f,
                    isActive = true
                });
            }
        }

        public void RemoveVent(HydrothermalVent vent)
        {
            int idx = vents.IndexOf(vent);
            if (idx >= 0)
            {
                vents.RemoveAt(idx);
                plumeStates.RemoveAt(idx);
            }
        }

        private void OnDrawGizmos()
        {
            if (!drawPlumeEnvelope || vents == null) return;

            foreach (var vent in vents)
            {
                if (vent == null) continue;

                Vector3 ventPos = vent.VentPosition;
                Vector3 ventDir = vent.VentDirection;

                int steps = 24;
                Vector3 prevCenter = ventPos;
                float prevRadius = vent.ventDiameter * 0.5f;

                for (int i = 1; i <= steps; i++)
                {
                    float heightFrac = (float)i / steps;
                    float height = heightFrac * vent.maxPlumeRiseHeight;
                    float radius = vent.GetPlumeRadiusAtHeight(height);

                    Vector3 deflection = ambientCurrent * currentDeflectionCoeff * height;
                    Vector3 center = ventPos + ventDir * height + deflection;

                    float temp = vent.GetTemperatureAtHeight(height);
                    float t = Mathf.InverseLerp(vent.baseSeaTemperature(), vent.ventTemperature, temp);

                    Gizmos.color = new Color(t, 0.2f, 1f - t, 0.3f);
                    Gizmos.DrawWireSphere(center, radius);

                    DrawConeGizmo(prevCenter, center, prevRadius, radius, t);

                    prevCenter = center;
                    prevRadius = radius;
                }
            }
        }

        private void DrawConeGizmo(Vector3 bottom, Vector3 top, float bottomR, float topR, float t)
        {
            int segments = 12;
            for (int i = 0; i < segments; i++)
            {
                float angle1 = (float)i / segments * 360f * Mathf.Deg2Rad;
                float angle2 = (float)(i + 1) / segments * 360f * Mathf.Deg2Rad;

                Vector3 dir = (top - bottom).normalized;
                Vector3 right = Vector3.Cross(dir, Vector3.up).normalized;
                if (right.sqrMagnitude < 0.001f) right = Vector3.Cross(dir, Vector3.right).normalized;
                Vector3 forward = Vector3.Cross(right, dir).normalized;

                Vector3 b1 = bottom + right * Mathf.Cos(angle1) * bottomR + forward * Mathf.Sin(angle1) * bottomR;
                Vector3 b2 = bottom + right * Mathf.Cos(angle2) * bottomR + forward * Mathf.Sin(angle2) * bottomR;
                Vector3 t1 = top + right * Mathf.Cos(angle1) * topR + forward * Mathf.Sin(angle1) * topR;
                Vector3 t2 = top + right * Mathf.Cos(angle2) * topR + forward * Mathf.Sin(angle2) * topR;

                Gizmos.color = new Color(t, 0.3f, 0.2f, 0.15f);
                Gizmos.DrawLine(b1, t1);
                Gizmos.DrawLine(b1, b2);
                Gizmos.DrawLine(t1, t2);
            }
        }
    }
}
