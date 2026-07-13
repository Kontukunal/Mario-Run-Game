using System.Collections;
using UnityEngine;

/// <summary>
/// Mushroom / Fire Flower / Star / 1-Up. Emerges slowly from the block that
/// spawned it (non-solid while emerging so it can't be grabbed inside the
/// block), then behaves per kind.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
public class PowerUp : MonoBehaviour
{
    public enum Kind { Mushroom, FireFlower, Star, OneUp }

    public Kind kind = Kind.Mushroom;

    [Header("Motion")]
    public float speed = 3.4f;
    public float gravity = -46f;
    public float maxFall = -18f;
    public float starHopSpeed = 12f;
    public int facing = 1;

    Rigidbody2D rb;
    BoxCollider2D box;
    SpriteRenderer sr;

    Vector2 vel;
    bool emerging = true;
    bool collected;

    /// <summary>Flowers sit still; everything else walks.</summary>
    bool Walks => kind != Kind.FireFlower;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        box = GetComponent<BoxCollider2D>();
        sr = GetComponentInChildren<SpriteRenderer>();

        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.bodyType = RigidbodyType2D.Kinematic;
        box.enabled = false;
    }

    /// <summary>Called by the block. Rises one tile out of it, then goes live.</summary>
    public void Emerge(Vector3 from)
    {
        transform.position = from;
        StartCoroutine(EmergeRoutine(from));
    }

    IEnumerator EmergeRoutine(Vector3 from)
    {
        Sfx.Play(Sfx.Clip.PowerUpAppear);

        // Draw behind the block while sliding out of it.
        int order = sr.sortingOrder;
        sr.sortingOrder = -1;

        Vector3 to = from + Vector3.up * 1f;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / 0.7f;
            transform.position = Vector3.Lerp(from, to, Mathf.Clamp01(t));
            yield return null;
        }

        transform.position = to;
        sr.sortingOrder = order;
        emerging = false;
        box.enabled = true;
        rb.bodyType = RigidbodyType2D.Dynamic;

        if (kind == Kind.Star) vel.y = starHopSpeed;
    }

    void FixedUpdate()
    {
        if (emerging || collected) return;

        float dt = Time.fixedDeltaTime;
        vel = rb.linearVelocity;

        if (Walks)
        {
            vel.x = speed * facing;

            Bounds b = box.bounds;
            var probe = new Vector2(facing > 0 ? b.max.x + 0.03f : b.min.x - 0.03f, b.center.y);
            if (Physics2D.OverlapBox(probe, new Vector2(0.06f, b.size.y * 0.8f), 0f, Layers.GroundMask) != null)
                facing = -facing;

            bool grounded = Physics2D.OverlapBox(
                new Vector2(b.center.x, b.min.y - 0.03f),
                new Vector2(b.size.x * 0.85f, 0.1f), 0f, Layers.GroundMask) != null;

            // Stars bounce their way across the level.
            if (kind == Kind.Star && grounded && vel.y <= 0f) vel.y = starHopSpeed;
        }

        vel.y += gravity * dt;
        vel.y = Mathf.Max(vel.y, maxFall);
        rb.linearVelocity = vel;

        if (transform.position.y < -8f) Destroy(gameObject);
    }

    void OnTriggerEnter2D(Collider2D c) => Touch(c.gameObject);
    void OnCollisionEnter2D(Collision2D c) => Touch(c.gameObject);

    void Touch(GameObject other)
    {
        if (emerging || collected) return;

        var player = other.GetComponent<PlayerController>();
        if (player == null || player.IsDead) return;

        collected = true;

        switch (kind)
        {
            case Kind.Mushroom:
                player.Grow();
                GameManager.I.AddScore(1000, transform.position);
                break;
            case Kind.FireFlower:
                player.GiveFire();
                GameManager.I.AddScore(1000, transform.position);
                break;
            case Kind.Star:
                player.GiveStar();
                GameManager.I.AddScore(1000, transform.position);
                break;
            case Kind.OneUp:
                GameManager.I.AddLife(transform.position);
                break;
        }

        Destroy(gameObject);
    }
}
