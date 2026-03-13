using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public class MenuManager : MonoBehaviour
{
    public TMP_InputField ipInput;
    public TMP_InputField portInput;
    public TMP_Text statusText;

    private string defaultIP = GameConfig.defaultIP;
    private int defaultPort = GameConfig.defaultPort;

    public void OnConnectButton()
    {
        string ip = ipInput.text;
        if (string.IsNullOrEmpty(ip))
            ip = defaultIP;

        int port = defaultPort;
        if (!string.IsNullOrEmpty(portInput.text))
            int.TryParse(portInput.text, out port);

        // 保存服务器信息到 PlayerPrefs
        PlayerPrefs.SetString("ServerIP", ip);
        PlayerPrefs.SetInt("ServerPort", port);
        PlayerPrefs.Save();

        // 加载游戏场景
        SceneManager.LoadScene("Game");
    }
}