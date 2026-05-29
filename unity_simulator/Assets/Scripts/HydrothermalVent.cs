using UnityEngine;
using System;

namespace AUV.Simulation
{
    public enum VentType
    {
        BlackSmoker,
        WhiteSmoker,
        DiffuseFlow
    }

    public class HydrothermalVent : MonoBehaviour
    {
        [Header("烟囱类型")]
        public VentType ventType = VentType.BlackSmoker;

        [Header("喷口物理参数")]
        [Tooltip("喷口温度 (°C), 黑烟囱 280-400°C, 白烟囱 100-300°C, 扩散流 <100°C")]
        public float ventTemperature = 350f;
        [Tooltip("喷口流速 (m/s)")]
        public float exitVelocity = 2.0f;
        [Tooltip("喷口直径 (m)")]
        public float ventDiameter = 0.3f;
        [Tooltip("喷口盐度 (PSU), 热液通常远高于海水")]
        public float ventSalinity = 55.0f;
        [Tooltip("矿物浓度 (mg/L), 决定浑浊度")]
        public float mineralConcentration = 5000f;
        [Tooltip("硫化物含量比例 (0-1)")]
        public float sulfideRatio = 0.7f;
        [Tooltip("喷发脉动频率 (Hz)")]
        public float pulsationFrequency = 0.15f;
        [Tooltip("喷发脉动幅度 (0-1)")]
        public float pulsationAmplitude = 0.3f;

        [Header("羽流上升参数")]
        [Tooltip("最大上升高度 (m)")]
        public float maxPlumeRiseHeight = 200f;
        [Tooltip("中性浮力层高度比 (0-1), 羽流到达中性浮力的高度比")]
        public float neutralBuoyancyRatio = 0.65f;
        [Tooltip("羽流横向扩散率")]
        public float lateralSpreadRate = 0.12f;
        [Tooltip("羽流卷吸系数 (Morton-Taylor-Turner)")]
        public float entrainmentCoefficient = 0.12f;
        [Tooltip("环境海水卷吸导致的温度衰减率")]
        public float entrainmentCoolingRate = 0.95f;

        [Header("喷口位置与方向")]
        public Transform ventOrifice;
        public Vector3 ventDirection = Vector3.up;
        [Tooltip("喷口距海底高度 (m)")]
        public float ventHeightAboveSeabed = 5f;

        [Header("时间变异")]
        public bool enablePulsation = true;
        public bool enableEruption = false;
        [Tooltip("喷发间隔 (秒)")]
        public float eruptionInterval = 30f;
        [Tooltip("喷发持续时间 (秒)")]
        public float eruptionDuration = 5f;
        [Tooltip("喷发倍率")]
        public float eruptionMultiplier = 3.0f;

        private float currentIntensity;
        private float eruptionTimer;
        private bool isErupting;

        public Vector3 VentPosition => ventOrifice != null ? ventOrifice.position : transform.position;
        public Vector3 VentDirection => ventOrifice != null ? ventOrifice.up : ventDirection;
        public float CurrentIntensity => currentIntensity;
        public float CurrentTemperature => ventTemperature * currentIntensity;
        public float CurrentExitVelocity => exitVelocity * currentIntensity;
        public float CurrentMineralConcentration => mineralConcentration * currentIntensity;
        public bool IsErupting => isErupting;

        public event Action<HydrothermalVent> OnEruptionStart;
        public event Action<HydrothermalVent> OnEruptionEnd;

        private void Start()
        {
            if (ventOrifice == null)
            {
                GameObject orifice = new GameObject("VentOrifice");
                orifice.transform.SetParent(transform);
                orifice.transform.localPosition = Vector3.up * ventHeightAboveSeabed;
                ventOrifice = orifice.transform;
            }

            currentIntensity = 1f;
        }

        private void Update()
        {
            UpdatePulsation();
            UpdateEruption();
        }

        private void UpdatePulsation()
        {
            if (!enablePulsation)
            {
                currentIntensity = isErupting ? eruptionMultiplier : 1f;
                return;
            }

            float pulsation = Mathf.Sin(Time.time * pulsationFrequency * 2f * Mathf.PI) * pulsationAmplitude;
            float baseIntensity = 1f + pulsation;

            if (isErupting)
            {
                float eruptionRamp = Mathf.SmoothStep(0f, 1f, eruptionTimer / 0.5f);
                baseIntensity *= Mathf.Lerp(1f, eruptionMultiplier, eruptionRamp);
            }

            currentIntensity = Mathf.Max(0.1f, baseIntensity);
        }

        private void UpdateEruption()
        {
            if (!enableEruption) return;

            eruptionTimer += Time.deltaTime;

            if (!isErupting)
            {
                if (eruptionTimer >= eruptionInterval)
                {
                    isErupting = true;
                    eruptionTimer = 0f;
                    OnEruptionStart?.Invoke(this);
                }
            }
            else
            {
                if (eruptionTimer >= eruptionDuration)
                {
                    isErupting = false;
                    eruptionTimer = 0f;
                    OnEruptionEnd?.Invoke(this);
                }
            }
        }

        public float GetTemperatureAtHeight(float heightAboveVent)
        {
            float h = Mathf.Max(0f, heightAboveVent);
            float riseHeight = maxPlumeRiseHeight;
            float hRatio = Mathf.Clamp01(h / riseHeight);

            float temperature = ventTemperature * currentIntensity;

            float coolingFactor = Mathf.Exp(-2.5f * hRatio) * (1f - hRatio * hRatio);
            temperature *= coolingFactor;

            float mttEntrainment = 1f / (1f + entrainmentCoefficient * h / ventDiameter);
            temperature *= mttEntrainment;

            return Mathf.Max(baseSeaTemperature(), temperature);
        }

        public float GetSalinityAtHeight(float heightAboveVent)
        {
            float h = Mathf.Max(0f, heightAboveVent);
            float hRatio = Mathf.Clamp01(h / maxPlumeRiseHeight);

            float salinityAnomaly = (ventSalinity - 35f) * currentIntensity;
            float dilutionFactor = Mathf.Exp(-1.8f * hRatio);
            salinityAnomaly *= dilutionFactor;

            return 35f + salinityAnomaly;
        }

        public float GetVelocityAtHeight(float heightAboveVent)
        {
            float h = Mathf.Max(0f, heightAboveVent);
            float velocity = exitVelocity * currentIntensity;

            float mttDilution = 1f / Mathf.Sqrt(1f + entrainmentCoefficient * h / ventDiameter);
            velocity *= mttDilution;

            float buoyancyDecay = 1f - Mathf.Clamp01(h / maxPlumeRiseHeight);
            velocity *= buoyancyDecay;

            return velocity;
        }

        public float GetPlumeRadiusAtHeight(float heightAboveVent)
        {
            float h = Mathf.Max(0f, heightAboveVent);
            float radius = ventDiameter * 0.5f;
            radius += lateralSpreadRate * h;
            return radius;
        }

        public float GetMineralConcentrationAtHeight(float heightAboveVent)
        {
            float h = Mathf.Max(0f, heightAboveVent);
            float hRatio = Mathf.Clamp01(h / maxPlumeRiseHeight);
            float concentration = mineralConcentration * currentIntensity;
            float dilution = 1f / (1f + entrainmentCoefficient * h / ventDiameter);
            concentration *= dilution;
            concentration *= (1f - hRatio * hRatio);
            return concentration;
        }

        public float GetDensityAnomalyAtHeight(float heightAboveVent)
        {
            float temp = GetTemperatureAtHeight(heightAboveVent);
            float sal = GetSalinityAtHeight(heightAboveVent);
            float deltaT = temp - baseSeaTemperature();
            float deltaS = sal - 35f;

            float thermalEffect = -2.07e-4f * deltaT * 1027.9f;
            float halineEffect = 7.86e-4f * deltaS * 1027.9f;

            return thermalEffect + halineEffect;
        }

        private float baseSeaTemperature()
        {
            return 2.0f;
        }

        public bool IsPositionInPlume(Vector3 worldPosition, out float normalizedHeight)
        {
            Vector3 ventPos = VentPosition;
            Vector3 ventDir = VentDirection.normalized;

            Vector3 toPoint = worldPosition - ventPos;
            float alongPlume = Vector3.Dot(toPoint, ventDir);

            if (alongPlume < 0f)
            {
                normalizedHeight = 0f;
                return false;
            }

            float plumeRadius = GetPlumeRadiusAtHeight(alongPlume);
            Vector3 radialComponent = toPoint - alongPlume * ventDir;
            float radialDistance = radialComponent.magnitude;

            normalizedHeight = Mathf.Clamp01(alongPlume / maxPlumeRiseHeight);

            return radialDistance <= plumeRadius;
        }

        private void OnDrawGizmos()
        {
            Vector3 pos = ventOrifice != null ? ventOrifice.position : transform.position;
            Vector3 dir = ventOrifice != null ? ventOrifice.up : ventDirection;

            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(pos, ventDiameter * 0.5f);

            int steps = 20;
            Vector3 prevPos = pos;
            for (int i = 1; i <= steps; i++)
            {
                float h = (float)i / steps * maxPlumeRiseHeight;
                float radius = GetPlumeRadiusAtHeight(h);
                Vector3 center = pos + dir * h;

                float t = h / maxPlumeRiseHeight;
                Gizmos.color = new Color(1f - t, 0.3f, t, 0.3f);
                Gizmos.DrawWireSphere(center, radius);

                prevPos = center;
            }

            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(pos, pos + dir * maxPlumeRiseHeight * 0.65f);
        }
    }
}
