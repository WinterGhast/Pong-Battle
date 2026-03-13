using UnityEngine;

public static class GameConfig
{
    public const float smoothTime = 1.0f;
    public const bool localControl = true; // 是否允许本地控制挡板
    public const string defaultIP = "127.0.0.1";
    public const int defaultPort = 7777;
    public const float speed = 10f; //挡板速度
    public const KeyCode upKey = KeyCode.W; //挡板上移键
    public const KeyCode downKey = KeyCode.S; //挡板下移键
}
