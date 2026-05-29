using UnityEngine;
using System.Collections.Generic;

namespace AUV.Simulation
{
    public class SeabedTerrainGenerator : MonoBehaviour
    {
        [Header("地形设置")]
        public int terrainSize = 256;
        public float terrainHeight = 50f;
        public float noiseScale = 20f;
        public int octaves = 4;
        public float persistence = 0.5f;
        public float lacunarity = 2f;
        public Vector2 offset = Vector2.zero;

        [Header("地形特征")]
        public float canyonDepth = 20f;
        public float mountainHeight = 30f;
        public int seed = 42;

        private float[,] heightMap;
        private Terrain terrain;

        private void Awake()
        {
            terrain = GetComponent<Terrain>();
            if (terrain == null)
            {
                terrain = gameObject.AddComponent<Terrain>();
                TerrainCollider terrainCollider = gameObject.AddComponent<TerrainCollider>();
                terrainCollider.terrainData = terrain.terrainData;
            }

            GenerateTerrain();
        }

        public void GenerateTerrain()
        {
            Random.InitState(seed);
            heightMap = GenerateHeightMap();
            ApplyHeightMap();
        }

        public float[,] GenerateHeightMap()
        {
            float[,] map = new float[terrainSize, terrainSize];
            float maxNoiseHeight = float.MinValue;
            float minNoiseHeight = float.MaxValue;

            Vector2[] octaveOffsets = new Vector2[octaves];
            for (int i = 0; i < octaves; i++)
            {
                float offsetX = Random.Range(-100000f, 100000f) + offset.x;
                float offsetY = Random.Range(-100000f, 100000f) + offset.y;
                octaveOffsets[i] = new Vector2(offsetX, offsetY);
            }

            for (int y = 0; y < terrainSize; y++)
            {
                for (int x = 0; x < terrainSize; x++)
                {
                    float amplitude = 1f;
                    float frequency = 1f;
                    float noiseHeight = 0f;

                    for (int i = 0; i < octaves; i++)
                    {
                        float sampleX = (x - terrainSize / 2f) / noiseScale * frequency + octaveOffsets[i].x;
                        float sampleY = (y - terrainSize / 2f) / noiseScale * frequency + octaveOffsets[i].y;

                        float perlinValue = Mathf.PerlinNoise(sampleX, sampleY) * 2 - 1;
                        noiseHeight += perlinValue * amplitude;

                        amplitude *= persistence;
                        frequency *= lacunarity;
                    }

                    if (noiseHeight > maxNoiseHeight)
                        maxNoiseHeight = noiseHeight;
                    if (noiseHeight < minNoiseHeight)
                        minNoiseHeight = noiseHeight;

                    map[x, y] = noiseHeight;
                }
            }

            for (int y = 0; y < terrainSize; y++)
            {
                for (int x = 0; x < terrainSize; x++)
                {
                    map[x, y] = Mathf.InverseLerp(minNoiseHeight, maxNoiseHeight, map[x, y]);
                    map[x, y] = AddCanyonFeature(x, y, map[x, y]);
                    map[x, y] = AddMountainFeature(x, y, map[x, y]);
                }
            }

            return map;
        }

        private float AddCanyonFeature(int x, int y, float baseHeight)
        {
            float centerX = terrainSize / 2f;
            float centerY = terrainSize / 2f;
            
            float angle = Mathf.Atan2(y - centerY, x - centerX);
            float distance = Vector2.Distance(new Vector2(x, y), new Vector2(centerX, centerY));
            
            float canyonWidth = 10f + 5f * Mathf.Sin(angle * 3 + distance * 0.1f);
            float canyonEffect = Mathf.Sin(angle * 2) * Mathf.Exp(-distance * 0.02f);
            
            float normalizedDist = distance / (terrainSize / 2f);
            if (normalizedDist < 0.8f)
            {
                baseHeight -= canyonEffect * canyonDepth / terrainHeight * (1f - normalizedDist);
            }
            
            return Mathf.Clamp01(baseHeight);
        }

        private float AddMountainFeature(int x, int y, float baseHeight)
        {
            float mountainX = terrainSize * 0.3f;
            float mountainY = terrainSize * 0.7f;
            float mountainDist = Vector2.Distance(new Vector2(x, y), new Vector2(mountainX, mountainY));
            float mountainEffect = Mathf.Exp(-mountainDist * 0.02f) * mountainHeight / terrainHeight;
            
            baseHeight += mountainEffect;
            return Mathf.Clamp01(baseHeight);
        }

        private void ApplyHeightMap()
        {
            if (terrain == null || terrain.terrainData == null)
            {
                TerrainData terrainData = new TerrainData();
                terrainData.heightmapResolution = terrainSize + 1;
                terrainData.size = new Vector3(terrainSize, terrainHeight, terrainSize);
                terrain.terrainData = terrainData;
            }

            terrain.terrainData.SetHeights(0, 0, heightMap);
            terrain.Flush();
        }

        public float GetDepthAtWorldPosition(Vector3 worldPosition)
        {
            if (terrain == null) return 0f;

            Vector3 terrainPos = transform.position;
            float normalizedX = (worldPosition.x - terrainPos.x) / terrain.terrainData.size.x;
            float normalizedZ = (worldPosition.z - terrainPos.z) / terrain.terrainData.size.z;

            if (normalizedX < 0 || normalizedX > 1 || normalizedZ < 0 || normalizedZ > 1)
            {
                return terrainHeight;
            }

            int mapX = Mathf.FloorToInt(normalizedX * (terrainSize - 1));
            int mapZ = Mathf.FloorToInt(normalizedZ * (terrainSize - 1));

            float terrainHeightAtPos = heightMap[mapX, mapZ] * terrain.terrainData.size.y;
            float waterSurface = terrain.terrainData.size.y;
            
            float depth = waterSurface - terrainHeightAtPos + (waterSurface - worldPosition.y);
            return Mathf.Max(0f, depth);
        }

        public float GetSeabedHeight(Vector3 worldPosition)
        {
            if (terrain == null) return 0f;

            Vector3 terrainPos = transform.position;
            float normalizedX = (worldPosition.x - terrainPos.x) / terrain.terrainData.size.x;
            float normalizedZ = (worldPosition.z - terrainPos.z) / terrain.terrainData.size.z;

            normalizedX = Mathf.Clamp01(normalizedX);
            normalizedZ = Mathf.Clamp01(normalizedZ);

            int mapX = Mathf.FloorToInt(normalizedX * (terrainSize - 1));
            int mapZ = Mathf.FloorToInt(normalizedZ * (terrainSize - 1));

            return heightMap[mapX, mapZ] * terrain.terrainData.size.y + terrainPos.y;
        }

        public void UpdateSeed(int newSeed)
        {
            seed = newSeed;
            GenerateTerrain();
        }
    }
}
