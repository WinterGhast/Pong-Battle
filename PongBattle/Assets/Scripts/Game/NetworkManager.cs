using System;
using System.Collections;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public class NetworkManager : MonoBehaviour
{
    public GameManager gameManager; // 引用GameManager，用于更新状态
    // 连接状态UI
    public TMP_Text statusText;
    public GameObject waitingPanel;
    public GameObject disconnectPanel;

    private string serverIP;
    private int serverPort;

    private TcpClient socket;
    private NetworkStream stream;
    private Thread receiveThread;
    private bool isConnected = false;

    // 消息队列（用于线程安全）
    private Queue<string> messageQueue = new Queue<string>();
    private object queueLock = new object();
    private readonly object sendLock = new object();

    void Start()
    {
        Application.runInBackground = true; // 允许后台运行
        serverIP = PlayerPrefs.GetString("ServerIP", GameConfig.defaultIP);
        serverPort = PlayerPrefs.GetInt("ServerPort", GameConfig.defaultPort);
        ConnectToServer();
    }

    void Update()
    {
        // 在主线程处理收到的消息
        lock (queueLock)
        {
            while (messageQueue.Count > 0)
            {
                string message = messageQueue.Dequeue();
                ProcessMessage(message);
            }
        }
    }

    public void ConnectToServer()
    {
        try
        {
            if (statusText != null) statusText.text = "连接中...";
            socket = new TcpClient(serverIP, serverPort);
            stream = socket.GetStream();
            isConnected = true;
            Debug.Log("Connected to server");
            if (statusText != null) statusText.text = "已连接";
            if (waitingPanel != null) waitingPanel.SetActive(true);
            if (disconnectPanel != null) disconnectPanel.SetActive(false);

            // 启动接收线程
            receiveThread = new Thread(ReceiveData);
            receiveThread.Start();
        }
        catch (SocketException e)
        {
            Debug.LogError("Socket error: " + e.Message);
            if (statusText != null) statusText.text = "连接失败";
        }
    }

    void ReceiveData()
    {
        byte[] buffer = new byte[4096];
        StringBuilder sb = new StringBuilder();

        while (isConnected)
        {
            try
            {
                int bytesRead = stream.Read(buffer, 0, buffer.Length);
                if (bytesRead == 0) break; // 服务器关闭连接

                string data = Encoding.UTF8.GetString(buffer, 0, bytesRead);
                sb.Append(data);

                // 按换行符分割消息（服务器以\n分隔）
                string fullString = sb.ToString();
                int newlineIndex;
                while ((newlineIndex = fullString.IndexOf('\n')) >= 0)
                {
                    string fullLine = fullString.Substring(0, newlineIndex);
                    fullString = fullString.Substring(newlineIndex + 1);

                    // ... 按行分割得到 fullLine（包含可能的校验）

                    // 分离消息体和校验值
                    int separatorIndex = fullLine.LastIndexOf('|');
                    if (separatorIndex < 0)
                    {
                        // 没有校验值，可能是不合法消息，直接丢弃
                        continue;
                    }

                    string jsonPart = fullLine.Substring(0, separatorIndex);
                    string checksumPart = fullLine.Substring(separatorIndex + 1);

                    // 重新计算校验
                    byte expectedChecksum = ChecksumHelper.CalculateChecksum(jsonPart);
                    byte receivedChecksum;
                    if (!byte.TryParse(checksumPart, System.Globalization.NumberStyles.HexNumber, null, out receivedChecksum))
                    {
                        // 校验值格式错误，丢弃
                        continue;
                    }

                    if (expectedChecksum != receivedChecksum)
                    {
                        // 校验失败，可能被篡改，记录日志并丢弃
                        Debug.Log("Checksum mismatch in message: " + fullLine);
                        continue;
                    }

                    // 校验通过，将 jsonPart 作为消息传递给上层

                    lock (queueLock)
                    {
                        messageQueue.Enqueue(jsonPart);
                    }
                }
                sb.Clear();
                sb.Append(fullString); // 剩余部分
            }
            catch (Exception e)
            {
                Debug.LogError("Receive error: " + e.Message);
                break;
            }
        }
        Disconnect();
    }

    public void SendNetworkMessage(string message)
    {
        if (!isConnected || stream == null) return;
        lock (sendLock)
        {
            try
            {
                // 计算校验值
                byte checksum = ChecksumHelper.CalculateChecksum(message);
                string checksumStr = checksum.ToString("X2"); // 转换为两位十六进制

                // 组合新消息：原始消息 + "|" + 校验值
                string fullMessage = message + "|" + checksumStr;

                // 确保消息以换行符结尾
                if (!fullMessage.EndsWith("\n"))
                    fullMessage += "\n";
                byte[] data = Encoding.UTF8.GetBytes(fullMessage);
                stream.Write(data, 0, data.Length);
            }
            catch (Exception e)
            {
                Debug.LogError("Send error: " + e.Message);
            }
        }
    }

    void ProcessMessage(string json)
    {
        // 解析JSON
        try
        {
            var msg = JsonUtility.FromJson<BaseMessage>(json);
            switch (msg.type)
            {
                case "ASSIGN":
                    // 服务器分配左右身份
                    var assignMsg = JsonUtility.FromJson<AssignMessage>(json);
                    gameManager.AssignSide(assignMsg.side);
                    if (waitingPanel != null) waitingPanel.SetActive(false);
                    break;
                case "STATE":
                    var stateMsg = JsonUtility.FromJson<StateMessage>(json);
                    gameManager.UpdateGameState(stateMsg);
                    break;
                case "PING":
                    // 收到 PING，立即回复 PONG
                    SendNetworkMessage("{\"type\":\"PONG\"}");
                    break;
                case "OPPONENT_DISCONNECTED":
                    // 显示提示并返回主菜单等
                    Debug.Log("Opponent disconnected");
                    if (disconnectPanel != null) disconnectPanel.SetActive(true);
                    break;
                default:
                    Debug.Log("Unknown message type: " + msg.type);
                    break;
            }
        }
        catch (Exception e)
        {
            Debug.LogError("JSON parse error: " + e.Message + " JSON: " + json);
        }
    }

    void Disconnect()
    {
        if (!isConnected) return;
        isConnected = false;
        if (stream != null) stream.Close();
        if (socket != null) socket.Close();
        if (receiveThread != null && receiveThread.IsAlive) receiveThread.Join(1000);
        Debug.Log("Disconnected from server");
        if (statusText != null) statusText.text = "断开连接";
    }

    public void BackToMenu()
    {
        Disconnect(); // 确保断开连接、停止线程
        Destroy(gameObject);
        SceneManager.LoadScene("MainMenu");
    }

    void OnDestroy()
    {
        Disconnect();
    }
}

// 消息类定义（与服务器对应）
[Serializable]
public class BaseMessage
{
    public string type;
}

[Serializable]
public class AssignMessage : BaseMessage
{
    public string side; // "left" 或 "right"
}

[Serializable]
public class StateMessage : BaseMessage
{
    public BallData ball;
    public float paddle1Y;
    public float paddle2Y;
    public int[] score;
}

[Serializable]
public class BallData
{
    public float x;
    public float y;
    public float vx;
    public float vy;
}