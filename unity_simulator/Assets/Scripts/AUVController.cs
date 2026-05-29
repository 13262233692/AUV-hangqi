using UnityEngine;
using System;

namespace AUV.Simulation
{
    public class AUVController : MonoBehaviour
    {
        [Header("AUV 设置")]
        public float moveSpeed = 5f;
        public float diveSpeed = 2f;
        public float turnSpeed = 30f;
        public float targetDepth = 10f;

        [Header("位置")]
        public Vector3 startPosition = new Vector3(128f, 30f, 128f);
        public double startLatitude = 31.2304;
        public double startLongitude = 121.4737;

        [Header("引用")]
        public SeabedTerrainGenerator terrainGenerator;
        public UDPSender udpSender;
        public AUVBuoyancyModifier buoyancyModifier;

        [Header("调试")]
        public bool showGizmos = true;
        public Color gizmoColor = Color.yellow;

        private float currentHeading;
        private double currentLatitude;
        private double currentLongitude;
        private float currentDepth;
        private float depthBelowSurface;
        private float effectiveMoveSpeed;
        private float effectiveDiveSpeed;

        public event Action<SonarData> OnSonarUpdate;
        public event Action<PositionData> OnPositionUpdate;

        public struct SonarData
        {
            public float DepthMeters;
            public float DepthFeet;
            public float DepthFathoms;
            public DateTime Timestamp;
        }

        public struct PositionData
        {
            public double Latitude;
            public double Longitude;
            public float Heading;
            public DateTime Timestamp;
        }

        private void Start()
        {
            transform.position = startPosition;
            currentLatitude = startLatitude;
            currentLongitude = startLongitude;
            currentHeading = 0f;
            currentDepth = startPosition.y;
            effectiveMoveSpeed = moveSpeed;
            effectiveDiveSpeed = diveSpeed;

            if (terrainGenerator == null)
            {
                terrainGenerator = FindObjectOfType<SeabedTerrainGenerator>();
            }

            if (udpSender == null)
            {
                udpSender = FindObjectOfType<UDPSender>();
            }

            if (buoyancyModifier == null)
            {
                buoyancyModifier = GetComponent<AUVBuoyancyModifier>();
            }
        }

        private void Update()
        {
            UpdateEffectiveSpeeds();
            HandleInput();
            UpdatePosition();
            CalculateDepth();
            ApplyBuoyancyDrift();
            SendNMEAMessages();
        }

        private void UpdateEffectiveSpeeds()
        {
            if (buoyancyModifier != null)
            {
                effectiveMoveSpeed = buoyancyModifier.GetEffectiveMoveSpeed();
                effectiveDiveSpeed = buoyancyModifier.GetEffectiveDiveSpeed();
            }
            else
            {
                effectiveMoveSpeed = moveSpeed;
                effectiveDiveSpeed = diveSpeed;
            }
        }

        private void ApplyBuoyancyDrift()
        {
            if (buoyancyModifier == null) return;

            float buoyancyForce = buoyancyModifier.NetBuoyancyForce;
            float driftSpeed = buoyancyForce * 0.001f;
            driftSpeed = Mathf.Clamp(driftSpeed, -2f, 2f);

            if (Mathf.Abs(driftSpeed) > 0.01f)
            {
                Vector3 newPos = transform.position;
                newPos.y += driftSpeed * Time.deltaTime;
                newPos.y = Mathf.Clamp(newPos.y, 1f, 100f);
                transform.position = newPos;
            }
        }

        private void HandleInput()
        {
            float forward = 0f;
            float turn = 0f;
            float vertical = 0f;

            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow))
                forward = 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow))
                forward = -1f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow))
                turn = -1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow))
                turn = 1f;
            if (Input.GetKey(KeyCode.PageUp) || Input.GetKey(KeyCode.Q))
                vertical = 1f;
            if (Input.GetKey(KeyCode.PageDown) || Input.GetKey(KeyCode.E))
                vertical = -1f;

            currentHeading += turn * turnSpeed * Time.deltaTime;
            currentHeading = Mathf.Repeat(currentHeading, 360f);

            Vector3 moveDir = Quaternion.Euler(0, currentHeading, 0) * Vector3.forward;
            transform.position += moveDir * forward * effectiveMoveSpeed * Time.deltaTime;

            Vector3 newPos = transform.position;
            newPos.y += vertical * effectiveDiveSpeed * Time.deltaTime;
            newPos.y = Mathf.Clamp(newPos.y, 1f, 100f);
            transform.position = newPos;

            UpdateGeographicPosition(moveDir, forward);
        }

        private void UpdateGeographicPosition(Vector3 moveDir, float forward)
        {
            if (Mathf.Abs(forward) > 0.01f)
            {
                double metersPerDegree = 111000.0;
                double deltaLat = moveDir.z * forward * effectiveMoveSpeed * Time.deltaTime / metersPerDegree;
                double deltaLon = moveDir.x * forward * effectiveMoveSpeed * Time.deltaTime / (metersPerDegree * Math.Cos(currentLatitude * Mathf.Deg2Rad));

                currentLatitude += deltaLat;
                currentLongitude += deltaLon;
            }
        }

        private void UpdatePosition()
        {
            currentDepth = transform.position.y;
        }

        private void CalculateDepth()
        {
            if (terrainGenerator != null)
            {
                float seabedHeight = terrainGenerator.GetSeabedHeight(transform.position);
                depthBelowSurface = currentDepth - seabedHeight;
                depthBelowSurface = Mathf.Max(0.5f, depthBelowSurface);
            }
            else
            {
                depthBelowSurface = targetDepth;
            }
        }

        private void SendNMEAMessages()
        {
            if (udpSender == null) return;

            string dbtMessage = NMEAGenerator.GenerateDBT(depthBelowSurface);
            string ggaMessage = NMEAGenerator.GenerateGGA(currentLatitude, currentLongitude);
            string hdtMessage = NMEAGenerator.GenerateHDT(currentHeading);

            string combinedMessage = dbtMessage + ggaMessage + hdtMessage;

            if (buoyancyModifier != null)
            {
                var telemetry = buoyancyModifier.GetTelemetry();
                string xdrMessage = NMEAGenerator.GenerateXDR(
                    telemetry.EffectiveDensity, telemetry.DensityAnomaly,
                    telemetry.TemperatureAnomaly + 2.0, telemetry.TemperatureAnomaly,
                    35.0 + telemetry.DensityAnomaly * 0.1,
                    telemetry.BuoyancyForce, telemetry.BallastAdjustment,
                    telemetry.PerformanceFactor, telemetry.InPlume, telemetry.EmergencyAscent);
                combinedMessage += xdrMessage;
            }

            udpSender.SendMessage(combinedMessage);

            OnSonarUpdate?.Invoke(new SonarData
            {
                DepthMeters = depthBelowSurface,
                DepthFeet = depthBelowSurface * 3.28084f,
                DepthFathoms = depthBelowSurface * 0.546807f,
                Timestamp = DateTime.UtcNow
            });

            OnPositionUpdate?.Invoke(new PositionData
            {
                Latitude = currentLatitude,
                Longitude = currentLongitude,
                Heading = currentHeading,
                Timestamp = DateTime.UtcNow
            });
        }

        private void OnDrawGizmos()
        {
            if (!showGizmos) return;

            Gizmos.color = gizmoColor;
            Gizmos.DrawWireSphere(transform.position, 2f);

            Gizmos.DrawLine(transform.position, transform.position + transform.forward * 5f);

            if (terrainGenerator != null)
            {
                float seabedHeight = terrainGenerator.GetSeabedHeight(transform.position);
                Vector3 seabedPos = new Vector3(transform.position.x, seabedHeight, transform.position.z);
                
                Gizmos.color = Color.blue;
                Gizmos.DrawLine(transform.position, seabedPos);
                Gizmos.DrawWireSphere(seabedPos, 1f);
            }
        }

        public void SetDepth(float newDepth)
        {
            targetDepth = newDepth;
        }

        public void SetHeading(float newHeading)
        {
            currentHeading = newHeading;
        }

        public float GetDepthBelowSurface()
        {
            return depthBelowSurface;
        }

        public double GetLatitude()
        {
            return currentLatitude;
        }

        public double GetLongitude()
        {
            return currentLongitude;
        }

        public float GetHeading()
        {
            return currentHeading;
        }
    }
}
