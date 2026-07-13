using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Super-Mario-Bros-flavoured platforming: separate walk/run top speeds, a hard
/// skid state when you reverse at speed, momentum you keep in the air, a jump
/// whose height scales with both run speed and how long you hold the button,
/// plus coyote time and jump buffering.
///
/// Gravity is integrated by hand (Physics2D.gravity is zeroed) so ascent and
/// descent can use different rates - that asymmetry is what makes the jump feel
/// right, and it's not expressible with a single gravityScale.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
public class PlayerController : MonoBehaviour
{
    public enum Power { Small, Big, Fire }

    [Header("Run / walk")]
    public float walkMaxSpeed = 5.6f;
    public float runMaxSpeed = 9.2f;
    public float walkAccel = 34f;
    public float runAccel = 42f;
    public float groundFriction = 36f;
    public float skidDecel = 78f;
    public float airAccel = 24f;
    public float airFriction = 3f;

    [Header("Jump")]
    public float jumpVelocity = 17.6f;
    public float jumpSpeedBonus = 3.2f;      // extra launch when running flat out
    public float gravity = -62f;
    public float holdGravityScale = 0.45f;   // while rising with jump held
    public float releaseGravityScale = 2.4f; // cutting the jump short
    public float fallGravityScale = 1.25f;
    public float maxFallSpeed = -24f;
    public float coyoteTime = 0.09f;
    public float jumpBuffer = 0.11f;
    public float stompBounce = 13f;
    public float stompBounceHeld = 17f;

    [Header("State")]
    public Power power = Power.Small;

    /// <summary>
    /// Falling below this kills. Checked explicitly rather than leaning on the
    /// KillZone trigger: at terminal velocity the player crosses a thin trigger
    /// in a couple of physics steps, and any hiccup there means falling forever
    /// instead of dying. The trigger still exists to clean up enemies and items.
    /// </summary>
    public float deathPlaneY = -3f;

    [Header("Sprites (assigned by the builder)")]
    public Sprite[] smallIdle, smallWalk, smallJump, smallSkid, smallDead;
    public Sprite[] bigIdle, bigWalk, bigJump, bigSkid, bigDuck;
    public Sprite[] fireIdle, fireWalk, fireJump, fireSkid, fireDuck;
    public GameObject fireballPrefab;

    // --- runtime -----------------------------------------------------------
    Rigidbody2D rb;
    BoxCollider2D box;
    SpriteRenderer sr;
    SpriteAnimator anim;

    Vector2 vel;
    float coyote, buffered;
    bool grounded, wasGrounded;
    bool jumpHeld, jumpConsumed;
    int facing = 1;
    bool ducking;
    bool dead;
    bool starPower;
    float starTimer;
    float invulnTimer;      // post-hit mercy window
    bool controlLocked;     // flagpole / pipe cutscenes

    public Vector2 Velocity => vel;
    public bool IsBig => power != Power.Small;
    public bool IsStar => starPower;
    public bool IsDead => dead;
    public bool IsInvulnerable => invulnTimer > 0f || starPower;
    public BoxCollider2D Box => box;
    public int Facing => facing;

    // Collider shapes per form. 1 unit == 1 tile; the sprite pivot is at the feet.
    static readonly Vector2 SmallSize = new(0.68f, 0.92f);
    static readonly Vector2 SmallOffset = new(0f, 0.46f);
    static readonly Vector2 BigSize = new(0.72f, 1.84f);
    static readonly Vector2 BigOffset = new(0f, 0.92f);
    static readonly Vector2 DuckSize = new(0.72f, 1.0f);
    static readonly Vector2 DuckOffset = new(0f, 0.5f);

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        box = GetComponent<BoxCollider2D>();
        sr = GetComponentInChildren<SpriteRenderer>();
        anim = GetComponentInChildren<SpriteAnimator>();

        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;

        ApplyForm();
    }

    // ================================================================= input
    void Update()
    {
        if (dead || controlLocked) { ReadNothing(); Animate(0f); return; }

        float h = 0f;
        bool run = false, jumpPressed = false, down = false;

        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) h -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) h += 1f;
            down = kb.sKey.isPressed || kb.downArrowKey.isPressed;
            run = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed || kb.xKey.isPressed;
            jumpHeld = kb.spaceKey.isPressed || kb.zKey.isPressed || kb.upArrowKey.isPressed || kb.wKey.isPressed;
            jumpPressed = kb.spaceKey.wasPressedThisFrame || kb.zKey.wasPressedThisFrame
                          || kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame;
            if ((kb.leftShiftKey.wasPressedThisFrame || kb.xKey.wasPressedThisFrame) && power == Power.Fire)
                ShootFireball();
        }

        var gp = Gamepad.current;
        if (gp != null)
        {
            float gx = gp.leftStick.x.ReadValue() + gp.dpad.x.ReadValue();
            if (Mathf.Abs(gx) > 0.2f) h += gx;
            down |= gp.leftStick.y.ReadValue() < -0.5f || gp.dpad.down.isPressed;
            run |= gp.buttonWest.isPressed;
            jumpHeld |= gp.buttonSouth.isPressed;
            jumpPressed |= gp.buttonSouth.wasPressedThisFrame;
            if (gp.buttonWest.wasPressedThisFrame && power == Power.Fire) ShootFireball();
        }

        inputX = Mathf.Clamp(h, -1f, 1f);
        running = run;
        wantDuck = down && IsBig && grounded;

        if (jumpPressed) buffered = jumpBuffer;
        else buffered -= Time.deltaTime;

        if (!jumpHeld) jumpConsumed = false;

        if (starTimer > 0f)
        {
            starTimer -= Time.deltaTime;
            if (starTimer <= 0f) { starPower = false; sr.color = Color.white; }
        }
        if (invulnTimer > 0f) invulnTimer -= Time.deltaTime;

        Tint();
        Animate(inputX);
    }

    void ReadNothing()
    {
        inputX = 0f;
        running = false;
        wantDuck = false;
        jumpHeld = false;
    }

    float inputX;
    bool running, wantDuck;

    // ================================================================ physics
    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        vel = rb.linearVelocity;

        if (!dead && transform.position.y < deathPlaneY)
        {
            Kill(instant: true);
            return;
        }

        wasGrounded = grounded;
        grounded = GroundCheck();

        if (grounded && !wasGrounded && vel.y <= 0.1f) Land();
        if (grounded) coyote = coyoteTime;
        else coyote -= dt;

        if (dead || controlLocked)
        {
            vel.y += gravity * dt;
            vel.y = Mathf.Max(vel.y, maxFallSpeed);
            if (dead) vel.x = 0f;
            rb.linearVelocity = vel;
            return;
        }

        Horizontal(dt);
        Vertical(dt);

        rb.linearVelocity = vel;

        if (ducking != wantDuck) SetDucking(wantDuck);
    }

    void Horizontal(float dt)
    {
        // Ducking pins you in place (classic behaviour); air control still applies.
        float ix = ducking && grounded ? 0f : inputX;

        if (Mathf.Abs(ix) > 0.01f)
        {
            facing = ix > 0f ? 1 : -1;

            float max = running ? runMaxSpeed : walkMaxSpeed;
            float target = ix * max;

            bool reversing = Mathf.Abs(vel.x) > 0.6f && Mathf.Sign(ix) != Mathf.Sign(vel.x);
            skidding = grounded && reversing;

            float a = skidding ? skidDecel
                    : grounded ? (running ? runAccel : walkAccel)
                    : airAccel;

            // Above the walk cap with run released, bleed down instead of snapping.
            if (!running && Mathf.Abs(vel.x) > walkMaxSpeed && !reversing)
                vel.x = Mathf.MoveTowards(vel.x, target, groundFriction * 0.5f * dt);
            else
                vel.x = Mathf.MoveTowards(vel.x, target, a * dt);
        }
        else
        {
            skidding = false;
            vel.x = Mathf.MoveTowards(vel.x, 0f, (grounded ? groundFriction : airFriction) * dt);
        }
    }

    bool skidding;

    void Vertical(float dt)
    {
        // Jump: buffered press + (grounded or coyote) and the button was released
        // since the last jump, so holding it doesn't auto-bounce.
        if (buffered > 0f && coyote > 0f && !jumpConsumed)
        {
            float bonus = Mathf.InverseLerp(0f, runMaxSpeed, Mathf.Abs(vel.x)) * jumpSpeedBonus;
            vel.y = jumpVelocity + bonus;
            buffered = 0f;
            coyote = 0f;
            jumpConsumed = true;
            grounded = false;
            Sfx.Play(IsBig ? Sfx.Clip.JumpBig : Sfx.Clip.Jump, 0.7f);
        }

        float g = gravity;
        if (vel.y > 0.01f) g *= jumpHeld ? holdGravityScale : releaseGravityScale;
        else g *= fallGravityScale;

        vel.y += g * dt;
        vel.y = Mathf.Max(vel.y, maxFallSpeed);

        if (vel.y > 0.01f) CeilingCheck();
    }

    bool GroundCheck()
    {
        Bounds b = box.bounds;
        var size = new Vector2(b.size.x * 0.90f, 0.10f);
        var centre = new Vector2(b.center.x, b.min.y - 0.03f);
        var hit = Physics2D.OverlapBox(centre, size, 0f, Layers.GroundMask);
        // Only counts as ground while actually descending onto it.
        return hit != null && vel.y <= 0.05f;
    }

    void CeilingCheck()
    {
        Bounds b = box.bounds;
        // Narrow probe: a wide one clips blocks the player is only brushing past.
        var size = new Vector2(b.size.x * 0.45f, 0.10f);
        var centre = new Vector2(b.center.x, b.max.y + 0.05f);

        var hits = Physics2D.OverlapBoxAll(centre, size, 0f, Layers.GroundMask);
        if (hits.Length == 0) return;

        // Bump whichever block sits closest to the player's centre.
        Bumpable best = null;
        float bestDx = float.MaxValue;
        foreach (var h in hits)
        {
            var bump = h.GetComponent<Bumpable>();
            if (bump == null) continue;
            float dx = Mathf.Abs(h.bounds.center.x - b.center.x);
            if (dx < bestDx) { bestDx = dx; best = bump; }
        }

        vel.y = Mathf.Min(vel.y, 0f);   // head hits stop the rise dead
        if (best != null) best.Bump(this);
        else Sfx.Play(Sfx.Clip.Bump, 0.5f);
    }

    void Land()
    {
        jumpConsumed = jumpHeld;   // must release before jumping again
    }

    // ================================================================== forms
    void ApplyForm()
    {
        if (ducking) { box.size = DuckSize; box.offset = DuckOffset; }
        else if (IsBig) { box.size = BigSize; box.offset = BigOffset; }
        else { box.size = SmallSize; box.offset = SmallOffset; }
    }

    void SetDucking(bool value)
    {
        // Don't stand up into a ceiling.
        if (!value && ducking && IsBig)
        {
            Bounds b = box.bounds;
            var size = new Vector2(BigSize.x * 0.9f, BigSize.y - DuckSize.y - 0.05f);
            var centre = new Vector2(b.center.x, transform.position.y + DuckSize.y + size.y * 0.5f + 0.02f);
            if (Physics2D.OverlapBox(centre, size, 0f, Layers.GroundMask) != null) return;
        }
        ducking = value;
        ApplyForm();
    }

    public void Grow()
    {
        if (power != Power.Small) { GameManager.I.AddScore(1000, transform.position); return; }
        power = Power.Big;
        ApplyForm();
        Sfx.Play(Sfx.Clip.PowerUp);
        StartCoroutine(FormFlash());
    }

    public void GiveFire()
    {
        if (power == Power.Fire) { GameManager.I.AddScore(1000, transform.position); return; }
        power = Power.Fire;
        ApplyForm();
        Sfx.Play(Sfx.Clip.PowerUp);
        StartCoroutine(FormFlash());
    }

    public void GiveStar()
    {
        starPower = true;
        starTimer = 11f;
        Sfx.Play(Sfx.Clip.PowerUp);
    }

    IEnumerator FormFlash()
    {
        // Brief freeze-frame on transformation, like the original.
        controlLocked = true;
        float t = 0f;
        while (t < 0.5f)
        {
            t += Time.deltaTime;
            sr.enabled = Mathf.Repeat(t, 0.08f) > 0.04f;
            yield return null;
        }
        sr.enabled = true;
        controlLocked = false;
    }

    // ================================================================= damage
    /// <summary>Enemy contact. Shrinks Fire/Big down one step, kills Small.</summary>
    public void Hit()
    {
        if (dead || IsInvulnerable || controlLocked) return;

        if (power == Power.Small)
        {
            Kill();
            return;
        }

        power = Power.Small;
        ducking = false;
        ApplyForm();
        invulnTimer = 1.6f;
        Sfx.Play(Sfx.Clip.Shrink);
        StartCoroutine(HitFlash());
    }

    IEnumerator HitFlash()
    {
        while (invulnTimer > 0f)
        {
            sr.enabled = Mathf.Repeat(invulnTimer, 0.12f) > 0.06f;
            yield return null;
        }
        sr.enabled = true;
    }

    public void Kill(bool instant = false)
    {
        if (dead) return;
        dead = true;

        StopAllCoroutines();
        sr.enabled = true;
        sr.color = Color.white;

        // Drop out of the world: no more collisions, one last hop.
        gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");
        box.enabled = false;
        rb.linearVelocity = Vector2.zero;
        if (!instant) rb.linearVelocity = new Vector2(0f, 14f);

        anim.Still(smallDead != null && smallDead.Length > 0 ? smallDead[0] : null);
        sr.sortingOrder = 100;

        Sfx.Play(Sfx.Clip.Die);
        GameManager.I.TimeFrozen = true;
        GameManager.I.PlayerDied();
    }

    /// <summary>Bounce off a stomped enemy. Higher if the jump button is down.</summary>
    public void StompBounce()
    {
        vel.y = jumpHeld ? stompBounceHeld : stompBounce;
        rb.linearVelocity = vel;
        jumpConsumed = true;
        CameraRig.Shake(0.05f);
    }

    public void LockControl(bool locked) => controlLocked = locked;

    // ============================================================== fireballs
    float fireCooldown;

    void ShootFireball()
    {
        if (fireballPrefab == null || dead || controlLocked) return;
        if (Time.time < fireCooldown) return;
        fireCooldown = Time.time + 0.28f;

        Vector3 at = transform.position + new Vector3(facing * 0.5f, IsBig ? 1.1f : 0.55f, 0f);
        var go = Instantiate(fireballPrefab, at, Quaternion.identity);
        go.GetComponent<Fireball>().Launch(facing);
        Sfx.Play(Sfx.Clip.Fireball, 0.6f);
    }

    // ============================================================== presentation
    void Tint()
    {
        if (!starPower) return;
        // Cycle hue fast while invincible.
        float h = Mathf.Repeat(Time.time * 6f, 1f);
        sr.color = Color.HSVToRGB(h, 0.55f, 1f);
    }

    void Animate(float ix)
    {
        if (anim == null) return;

        sr.flipX = facing < 0;

        Sprite[] idle = power switch { Power.Fire => fireIdle, Power.Big => bigIdle, _ => smallIdle };
        Sprite[] walk = power switch { Power.Fire => fireWalk, Power.Big => bigWalk, _ => smallWalk };
        Sprite[] jump = power switch { Power.Fire => fireJump, Power.Big => bigJump, _ => smallJump };
        Sprite[] skid = power switch { Power.Fire => fireSkid, Power.Big => bigSkid, _ => smallSkid };
        Sprite[] duck = power switch { Power.Fire => fireDuck, Power.Big => bigDuck, _ => null };

        if (dead) return;

        if (ducking && duck != null) { anim.Play(duck, 1f, false); return; }
        if (!grounded) { anim.Play(jump, 1f, false); return; }
        if (skidding) { anim.Play(skid, 1f, false); return; }

        if (Mathf.Abs(vel.x) > 0.15f)
        {
            anim.Play(walk, 10f);
            // Cycle speeds up with the run, so the legs match the ground.
            anim.SpeedScale = Mathf.Lerp(0.55f, 2.1f, Mathf.Abs(vel.x) / runMaxSpeed);
        }
        else
        {
            anim.Play(idle, 1f, false);
            anim.SpeedScale = 1f;
        }
    }
}
