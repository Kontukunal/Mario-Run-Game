using System.Collections;
using UnityEngine;

/// <summary>
/// Bounces along the ground, pops on the first enemy or wall it meets.
/// Kinematic + manual sweeping: a dynamic body this small and this fast tunnels
/// through 16px tiles even with continuous detection.
/// </summary>
public class Fireball : MonoBehaviour
{
    public float speed = 12f;
    public float gravity = -46f;
    public float bounceSpeed = 11f;
    public float maxFall = -18f;
    public float life = 4f;

    [Header("Sprites")]
    public Sprite[] spinFrames;
    public Sprite[] burstFrames;

    SpriteRenderer sr;
    SpriteAnimator anim;
    CircleCollider2D circle;

    Vector2 vel;
    int dir = 1;
    bool popped;

    void Awake()
    {
        sr = GetComponentInChildren<SpriteRenderer>();
        anim = GetComponentInChildren<SpriteAnimator>();
        circle = GetComponent<CircleCollider2D>();
    }

    public void Launch(int facing)
    {
        dir = facing;
        vel = new Vector2(speed * dir, -2f);
        if (anim != null && spinFrames != null && spinFrames.Length > 0) anim.Play(spinFrames, 16f);
        Destroy(gameObject, life);
    }

    void FixedUpdate()
    {
        if (popped) return;

        float dt = Time.fixedDeltaTime;
        vel.y = Mathf.Max(vel.y + gravity * dt, maxFall);

        float r = circle.radius;
        Vector2 pos = transform.position;
        Vector2 step = vel * dt;

        // Horizontal sweep: a wall ends the fireball.
        var hx = Physics2D.CircleCast(pos, r, new Vector2(Mathf.Sign(step.x), 0f),
                                      Mathf.Abs(step.x) + 0.02f, Layers.GroundMask);
        if (hx.collider != null) { Pop(); return; }
        pos.x += step.x;

        // Vertical sweep: the floor bounces it.
        var hy = Physics2D.CircleCast(pos, r, new Vector2(0f, Mathf.Sign(step.y)),
                                      Mathf.Abs(step.y) + 0.02f, Layers.GroundMask);
        if (hy.collider != null)
        {
            pos.y = hy.point.y + (step.y < 0f ? r : -r);
            if (step.y < 0f) vel.y = bounceSpeed;   // floor
            else vel.y = 0f;                        // ceiling
        }
        else
        {
            pos.y += step.y;
        }

        transform.position = pos;

        // Enemies: overlap test, since we moved by hand rather than via physics.
        var hit = Physics2D.OverlapCircle(pos, r, Layers.EnemyMask);
        if (hit != null)
        {
            var e = hit.GetComponentInParent<EnemyBase>();
            if (e != null && !e.IsDying)
            {
                e.Burn();
                Pop();
            }
        }
    }

    void Pop()
    {
        if (popped) return;
        popped = true;

        vel = Vector2.zero;
        if (circle != null) circle.enabled = false;

        if (anim != null && burstFrames != null && burstFrames.Length > 0)
            anim.Play(burstFrames, 18f, false);

        StartCoroutine(Vanish());
    }

    IEnumerator Vanish()
    {
        yield return new WaitForSeconds(0.18f);
        Destroy(gameObject);
    }
}
