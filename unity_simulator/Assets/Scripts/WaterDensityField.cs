using UnityEngine;
using System;

namespace AUV.Simulation
{
    public class WaterDensityField : MonoBehaviour
    {
        [Header("网格设置")]
        public int gridResolutionX = 32;
        public int gridResolutionY = 32;
        public int gridResolutionZ = 32;
        public Vector3 fieldSize = new Vector3(60f, 40f, 60f);
        public Vector3 fieldOrigin = Vector3.zero;

        [Header("海水基准参数")]
        [Tooltip("深海海水基准密度 (kg/m³) at 4°C, 35 PSU")]
        public float baseDensity = 1027.9f;
        [Tooltip("基准温度 (°C)")]
        public float baseTemperature = 2.0f;
        [Tooltip("基准盐度 (PSU)")]
        public float baseSalinity = 35.0f;
        [Tooltip("海水热膨胀系数 (1/°C)")]
        public float thermalExpansionCoeff = 2.07e-4f;
        [Tooltip("盐度收缩系数 (1/PSU)")]
        public float halineContractionCoeff = 7.86e-4f;
        [Tooltip("深度压力密度梯度 (kg/m³ per meter)")]
        public float depthPressureGradient = 0.0045f;

        [Header("扩散参数")]
        [Tooltip("热扩散系数 (m²/s)")]
        public float thermalDiffusivity = 1.4e-3f;
        [Tooltip("盐度扩散系数 (m²/s)")]
        public float halineDiffusivity = 7.2e-4f;
        [Tooltip("数值扩散稳定因子 (0-1)")]
        public float stabilityFactor = 0.4f;

        [Header("可视化")]
        public bool showDensityGizmos = false;
        public bool showTemperatureGizmos = false;
        public float gizmoDrawThreshold = 0.5f;

        private float[] temperatureField;
        private float[] salinityField;
        private float[] densityField;
        private float[] tempBuffer;
        private float[] salBuffer;
        private int totalCells;

        public int TotalCells => totalCells;
        public Vector3 CellSize => new Vector3(
            fieldSize.x / gridResolutionX,
            fieldSize.y / gridResolutionY,
            fieldSize.z / gridResolutionZ);

        private void Awake()
        {
            InitializeField();
        }

        public void InitializeField()
        {
            totalCells = gridResolutionX * gridResolutionY * gridResolutionZ;
            temperatureField = new float[totalCells];
            salinityField = new float[totalCells];
            densityField = new float[totalCells];
            tempBuffer = new float[totalCells];
            salBuffer = new float[totalCells];

            for (int i = 0; i < totalCells; i++)
            {
                temperatureField[i] = baseTemperature;
                salinityField[i] = baseSalinity;
            }

            ComputeDensityField();
        }

        public int GetCellIndex(int x, int y, int z)
        {
            if (x < 0 || x >= gridResolutionX ||
                y < 0 || y >= gridResolutionY ||
                z < 0 || z >= gridResolutionZ)
                return -1;
            return x + y * gridResolutionX + z * gridResolutionX * gridResolutionY;
        }

        public void GetCellCoords(int index, out int x, out int y, out int z)
        {
            z = index / (gridResolutionX * gridResolutionY);
            int remainder = index % (gridResolutionX * gridResolutionY);
            y = remainder / gridResolutionX;
            x = remainder % gridResolutionX;
        }

        public Vector3 CellCenterToWorld(int x, int y, int z)
        {
            Vector3 cellSize = CellSize;
            return fieldOrigin + new Vector3(
                (x + 0.5f) * cellSize.x,
                (y + 0.5f) * cellSize.y,
                (z + 0.5f) * cellSize.z);
        }

        public void WorldToCell(Vector3 worldPos, out int x, out int y, out int z)
        {
            Vector3 local = worldPos - fieldOrigin;
            Vector3 cellSize = CellSize;
            x = Mathf.FloorToInt(local.x / cellSize.x);
            y = Mathf.FloorToInt(local.y / cellSize.y);
            z = Mathf.FloorToInt(local.z / cellSize.z);
            x = Mathf.Clamp(x, 0, gridResolutionX - 1);
            y = Mathf.Clamp(y, 0, gridResolutionY - 1);
            z = Mathf.Clamp(z, 0, gridResolutionZ - 1);
        }

        public void AddHeatAtCell(int x, int y, int z, float temperatureDelta, float salinityDelta)
        {
            int idx = GetCellIndex(x, y, z);
            if (idx < 0) return;

            temperatureField[idx] += temperatureDelta;
            salinityField[idx] += salinityDelta;
        }

        public void AddHeatAtWorld(Vector3 worldPos, float radius, float temperatureDelta, float salinityDelta)
        {
            WorldToCell(worldPos, out int cx, out int cy, out int cz);
            Vector3 cellSize = CellSize;
            int cellRadius = Mathf.CeilToInt(radius / Mathf.Min(cellSize.x, cellSize.y, cellSize.z));

            for (int dz = -cellRadius; dz <= cellRadius; dz++)
            {
                for (int dy = -cellRadius; dy <= cellRadius; dy++)
                {
                    for (int dx = -cellRadius; dx <= cellRadius; dx++)
                    {
                        int nx = cx + dx;
                        int ny = cy + dy;
                        int nz = cz + dz;
                        int idx = GetCellIndex(nx, ny, nz);
                        if (idx < 0) continue;

                        Vector3 cellWorld = CellCenterToWorld(nx, ny, nz);
                        float dist = Vector3.Distance(worldPos, cellWorld);
                        if (dist > radius) continue;

                        float falloff = 1.0f - (dist / radius);
                        falloff = falloff * falloff;

                        temperatureField[idx] += temperatureDelta * falloff;
                        salinityField[idx] += salinityDelta * falloff;
                    }
                }
            }
        }

        public float ComputeDensity(float temperature, float salinity, float depth)
        {
            float deltaT = temperature - baseTemperature;
            float deltaS = salinity - baseSalinity;

            float rho = baseDensity
                - thermalExpansionCoeff * deltaT * baseDensity
                + halineContractionCoeff * deltaS * baseDensity
                + depthPressureGradient * depth;

            float quadraticT = -5.0e-6f * deltaT * deltaT * baseDensity;
            rho += quadraticT;

            return rho;
        }

        public void ComputeDensityField()
        {
            for (int z = 0; z < gridResolutionZ; z++)
            {
                for (int y = 0; y < gridResolutionY; y++)
                {
                    for (int x = 0; x < gridResolutionX; x++)
                    {
                        int idx = GetCellIndex(x, y, z);
                        Vector3 cellWorld = CellCenterToWorld(x, y, z);
                        float depth = Mathf.Max(0f, -cellWorld.y);
                        densityField[idx] = ComputeDensity(
                            temperatureField[idx],
                            salinityField[idx],
                            depth);
                    }
                }
            }
        }

        public void DiffuseField(float deltaTime)
        {
            float maxDiffusivity = Mathf.Max(thermalDiffusivity, halineDiffusivity);
            Vector3 cellSize = CellSize;
            float minCellSize = Mathf.Min(cellSize.x, cellSize.y, cellSize.z);
            float maxStableDt = (minCellSize * minCellSize) / (6f * maxDiffusivity);
            float effectiveDt = Mathf.Min(deltaTime, maxStableDt * stabilityFactor);

            int subSteps = Mathf.CeilToInt(deltaTime / effectiveDt);
            subSteps = Mathf.Clamp(subSteps, 1, 10);
            float subDt = deltaTime / subSteps;

            for (int step = 0; step < subSteps; step++)
            {
                Array.Copy(temperatureField, tempBuffer, totalCells);
                Array.Copy(salinityField, salBuffer, totalCells);

                for (int z = 0; z < gridResolutionZ; z++)
                {
                    for (int y = 0; y < gridResolutionY; y++)
                    {
                        for (int x = 0; x < gridResolutionX; x++)
                        {
                            int idx = GetCellIndex(x, y, z);
                            float laplacianT = 0f;
                            float laplacianS = 0f;
                            int neighbors = 0;

                            int[] dxArr = { -1, 1, 0, 0, 0, 0 };
                            int[] dyArr = { 0, 0, -1, 1, 0, 0 };
                            int[] dzArr = { 0, 0, 0, 0, -1, 1 };

                            for (int d = 0; d < 6; d++)
                            {
                                int ni = GetCellIndex(x + dxArr[d], y + dyArr[d], z + dzArr[d]);
                                if (ni >= 0)
                                {
                                    laplacianT += tempBuffer[ni] - tempBuffer[idx];
                                    laplacianS += salBuffer[ni] - salBuffer[idx];
                                    neighbors++;
                                }
                            }

                            float factor = thermalDiffusivity * subDt / (minCellSize * minCellSize);
                            temperatureField[idx] += factor * laplacianT;

                            float sFactor = halineDiffusivity * subDt / (minCellSize * minCellSize);
                            salinityField[idx] += sFactor * laplacianS;

                            temperatureField[idx] = Mathf.Lerp(temperatureField[idx], baseTemperature, 0.001f * subDt);
                            salinityField[idx] = Mathf.Lerp(salinityField[idx], baseSalinity, 0.0005f * subDt);
                        }
                    }
                }
            }

            ComputeDensityField();
        }

        public void ApplyBuoyantTransport(float deltaTime)
        {
            Array.Copy(temperatureField, tempBuffer, totalCells);
            Array.Copy(salinityField, salBuffer, totalCells);

            for (int z = 0; z < gridResolutionZ; z++)
            {
                for (int y = 1; y < gridResolutionY; y++)
                {
                    for (int x = 0; x < gridResolutionX; x++)
                    {
                        int idx = GetCellIndex(x, y, z);
                        int belowIdx = GetCellIndex(x, y - 1, z);

                        if (belowIdx < 0) continue;

                        float densityHere = densityField[idx];
                        float densityBelow = densityField[belowIdx];

                        if (densityBelow < densityHere)
                        {
                            float buoyancyRate = (densityHere - densityBelow) / baseDensity * 0.5f;
                            float transfer = Mathf.Min(buoyancyRate * deltaTime, 0.3f);

                            temperatureField[idx] = Mathf.Lerp(tempBuffer[idx], tempBuffer[belowIdx], transfer);
                            salinityField[idx] = Mathf.Lerp(salBuffer[idx], salBuffer[belowIdx], transfer);
                            temperatureField[belowIdx] = Mathf.Lerp(tempBuffer[belowIdx], tempBuffer[idx], transfer);
                            salinityField[belowIdx] = Mathf.Lerp(salBuffer[belowIdx], salBuffer[idx], transfer);
                        }
                    }
                }
            }

            ComputeDensityField();
        }

        public float GetTemperatureAtWorld(Vector3 worldPos)
        {
            WorldToCell(worldPos, out int x, out int y, out int z);
            int idx = GetCellIndex(x, y, z);
            return idx >= 0 ? temperatureField[idx] : baseTemperature;
        }

        public float GetSalinityAtWorld(Vector3 worldPos)
        {
            WorldToCell(worldPos, out int x, out int y, out int z);
            int idx = GetCellIndex(x, y, z);
            return idx >= 0 ? salinityField[idx] : baseSalinity;
        }

        public float GetDensityAtWorld(Vector3 worldPos)
        {
            WorldToCell(worldPos, out int x, out int y, out int z);
            int idx = GetCellIndex(x, y, z);
            return idx >= 0 ? densityField[idx] : baseDensity;
        }

        public float GetBuoyancyForceAtWorld(Vector3 worldPos, float auvVolume, float auvMass)
        {
            float localDensity = GetDensityAtWorld(worldPos);
            float displacedMass = localDensity * auvVolume;
            float netBuoyancy = (displacedMass - auvMass) * Physics.gravity.y;
            return netBuoyancy;
        }

        public float GetDensityAnomalyAtWorld(Vector3 worldPos)
        {
            return GetDensityAtWorld(worldPos) - baseDensity;
        }

        private void OnDrawGizmos()
        {
            if (temperatureField == null) return;

            Vector3 cellSize = CellSize;

            if (showTemperatureGizmos)
            {
                for (int z = 0; z < gridResolutionZ; z += 2)
                {
                    for (int y = 0; y < gridResolutionY; y += 2)
                    {
                        for (int x = 0; x < gridResolutionX; x += 2)
                        {
                            int idx = GetCellIndex(x, y, z);
                            if (idx < 0) continue;

                            float temp = temperatureField[idx];
                            float anomaly = temp - baseTemperature;

                            if (Mathf.Abs(anomaly) < gizmoDrawThreshold) continue;

                            Vector3 center = CellCenterToWorld(x, y, z);
                            float t = Mathf.InverseLerp(0, 350f, anomaly);
                            Gizmos.color = new Color(t, 0.2f, 1f - t, t * 0.6f);
                            Gizmos.DrawWireCube(center, cellSize * 0.8f);
                        }
                    }
                }
            }

            if (showDensityGizmos)
            {
                for (int z = 0; z < gridResolutionZ; z += 2)
                {
                    for (int y = 0; y < gridResolutionY; y += 2)
                    {
                        for (int x = 0; x < gridResolutionX; x += 2)
                        {
                            int idx = GetCellIndex(x, y, z);
                            if (idx < 0) continue;

                            float anomaly = densityField[idx] - baseDensity;
                            if (Mathf.Abs(anomaly) < gizmoDrawThreshold) continue;

                            Vector3 center = CellCenterToWorld(x, y, z);
                            float t = Mathf.InverseLerp(-5f, 5f, anomaly);
                            Gizmos.color = new Color(1f - t, 0.5f, t, 0.4f);
                            Gizmos.DrawWireCube(center, cellSize * 0.8f);
                        }
                    }
                }
            }
        }
    }
}
