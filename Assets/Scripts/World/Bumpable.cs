using System.Collections;
using UnityEngine;

/// <summary>Anything the player can headbutt from below.</summary>
public abstract class Bumpable : MonoBehaviour
{
    protected bool spent;
    Vector3 restPos;
    Coroutine nudge;

    protected virtual void Awake() => restPos = transform.position;

    public abstract void Bump(PlayerController player);

    /// <summary>The little upward knock every struck block does.</summary>
    protected void Nudge()
    {
        if (nudge != null) StopCoroutine(nudge);
        nudge = StartCoroutine(NudgeRoutine());
    }

    IEnumerator NudgeRoutine()
    {
        const float height = 0.32f;
        const float dur = 0.16f;

        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / dur;
            float y = Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI) * height;   // up and back down
            transform.position = restPos + Vector3.up * y;
            yield return null;
        }
        transform.position = restPos;
        nudge = null;
    }

    /// <summary>Enemies standing on a struck block get flipped.</summary>
    protected void FlipEnemiesAbove()
    {
        var hits = Physics2D.OverlapBoxAll(
            transform.position + Vector3.up * 0.75f,
            new Vector2(0.9f, 0.5f), 0f, Layers.EnemyMask);

        foreach (var h in hits)
        {
            var e = h.GetComponentInParent<EnemyBase>();
            if (e != null && !e.IsDying)
            {
                GameManager.I.AddScore(100, e.transform.position);
                e.Die(EnemyBase.DeathKind.Flipped);
            }
        }
    }
}
