using System.Text.Json;

namespace PongServer
{
    public class GameRoom
    {
        private ClientConnection _player1;
        private ClientConnection _player2;
        private bool _isRunning;
        private Thread _gameLoopThread;
        private DateTime _lastHeartbeatCheck = DateTime.UtcNow;
        private DateTime _lastPingTime = DateTime.UtcNow;

        // 游戏状态
        private float _ballX, _ballY;
        private float _ballVx, _ballVy;
        private float _paddle1Y, _paddle2Y;
        private int _score1, _score2;
        private readonly object _stateLock = new object();

        private Random _random = new Random();

        public event Action<GameRoom> OnRoomClosed;

        public GameRoom(ClientConnection p1, ClientConnection p2)
        {
            _player1 = p1;
            _player2 = p2;
            p1.CurrentRoom = this;
            p2.CurrentRoom = this;

            // 设置玩家角色（左/右）
            // 可以简单按连接顺序分配：p1左，p2右
            // 也可以让客户端自行选择，这里简单处理
            p1.SendMessage(JsonSerializer.Serialize(new { type = "ASSIGN", side = "left" }));
            p2.SendMessage(JsonSerializer.Serialize(new { type = "ASSIGN", side = "right" }));

            // 注册消息事件
            p1.OnMessageReceived += OnPlayerMessage;
            p2.OnMessageReceived += OnPlayerMessage;
            p1.OnDisconnected += OnPlayerDisconnected;
            p2.OnDisconnected += OnPlayerDisconnected;

            // 初始化游戏
            ResetBall();
        }

        public void Run()
        {
            _isRunning = true;
            _gameLoopThread = new Thread(GameLoop);
            _gameLoopThread.Start();
        }

        private void GameLoop()
        {
            // 固定时间步长（例如每秒30次更新）
            float fixedDeltaTime = 1f / 30f;
            while (_isRunning)
            {
                DateTime start = DateTime.UtcNow;
                DateTime now = DateTime.UtcNow;

                UpdateGame(fixedDeltaTime);
                BroadcastState();

                // 发送 PING
                if ((now - _lastPingTime).TotalSeconds >= ServerConfig.PingInterval)
                {
                    SendPing();
                    _lastPingTime = now;
                }

                // 心跳检查
                if ((now - _lastHeartbeatCheck).TotalSeconds >= ServerConfig.HeartbeatInterval)
                {
                    CheckHeartbeats();
                    _lastHeartbeatCheck = now;
                }

                // 简单的帧率控制
                TimeSpan elapsed = DateTime.UtcNow - start;
                int sleepMs = (int)(fixedDeltaTime * 1000) - (int)elapsed.TotalMilliseconds;
                if (sleepMs > 0)
                    Thread.Sleep(sleepMs);
            }
        }

        private void UpdateGame(float deltaTime)
        {
            lock (_stateLock)
            {
                // 移动球
                _ballX += _ballVx * deltaTime;
                _ballY += _ballVy * deltaTime;

                // 碰撞上下边界
                if (_ballY > ServerConfig.TopBound)
                {
                    _ballY = ServerConfig.TopBound;
                    _ballVy = -_ballVy;
                }
                else if (_ballY < ServerConfig.BottomBound)
                {
                    _ballY = ServerConfig.BottomBound;
                    _ballVy = -_ballVy;
                }

                // 碰撞挡板（左）
                if (_ballX < ServerConfig.Paddle1RightBound && _ballX > ServerConfig.Paddle1LeftBound && _ballY > _paddle1Y - ServerConfig.PaddleHalfHeight && _ballY < _paddle1Y + ServerConfig.PaddleHalfHeight && _ballVx < 0)
                {
                    // 反弹，并调整角度
                    float hitPos = (_ballY - _paddle1Y) / ServerConfig.PaddleHalfHeight; // -1..1
                    _ballVx = ServerConfig.BallSpeed;
                    _ballVy = hitPos * ServerConfig.BallSpeed; // 根据击中点改变y速度
                    _ballX = ServerConfig.Paddle1RightBound; // 防止卡在挡板内
                }
                // 碰撞挡板（右）
                else if (_ballX > ServerConfig.Paddle2LeftBound && _ballX < ServerConfig.Paddle2RightBound && _ballY > _paddle2Y - ServerConfig.PaddleHalfHeight && _ballY < _paddle2Y + ServerConfig.PaddleHalfHeight && _ballVx > 0)
                {
                    float hitPos = (_ballY - _paddle2Y) / ServerConfig.PaddleHalfHeight;
                    _ballVx = -ServerConfig.BallSpeed;
                    _ballVy = hitPos * ServerConfig.BallSpeed;
                    _ballX = ServerConfig.Paddle2LeftBound;
                }

                // 检查得分
                if (_ballX < ServerConfig.LeftBound)
                {
                    _score2++; // 右玩家得分
                    ResetBall();
                }
                else if (_ballX > ServerConfig.RightBound)
                {
                    _score1++; // 左玩家得分
                    ResetBall();
                }

                // 限制速度大小（防止异常）
                float speed = (float)Math.Sqrt(_ballVx * _ballVx + _ballVy * _ballVy);
                if (speed > ServerConfig.BallSpeed * 1.5f)
                {
                    _ballVx = _ballVx / speed * ServerConfig.BallSpeed;
                    _ballVy = _ballVy / speed * ServerConfig.BallSpeed;
                }
            }
        }

        private void ResetBall()
        {
            // 随机方向发球
            float xDir = _random.Next(0, 2) == 0 ? -1 : 1;
            float yDir = (float)(_random.NextDouble() * 2 - 1);
            Vector2 dir = new Vector2(xDir, yDir).normalized;
            _ballX = 0;
            _ballY = 0;
            _ballVx = dir.x * ServerConfig.BallSpeed;
            _ballVy = dir.y * ServerConfig.BallSpeed;
        }

        private void BroadcastState()
        {
            lock (_stateLock)
            {
                var state = new StateMessage
                {
                    Ball = new BallData { X = _ballX, Y = _ballY, Vx = _ballVx, Vy = _ballVy },
                    Paddle1Y = _paddle1Y,
                    Paddle2Y = _paddle2Y,
                    Score = new int[] { _score1, _score2 }
                };
                string json = JsonSerializer.Serialize(state);
                _player1.SendMessage(json);
                _player2.SendMessage(json);
            }
        }

        private void OnPlayerMessage(ClientConnection sender, string message)
        {
            // 解析消息
            try
            {
                var baseMsg = JsonSerializer.Deserialize<BaseMessage>(message);
                if (baseMsg.Type == "MOVE")
                {
                    var moveMsg = JsonSerializer.Deserialize<MoveMessage>(message);
                    lock (_stateLock)
                    {
                        // 根据玩家身份更新对应挡板位置
                        if (sender == _player1)
                        {
                            _paddle1Y = moveMsg.Y;
                        }
                        else if (sender == _player2)
                        {
                            _paddle2Y = moveMsg.Y;
                        }
                    }
                }
                // 可以处理其他消息类型
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error parsing message: {ex.Message}");
            }
        }

        private void OnPlayerDisconnected(ClientConnection client)
        {
            // 通知另一个玩家，并关闭房间
            var other = client == _player1 ? _player2 : _player1;
            other?.SendMessage(JsonSerializer.Serialize(new { type = "OPPONENT_DISCONNECTED" }));
            Stop();
        }

        private void SendPing()
        {
            string pingMsg = "{\"type\":\"PING\"}";
            _player1.SendMessage(pingMsg);
            _player2.SendMessage(pingMsg);
        }

        private void CheckHeartbeats()
        {
            if ((DateTime.UtcNow - _player1.LastHeartbeat).TotalSeconds > ServerConfig.HeartbeatTimeout)
            {
                Console.WriteLine($"Player {_player1.PlayerId} heartbeat timeout, disconnecting.");
                _player1.Disconnect();
            }
            if ((DateTime.UtcNow - _player2.LastHeartbeat).TotalSeconds > ServerConfig.HeartbeatTimeout)
            {
                Console.WriteLine($"Player {_player2.PlayerId} heartbeat timeout, disconnecting.");
                _player2.Disconnect();
            }
        }

        public void Stop()
        {
            if (!_isRunning) return;
            _isRunning = false;
            _player1.OnMessageReceived -= OnPlayerMessage;
            _player2.OnMessageReceived -= OnPlayerMessage;
            _player1.OnDisconnected -= OnPlayerDisconnected;
            _player2.OnDisconnected -= OnPlayerDisconnected;
            _player1.Disconnect();
            _player2.Disconnect();

            // 触发房间关闭事件
            OnRoomClosed?.Invoke(this);
        }
    }

    // 简单的Vector2辅助结构
    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public Vector2 normalized
        {
            get
            {
                float len = (float)Math.Sqrt(x * x + y * y);
                if (len == 0) return new Vector2(0, 0);
                return new Vector2(x / len, y / len);
            }
        }
    }
}