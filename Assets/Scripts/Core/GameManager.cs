using System;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Layer names + the collision matrix the game relies on.</summary>
public static class Layers
{
    public const string Ground = "Ground";
    public const string Player = "Player";
    public const string Enemy = "Enemy";
    public const string Item = "Item";
    public const string Fireball = "Fireball";

    public static int GroundMask => LayerMask.GetMask(Ground);
    public static int EnemyMask => LayerMask.GetMask(Enemy);
    public static int PlayerMask => LayerMask.GetMask(Player);

    /// <summary>
    /// Applied in code rather than the project's physics matrix so the rules
    /// travel with the scripts and can't be silently unset in the inspector.
    /// </summary>
    public static void ApplyCollisionMatrix()
    {
        int player = LayerMask.NameToLayer(Player);
        int enemy = LayerMask.NameToLayer(Enemy);
        int item = LayerMask.NameToLayer(Item);
        int fire = LayerMask.NameToLayer(Fireball);

        Physics2D.IgnoreLayerCollision(item, enemy, true);
        Physics2D.IgnoreLayerCollision(item, item, true);
        Physics2D.IgnoreLayerCollision(fire, player, true);
        Physics2D.IgnoreLayerCollision(fire, item, true);
        Physics2D.IgnoreLayerCollision(fire, fire, true);
        Physics2D.IgnoreLayerCollision(player, player, true);
    }
}

/// <summary>
/// Run state that has to outlive a scene reload. The GameManager instance is
/// rebuilt every time the level restarts, so lives/score live here instead.
/// </summary>
public static class Progress
{
    public const int StartingLives = 3;

    public static int Lives = StartingLives;
    public static int Score;
    public static int Coins;

    public static void Reset()
    {
        Lives = StartingLives;
        Score = 0;
        Coins = 0;
    }

    /// <summary>
    /// Statics survive entering play mode in the editor (there's no fresh domain
    /// unless "Reload Domain" is on), so last session's score would carry into
    /// the next one. This runs once per play session, before any scene loads -
    /// which is exactly the granularity we want: reset per run, but persist
    /// across the LoadScene we do on death.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay() => Reset();
}

/// <summary>Score, coins, lives, timer, and the death/respawn flow.</summary>
public class GameManager : MonoBehaviour
{
    public static GameManager I { get; private set; }

    public const string TitleScene = "Title";
    public const string EndingScene = "Ending";
    public const string FirstLevel = "Level1-1";

    [Header("Level")]
    public float levelTime = 400f;
    public int World = 1;
    public int Level = 1;

    /// <summary>Scene to load on clearing this level. Empty = last level, go to the ending.</summary>
    public string nextScene = "";

    public int Lives => Progress.Lives;
    public int Score => Progress.Score;
    public int Coins => Progress.Coins;

    public bool LevelComplete { get; private set; }
    public bool IsGameOver { get; private set; }
    public bool TimeFrozen { get; set; }

    public event Action Changed;

    float timeAccumulator;

    void Awake()
    {
        if (I != null && I != this) { Destroy(gameObject); return; }
        I = this;
        Layers.ApplyCollisionMatrix();
        // Enemies/items step on a fixed budget; the player integrates its own
        // gravity, so global gravity stays off.
        Physics2D.gravity = Vector2.zero;
    }

    void Update()
    {
        if (LevelComplete || TimeFrozen || levelTime <= 0f) return;

        // The classic clock ticks faster than wall time (~2.5 units/sec).
        timeAccumulator += Time.deltaTime * 2.5f;
        if (timeAccumulator >= 1f)
        {
            int ticks = Mathf.FloorToInt(timeAccumulator);
            timeAccumulator -= ticks;
            levelTime = Mathf.Max(0f, levelTime - ticks);
            Changed?.Invoke();

            if (levelTime <= 0f)
            {
                var p = FindFirstObjectByType<PlayerController>();
                if (p != null) p.Kill(instant: true);
            }
        }
    }

    public void AddScore(int amount, Vector3 at, bool showPopup = true)
    {
        Progress.Score += amount;
        if (showPopup) FloatingScore.Spawn(at, amount.ToString());
        Changed?.Invoke();
    }

    public void AddCoin(Vector3 at)
    {
        Progress.Coins++;
        Progress.Score += 200;
        if (Progress.Coins >= 100) { Progress.Coins -= 100; AddLife(at); }
        Changed?.Invoke();
        Sfx.Play(Sfx.Clip.Coin);
    }

    public void AddLife(Vector3 at)
    {
        Progress.Lives++;
        FloatingScore.Spawn(at, "1UP");
        Changed?.Invoke();
        Sfx.Play(Sfx.Clip.OneUp);
    }

    public void CompleteLevel()
    {
        if (LevelComplete) return;
        LevelComplete = true;
        Changed?.Invoke();
        StartCoroutine(FinishRoutine());
    }

    System.Collections.IEnumerator FinishRoutine()
    {
        // Remaining time converts to score.
        yield return new WaitForSeconds(1.5f);
        while (levelTime > 0f)
        {
            levelTime = Mathf.Max(0f, levelTime - 4f);
            Progress.Score += 200;
            Changed?.Invoke();
            Sfx.Play(Sfx.Clip.Coin, 0.4f);
            yield return new WaitForSeconds(0.02f);
        }
        yield return new WaitForSeconds(2.5f);

        // On to the next level, or the ending if this was the last one.
        SceneManager.LoadScene(string.IsNullOrEmpty(nextScene) ? EndingScene : nextScene);
    }

    public void PlayerDied()
    {
        Progress.Lives--;
        Changed?.Invoke();
        StartCoroutine(DeathRoutine());
    }

    System.Collections.IEnumerator DeathRoutine()
    {
        yield return new WaitForSeconds(3f);

        if (Progress.Lives > 0)
        {
            // Retry the level. Score and coins carry; the level resets.
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            yield break;
        }

        // Out of lives: hand over to the Game Over screen and wait for the
        // player rather than yanking them straight back to the start.
        IsGameOver = true;
        TimeFrozen = true;
        Changed?.Invoke();
    }

    /// <summary>Game Over -> start a brand new run from the first level.</summary>
    public void Retry()
    {
        Progress.Reset();
        SceneManager.LoadScene(FirstLevel);
    }

    public void QuitToTitle()
    {
        Progress.Reset();
        SceneManager.LoadScene(TitleScene);
    }
}
