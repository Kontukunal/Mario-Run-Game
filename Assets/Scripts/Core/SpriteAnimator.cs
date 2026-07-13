using UnityEngine;

/// <summary>
/// Frame-swapping animator. Deliberately not Unity's Animator: clips here are
/// just Sprite arrays the builder can assign, with no controller assets to keep
/// in sync.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class SpriteAnimator : MonoBehaviour
{
    public Sprite[] frames;
    public float fps = 8f;
    public bool loop = true;

    /// <summary>Scales playback with movement speed (0 = animator's own fps).</summary>
    public float SpeedScale { get; set; } = 1f;

    SpriteRenderer cached;
    float t;
    int index;

    // Resolved lazily rather than in Awake: other components (Shellback, Kritter)
    // call Play() from their own Awake, and Unity gives no ordering guarantee
    // between the Awakes on a single GameObject.
    SpriteRenderer Sr => cached != null ? cached : cached = GetComponent<SpriteRenderer>();

    /// <summary>Swap the playing clip. No-op if it's already the current one.</summary>
    public void Play(Sprite[] clip, float clipFps = -1f, bool clipLoop = true)
    {
        if (clip == null || clip.Length == 0 || frames == clip) return;
        frames = clip;
        if (clipFps > 0f) fps = clipFps;
        loop = clipLoop;
        t = 0f;
        index = 0;
        Sr.sprite = frames[0];
    }

    /// <summary>Show one sprite and stop animating.</summary>
    public void Still(Sprite sprite)
    {
        frames = null;
        if (sprite != null) Sr.sprite = sprite;
    }

    void Update()
    {
        if (frames == null || frames.Length < 2) return;

        float rate = fps * SpeedScale;
        if (rate <= 0f) return;

        t += Time.deltaTime * rate;
        while (t >= 1f)
        {
            t -= 1f;
            index++;
            if (index >= frames.Length)
            {
                if (loop) index = 0;
                else { index = frames.Length - 1; frames = null; break; }
            }
        }
        if (frames != null) Sr.sprite = frames[index];
    }
}
