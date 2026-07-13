using UnityEngine;

/// <summary>
/// Molten floor in the castle. Kills on contact - a Star won't save you, which
/// is the whole point of the castle being scary.
/// </summary>
[RequireComponent(typeof(BoxCollider2D))]
public class Lava : MonoBehaviour
{
    public Sprite[] frames;

    void Start()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;

        var anim = GetComponent<SpriteAnimator>();
        if (anim != null && frames != null && frames.Length > 0)
        {
            anim.Play(frames, 5f);
            // Desync neighbours so a lava lake churns instead of pulsing as one.
            anim.SpeedScale = Random.Range(0.8f, 1.25f);
        }
    }

    void OnTriggerEnter2D(Collider2D c) => Touch(c);
    void OnTriggerStay2D(Collider2D c) => Touch(c);

    void Touch(Collider2D c)
    {
        var player = c.GetComponent<PlayerController>();
        if (player != null && !player.IsDead)
        {
            player.Kill(instant: true);
            return;
        }

        var enemy = c.GetComponentInParent<EnemyBase>();
        if (enemy != null && !enemy.IsDying) enemy.Die(EnemyBase.DeathKind.Flipped);
    }
}
