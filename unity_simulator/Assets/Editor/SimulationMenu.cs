using UnityEngine;
using UnityEditor;

namespace AUV.Simulation.Editor
{
    public class SimulationMenu
    {
        [MenuItem("AUV Simulation/Setup Scene %#s")]
        public static void SetupScene()
        {
            SceneSetup setup = Object.FindObjectOfType<SceneSetup>();
            if (setup == null)
            {
                GameObject setupObj = new GameObject("Scene Setup");
                setup = setupObj.AddComponent<SceneSetup>();
            }

            setup.SetupScene();
            Debug.Log("[AUV Simulation] Scene setup complete!");
        }

        [MenuItem("AUV Simulation/Create UDP Sender")]
        public static void CreateUDPSender()
        {
            GameObject senderObj = new GameObject("UDP Sender");
            UDPSender sender = senderObj.AddComponent<UDPSender>();
            
            Selection.activeGameObject = senderObj;
            Debug.Log("[AUV Simulation] UDP Sender created!");
        }

        [MenuItem("AUV Simulation/Create UI Panel")]
        public static void CreateUIPanel()
        {
            GameObject canvasObj = new GameObject("Simulation Canvas");
            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasObj.AddComponent<CanvasScaler>();
            canvasObj.AddComponent<GraphicRaycaster>();

            GameObject uiObj = new GameObject("Simulation UI");
            uiObj.transform.SetParent(canvasObj.transform);
            SimulationUI ui = uiObj.AddComponent<SimulationUI>();

            Selection.activeGameObject = canvasObj;
            Debug.Log("[AUV Simulation] UI Panel created!");
        }

        [MenuItem("AUV Simulation/Generate Test NMEA Message")]
        public static void GenerateTestMessage()
        {
            string dbt = NMEAGenerator.GenerateDBT(15.5);
            string gga = NMEAGenerator.GenerateGGA(31.2304, 121.4737);
            string hdt = NMEAGenerator.GenerateHDT(90.0);

            Debug.Log($"[Test DBT] {dbt}");
            Debug.Log($"[Test GGA] {gga}");
            Debug.Log($"[Test HDT] {hdt}");

            bool dbtValid = NMEAGenerator.ValidateChecksum(dbt.Trim());
            bool ggaValid = NMEAGenerator.ValidateChecksum(gga.Trim());
            bool hdtValid = NMEAGenerator.ValidateChecksum(hdt.Trim());

            Debug.Log($"Checksum Validation - DBT: {dbtValid}, GGA: {ggaValid}, HDT: {hdtValid}");
        }
    }
}
