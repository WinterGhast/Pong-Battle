using UnityEngine;

public class BallController : MonoBehaviour
{
    private float smoothTime = GameConfig.smoothTime;

    private Vector3 targetPosition;

    void Start()
    {

    }

    void Update()
    {
        transform.position = Vector3.Lerp(transform.position, targetPosition, smoothTime);
    }

    public void SetPosition(Vector3 pos)
    {
        targetPosition = pos;
    }
}