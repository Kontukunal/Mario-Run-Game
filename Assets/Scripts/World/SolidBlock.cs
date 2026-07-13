using UnityEngine;

/// <summary>Plain solid block that just thuds. Nothing inside.</summary>
public class SolidBlock : Bumpable
{
    public override void Bump(PlayerController player)
    {
        Sfx.Play(Sfx.Clip.Bump, 0.5f);
        FlipEnemiesAbove();
    }
}
