using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class GameManager : MonoBehaviour
{
    public TMP_Text scoreText;
    public BallController ball; // 引用球的脚本
    public PaddleController leftPaddle; // 引用左挡板
    public PaddleController rightPaddle; // 引用右挡板

    private bool localControl = GameConfig.localControl; // 是否允许本地控制挡板

    private int leftScore = 0;
    private int rightScore = 0;
    private string mySide; // "left" 或 "right"

    void Start()
    {
        // 初始UI
        UpdateScoreUI();
    }

    public void AssignSide(string side)
    {
        mySide = side;
        Debug.Log("I am " + side);

        // 根据身份禁用对方挡板的本地控制
        if (side == "left")
        {
            leftPaddle.SetLocalControl(localControl);
            rightPaddle.SetLocalControl(false);
        }
        else
        {
            leftPaddle.SetLocalControl(false);
            rightPaddle.SetLocalControl(localControl);
        }
    }

    public void UpdateGameState(StateMessage state)
    {
        // 更新球的位置
        if (ball != null)
        {
            ball.SetPosition(new Vector3(state.ball.x, state.ball.y, 0));
        }

        // 更新挡板位置
        if (mySide == "left")
        {
            if (!localControl)
            {
                leftPaddle.SetPositionY(state.paddle1Y);
            }
            rightPaddle.SetPositionY(state.paddle2Y);
        }
        else
        {
            if (!localControl)
            {
                rightPaddle.SetPositionY(state.paddle2Y);
            }
            leftPaddle.SetPositionY(state.paddle1Y);
        }

        // 更新比分
        leftScore = state.score[0];
        rightScore = state.score[1];
        UpdateScoreUI();
    }

    void UpdateScoreUI()
    {
        if (scoreText != null)
            scoreText.text = leftScore + " : " + rightScore;
    }
}