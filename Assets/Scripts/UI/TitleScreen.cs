using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Front-end. Any start button drops you into the first level.</summary>
public class TitleScreen : MonoBehaviour
{
    public Text promptText;
    public Transform heroSprite;

    float t;

    void Start() => Progress.Reset();

    void Update()
    {
        t += Time.deltaTime;

        // Blink the prompt and bob the hero, so the screen isn't dead.
        if (promptText != null)
            promptText.enabled = Mathf.Repeat(t, 1.0f) > 0.35f;

        if (heroSprite != null)
            heroSprite.localPosition = new Vector3(0f, Mathf.Sin(t * 2.4f) * 8f, 0f);

        var kb = Keyboard.current;
        var gp = Gamepad.current;

        bool start = (kb != null && (kb.spaceKey.wasPressedThisFrame
                                     || kb.enterKey.wasPressedThisFrame))
                     || (gp != null && (gp.buttonSouth.wasPressedThisFrame
                                        || gp.startButton.wasPressedThisFrame));

        if (start)
        {
            Sfx.Play(Sfx.Clip.PowerUp);
            SceneManager.LoadScene(GameManager.FirstLevel);
        }
    }
}
