using UnityEngine;

/// <summary>Question block. Holds a coin or an item; goes inert once emptied.</summary>
public class QuestionBlock : Bumpable
{
    public enum Content { Coin, Mushroom, FireFlower, Star, OneUp, MultiCoin }

    public Content content = Content.Coin;
    public int multiCoinCount = 5;

    [Header("Sprites")]
    public Sprite[] activeFrames;
    public Sprite usedSprite;
    public Sprite[] coinSpinFrames;

    [Header("Prefabs")]
    public GameObject mushroomPrefab;
    public GameObject fireFlowerPrefab;
    public GameObject starPrefab;
    public GameObject oneUpPrefab;

    SpriteAnimator anim;
    int coinsLeft;

    protected override void Awake()
    {
        base.Awake();
        anim = GetComponentInChildren<SpriteAnimator>();
        coinsLeft = content == Content.MultiCoin ? multiCoinCount : 1;
    }

    void Start()
    {
        if (anim != null && activeFrames != null && activeFrames.Length > 0)
            anim.Play(activeFrames, 3f);
    }

    public override void Bump(PlayerController player)
    {
        if (spent) { Sfx.Play(Sfx.Clip.Bump, 0.5f); return; }

        Nudge();
        FlipEnemiesAbove();

        switch (content)
        {
            case Content.Coin:
            case Content.MultiCoin:
                GiveCoin();
                coinsLeft--;
                if (coinsLeft <= 0) Spend();
                break;

            // A small player gets a mushroom; a big one gets the flower instead.
            case Content.Mushroom:
            case Content.FireFlower:
                Spawn(player.IsBig && fireFlowerPrefab != null ? fireFlowerPrefab : mushroomPrefab);
                Spend();
                break;

            case Content.Star:
                Spawn(starPrefab);
                Spend();
                break;

            case Content.OneUp:
                Spawn(oneUpPrefab);
                Spend();
                break;
        }
    }

    void GiveCoin()
    {
        GameManager.I.AddCoin(transform.position);   // banks the 200 and the sound
        CoinPop.Spawn(transform.position + Vector3.up * 1f, coinSpinFrames);
        FloatingScore.Spawn(transform.position + Vector3.up * 1.4f, "200");
    }

    void Spawn(GameObject prefab)
    {
        if (prefab == null) return;
        var go = Instantiate(prefab, transform.position, Quaternion.identity);
        go.GetComponent<PowerUp>().Emerge(transform.position);
    }

    void Spend()
    {
        spent = true;
        if (anim != null) anim.Still(usedSprite);
    }
}
