namespace PongServer
{
    public static class ServerConfig
    {
        public const int Port = 7777;
        public const int MaxPlayers = 2;
        public const float PaddleSpeed = 10f;
        public const float BallSpeed = 16f;
        public const float PaddleHalfHeight = 2.5f;     // 挡板高度5/2
        public const float Paddle1LeftBound = -8.5f;    //左挡板左边界
        public const float Paddle1RightBound = -7.5f;   //左挡板右边界
        public const float Paddle2LeftBound = 7.5f;     //右挡板左边界
        public const float Paddle2RightBound = 8.5f;    //右挡板右边界
        public const float TopBound = 8f;               // 上边界
        public const float BottomBound = -8f;           //下边界
        public const float LeftBound = -12f;            // 左墙（得分区域）
        public const float RightBound = 12f;            // 右墙
        public const float HeartbeatInterval = 5f;     // 检查间隔
        public const float HeartbeatTimeout = 30f;     // 超时阈值
        public const float PingInterval = 10f;         //发送PING间隔
    }
}