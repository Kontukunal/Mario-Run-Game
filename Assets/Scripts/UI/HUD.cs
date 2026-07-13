using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Score / coins / world / time readout, the "WORLD 1-2" card shown on entering
/// a level, and the Game Over screen. Built entirely from code by GameBuilder,
/// so there's no prefab to fall out of sync with the scripts.
/// </summary>
public class HUD : MonoBehaviour
{
    [Header("Readout")]
    public Text scoreText;
    public Text coinText;
    public Text worldText;
    public Text timeText;
    public Text livesText;
    public Text bannerText;

    [Header("Level intro card")]
    public GameObject introPanel;
    public Text introTitle;
    public Text introSub;

    [Header("Game over")]
    public GameObject gameOverPanel;
    public Text gameOverTitle;
    public Text gameOverHint;

    bool gameOverShown;

    void Awake()
    {
        // Set at runtime, not by the builder: a static assigned in the editor
        // doesn't survive the jump into play mode.
        FloatingScore.Font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    void Start()
    {
        if (gameOverPanel != null) gameOverPanel.SetActive(false);

        if (GameManager.I != null)
        {
            GameManager.I.Changed += Refresh;
            Refresh();
            StartCoroutine(IntroCard());
        }
    }

    void OnDestroy()
    {
        if (GameManager.I != null) GameManager.I.Changed -= Refresh;
    }

    /// <summary>Black card reading "WORLD 1-2" while the level holds still.</summary>
    IEnumerator IntroCard()
    {
        var g = GameManager.I;
        if (introPanel == null) yield break;

        g.TimeFrozen = true;
        var player = FindFirstObjectByType<PlayerController>();
        if (player != null) player.LockControl(true);

        introPanel.SetActive(true);
        if (introTitle != null) introTitle.text = $"WORLD {g.World}-{g.Level}";
        if (introSub != null) introSub.text = $"×  {Mathf.Max(0, g.Lives)}";

        yield return new WaitForSeconds(1.9f);

        introPanel.SetActive(false);
        g.TimeFrozen = false;
        if (player != null) player.LockControl(false);
    }

    void Update()
    {
        var g = GameManager.I;
        if (g == null || !g.IsGameOver) return;

        if (!gameOverShown)
        {
            gameOverShown = true;
            if (gameOverPanel != null) gameOverPanel.SetActive(true);
            if (gameOverTitle != null) gameOverTitle.text = "GAME OVER";
            if (gameOverHint != null)
                gameOverHint.text = $"FINAL SCORE  {g.Score:D6}\n\n" +
                                    "SPACE - TRY AGAIN\nESC - TITLE SCREEN";
        }

        var kb = Keyboard.current;
        var gp = Gamepad.current;

        bool retry = (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
                     || (gp != null && gp.buttonSouth.wasPressedThisFrame);
        bool title = (kb != null && kb.escapeKey.wasPressedThisFrame)
                     || (gp != null && gp.startButton.wasPressedThisFrame);

        if (retry) g.Retry();
        else if (title) g.QuitToTitle();
    }

    void Refresh()
    {
        var g = GameManager.I;
        if (g == null) return;

        if (scoreText != null) scoreText.text = $"SCORE\n{g.Score:D6}";
        if (coinText != null) coinText.text = $"COINS\n×{g.Coins:D2}";
        if (worldText != null) worldText.text = $"WORLD\n{g.World}-{g.Level}";
        if (timeText != null) timeText.text = $"TIME\n{Mathf.CeilToInt(g.levelTime):D3}";
        if (livesText != null) livesText.text = $"LIVES\n×{Mathf.Max(0, g.Lives)}";

        if (bannerText != null)
        {
            bannerText.enabled = g.LevelComplete;
            if (g.LevelComplete) bannerText.text = "COURSE CLEAR!";
        }
    }
}
