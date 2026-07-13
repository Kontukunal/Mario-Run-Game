using UnityEngine;

/// <summary>
/// Brick. A small player just knocks it; a big one shatters it. Bricks that
/// hide coins behave like a question block until they run dry.
/// </summary>
public class BrickBlock : Bumpable
{
    [Header("Sprites")]
    public Sprite usedSprite;
    public Sprite[] coinSpinFrames;
    public Sprite shardSprite;

    [Header("Contents")]
    public int coinCount = 0;      // 0 = a plain, breakable brick

    SpriteAnimator anim;
    SpriteRenderer sr;
    float coinTimeout;

    protected override void Awake()
    {
        base.Awake();
        anim = GetComponentInChildren<SpriteAnimator>();
        sr = GetComponentInChildren<SpriteRenderer>();
    }

    public override void Bump(PlayerController player)
    {
        if (spent) { Sfx.Play(Sfx.Clip.Bump, 0.5f); return; }

        if (coinCount > 0)
        {
            // Coin brick: dispense, then seal after a short window, as in the original.
            if (coinTimeout == 0f) coinTimeout = Time.time + 4f;

            Nudge();
            FlipEnemiesAbove();
            GameManager.I.AddCoin(transform.position);
            CoinPop.Spawn(transform.position + Vector3.up * 1f, coinSpinFrames);
            FloatingScore.Spawn(transform.position + Vector3.up * 1.4f, "200");

            coinCount--;
            if (coinCount <= 0 || Time.time > coinTimeout) Spend();
            return;
        }

        if (player.IsBig)
        {
            Shatter();
        }
        else
        {
            Nudge();
            FlipEnemiesAbove();
            Sfx.Play(Sfx.Clip.Bump, 0.6f);
        }
    }

    void Spend()
    {
        spent = true;
        if (anim != null) anim.Still(usedSprite);
        else if (sr != null) sr.sprite = usedSprite;
    }

    void Shatter()
    {
        FlipEnemiesAbove();
        GameManager.I.AddScore(50, transform.position, showPopup: false);
        Sfx.Play(Sfx.Clip.BreakBlock);
        CameraRig.Shake(0.09f);

        // Four shards, thrown out in an X.
        for (int i = 0; i < 4; i++)
        {
            var go = new GameObject("Shard");
            go.transform.position = transform.position + new Vector3(
                i % 2 == 0 ? -0.22f : 0.22f, i < 2 ? 0.6f : 0.2f, 0f);

            var ssr = go.AddComponent<SpriteRenderer>();
            ssr.sprite = shardSprite;
            ssr.sortingLayerName = "Foreground";
            ssr.sortingOrder = 15;

            var shard = go.AddComponent<Shard>();
            shard.velocity = new Vector2(i % 2 == 0 ? -3.6f : 3.6f, i < 2 ? 14f : 9f);
        }

        Destroy(gameObject);
    }
}
