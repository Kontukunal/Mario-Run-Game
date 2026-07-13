using UnityEngine;

/// <summary>Anything that falls in here dies. Pits, and the world floor.</summary>
public class KillZone : MonoBehaviour
{
    void Reset()
    {
        var c = GetComponent<BoxCollider2D>();
        if (c != null) c.isTrigger = true;
    }

    void OnTriggerEnter2D(Collider2D c)
    {
        var player = c.GetComponent<PlayerController>();
        if (player != null) { player.Kill(instant: true); return; }

        // Enemies and items that fall out just get cleaned up.
        //
        // Destroy the ACTOR, never transform.root: enemies are parented under
        // Level/Actors, so root is the whole level. Destroying that deletes the
        // terrain out from under the player and reads as "an enemy fell and I lost".
        var enemy = c.GetComponentInParent<EnemyBase>();
        if (enemy != null) { Destroy(enemy.gameObject); return; }

        var item = c.GetComponentInParent<PowerUp>();
        if (item != null) Destroy(item.gameObject);
    }
}
