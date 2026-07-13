using System.Collections;
using UnityEngine;

/// <summary>
/// Shelled walker. Stomp it and it withdraws into a shell; touch the resting
/// shell and it rockets off, killing anything it hits - including you, and
/// including itself if it comes back off a wall while you're standing there.
/// Stomp a sliding shell to stop it again.
/// </summary>
public class Shellback : EnemyBase
{
    public enum Mode { Walking, Shell, Sliding }

    [Header("Sprites")]
    public Sprite[] walkFrames;
    public Sprite shellSprite;
    public Sprite[] shellSpinFrames;

    [Header("Shell")]
    public float slideSpeed = 11f;
    public float wakeUpAfter = 6f;      // a resting shell eventually revives

    public Mode mode = Mode.Walking;

    float shellTimer;
    float kickGrace;                    // stops the kick re-triggering on the same touch

    // Collider shapes: the shell is squatter than the standing walker.
    static readonly Vector2 WalkSize = new(0.7f, 1.45f);
    static readonly Vector2 WalkOffset = new(0f, 0.72f);
    static readonly Vector2 ShellSize = new(0.8f, 0.8f);
    static readonly Vector2 ShellOffset = new(0f, 0.4f);

    protected override void Awake()
    {
        base.Awake();
        speed = 1.9f;
        stompScore = 100;
        ApplyMode();
    }

    protected override void OnWake()
    {
        if (mode == Mode.Walking && anim != null && walkFrames != null && walkFrames.Length > 0)
            anim.Play(walkFrames, 5f);
    }

    protected override void Step(float dt)
    {
        kickGrace -= dt;

        switch (mode)
        {
            case Mode.Walking:
                vel.x = speed * facing;
                if (WallAhead() || (turnAtLedges && grounded && !GroundAhead())) Turn();
                break;

            case Mode.Shell:
                vel.x = 0f;
                shellTimer += dt;
                if (shellTimer > wakeUpAfter) Revive();
                else if (shellTimer > wakeUpAfter - 1.5f && sr != null)
                    sr.enabled = Mathf.Repeat(shellTimer, 0.16f) > 0.08f;   // about to wake
                break;

            case Mode.Sliding:
                vel.x = slideSpeed * facing;
                if (WallAhead()) { Turn(); Sfx.Play(Sfx.Clip.Bump, 0.4f); }
                break;
        }
    }

    protected override void OnStomped(PlayerController player)
    {
        player.StompBounce();

        switch (mode)
        {
            case Mode.Walking:
                GameManager.I.AddScore(stompScore, transform.position);
                Sfx.Play(Sfx.Clip.Stomp);
                EnterShell();
                break;

            case Mode.Sliding:
                Sfx.Play(Sfx.Clip.Stomp);
                mode = Mode.Shell;
                shellTimer = 0f;
                ApplyMode();
                break;

            case Mode.Shell:
                // Stomping a resting shell kicks it out from under you.
                Kick(player.transform.position.x < transform.position.x ? 1 : -1);
                break;
        }
    }

    /// <summary>
    /// Side-on contact. A resting shell gets kicked away; anything else - a
    /// walking Shellback or a shell already sliding - hurts.
    /// </summary>
    protected override void OnPlayerSideContact(PlayerController player)
    {
        if (mode == Mode.Shell && kickGrace <= 0f)
            Kick(player.transform.position.x < transform.position.x ? 1 : -1);
        else
            player.Hit();
    }

    public void Kick(int dir)
    {
        facing = dir;
        mode = Mode.Sliding;
        shellTimer = 0f;
        kickGrace = 0.2f;
        if (sr != null) sr.enabled = true;
        ApplyMode();
        Sfx.Play(Sfx.Clip.Kick);
        CameraRig.Shake(0.04f);
    }

    void EnterShell()
    {
        mode = Mode.Shell;
        shellTimer = 0f;
        kickGrace = 0.25f;
        ApplyMode();
    }

    void Revive()
    {
        mode = Mode.Walking;
        shellTimer = 0f;
        if (sr != null) sr.enabled = true;
        ApplyMode();
    }

    void ApplyMode()
    {
        bool shell = mode != Mode.Walking;
        box.size = shell ? ShellSize : WalkSize;
        box.offset = shell ? ShellOffset : WalkOffset;

        if (anim == null) return;
        switch (mode)
        {
            case Mode.Walking:
                if (walkFrames != null && walkFrames.Length > 0) anim.Play(walkFrames, 5f);
                break;
            case Mode.Shell:
                anim.Still(shellSprite);
                break;
            case Mode.Sliding:
                if (shellSpinFrames != null && shellSpinFrames.Length > 0) anim.Play(shellSpinFrames, 18f);
                break;
        }
    }

    // A sliding shell mows down other enemies.
    protected override void OnEnemyContact(EnemyBase other)
    {
        if (other == null || other.IsDying) return;

        if (mode == Mode.Sliding)
        {
            GameManager.I.AddScore(200, other.transform.position);
            other.Die(DeathKind.Flipped);
            Sfx.Play(Sfx.Clip.Kick, 0.6f);
        }
        else if (mode == Mode.Walking)
        {
            Turn();
        }
    }
}
