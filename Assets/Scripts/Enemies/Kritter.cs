using UnityEngine;

/// <summary>Plodding stomper. Walks, turns at walls, flattens when jumped on.</summary>
public class Kritter : EnemyBase
{
    public Sprite[] walkFrames;
    public Sprite squashedSprite;

    protected override void Awake()
    {
        base.Awake();
        speed = 2.2f;
        stompScore = 100;
    }

    protected override void OnWake()
    {
        if (anim != null && walkFrames != null && walkFrames.Length > 0)
            anim.Play(walkFrames, 6f);
    }

    protected override void OnSquashVisual()
    {
        if (anim != null) anim.Still(squashedSprite);
    }
}
