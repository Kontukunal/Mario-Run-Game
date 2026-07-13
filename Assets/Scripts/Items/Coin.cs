using UnityEngine;

/// <summary>Free-standing spinning coin. Trigger, collected on touch.</summary>
[RequireComponent(typeof(BoxCollider2D))]
public class Coin : MonoBehaviour
{
    public Sprite[] spinFrames;

    void Start()
    {
        var anim = GetComponentInChildren<SpriteAnimator>();
        if (anim != null && spinFrames != null && spinFrames.Length > 0)
        {
            anim.Play(spinFrames, 9f);
            // Desync the spin so a row of coins doesn't pulse in lockstep.
            anim.SpeedScale = Random.Range(0.9f, 1.15f);
        }
        GetComponent<BoxCollider2D>().isTrigger = true;
    }

    void OnTriggerEnter2D(Collider2D c)
    {
        if (c.GetComponent<PlayerController>() == null) return;
        GameManager.I.AddCoin(transform.position);
        FloatingScore.Spawn(transform.position, "200");
        Destroy(gameObject);
    }
}
