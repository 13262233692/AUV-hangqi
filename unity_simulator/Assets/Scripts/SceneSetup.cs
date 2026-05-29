using UnityEngine;

namespace AUV.Simulation
{
    [ExecuteInEditMode]
    public class SceneSetup : MonoBehaviour
    {
        [Header("场景设置")]
        public bool setupOnStart = true;
        public Color waterColor = new Color(0.1f, 0.3f, 0.5f, 0.8f);
        public Color ambientColor = new Color(0.15f, 0.25f, 0.35f);

        [Header("光照设置")]
        public Vector3 sunDirection = new Vector3(50f, 180f, 0f);
        public float sunIntensity = 0.6f;

        [Header("物体引用")]
        public GameObject terrainObject;
        public GameObject auvObject;
        public Light sunLight;

        private void Start()
        {
            if (setupOnStart && Application.isPlaying)
            {
                SetupScene();
            }
        }

        public void SetupScene()
        {
            SetupLighting();
            SetupTerrain();
            SetupAUV();
            SetupCamera();
        }

        private void SetupLighting()
        {
            if (sunLight == null)
            {
                sunLight = FindObjectOfType<Light>();
                if (sunLight == null)
                {
                    GameObject lightObj = new GameObject("Sun Light");
                    sunLight = lightObj.AddComponent<Light>();
                    sunLight.type = LightType.Directional;
                }
            }

            sunLight.transform.rotation = Quaternion.Euler(sunDirection);
            sunLight.intensity = sunIntensity;

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = ambientColor;
            RenderSettings.fog = true;
            RenderSettings.fogColor = waterColor;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 10f;
            RenderSettings.fogEndDistance = 100f;
        }

        private void SetupTerrain()
        {
            if (terrainObject == null)
            {
                terrainObject = new GameObject("Seabed Terrain");
                terrainObject.transform.position = Vector3.zero;
            }

            if (terrainObject.GetComponent<SeabedTerrainGenerator>() == null)
            {
                terrainObject.AddComponent<SeabedTerrainGenerator>();
            }

            if (terrainObject.GetComponent<Terrain>() == null)
            {
                Terrain terrain = terrainObject.AddComponent<Terrain>();
                TerrainCollider collider = terrainObject.AddComponent<TerrainCollider>();
                collider.terrainData = terrain.terrainData;
            }
        }

        private void SetupAUV()
        {
            if (auvObject == null)
            {
                auvObject = new GameObject("AUV");
                auvObject.transform.position = new Vector3(128f, 30f, 128f);

                GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                body.transform.SetParent(auvObject.transform);
                body.transform.localPosition = Vector3.zero;
                body.transform.localRotation = Quaternion.Euler(0, 0, 90f);
                body.transform.localScale = new Vector3(1f, 2f, 1f);
                Renderer renderer = body.GetComponent<Renderer>();
                renderer.material.color = Color.yellow;

                DestroyImmediate(body.GetComponent<Collider>());
            }

            if (auvObject.GetComponent<AUVController>() == null)
            {
                auvObject.AddComponent<AUVController>();
            }
        }

        private void SetupCamera()
        {
            Camera mainCamera = Camera.main;
            if (mainCamera == null)
            {
                GameObject camObj = new GameObject("Main Camera");
                mainCamera = camObj.AddComponent<Camera>();
                camObj.tag = "MainCamera";
            }

            mainCamera.clearFlags = CameraClearFlags.SolidColor;
            mainCamera.backgroundColor = waterColor;
            mainCamera.transform.position = new Vector3(128f, 50f, 150f);
            mainCamera.transform.LookAt(new Vector3(128f, 30f, 128f));

            if (mainCamera.GetComponent<CameraController>() == null)
            {
                mainCamera.gameObject.AddComponent<CameraController>();
            }
        }
    }
}
