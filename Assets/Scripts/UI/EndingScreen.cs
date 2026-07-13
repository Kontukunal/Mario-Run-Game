using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>You beat 1-4. Shows the final tally and lets you go again.</summary>
public class EndingScreen : MonoBehaviour
{
    public Text titleText;
    public Text scoreText;
    public Text promptText;

    float t;

    void Start()
    {
        if (titleText != null) titleText.text = "THANK YOU!\nYOUR QUEST IS OVER.";

        if (scoreText != null)
            scoreText.text = $"FINAL SCORE\n{Progress.Score:D6}\n\n" +
                             $"COINS  ×{Progress.Coins:D2}\n" +
                             $"LIVES LEFT  ×{Mathf.Max(0, Progress.Lives)}";

        Sfx.Play(Sfx.Clip.OneUp);
    }

    void Update()
    {
        t += Time.deltaTime;

        if (titleText != null)
        {
            // Slow rainbow cycle on the headline - it's a victory screen.
            titleText.color = Color.HSVToRGB(Mathf.Repeat(t * 0.25f, 1f), 0.45f, 1f);
        }

        if (promptText != null)
            promptText.enabled = Mathf.Repeat(t, 1.0f) > 0.35f;

        var kb = Keyboard.current;
        var gp = Gamepad.current;

        bool go = (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
                  || (gp != null && (gp.buttonSouth.wasPressedThisFrame || gp.startButton.wasPressedThisFrame));

        if (go)
        {
            Progress.Reset();
            SceneManager.LoadScene(GameManager.TitleScene);
        }
    }
}
