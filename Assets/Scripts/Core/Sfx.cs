using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Chiptune sound effects synthesised at runtime. No audio assets: every clip
/// is a handful of square/triangle/noise segments rendered into an AudioClip on
/// first use, then cached.
/// </summary>
public static class Sfx
{
    public enum Clip
    {
        Jump, JumpBig, Stomp, Coin, Bump, BreakBlock, PowerUpAppear,
        PowerUp, Fireball, Kick, Die, OneUp, Flagpole, Warp, Shrink
    }

    enum Wave { Square, Triangle, Saw, Noise }

    struct Seg
    {
        public float f0, f1;   // start/end frequency (Hz); a glide when they differ
        public float dur;      // seconds
        public Wave wave;
        public float vol;
        public float duty;     // square only
    }

    const int Rate = 44100;

    static readonly Dictionary<Clip, AudioClip> cache = new();
    static AudioSource source;

    static AudioSource Source
    {
        get
        {
            if (source == null)
            {
                var go = new GameObject("~Sfx");
                Object.DontDestroyOnLoad(go);
                source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
            }
            return source;
        }
    }

    public static void Play(Clip clip, float volume = 1f)
    {
        if (!cache.TryGetValue(clip, out var ac))
        {
            ac = Render(clip);
            cache[clip] = ac;
        }
        if (ac != null) Source.PlayOneShot(ac, Mathf.Clamp01(volume) * 0.5f);
    }

    // ---------------------------------------------------------------- scores

    static Seg S(float f0, float f1, float dur, Wave w = Wave.Square, float vol = 1f, float duty = 0.5f)
        => new Seg { f0 = f0, f1 = f1, dur = dur, wave = w, vol = vol, duty = duty };

    static Seg[] Score(Clip c) => c switch
    {
        Clip.Jump => new[] {
            S(320, 640, 0.09f, Wave.Square, 0.9f, 0.25f),
            S(640, 720, 0.07f, Wave.Square, 0.5f, 0.25f),
        },
        Clip.JumpBig => new[] {
            S(240, 560, 0.12f, Wave.Square, 0.9f, 0.35f),
            S(560, 660, 0.09f, Wave.Square, 0.5f, 0.35f),
        },
        Clip.Stomp => new[] {
            S(700, 180, 0.05f, Wave.Square, 0.9f, 0.5f),
            S(1400, 300, 0.06f, Wave.Noise, 0.35f),
        },
        Clip.Coin => new[] {
            S(988, 988, 0.05f, Wave.Square, 0.8f, 0.5f),   // B5
            S(1319, 1319, 0.30f, Wave.Square, 0.8f, 0.5f), // E6
        },
        Clip.Bump => new[] {
            S(200, 120, 0.06f, Wave.Square, 0.7f, 0.5f),
        },
        Clip.BreakBlock => new[] {
            S(500, 90, 0.10f, Wave.Noise, 0.8f),
            S(280, 60, 0.10f, Wave.Square, 0.5f, 0.5f),
        },
        Clip.PowerUpAppear => new[] {
            S(392, 392, 0.06f, Wave.Triangle, 0.7f),
            S(523, 523, 0.06f, Wave.Triangle, 0.7f),
            S(659, 659, 0.06f, Wave.Triangle, 0.7f),
            S(784, 784, 0.12f, Wave.Triangle, 0.7f),
        },
        Clip.PowerUp => new[] {
            S(392, 392, 0.05f, Wave.Square, 0.8f, 0.5f),
            S(523, 523, 0.05f, Wave.Square, 0.8f, 0.5f),
            S(659, 659, 0.05f, Wave.Square, 0.8f, 0.5f),
            S(784, 784, 0.05f, Wave.Square, 0.8f, 0.5f),
            S(1047, 1047, 0.05f, Wave.Square, 0.8f, 0.5f),
            S(1319, 1319, 0.16f, Wave.Square, 0.8f, 0.5f),
        },
        Clip.Fireball => new[] {
            S(900, 300, 0.08f, Wave.Saw, 0.6f),
        },
        Clip.Kick => new[] {
            S(300, 900, 0.05f, Wave.Square, 0.7f, 0.25f),
            S(900, 200, 0.05f, Wave.Noise, 0.4f),
        },
        Clip.Die => new[] {
            S(494, 494, 0.12f, Wave.Square, 0.8f, 0.5f),
            S(0, 0, 0.10f, Wave.Square, 0f),
            S(392, 392, 0.10f, Wave.Square, 0.8f, 0.5f),
            S(330, 330, 0.10f, Wave.Square, 0.8f, 0.5f),
            S(262, 262, 0.10f, Wave.Square, 0.8f, 0.5f),
            S(220, 110, 0.40f, Wave.Square, 0.8f, 0.5f),
        },
        Clip.OneUp => new[] {
            S(1319, 1319, 0.08f, Wave.Triangle, 0.8f),
            S(1568, 1568, 0.08f, Wave.Triangle, 0.8f),
            S(2093, 2093, 0.08f, Wave.Triangle, 0.8f),
            S(1760, 1760, 0.08f, Wave.Triangle, 0.8f),
            S(1976, 1976, 0.08f, Wave.Triangle, 0.8f),
            S(2637, 2637, 0.20f, Wave.Triangle, 0.8f),
        },
        Clip.Flagpole => new[] {
            S(262, 262, 0.05f, Wave.Triangle, 0.7f),
            S(330, 330, 0.05f, Wave.Triangle, 0.7f),
            S(392, 392, 0.05f, Wave.Triangle, 0.7f),
            S(523, 523, 0.05f, Wave.Triangle, 0.7f),
            S(659, 659, 0.05f, Wave.Triangle, 0.7f),
            S(784, 784, 0.05f, Wave.Triangle, 0.7f),
            S(1047, 1047, 0.20f, Wave.Triangle, 0.7f),
        },
        Clip.Warp => new[] {
            S(600, 120, 0.25f, Wave.Square, 0.6f, 0.25f),
        },
        Clip.Shrink => new[] {
            S(700, 500, 0.06f, Wave.Square, 0.7f, 0.25f),
            S(500, 700, 0.06f, Wave.Square, 0.7f, 0.25f),
            S(700, 400, 0.10f, Wave.Square, 0.7f, 0.25f),
        },
        _ => new[] { S(440, 440, 0.1f) },
    };

    // ---------------------------------------------------------------- synth

    static AudioClip Render(Clip clip)
    {
        Seg[] segs = Score(clip);

        int total = 0;
        foreach (var s in segs) total += Mathf.Max(1, Mathf.RoundToInt(s.dur * Rate));

        var data = new float[total];
        var rng = new System.Random(clip.GetHashCode());

        int write = 0;
        float phase = 0f;

        foreach (var s in segs)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(s.dur * Rate));
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float freq = Mathf.Lerp(s.f0, s.f1, t);

                phase += freq / Rate;
                if (phase > 1f) phase -= Mathf.Floor(phase);

                float v = s.wave switch
                {
                    Wave.Square => phase < s.duty ? 1f : -1f,
                    Wave.Triangle => 4f * Mathf.Abs(phase - 0.5f) - 1f,
                    Wave.Saw => 2f * phase - 1f,
                    Wave.Noise => (float)(rng.NextDouble() * 2.0 - 1.0),
                    _ => 0f,
                };

                // Short attack + decay so segments don't click into each other.
                float env = Mathf.Min(1f, i / (Rate * 0.004f)) * (1f - t * 0.35f);
                data[write++] = v * s.vol * env * 0.35f;
            }
        }

        var ac = AudioClip.Create(clip.ToString(), total, 1, Rate, false);
        ac.SetData(data, 0);
        return ac;
    }
}
