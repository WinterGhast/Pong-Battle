using System;
using UnityEngine;

public class PaddleController : MonoBehaviour
{
    public NetworkManager net;

    private float speed = GameConfig.speed;
    private KeyCode upKey = GameConfig.upKey;
    private KeyCode downKey = GameConfig.downKey;

    private Rigidbody2D rb;
    private bool localControl = false; // 默认禁用本地控制
    private float moveInput = 0f;

    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
    }

    void Update()
    {
        if (localControl)
        {
            moveInput = 0;
            if (Input.GetKey(upKey)) moveInput = 1;
            if (Input.GetKey(downKey)) moveInput = -1;
        }
    }

    void FixedUpdate()
    {
        if (localControl && moveInput != 0)
        {
            Vector2 newPos = rb.position + Vector2.up * moveInput * speed * Time.fixedDeltaTime;
            newPos.y = Mathf.Clamp(newPos.y, -8f, 8f);
            rb.MovePosition(newPos);
            SendMoveMessage(newPos.y);
        }
    }

    void SendMoveMessage(float y)
    {
        if (net != null)
        {
            MoveMessage msg = new MoveMessage();
            msg.type = "MOVE";
            msg.y = y;
            // 注意：服务器需要playerId来识别玩家，但这里我们没有在消息中携带ID
            // 服务器通过socket连接区分玩家，所以可以省略playerId，或者从服务器分配后保存。
            // 简单起见，我们发送不带playerId的MOVE消息，服务器根据连接确定身份。
            // 但服务器代码期望有playerId字段，我们可以忽略，或者修改服务器代码不再依赖playerId。
            // 这里我们发送包含y的JSON。
            string json = JsonUtility.ToJson(msg);
            net.SendNetworkMessage(json);
        }
    }

    public void SetLocalControl(bool enabled)
    {
        localControl = enabled;
    }

    public void SetPositionY(float y)
    {
        // 由网络更新挡板位置
        Vector2 pos = rb.position;
        pos.y = y;
        rb.MovePosition(pos);
    }
}

[Serializable]
public class MoveMessage
{
    public string type = "MOVE";
    public float y;
}