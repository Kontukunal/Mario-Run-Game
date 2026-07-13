using System.Collections;
using UnityEngine;

/// <summary>
/// The coin that pops out of a struck block: arcs up, spins, disappears.
/// Purely cosmetic - the block has already banked the score.
/// </summary>
public class CoinPop : MonoBehaviour
{
    public static void Spawn(Vector3 at, Sprite[] frames)
    {
        var go = new GameObject("CoinPop");
        go.transform.position = at;

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sortingLayerName = "Foreground";
        sr.sortingOrder = 20;
        if (frames != null && frames.Length > 0) sr.sprite = frames[0];

        var anim = go.AddComponent<SpriteAnimator>();
        anim.Play(frames, 22f);

        var pop = go.AddComponent<CoinPop>();
        pop.StartCoroutine(pop.Arc());
    }

    IEnumerator Arc()
    {
        float vy = 13f;
        float t = 0f;
        while (t < 0.62f)
        {
            t += Time.deltaTime;
            vy += -46f * Time.deltaTime;
            transform.position += Vector3.up * vy * Time.deltaTime;
            yield return null;
        }
        Destroy(gameObject);
    }
}
