using UnityEngine;
using UnityEngine.UI;

namespace AUV.Simulation
{
    public class SimulationUI : MonoBehaviour
    {
        [Header("引用")]
        public AUVController auvController;
        public SeabedTerrainGenerator terrainGenerator;
        public UDPSender udpSender;

        [Header("UI 元素")]
        public Text depthText;
        public Text positionText;
        public Text headingText;
        public Text statusText;
        public Text packetsSentText;

        [Header("控制面板")]
        public InputField ipInputField;
        public InputField portInputField;
        public InputField seedInputField;
        public Slider speedSlider;
        public Toggle noiseToggle;

        private uint packetsSent;

        private void Start()
        {
            if (udpSender != null)
            {
                udpSender.OnMessageSent += OnMessageSent;
                udpSender.OnError += OnError;
            }

            if (speedSlider != null)
            {
                speedSlider.onValueChanged.AddListener(OnSpeedChanged);
            }

            if (noiseToggle != null)
            {
                noiseToggle.onValueChanged.AddListener(OnNoiseToggled);
            }
        }

        private void Update()
        {
            UpdateInfoDisplay();
        }

        private void UpdateInfoDisplay()
        {
            if (auvController != null)
            {
                if (depthText != null)
                {
                    float depth = auvController.GetDepthBelowSurface();
                    depthText.text = $"深度: {depth:F2} 米";
                }

                if (positionText != null)
                {
                    double lat = auvController.GetLatitude();
                    double lon = auvController.GetLongitude();
                    positionText.text = $"位置: {lat:F6}, {lon:F6}";
                }

                if (headingText != null)
                {
                    float heading = auvController.GetHeading();
                    headingText.text = $"航向: {heading:F1}°";
                }
            }

            if (packetsSentText != null)
            {
                packetsSentText.text = $"发送包数: {packetsSent}";
            }
        }

        public void OnConnectClicked()
        {
            if (udpSender == null) return;

            string ip = ipInputField != null ? ipInputField.text : "127.0.0.1";
            int port = 8888;
            
            if (portInputField != null && int.TryParse(portInputField.text, out int parsedPort))
            {
                port = parsedPort;
            }

            udpSender.UpdateTarget(ip, port);
            
            if (!udpSender.enabled)
            {
                udpSender.StartSending();
            }

            UpdateStatus($"连接到 {ip}:{port}");
        }

        public void OnDisconnectClicked()
        {
            if (udpSender != null)
            {
                udpSender.StopSending();
                UpdateStatus("已断开连接");
            }
        }

        public void OnRegenerateTerrainClicked()
        {
            if (terrainGenerator == null) return;

            if (seedInputField != null && int.TryParse(seedInputField.text, out int seed))
            {
                terrainGenerator.UpdateSeed(seed);
            }
            else
            {
                terrainGenerator.UpdateSeed(Random.Range(0, 10000));
            }

            UpdateStatus("地形已重新生成");
        }

        private void OnSpeedChanged(float value)
        {
            if (auvController != null)
            {
                auvController.moveSpeed = value;
            }
        }

        private void OnNoiseToggled(bool isOn)
        {
            if (udpSender != null)
            {
                udpSender.addNoise = isOn;
            }
        }

        private void OnMessageSent(string message)
        {
            packetsSent++;
        }

        private void OnError(string error)
        {
            UpdateStatus($"错误: {error}");
        }

        private void UpdateStatus(string message)
        {
            if (statusText != null)
            {
                statusText.text = message;
            }
        }

        private void OnDestroy()
        {
            if (udpSender != null)
            {
                udpSender.OnMessageSent -= OnMessageSent;
                udpSender.OnError -= OnError;
            }
        }
    }
}
