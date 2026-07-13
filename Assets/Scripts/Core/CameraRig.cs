using UnityEngine;

/// <summary>
/// Follows the player, never scrolls backwards, and clamps to the level bounds.
/// Also owns screen shake so block bumps and stomps have some weight.
/// </summary>
public class CameraRig : MonoBehaviour
{
    public Transform target;
    public float minX = 0f;
    public float maxX = 200f;
    public float groundY = 0f;

    [Header("Follow")]
    public float lookAhead = 1.6f;
    public float smooth = 0.10f;
    public float yOffset = 2.2f;

    Camera cam;
    float furthestX;      // the camera never backtracks
    float velX, velY;
    Vector2 shake;
    float shakeAmount;

    public static CameraRig I { get; private set; }

    void Awake()
    {
        I = this;
        cam = GetComponent<Camera>();
    }

    void Start()
    {
        if (target == null)
        {
            var p = FindFirstObjectByType<PlayerController>();
            if (p != null) target = p.transform;
        }
        if (target != null)
        {
            furthestX = target.position.x;
            transform.position = Desired(instant: true);
        }
    }

    void LateUpdate()
    {
        if (target == null) return;

        Vector3 want = Desired(instant: false);
        Vector3 pos = transform.position;
        pos.x = Mathf.SmoothDamp(pos.x, want.x, ref velX, smooth);
        pos.y = Mathf.SmoothDamp(pos.y, want.y, ref velY, smooth * 2.2f);

        if (shakeAmount > 0.0001f)
        {
            shakeAmount = Mathf.MoveTowards(shakeAmount, 0f, Time.deltaTime * 1.4f);
            shake = Random.insideUnitCircle * shakeAmount;
            pos.x += shake.x;
            pos.y += shake.y;
        }

        transform.position = pos;
    }

    Vector3 Desired(bool instant)
    {
        float half = cam.orthographicSize * cam.aspect;

        float ahead = target.position.x;
        var pc = target.GetComponent<PlayerController>();
        if (pc != null) ahead += Mathf.Clamp(pc.Velocity.x, -1f, 1f) * lookAhead;

        furthestX = Mathf.Max(furthestX, ahead);
        float x = Mathf.Clamp(furthestX, minX + half, Mathf.Max(minX + half, maxX - half));

        // Only track upward once the player is meaningfully above the floor,
        // so ordinary jumps don't bob the whole screen.
        float ty = target.position.y;
        float y = ty > groundY + 3.5f ? ty + yOffset - 3.5f : groundY + yOffset;

        return new Vector3(x, y, instant ? -10f : transform.position.z);
    }

    public static void Shake(float amount = 0.12f)
    {
        if (I != null) I.shakeAmount = Mathf.Max(I.shakeAmount, amount);
    }
}
