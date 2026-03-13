using System.Net.Sockets;
using System.Text;

namespace PongServer
{
    public class ClientConnection
    {
        private TcpClient _tcpClient;
        private NetworkStream _stream;
        private Thread _receiveThread;
        private bool _isConnected;

        public bool IsConnected => _isConnected;
        public string PlayerId { get; private set; } // 可以简单用GUID
        public GameRoom CurrentRoom { get; set; }
        public DateTime LastHeartbeat { get; set; } = DateTime.UtcNow;

        // 接收到的消息队列
        public event Action<ClientConnection, string> OnMessageReceived;
        public event Action<ClientConnection> OnDisconnected;

        private StringBuilder _buffer = new StringBuilder();

        public ClientConnection(TcpClient tcpClient)
        {
            _tcpClient = tcpClient;
            _stream = tcpClient.GetStream();
            _isConnected = true;
            PlayerId = Guid.NewGuid().ToString();

            _receiveThread = new Thread(ReceiveLoop);
            _receiveThread.Start();
        }

        private void ReceiveLoop()
        {
            byte[] buffer = new byte[4096];
            while (_isConnected)
            {
                try
                {
                    int bytesRead = _stream.Read(buffer, 0, buffer.Length);
                    if (bytesRead == 0)
                    {
                        // 连接关闭
                        Disconnect();
                        break;
                    }

                    string chunk = Encoding.UTF8.GetString(buffer, 0, bytesRead);
                    _buffer.Append(chunk);

                    int newlineIndex;
                    while ((newlineIndex = _buffer.ToString().IndexOf('\n')) >= 0)
                    {
                        string fullLine = _buffer.ToString(0, newlineIndex);
                        _buffer.Remove(0, newlineIndex + 1);

                        // ... 按行分割得到 fullLine（包含可能的校验）
                        // fullLine 格式如: {"type":"MOVE","y":3.5}|A3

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
                            Console.WriteLine($"Checksum mismatch from {PlayerId}, message ignored.");
                            continue;
                        }

                        // 校验通过，将 jsonPart 作为消息传递给上层
                        if (jsonPart.Contains("\"type\":\"PONG\""))
                        {
                            LastHeartbeat = DateTime.UtcNow;
                        }
                        Console.WriteLine($"Received from {PlayerId}: {jsonPart}");
                        OnMessageReceived?.Invoke(this, jsonPart);
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Receive error: {ex.Message}");
                    Disconnect();
                    break;
                }
            }
        }

        public void SendMessage(string message)
        {
            if (!_isConnected) return;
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
                _stream.Write(data, 0, data.Length);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Send error: {ex.Message}");
                Disconnect();
            }
        }

        public void Disconnect()
        {
            if (!_isConnected) return;
            _isConnected = false;
            CurrentRoom = null;
            _tcpClient.Close();
            OnDisconnected?.Invoke(this);
            Console.WriteLine($"Client {PlayerId} disconnected.");
        }
    }
}