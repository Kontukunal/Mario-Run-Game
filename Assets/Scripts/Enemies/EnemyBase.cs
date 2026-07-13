using System.Collections;
using UnityEngine;

/// <summary>
/// Shared enemy behaviour: patrol until you hit a wall, turn around, fall off
/// ledges, and resolve player contact into either a stomp or a hit.
///
/// Enemies stay asleep until the camera is near them, which is what keeps a
/// long level from having fifty things walking into walls off-screen.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
public abstract class EnemyBase : MonoBehaviour
{
    [Header("Patrol")]
    public float speed = 2.2f;
    public int facing = -1;
    public float gravity = -46f;
    public float maxFall = -20f;

    /// <summary>Turn around at a ledge rather than walking off into a pit.</summary>
    public bool turnAtLedges = true;

    [Header("Activation")]
    public float wakeDistance = 14f;

    [Header("Scoring")]
    public int stompScore = 100;

    protected Rigidbody2D rb;
    protected BoxCollider2D box;
    protected SpriteRenderer sr;
    protected SpriteAnimator anim;

    protected Vector2 vel;
    protected bool grounded;
    protected bool awake_;
    protected bool dying;

    Transform cam;

    protected virtual void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        box = GetComponent<BoxCollider2D>();
        sr = GetComponentInChildren<SpriteRenderer>();
        anim = GetComponentInChildren<SpriteAnimator>();

        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
    }

    protected virtual void Start()
    {
        cam = Camera.main != null ? Camera.main.transform : null;
    }

    protected virtual void FixedUpdate()
    {
        if (dying) return;

        if (!awake_)
        {
            if (cam == null || Mathf.Abs(transform.position.x - cam.position.x) > wakeDistance) return;
            awake_ = true;
            OnWake();
        }

        float dt = Time.fixedDeltaTime;
        vel = rb.linearVelocity;

        grounded = Physics2D.OverlapBox(
            new Vector2(box.bounds.center.x, box.bounds.min.y - 0.03f),
            new Vector2(box.bounds.size.x * 0.85f, 0.1f), 0f, Layers.GroundMask) != null;

        Step(dt);

        vel.y += gravity * dt;
        vel.y = Mathf.Max(vel.y, maxFall);
        rb.linearVelocity = vel;

        // Fell out of the world.
        if (transform.position.y < -8f) Destroy(gameObject);
    }

    protected virtual void OnWake() { }

    /// <summary>
    /// Per-tick movement: walk forward, turn at walls, and (unless
    /// turnAtLedges is off) turn at the edge of the ground instead of
    /// stepping into a pit.
    /// </summary>
    protected virtual void Step(float dt)
    {
        vel.x = speed * facing;
        if (WallAhead() || (turnAtLedges && grounded && !GroundAhead())) Turn();
    }

    protected bool WallAhead()
    {
        Bounds b = box.bounds;
        var origin = new Vector2(facing > 0 ? b.max.x + 0.02f : b.min.x - 0.02f, b.center.y);
        var size = new Vector2(0.06f, b.size.y * 0.8f);
        return Physics2D.OverlapBox(origin, size, 0f, Layers.GroundMask) != null;
    }

    /// <summary>Is there floor just past the leading foot?</summary>
    protected bool GroundAhead()
    {
        Bounds b = box.bounds;
        var probe = new Vector2(facing > 0 ? b.max.x + 0.12f : b.min.x - 0.12f, b.min.y - 0.15f);
        return Physics2D.OverlapCircle(probe, 0.10f, Layers.GroundMask) != null;
    }

    protected void Turn()
    {
        facing = -facing;
        if (sr != null) sr.flipX = facing > 0;
    }

    // ============================================================== collisions
    // These four are the only Unity message receivers. Subclasses customise
    // behaviour by overriding OnStomped / OnPlayerSideContact / OnEnemyContact -
    // NOT by declaring their own OnCollisionEnter2D, which would hide these and
    // silently disable stomping.
    //
    // Both solid and trigger contacts are handled: walkers are solid so they can
    // be landed on, while things like the Piranha are triggers you pass through.
    void OnCollisionEnter2D(Collision2D c) => Contact(c.gameObject);
    void OnCollisionStay2D(Collision2D c) => Contact(c.gameObject);
    void OnTriggerEnter2D(Collider2D c) => Contact(c.gameObject);
    void OnTriggerStay2D(Collider2D c) => Contact(c.gameObject);

    void Contact(GameObject other)
    {
        if (dying) return;

        if (other.layer == LayerMask.NameToLayer(Layers.Enemy))
        {
            OnEnemyContact(other.GetComponent<EnemyBase>());
            return;
        }

        var player = other.GetComponent<PlayerController>();
        if (player == null || player.IsDead) return;

        if (player.IsStar)
        {
            GameManager.I.AddScore(stompScore, transform.position);
            Die(DeathKind.Flipped);
            return;
        }

        // Stomp test on geometry, not contact normals: the player's feet must be
        // at or above our head and they must be on the way down. Normals lie on
        // corner contacts and produce phantom stomps.
        bool fromAbove = player.Box.bounds.min.y >= box.bounds.max.y - 0.28f;
        bool descending = player.Velocity.y <= 0.5f;

        if (fromAbove && descending && CanBeStomped) OnStomped(player);
        else OnPlayerSideContact(player);
    }

    protected virtual bool CanBeStomped => true;

    protected virtual void OnStomped(PlayerController player)
    {
        player.StompBounce();
        GameManager.I.AddScore(stompScore, transform.position);
        Sfx.Play(Sfx.Clip.Stomp);
        Die(DeathKind.Squashed);
    }

    /// <summary>Contact that isn't a stomp. Default: the player takes the hit.</summary>
    protected virtual void OnPlayerSideContact(PlayerController player) => player.Hit();

    protected virtual void OnEnemyContact(EnemyBase other)
    {
        if (other != null && !other.dying) Turn();
    }

    public bool IsDying => dying;

    // ================================================================== death
    public enum DeathKind { Squashed, Flipped, Burned }

    public virtual void Die(DeathKind kind)
    {
        if (dying) return;
        dying = true;

        if (kind == DeathKind.Squashed)
        {
            StartCoroutine(SquashRoutine());
        }
        else
        {
            // Knocked over: flip upside-down and tumble off-screen.
            box.enabled = false;
            rb.linearVelocity = new Vector2(0f, 12f);
            rb.gravityScale = 0f;
            sr.flipY = true;
            sr.sortingOrder -= 1;
            StartCoroutine(TumbleRoutine());
        }
    }

    /// <summary>Killed by a fireball.</summary>
    public void Burn()
    {
        GameManager.I.AddScore(stompScore, transform.position);
        Die(DeathKind.Flipped);
    }

    IEnumerator SquashRoutine()
    {
        vel = Vector2.zero;
        rb.linearVelocity = Vector2.zero;
        rb.bodyType = RigidbodyType2D.Kinematic;
        box.enabled = false;
        OnSquashVisual();
        yield return new WaitForSeconds(0.5f);
        Destroy(gameObject);
    }

    IEnumerator TumbleRoutine()
    {
        float t = 0f;
        while (t < 3f && transform.position.y > -8f)
        {
            t += Time.deltaTime;
            rb.linearVelocity += new Vector2(0f, gravity * Time.deltaTime);
            yield return null;
        }
        Destroy(gameObject);
    }

    protected virtual void OnSquashVisual() { }
}
