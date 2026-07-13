using System.Collections;
using UnityEngine;

/// <summary>
/// End-of-level flagpole. Grabbing it locks input, slides the player down,
/// drops the flag, walks them into the castle, and hands off to the GameManager.
/// Score scales with how high up the pole you caught it.
/// </summary>
public class Flagpole : MonoBehaviour
{
    public Transform flag;
    public Transform poleBottom;
    public Transform poleTop;
    public Transform castleDoor;

    public float slideSpeed = 5.5f;
    public float walkSpeed = 3.2f;

    bool taken;

    void Reset()
    {
        var c = GetComponent<BoxCollider2D>();
        if (c != null) c.isTrigger = true;
    }

    void OnTriggerEnter2D(Collider2D c)
    {
        if (taken) return;
        var player = c.GetComponent<PlayerController>();
        if (player == null || player.IsDead) return;

        taken = true;
        StartCoroutine(Sequence(player));
    }

    IEnumerator Sequence(PlayerController player)
    {
        GameManager.I.TimeFrozen = true;
        player.LockControl(true);
        Sfx.Play(Sfx.Clip.Flagpole);

        var rb = player.GetComponent<Rigidbody2D>();
        rb.linearVelocity = Vector2.zero;
        rb.bodyType = RigidbodyType2D.Kinematic;

        float topY = poleTop.position.y;
        float botY = poleBottom.position.y;

        // Higher grab = more points.
        float t01 = Mathf.InverseLerp(botY, topY, player.transform.position.y);
        int[] tiers = { 100, 400, 800, 2000, 5000 };
        int award = tiers[Mathf.Clamp(Mathf.FloorToInt(t01 * tiers.Length), 0, tiers.Length - 1)];
        GameManager.I.AddScore(award, player.transform.position + Vector3.up);

        // Snap onto the pole.
        var p = player.transform.position;
        p.x = transform.position.x - 0.12f;
        player.transform.position = p;

        // Slide down, flag follows.
        float flagStartY = flag != null ? flag.position.y : topY;
        while (player.transform.position.y > botY + 0.02f)
        {
            player.transform.position = Vector3.MoveTowards(
                player.transform.position, new Vector3(p.x, botY, p.z), slideSpeed * Time.deltaTime);

            if (flag != null)
            {
                float f = Mathf.InverseLerp(topY, botY, player.transform.position.y);
                var fp = flag.position;
                fp.y = Mathf.Lerp(flagStartY, botY + 0.6f, f);
                flag.position = fp;
            }
            yield return null;
        }

        yield return new WaitForSeconds(0.35f);

        // Hop to the far side of the pole and walk into the castle.
        var sr = player.GetComponentInChildren<SpriteRenderer>();
        if (sr != null) sr.flipX = false;
        player.transform.position += new Vector3(0.7f, 0f, 0f);

        float doorX = castleDoor != null ? castleDoor.position.x : transform.position.x + 8f;
        while (player.transform.position.x < doorX)
        {
            player.transform.position += Vector3.right * walkSpeed * Time.deltaTime;
            yield return null;
        }

        if (sr != null) sr.enabled = false;   // through the door
        GameManager.I.CompleteLevel();
    }
}
