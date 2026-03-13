using System.Text.Json.Serialization;

namespace PongServer
{
    public class BaseMessage
    {
        [JsonPropertyName("type")]
        public string Type { get; set; }
    }

    public class MoveMessage : BaseMessage
    {
        [JsonPropertyName("y")]
        public float Y { get; set; } // 挡板的目标Y坐标（游戏世界坐标）
    }

    public class StateMessage : BaseMessage
    {
        public StateMessage()
        {
            Type = "STATE";
        }

        [JsonPropertyName("ball")]
        public BallData Ball { get; set; }

        [JsonPropertyName("paddle1Y")]
        public float Paddle1Y { get; set; }

        [JsonPropertyName("paddle2Y")]
        public float Paddle2Y { get; set; }

        [JsonPropertyName("score")]
        public int[] Score { get; set; } = new int[2];
    }

    public class BallData
    {
        [JsonPropertyName("x")]
        public float X { get; set; }
        [JsonPropertyName("y")]
        public float Y { get; set; }
        [JsonPropertyName("vx")]
        public float Vx { get; set; }
        [JsonPropertyName("vy")]
        public float Vy { get; set; }
    }

    // 其他消息类型可以根据需要添加
}