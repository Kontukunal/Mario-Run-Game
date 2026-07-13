using UnityEngine;

/// <summary>
/// Pipe plant. Rises, snaps, retreats. Can't be stomped - only burned - and it
/// politely stays down while the player is standing right on top of its pipe.
/// </summary>
public class Piranha : EnemyBase
{
    [Header("Sprites")]
    public Sprite[] biteFrames;

    [Header("Motion")]
    public float riseHeight = 1.6f;
    public float riseSpeed = 2.4f;
    public float upDwell = 1.8f;
    public float downDwell = 1.2f;
    public float playerNearRadius = 1.6f;

    enum Phase { Down, Rising, Up, Falling }

    Phase phase = Phase.Down;
    float timer;
    Vector3 basePos;      // fully retracted (inside the pipe)
    Vector3 topPos;
    Transform player;

    protected override void Awake()
    {
        base.Awake();
        stompScore = 200;
        gravity = 0f;                                  // it's on a stalk, not falling
        rb.bodyType = RigidbodyType2D.Kinematic;
        basePos = transform.position;
        topPos = basePos + Vector3.up * riseHeight;
        transform.position = basePos;
        wakeDistance = 16f;
    }

    protected override void Start()
    {
        base.Start();
        var p = FindFirstObjectByType<PlayerController>();
        if (p != null) player = p.transform;
        if (anim != null && biteFrames != null && biteFrames.Length > 0)
            anim.Play(biteFrames, 4f);
    }

    protected override bool CanBeStomped => false;   // those are teeth

    protected override void FixedUpdate()
    {
        if (dying || !Awakened()) return;

        float dt = Time.fixedDeltaTime;
        timer += dt;

        switch (phase)
        {
            case Phase.Down:
                if (timer >= downDwell && !PlayerOverhead())
                {
                    phase = Phase.Rising;
                    timer = 0f;
                }
                break;

            case Phase.Rising:
                transform.position = Vector3.MoveTowards(transform.position, topPos, riseSpeed * dt);
                if (Vector3.Distance(transform.position, topPos) < 0.01f) { phase = Phase.Up; timer = 0f; }
                break;

            case Phase.Up:
                if (timer >= upDwell) { phase = Phase.Falling; timer = 0f; }
                break;

            case Phase.Falling:
                transform.position = Vector3.MoveTowards(transform.position, basePos, riseSpeed * dt);
                if (Vector3.Distance(transform.position, basePos) < 0.01f) { phase = Phase.Down; timer = 0f; }
                break;
        }
    }

    bool Awakened()
    {
        if (awake_) return true;
        var cam = Camera.main;
        if (cam == null) return false;
        if (Mathf.Abs(transform.position.x - cam.transform.position.x) > wakeDistance) return false;
        awake_ = true;
        return true;
    }

    /// <summary>Standing on the pipe mouth keeps it from emerging into you.</summary>
    bool PlayerOverhead()
    {
        if (player == null) return false;
        return Mathf.Abs(player.position.x - basePos.x) < playerNearRadius
               && player.position.y > basePos.y - 0.5f;
    }
}
