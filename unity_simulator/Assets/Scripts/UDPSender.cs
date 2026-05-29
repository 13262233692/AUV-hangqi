using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

namespace AUV.Simulation
{
    public class UDPSender : MonoBehaviour
    {
        [Header("UDP 设置")]
        public string targetIP = "127.0.0.1";
        public int targetPort = 8888;
        public bool autoStart = true;

        [Header("发送设置")]
        public int sendRateHz = 10;
        public bool addNoise = true;
        public float noiseAmount = 0.1f;

        private UdpClient udpClient;
        private IPEndPoint remoteEndPoint;
        private Thread sendThread;
        private volatile bool isRunning;
        private volatile string currentNMEAMessage;
        private object messageLock = new object();

        public event Action<string> OnMessageSent;
        public event Action<string> OnError;

        private void Start()
        {
            if (autoStart)
            {
                StartSending();
            }
        }

        public bool StartSending()
        {
            try
            {
                udpClient = new UdpClient();
                remoteEndPoint = new IPEndPoint(IPAddress.Parse(targetIP), targetPort);
                isRunning = true;

                sendThread = new Thread(SendLoop);
                sendThread.IsBackground = true;
                sendThread.Start();

                Debug.Log($"[UDP Sender] Started sending to {targetIP}:{targetPort}");
                return true;
            }
            catch (Exception ex)
            {
                string errorMsg = $"Failed to start UDP sender: {ex.Message}";
                Debug.LogError(errorMsg);
                OnError?.Invoke(errorMsg);
                return false;
            }
        }

        public void StopSending()
        {
            isRunning = false;

            if (sendThread != null && sendThread.IsAlive)
            {
                sendThread.Join(1000);
            }

            if (udpClient != null)
            {
                udpClient.Close();
                udpClient.Dispose();
                udpClient = null;
            }

            Debug.Log("[UDP Sender] Stopped");
        }

        public void SendMessage(string message)
        {
            lock (messageLock)
            {
                currentNMEAMessage = message;
            }
        }

        public void SendImmediate(string message)
        {
            if (udpClient == null || !isRunning)
            {
                Debug.LogWarning("[UDP Sender] Cannot send - not connected");
                return;
            }

            try
            {
                byte[] data = Encoding.ASCII.GetBytes(message);
                udpClient.Send(data, data.Length, remoteEndPoint);
                OnMessageSent?.Invoke(message);
            }
            catch (Exception ex)
            {
                string errorMsg = $"Failed to send message: {ex.Message}";
                Debug.LogError(errorMsg);
                OnError?.Invoke(errorMsg);
            }
        }

        private void SendLoop()
        {
            float sleepTime = 1000f / sendRateHz;

            while (isRunning)
            {
                string messageToSend = null;
                lock (messageLock)
                {
                    if (!string.IsNullOrEmpty(currentNMEAMessage))
                    {
                        messageToSend = currentNMEAMessage;
                    }
                }

                if (!string.IsNullOrEmpty(messageToSend))
                {
                    try
                    {
                        string finalMessage = addNoise ? AddNoiseToMessage(messageToSend) : messageToSend;
                        byte[] data = Encoding.ASCII.GetBytes(finalMessage);
                        udpClient.Send(data, data.Length, remoteEndPoint);
                        OnMessageSent?.Invoke(finalMessage);
                    }
                    catch (Exception ex)
                    {
                        Debug.LogError($"[UDP Sender] Send error: {ex.Message}");
                    }
                }

                Thread.Sleep((int)sleepTime);
            }
        }

        private string AddNoiseToMessage(string message)
        {
            if (string.IsNullOrEmpty(message) || message.Length < 10)
                return message;

            int asteriskIndex = message.IndexOf('*');
            if (asteriskIndex == -1)
                return message;

            string dataPart = message.Substring(0, asteriskIndex);
            string[] fields = dataPart.Split(',');

            if (fields.Length < 3)
                return message;

            for (int i = 1; i < fields.Length; i++)
            {
                if (double.TryParse(fields[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double value))
                {
                    double noise = UnityEngine.Random.Range(-noiseAmount, noiseAmount);
                    value += noise * value;
                    fields[i] = value.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
                }
            }

            string newData = string.Join(",", fields);
            string newChecksum = CalculateChecksum(newData);

            return $"{newData}*{newChecksum}\r\n";
        }

        private string CalculateChecksum(string data)
        {
            int checksum = 0;
            int startIndex = data.StartsWith("$") ? 1 : 0;

            for (int i = startIndex; i < data.Length; i++)
            {
                checksum ^= (byte)data[i];
            }

            return checksum.ToString("X2");
        }

        public void UpdateTarget(string ip, int port)
        {
            targetIP = ip;
            targetPort = port;

            if (isRunning)
            {
                StopSending();
                StartSending();
            }
        }

        private void OnDestroy()
        {
            StopSending();
        }

        private void OnApplicationQuit()
        {
            StopSending();
        }
    }
}
