using UnityEngine;
using System;

namespace AUV.Simulation
{
    [RequireComponent(typeof(AUVController))]
    public class AUVBuoyancyModifier : MonoBehaviour
    {
        [Header("引用")]
        public ThermalPlumeSimulator plumeSimulator;
        public WaterDensityField densityField;

        [Header("AUV 物理参数")]
        [Tooltip("AUV 排水体积 (m³)")]
        public float auvDisplacement = 0.5f;
        [Tooltip("AUV 质量 (kg)")]
        public float auvMass = 500f;
        [Tooltip("AUV 中性浮力配重 (kg)")]
        public float neutralBuoyancyWeight = 13.9f;
        [Tooltip("浮力调节系统最大能力 (N)")]
        public float maxBallastForce = 50f;
        [Tooltip("浮力调节响应速度 (N/s)")]
        public float ballastResponseSpeed = 10f;

        [Header("热液影响参数")]
        [Tooltip("密度变化对浮力的灵敏度")]
        public float densitySensitivity = 1.0f;
        [Tooltip("高温对电子设备的影响阈值 (°C)")]
        public float criticalTemperature = 60f;
        [Tooltip("温度超过阈值时的性能衰减率")]
        public float performanceDegradationRate = 0.5f;
        [Tooltip("矿物颗粒沉积速率")]
        public float sedimentationRate = 0.01f;

        [Header("浮力状态")]
        public float currentBuoyancyForce;
        public float currentDensityAnomaly;
        public float currentTemperatureAnomaly;
        public float currentBallastAdjustment;
        public float effectiveDensity;
        public float performanceFactor = 1f;
        public bool inPlumeRegion;
        public float plumeExposureTime;

        [Header("安全阈值")]
        [Tooltip("最大允许密度异常 (kg/m³)")]
        public float maxDensityAnomaly = 5f;
        [Tooltip("自动上浮触发阈值 (密度异常)")]
        public float emergencyAscentThreshold = 3f;
        [Tooltip("自动上浮力 (N)")]
        public float emergencyAscentForce = 100f;

        public event Action<float> OnBuoyancyChanged;
        public event Action<float> OnTemperatureWarning;
        public event Action OnEmergencyAscent;

        private AUVController auvController;
        private Rigidbody auvRigidbody;
        private float targetBallast;
        private bool emergencyAscentTriggered;

        public float NetBuoyancyForce => currentBuoyancyForce;
        public float PerformanceFactor => performanceFactor;
        public bool IsInPlume => inPlumeRegion;

        private void Start()
        {
            auvController = GetComponent<AUVController>();

            if (plumeSimulator == null)
            {
                plumeSimulator = FindObjectOfType<ThermalPlumeSimulator>();
            }

            if (densityField == null)
            {
                densityField = FindObjectOfType<WaterDensityField>();
            }

            float neutralDensity = (auvMass + neutralBuoyancyWeight) / auvDisplacement;
        }

        private void Update()
        {
            UpdateEnvironmentSensing();
            UpdateBuoyancyPhysics();
            UpdateBallastControl();
            UpdatePerformanceEffects();
            CheckSafetyThresholds();
        }

        private void FixedUpdate()
        {
            ApplyBuoyancyForces();
        }

        private void UpdateEnvironmentSensing()
        {
            Vector3 auvPos = transform.position;

            if (densityField != null)
            {
                effectiveDensity = densityField.GetDensityAtWorld(auvPos);
                currentDensityAnomaly = densityField.GetDensityAnomalyAtWorld(auvPos);
                currentTemperatureAnomaly = densityField.GetTemperatureAtWorld(auvPos) - densityField.baseTemperature;
            }
            else
            {
                effectiveDensity = 1027.9f;
                currentDensityAnomaly = 0f;
                currentTemperatureAnomaly = 0f;
            }

            if (plumeSimulator != null)
            {
                HydrothermalVent[] vents = FindObjectsOfType<HydrothermalVent>();
                inPlumeRegion = false;
                foreach (var vent in vents)
                {
                    float normHeight;
                    if (vent.IsPositionInPlume(auvPos, out normHeight))
                    {
                        inPlumeRegion = true;
                        break;
                    }
                }
            }

            if (inPlumeRegion)
            {
                plumeExposureTime += Time.deltaTime;
            }
            else
            {
                plumeExposureTime = Mathf.Max(0f, plumeExposureTime - Time.deltaTime * 0.5f);
            }
        }

        private void UpdateBuoyancyPhysics()
        {
            float displacedMass = effectiveDensity * auvDisplacement;
            float gravityForce = (auvMass + neutralBuoyancyWeight + currentBallastAdjustment) * Physics.gravity.y;
            float buoyancyForce = displacedMass * (-Physics.gravity.y);

            float densityEffect = -currentDensityAnomaly * auvDisplacement * (-Physics.gravity.y) * densitySensitivity;

            float ventThermalBuoyancy = 0f;
            if (inPlumeRegion && plumeSimulator != null)
            {
                ventThermalBuoyancy = plumeSimulator.GetNetBuoyancyAtPosition(
                    transform.position, auvDisplacement, auvMass);
            }

            currentBuoyancyForce = buoyancyForce + gravityForce + densityEffect;

            OnBuoyancyChanged?.Invoke(currentBuoyancyForce);
        }

        private void UpdateBallastControl()
        {
            if (emergencyAscentTriggered)
            {
                targetBallast = -maxBallastForce;
            }
            else
            {
                float desiredCompensation = -currentBuoyancyForce * 0.3f;
                desiredCompensation = Mathf.Clamp(desiredCompensation, -maxBallastForce, maxBallastForce);
                targetBallast = desiredCompensation;
            }

            currentBallastAdjustment = Mathf.Lerp(
                currentBallastAdjustment,
                targetBallast,
                ballastResponseSpeed * Time.deltaTime
            );

            currentBallastAdjustment = Mathf.Clamp(currentBallastAdjustment, -maxBallastForce, maxBallastForce);
        }

        private void UpdatePerformanceEffects()
        {
            float tempDegradation = 1f;
            if (currentTemperatureAnomaly > criticalTemperature)
            {
                float excessTemp = currentTemperatureAnomaly - criticalTemperature;
                tempDegradation = Mathf.Max(0.2f, 1f - excessTemp * performanceDegradationRate * 0.01f);
            }

            float sedimentDegradation = 1f;
            if (inPlumeRegion)
            {
                sedimentDegradation = Mathf.Max(0.5f, 1f - sedimentationRate * plumeExposureTime);
            }

            performanceFactor = tempDegradation * sedimentDegradation;

            if (currentTemperatureAnomaly > criticalTemperature * 0.8f)
            {
                OnTemperatureWarning?.Invoke(currentTemperatureAnomaly);
            }
        }

        private void CheckSafetyThresholds()
        {
            if (Mathf.Abs(currentDensityAnomaly) > emergencyAscentThreshold && !emergencyAscentTriggered)
            {
                emergencyAscentTriggered = true;
                OnEmergencyAscent?.Invoke();
                Debug.LogWarning($"[AUV Safety] Emergency ascent triggered! Density anomaly: {currentDensityAnomaly:F2} kg/m³");
            }

            if (emergencyAscentTriggered && Mathf.Abs(currentDensityAnomaly) < emergencyAscentThreshold * 0.5f)
            {
                emergencyAscentTriggered = false;
                Debug.Log("[AUV Safety] Emergency ascent cancelled - density normalized");
            }
        }

        private void ApplyBuoyancyForces()
        {
            if (auvRigidbody != null)
            {
                auvRigidbody.AddForce(Vector3.up * currentBuoyancyForce * Time.fixedDeltaTime, ForceMode.Force);

                if (emergencyAscentTriggered)
                {
                    auvRigidbody.AddForce(Vector3.up * emergencyAscentForce * Time.fixedDeltaTime, ForceMode.Force);
                }
            }
        }

        public float GetEffectiveMoveSpeed()
        {
            return auvController != null ? auvController.moveSpeed * performanceFactor : 0f;
        }

        public float GetEffectiveDiveSpeed()
        {
            float diveMod = 1f + currentDensityAnomaly * 0.1f;
            diveMod = Mathf.Clamp(diveMod, 0.5f, 2f);
            return auvController != null ? auvController.diveSpeed * diveMod * performanceFactor : 0f;
        }

        public void ForceEmergencyAscent()
        {
            emergencyAscentTriggered = true;
            OnEmergencyAscent?.Invoke();
        }

        public void CancelEmergencyAscent()
        {
            emergencyAscentTriggered = false;
        }

        public struct BuoyancyTelemetry
        {
            public float BuoyancyForce;
            public float DensityAnomaly;
            public float TemperatureAnomaly;
            public float BallastAdjustment;
            public float PerformanceFactor;
            public float EffectiveDensity;
            public bool InPlume;
            public float PlumeExposureTime;
            public bool EmergencyAscent;
        }

        public BuoyancyTelemetry GetTelemetry()
        {
            return new BuoyancyTelemetry
            {
                BuoyancyForce = currentBuoyancyForce,
                DensityAnomaly = currentDensityAnomaly,
                TemperatureAnomaly = currentTemperatureAnomaly,
                BallastAdjustment = currentBallastAdjustment,
                PerformanceFactor = performanceFactor,
                EffectiveDensity = effectiveDensity,
                InPlume = inPlumeRegion,
                PlumeExposureTime = plumeExposureTime,
                EmergencyAscent = emergencyAscentTriggered
            };
        }

        private void OnDrawGizmos()
        {
            Vector3 pos = transform.position;

            Gizmos.color = inPlumeRegion ? Color.red : Color.cyan;
            Gizmos.DrawWireSphere(pos + Vector3.up * 2f, 0.5f);

            if (Mathf.Abs(currentBuoyancyForce) > 1f)
            {
                Vector3 forceDir = Vector3.up * Mathf.Sign(currentBuoyancyForce);
                float forceMag = Mathf.Clamp(Mathf.Abs(currentBuoyancyForce) * 0.01f, 0.5f, 5f);
                Gizmos.color = currentBuoyancyForce > 0 ? Color.green : Color.magenta;
                Gizmos.DrawLine(pos, pos + forceDir * forceMag);
                Gizmos.DrawSphere(pos + forceDir * forceMag, 0.2f);
            }

            if (emergencyAscentTriggered)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawLine(pos, pos + Vector3.up * 3f);
            }
        }
    }
}
