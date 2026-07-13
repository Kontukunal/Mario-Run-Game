using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Builds the entire game from the generated art + the ASCII level map:
/// layers, sprite import settings, materials, prefabs, the level, lighting and
/// post-processing, the HUD, and the scene.
///
/// Everything here is derived - nothing is hand-placed in the editor - so
/// "Mario/Rebuild Game" always reproduces the same result from source.
/// </summary>
public static class GameBuilder
{
    const int PPU = 16;

    const string ArtRoot = "Assets/Art";
    const string PrefabRoot = "Assets/Prefabs";
    const string SceneRoot = "Assets/Scenes";
    const string MatRoot = "Assets/Materials";

    // ------------------------------------------------------------------ levels
    enum Theme { Overworld, Underground, Sky, Castle }

    class LevelDef
    {
        public string Scene;    // scene name (also what nextScene points at)
        public string Map;      // ASCII map under Assets/Levels
        public int World, Level;
        public float Time;
        public string Next;     // "" == last level, go to the ending
        public Theme Theme;
    }

    /// <summary>
    /// The whole game, in order. Add a row + an ASCII map and it ships.
    /// Build order in EditorBuildSettings is Title, these, Ending.
    /// </summary>
    static readonly LevelDef[] Levels =
    {
        new() { Scene = "Level1-1", Map = "1-1", World = 1, Level = 1, Time = 400,
                Next = "Level1-2", Theme = Theme.Overworld },
        new() { Scene = "Level1-2", Map = "1-2", World = 1, Level = 2, Time = 400,
                Next = "Level1-3", Theme = Theme.Underground },
        new() { Scene = "Level1-3", Map = "1-3", World = 1, Level = 3, Time = 300,
                Next = "Level1-4", Theme = Theme.Sky },
        new() { Scene = "Level1-4", Map = "1-4", World = 1, Level = 4, Time = 300,
                Next = "", Theme = Theme.Castle },
    };

    // Per-theme look: tiles, sky, and how the world is lit.
    struct Look
    {
        public string Ground, GroundMid, Brick;
        public Color Background, Light;
        public float LightIntensity;
        public bool Sky;      // gradient + parallax ridge
        public bool Scenery;  // hills, bushes, clouds
    }

    static Look LookOf(Theme t) => t switch
    {
        Theme.Underground => new Look
        {
            Ground = "tile_ground_ug", GroundMid = "tile_ground_mid_ug", Brick = "tile_brick_ug",
            Background = new Color(0.02f, 0.03f, 0.09f),
            Light = new Color(0.62f, 0.76f, 1f), LightIntensity = 0.82f,
            Sky = false, Scenery = false,
        },
        Theme.Castle => new Look
        {
            Ground = "tile_ground_castle", GroundMid = "tile_ground_mid_castle", Brick = "tile_brick_castle",
            Background = new Color(0.06f, 0.03f, 0.05f),
            Light = new Color(1f, 0.72f, 0.55f), LightIntensity = 0.74f,
            Sky = false, Scenery = false,
        },
        Theme.Sky => new Look
        {
            Ground = "tile_ground", GroundMid = "tile_ground_mid", Brick = "tile_brick",
            Background = new Color(0.42f, 0.65f, 0.96f),
            Light = new Color(1f, 0.99f, 0.96f), LightIntensity = 1.0f,
            Sky = true, Scenery = false,
        },
        _ => new Look
        {
            Ground = "tile_ground", GroundMid = "tile_ground_mid", Brick = "tile_brick",
            Background = new Color(0.36f, 0.58f, 0.93f),
            Light = new Color(1f, 0.98f, 0.94f), LightIntensity = 0.92f,
            Sky = true, Scenery = true,
        },
    };

    static Dictionary<string, Sprite> sprites;
    static Material litMat, unlitMat;

    // Sprites whose pivot belongs at the feet rather than the middle.
    static readonly string[] BottomPivot =
    {
        "hero_", "kritter_", "shellback_", "piranha_", "shell_",
        "mushroom", "fireflower", "star", "bush", "hill", "castle",
    };

    [MenuItem("Mario/Rebuild Game %#m")]
    public static void Build()
    {
        try
        {
            EditorUtility.DisplayProgressBar("Building", "Layers + sorting layers", 0.05f);
            EnsureLayers();

            // Without this the editor freezes play mode whenever it loses focus,
            // which makes the game unplayable on a second monitor and impossible
            // to drive from outside.
            PlayerSettings.runInBackground = true;

            EditorUtility.DisplayProgressBar("Building", "Importing sprites", 0.15f);
            ImportSprites();
            LoadSprites();

            EditorUtility.DisplayProgressBar("Building", "Materials", 0.35f);
            BuildMaterials();

            EditorUtility.DisplayProgressBar("Building", "Prefabs", 0.45f);
            var prefabs = BuildPrefabs();

            var scenePaths = new List<string>();

            EditorUtility.DisplayProgressBar("Building", "Title screen", 0.68f);
            scenePaths.Add(BuildTitleScene());

            for (int i = 0; i < Levels.Length; i++)
            {
                var def = Levels[i];
                EditorUtility.DisplayProgressBar("Building",
                    $"Level {def.World}-{def.Level}", 0.70f + 0.06f * i);
                scenePaths.Add(BuildScene(prefabs, def));
            }

            EditorUtility.DisplayProgressBar("Building", "Ending screen", 0.95f);
            scenePaths.Add(BuildEndingScene());

            // Build order: Title, levels in sequence, Ending.
            EditorBuildSettings.scenes = scenePaths
                .Select(p => new EditorBuildSettingsScene(p, true))
                .ToArray();

            EditorSceneManager.OpenScene(SceneRoot + "/Title.unity");

            EditorUtility.ClearProgressBar();
            Debug.Log($"<b>[Mario]</b> Build complete: {Levels.Length} levels + title + ending. " +
                      "Press <b>Play</b>.");
        }
        catch (System.Exception e)
        {
            EditorUtility.ClearProgressBar();
            Debug.LogError("[Mario] Build failed: " + e);
            throw;
        }
    }

    // ==================================================================== layers
    static void EnsureLayers()
    {
        var tagManager = new SerializedObject(
            AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);

        var layers = tagManager.FindProperty("layers");
        string[] wanted = { Layers.Ground, Layers.Player, Layers.Enemy, Layers.Item, Layers.Fireball };

        foreach (var name in wanted)
        {
            bool exists = false;
            for (int i = 0; i < layers.arraySize; i++)
                if (layers.GetArrayElementAtIndex(i).stringValue == name) { exists = true; break; }
            if (exists) continue;

            // Layers 0-7 are Unity's; user layers start at 8.
            for (int i = 8; i < layers.arraySize; i++)
            {
                var slot = layers.GetArrayElementAtIndex(i);
                if (string.IsNullOrEmpty(slot.stringValue))
                {
                    slot.stringValue = name;
                    break;
                }
            }
        }

        // Sorting layers. Array ORDER is render order (first = furthest back), so
        // the whole list is rewritten rather than appended to - appending would
        // put "Sky" in front of "Default".
        var sorting = tagManager.FindProperty("m_SortingLayers");
        (string name, int id)[] order =
        {
            ("Sky", 1001), ("Far", 1002), ("Mid", 1003), ("Default", 0), ("Foreground", 1004),
        };

        sorting.ClearArray();
        for (int i = 0; i < order.Length; i++)
        {
            sorting.InsertArrayElementAtIndex(i);
            var e = sorting.GetArrayElementAtIndex(i);
            e.FindPropertyRelative("name").stringValue = order[i].name;
            e.FindPropertyRelative("uniqueID").intValue = order[i].id;   // Default must stay 0
            e.FindPropertyRelative("locked").boolValue = false;
        }

        tagManager.ApplyModifiedProperties();
        AssetDatabase.SaveAssets();
    }

    /// <summary>
    /// Light2D exposes normalMapQuality/normalMapDistance as read-only properties,
    /// so the backing serialized fields have to be poked directly. Without this the
    /// normal maps on the tiles are simply never sampled.
    /// </summary>
    static void EnableNormalMaps(Light2D light, float distance = 3f)
    {
        var so = new SerializedObject(light);
        var quality = so.FindProperty("m_NormalMapQuality");
        var dist = so.FindProperty("m_NormalMapDistance");
        if (quality != null) quality.intValue = 0;   // NormalMapQuality.Accurate
        if (dist != null) dist.floatValue = distance;
        so.ApplyModifiedProperties();
    }

    // =================================================================== sprites
    static void ImportSprites()
    {
        foreach (var path in Directory.GetFiles(ArtRoot, "*.png", SearchOption.AllDirectories))
        {
            var p = path.Replace('\\', '/');
            var importer = AssetImporter.GetAtPath(p) as TextureImporter;
            if (importer == null) continue;

            string name = Path.GetFileNameWithoutExtension(p);
            bool isNormal = name.EndsWith("_n");

            importer.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = PPU;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;
            importer.maxTextureSize = 2048;

            if (!isNormal)
            {
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;   // keeps 1px detail
                settings.spriteAlignment = (int)(WantsBottomPivot(name)
                    ? SpriteAlignment.BottomCenter
                    : SpriteAlignment.Center);
                importer.SetTextureSettings(settings);

                // Wire the matching normal map in as a secondary texture so the
                // URP 2D lights actually bevel the tiles.
                var normalPath = p.Replace(name + ".png", name + "_n.png");
                if (File.Exists(normalPath))
                {
                    var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
                    if (nrm != null)
                        importer.secondarySpriteTextures = new[]
                        {
                            new SecondarySpriteTexture { name = "_NormalMap", texture = nrm }
                        };
                }
            }

            importer.SaveAndReimport();
        }
    }

    static bool WantsBottomPivot(string name) =>
        BottomPivot.Any(prefix => name.StartsWith(prefix)) && !name.StartsWith("star_");

    static void LoadSprites()
    {
        sprites = new Dictionary<string, Sprite>();
        foreach (var path in Directory.GetFiles(ArtRoot, "*.png", SearchOption.AllDirectories))
        {
            var p = path.Replace('\\', '/');
            var s = AssetDatabase.LoadAssetAtPath<Sprite>(p);
            if (s != null) sprites[Path.GetFileNameWithoutExtension(p)] = s;
        }
        Debug.Log($"[Mario] Loaded {sprites.Count} sprites.");
    }

    static Sprite S(string name)
    {
        if (sprites.TryGetValue(name, out var s)) return s;
        Debug.LogWarning("[Mario] Missing sprite: " + name);
        return null;
    }

    static Sprite[] Clip(params string[] names) => names.Select(S).Where(s => s != null).ToArray();

    // ================================================================= materials
    static void BuildMaterials()
    {
        Directory.CreateDirectory(MatRoot);

        var lit = Shader.Find("Universal Render Pipeline/2D/Sprite-Lit-Default");
        var unlit = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (lit == null) lit = Shader.Find("Sprites/Default");
        if (unlit == null) unlit = Shader.Find("Sprites/Default");

        litMat = GetOrCreateMaterial(MatRoot + "/SpriteLit.mat", lit);
        unlitMat = GetOrCreateMaterial(MatRoot + "/SpriteUnlit.mat", unlit);
    }

    static Material GetOrCreateMaterial(string path, Shader shader)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, path);
        }
        else if (m.shader != shader)
        {
            m.shader = shader;
        }
        return m;
    }

    // =================================================================== helpers
    static GameObject NewSprite(string name, Sprite sprite, string sortingLayer, int order,
                               bool lit = true, bool animated = false)
    {
        var go = new GameObject(name);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingLayerName = sortingLayer;
        sr.sortingOrder = order;
        sr.sharedMaterial = lit ? litMat : unlitMat;
        if (animated) go.AddComponent<SpriteAnimator>();
        return go;
    }

    static void SetLayer(GameObject go, string layer)
    {
        int l = LayerMask.NameToLayer(layer);
        if (l < 0) { Debug.LogError("[Mario] Layer missing: " + layer); return; }
        go.layer = l;
        foreach (Transform t in go.transform) SetLayer(t.gameObject, layer);
    }

    static GameObject SavePrefab(GameObject go, string name)
    {
        Directory.CreateDirectory(PrefabRoot);
        string path = $"{PrefabRoot}/{name}.prefab";
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        return prefab;
    }

    // ==================================================================== prefabs
    class Prefabs
    {
        public GameObject Player, Kritter, Shellback, Piranha;
        public GameObject Mushroom, FireFlower, Star, OneUp, Fireball, Coin;
        public GameObject QuestionCoin, QuestionMushroom, QuestionFlower, QuestionStar, QuestionOneUp;
        public GameObject Brick, BrickCoin;
    }

    static Prefabs BuildPrefabs()
    {
        var P = new Prefabs();
        Directory.CreateDirectory(PrefabRoot);

        P.Fireball = BuildFireball();
        P.Mushroom = BuildPowerUp("Mushroom", PowerUp.Kind.Mushroom, Clip("mushroom"));
        P.OneUp = BuildPowerUp("OneUp", PowerUp.Kind.OneUp, Clip("mushroom_1up"));
        P.FireFlower = BuildPowerUp("FireFlower", PowerUp.Kind.FireFlower, Clip("fireflower0", "fireflower1"));
        P.Star = BuildPowerUp("Star", PowerUp.Kind.Star, Clip("star0", "star1"));

        P.Player = BuildPlayer(P.Fireball);
        P.Kritter = BuildKritter();
        P.Shellback = BuildShellback();
        P.Piranha = BuildPiranha();
        P.Coin = BuildCoin();

        P.QuestionCoin = BuildQuestion("QuestionCoin", QuestionBlock.Content.Coin, P);
        P.QuestionMushroom = BuildQuestion("QuestionMushroom", QuestionBlock.Content.Mushroom, P);
        P.QuestionFlower = BuildQuestion("QuestionFlower", QuestionBlock.Content.FireFlower, P);
        P.QuestionStar = BuildQuestion("QuestionStar", QuestionBlock.Content.Star, P);
        P.QuestionOneUp = BuildQuestion("QuestionOneUp", QuestionBlock.Content.OneUp, P);

        P.Brick = BuildBrick("Brick", 0);
        P.BrickCoin = BuildBrick("BrickCoin", 5);

        AssetDatabase.SaveAssets();
        return P;
    }

    static GameObject BuildPlayer(GameObject fireball)
    {
        var go = NewSprite("Player", S("hero_small_idle"), "Default", 10, lit: true, animated: true);
        SetLayer(go, Layers.Player);
        go.tag = "Player";

        var rb = go.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;

        var box = go.AddComponent<BoxCollider2D>();
        box.size = new Vector2(0.68f, 0.92f);
        box.offset = new Vector2(0f, 0.46f);
        box.sharedMaterial = FrictionlessMaterial();

        var pc = go.AddComponent<PlayerController>();
        pc.smallIdle = Clip("hero_small_idle");
        pc.smallWalk = Clip("hero_small_walk0", "hero_small_walk1", "hero_small_walk2");
        pc.smallJump = Clip("hero_small_jump");
        pc.smallSkid = Clip("hero_small_skid");
        pc.smallDead = Clip("hero_small_dead");

        pc.bigIdle = Clip("hero_big_idle");
        pc.bigWalk = Clip("hero_big_walk0", "hero_big_walk1", "hero_big_walk2");
        pc.bigJump = Clip("hero_big_jump");
        pc.bigSkid = Clip("hero_big_skid");
        pc.bigDuck = Clip("hero_big_duck");

        pc.fireIdle = Clip("hero_fire_idle");
        pc.fireWalk = Clip("hero_fire_walk0", "hero_fire_walk1", "hero_fire_walk2");
        pc.fireJump = Clip("hero_fire_jump");
        pc.fireSkid = Clip("hero_fire_skid");
        pc.fireDuck = Clip("hero_fire_duck");

        pc.fireballPrefab = fireball;

        // A soft light on the player keeps them readable against dark terrain.
        var light = new GameObject("PlayerGlow");
        light.transform.SetParent(go.transform, false);
        light.transform.localPosition = new Vector3(0f, 0.6f, 0f);
        var l2d = light.AddComponent<Light2D>();
        l2d.lightType = Light2D.LightType.Point;
        l2d.color = new Color(1f, 0.95f, 0.85f);
        l2d.intensity = 0.55f;
        l2d.pointLightOuterRadius = 4.5f;
        l2d.pointLightInnerRadius = 0.5f;

        return SavePrefab(go, "Player");
    }

    static PhysicsMaterial2D frictionless;

    static PhysicsMaterial2D FrictionlessMaterial()
    {
        if (frictionless != null) return frictionless;
        const string path = MatRoot + "/Frictionless.physicsMaterial2D";
        frictionless = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(path);
        if (frictionless == null)
        {
            // Zero friction stops the player sticking to walls mid-jump.
            frictionless = new PhysicsMaterial2D("Frictionless") { friction = 0f, bounciness = 0f };
            AssetDatabase.CreateAsset(frictionless, path);
        }
        return frictionless;
    }

    static GameObject BuildKritter()
    {
        var go = NewSprite("Kritter", S("kritter_walk0"), "Default", 5, lit: true, animated: true);
        SetLayer(go, Layers.Enemy);

        var rb = go.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        var box = go.AddComponent<BoxCollider2D>();
        box.size = new Vector2(0.86f, 0.9f);
        box.offset = new Vector2(0f, 0.45f);
        box.sharedMaterial = FrictionlessMaterial();

        var k = go.AddComponent<Kritter>();
        k.walkFrames = Clip("kritter_walk0", "kritter_walk1");
        k.squashedSprite = S("kritter_flat");

        return SavePrefab(go, "Kritter");
    }

    static GameObject BuildShellback()
    {
        var go = NewSprite("Shellback", S("shellback_walk0"), "Default", 5, lit: true, animated: true);
        SetLayer(go, Layers.Enemy);

        var rb = go.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        var box = go.AddComponent<BoxCollider2D>();
        box.size = new Vector2(0.7f, 1.45f);
        box.offset = new Vector2(0f, 0.72f);
        box.sharedMaterial = FrictionlessMaterial();

        var s = go.AddComponent<Shellback>();
        s.walkFrames = Clip("shellback_walk0", "shellback_walk1");
        s.shellSprite = S("shell_idle");
        s.shellSpinFrames = Clip("shell_idle", "shell_spin");

        return SavePrefab(go, "Shellback");
    }

    static GameObject BuildPiranha()
    {
        var go = NewSprite("Piranha", S("piranha_shut"), "Default", -1, lit: true, animated: true);
        SetLayer(go, Layers.Enemy);

        var rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;

        var box = go.AddComponent<BoxCollider2D>();
        box.size = new Vector2(0.85f, 1.4f);
        box.offset = new Vector2(0f, 0.7f);
        box.isTrigger = true;   // you pass through it and get bitten, not blocked

        var p = go.AddComponent<Piranha>();
        p.biteFrames = Clip("piranha_shut", "piranha_open");
        p.riseHeight = 2.2f;

        return SavePrefab(go, "Piranha");
    }

    static GameObject BuildPowerUp(string name, PowerUp.Kind kind, Sprite[] frames)
    {
        var go = NewSprite(name, frames.Length > 0 ? frames[0] : null, "Default", 8, lit: true, animated: true);
        SetLayer(go, Layers.Item);

        var rb = go.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.bodyType = RigidbodyType2D.Kinematic;

        var box = go.AddComponent<BoxCollider2D>();
        box.size = new Vector2(0.86f, 0.9f);
        box.offset = new Vector2(0f, 0.45f);
        box.sharedMaterial = FrictionlessMaterial();

        var pu = go.AddComponent<PowerUp>();
        pu.kind = kind;

        if (frames.Length > 1)
        {
            var anim = go.GetComponent<SpriteAnimator>();
            anim.frames = frames;
            anim.fps = kind == PowerUp.Kind.Star ? 12f : 5f;
        }

        // Items glow - it's how you spot a mushroom bouncing off in the distance.
        var light = new GameObject("Glow");
        light.transform.SetParent(go.transform, false);
        light.transform.localPosition = new Vector3(0f, 0.5f, 0f);
        var l2d = light.AddComponent<Light2D>();
        l2d.lightType = Light2D.LightType.Point;
        l2d.color = kind switch
        {
            PowerUp.Kind.FireFlower => new Color(1f, 0.55f, 0.2f),
            PowerUp.Kind.Star => new Color(1f, 0.95f, 0.4f),
            PowerUp.Kind.OneUp => new Color(0.5f, 1f, 0.5f),
            _ => new Color(1f, 0.5f, 0.5f),
        };
        l2d.intensity = kind == PowerUp.Kind.Star ? 1.6f : 0.9f;
        l2d.pointLightOuterRadius = kind == PowerUp.Kind.Star ? 5f : 3f;

        return SavePrefab(go, name);
    }

    static GameObject BuildFireball()
    {
        var go = NewSprite("Fireball", S("fireball0"), "Foreground", 12, lit: false, animated: true);
        SetLayer(go, Layers.Fireball);

        var circle = go.AddComponent<CircleCollider2D>();
        circle.radius = 0.22f;
        circle.isTrigger = true;

        var f = go.AddComponent<Fireball>();
        f.spinFrames = Clip("fireball0", "fireball1");
        f.burstFrames = Clip("burst0", "burst1", "burst2");

        var light = new GameObject("Glow");
        light.transform.SetParent(go.transform, false);
        var l2d = light.AddComponent<Light2D>();
        l2d.lightType = Light2D.LightType.Point;
        l2d.color = new Color(1f, 0.6f, 0.2f);
        l2d.intensity = 1.8f;
        l2d.pointLightOuterRadius = 3f;

        return SavePrefab(go, "Fireball");
    }

    static GameObject BuildCoin()
    {
        var go = NewSprite("Coin", S("coin0"), "Default", 6, lit: false, animated: true);
        SetLayer(go, Layers.Item);

        var box = go.AddComponent<BoxCollider2D>();
        box.size = new Vector2(0.7f, 0.9f);
        box.isTrigger = true;

        var c = go.AddComponent<Coin>();
        c.spinFrames = Clip("coin0", "coin1", "coin2", "coin3");

        var light = new GameObject("Glow");
        light.transform.SetParent(go.transform, false);
        var l2d = light.AddComponent<Light2D>();
        l2d.lightType = Light2D.LightType.Point;
        l2d.color = new Color(1f, 0.85f, 0.3f);
        l2d.intensity = 0.9f;
        l2d.pointLightOuterRadius = 2.2f;

        return SavePrefab(go, "Coin");
    }

    static GameObject BuildQuestion(string name, QuestionBlock.Content content, Prefabs P)
    {
        var go = NewSprite(name, S("block_question0"), "Default", 2, lit: true, animated: true);
        SetLayer(go, Layers.Ground);   // solid; the player's ceiling probe scans this layer

        var box = go.AddComponent<BoxCollider2D>();
        box.size = Vector2.one;
        box.sharedMaterial = FrictionlessMaterial();

        var q = go.AddComponent<QuestionBlock>();
        q.content = content;
        q.activeFrames = Clip("block_question0", "block_question1", "block_question2");
        q.usedSprite = S("block_used");
        q.coinSpinFrames = Clip("coin0", "coin1", "coin2", "coin3");
        q.mushroomPrefab = P.Mushroom;
        q.fireFlowerPrefab = P.FireFlower;
        q.starPrefab = P.Star;
        q.oneUpPrefab = P.OneUp;

        var light = new GameObject("Glow");
        light.transform.SetParent(go.transform, false);
        var l2d = light.AddComponent<Light2D>();
        l2d.lightType = Light2D.LightType.Point;
        l2d.color = new Color(1f, 0.85f, 0.35f);
        l2d.intensity = 0.7f;
        l2d.pointLightOuterRadius = 2.4f;

        return SavePrefab(go, name);
    }

    static GameObject BuildBrick(string name, int coins)
    {
        var go = NewSprite(name, S("tile_brick"), "Default", 2, lit: true, animated: true);
        SetLayer(go, Layers.Ground);

        var box = go.AddComponent<BoxCollider2D>();
        box.size = Vector2.one;
        box.sharedMaterial = FrictionlessMaterial();

        var b = go.AddComponent<BrickBlock>();
        b.coinCount = coins;
        b.usedSprite = S("block_used");
        b.coinSpinFrames = Clip("coin0", "coin1", "coin2", "coin3");
        b.shardSprite = S("brick_shard");

        return SavePrefab(go, name);
    }

    // ====================================================================== scene
    static string BuildScene(Prefabs P, LevelDef def)
    {
        var look = LookOf(def.Theme);

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var manager = new GameObject("GameManager");
        var gm = manager.AddComponent<GameManager>();
        gm.levelTime = def.Time;
        gm.World = def.World;
        gm.Level = def.Level;
        gm.nextScene = def.Next;

        var lines = File.ReadAllLines($"Assets/Levels/{def.Map}.txt").Where(l => l.Length > 0).ToArray();
        int rows = lines.Length;
        int cols = lines.Max(l => l.Length);

        // Map row r (top-down in the file) -> tile y (bottom-up in the world).
        char At(int x, int y)
        {
            int r = rows - 1 - y;
            if (r < 0 || r >= rows || x < 0 || x >= lines[r].Length) return '.';
            return lines[r][x];
        }

        var root = new GameObject("Level");
        var terrain = new GameObject("Terrain");
        terrain.transform.SetParent(root.transform);
        SetLayer(terrain, Layers.Ground);

        // One static body + composite collider for all the immovable scenery:
        // ~450 box colliders merge into a handful of polygons.
        var trb = terrain.AddComponent<Rigidbody2D>();
        trb.bodyType = RigidbodyType2D.Static;
        var comp = terrain.AddComponent<CompositeCollider2D>();
        comp.geometryType = CompositeCollider2D.GeometryType.Polygons;
        comp.generationType = CompositeCollider2D.GenerationType.Synchronous;

        var decor = new GameObject("Decor");
        decor.transform.SetParent(root.transform);

        var props = new GameObject("Props");
        props.transform.SetParent(root.transform);

        var actors = new GameObject("Actors");
        actors.transform.SetParent(root.transform);

        Vector3 spawn = new(3.5f, 2f, 0f);
        var pipeCells = new HashSet<(int, int)>();

        // Centre of tile (x,y) in world space. Tiles are 1x1, y=0 is the floor row.
        Vector3 Centre(int x, int y) => new(x + 0.5f, y + 0.5f, 0f);
        Vector3 Floor(int x, int y) => new(x + 0.5f, y, 0f);

        for (int y = 0; y < rows; y++)
        {
            for (int x = 0; x < cols; x++)
            {
                char c = At(x, y);
                if (c == '.') continue;

                switch (c)
                {
                    case '@':
                        spawn = Floor(x, y);
                        break;

                    case 'X':
                    {
                        // Capped tile only where the surface is actually exposed.
                        bool exposed = At(x, y + 1) != 'X';
                        var t = NewSprite($"Ground_{x}_{y}",
                                          S(exposed ? look.Ground : look.GroundMid), "Default", 0);
                        t.transform.SetParent(terrain.transform);
                        t.transform.position = Centre(x, y);
                        var bc = t.AddComponent<BoxCollider2D>();
                        bc.size = Vector2.one;
                        bc.usedByComposite = true;
                        SetLayer(t, Layers.Ground);
                        break;
                    }

                    case 'L':
                    {
                        // Lava: a trigger, not terrain - you fall into it, not onto it.
                        var t = NewSprite($"Lava_{x}_{y}", S("lava0"), "Default", 1,
                                          lit: false, animated: true);
                        t.transform.SetParent(props.transform);
                        t.transform.position = Centre(x, y);

                        var bc = t.AddComponent<BoxCollider2D>();
                        bc.size = new Vector2(1f, 0.8f);
                        bc.offset = new Vector2(0f, -0.1f);
                        bc.isTrigger = true;

                        var lv = t.AddComponent<Lava>();
                        lv.frames = Clip("lava0", "lava1", "lava2");

                        var lgo = new GameObject("Glow");
                        lgo.transform.SetParent(t.transform, false);
                        var ll = lgo.AddComponent<Light2D>();
                        ll.lightType = Light2D.LightType.Point;
                        ll.color = new Color(1f, 0.55f, 0.15f);
                        ll.intensity = 1.4f;
                        ll.pointLightOuterRadius = 4f;
                        break;
                    }

                    case '#':
                    {
                        var t = NewSprite($"Stone_{x}_{y}", S("tile_stone"), "Default", 1);
                        t.transform.SetParent(terrain.transform);
                        t.transform.position = Centre(x, y);
                        var bc = t.AddComponent<BoxCollider2D>();
                        bc.size = Vector2.one;
                        bc.usedByComposite = true;
                        SetLayer(t, Layers.Ground);
                        break;
                    }

                    case 'P':
                    case 'Q':
                    case 'p':
                    case 'q':
                    {
                        string sprite = c switch
                        {
                            'P' => "pipe_lip_l",
                            'Q' => "pipe_lip_r",
                            'p' => "pipe_body_l",
                            _ => "pipe_body_r",
                        };
                        var t = NewSprite($"Pipe_{x}_{y}", S(sprite), "Default", 1);
                        t.transform.SetParent(terrain.transform);
                        t.transform.position = Centre(x, y);
                        var bc = t.AddComponent<BoxCollider2D>();
                        bc.size = Vector2.one;
                        bc.usedByComposite = true;
                        SetLayer(t, Layers.Ground);
                        pipeCells.Add((x, y));
                        break;
                    }

                    // Bricks re-skin per theme; question blocks stay gold everywhere.
                    case 'B': Reskin(Place(P.Brick, props, Centre(x, y)), look.Brick); break;
                    case 'b': Reskin(Place(P.BrickCoin, props, Centre(x, y)), look.Brick); break;

                    case '?': Place(P.QuestionCoin, props, Centre(x, y)); break;
                    case 'M': Place(P.QuestionMushroom, props, Centre(x, y)); break;
                    case 'F': Place(P.QuestionFlower, props, Centre(x, y)); break;
                    case 'S': Place(P.QuestionStar, props, Centre(x, y)); break;
                    case '1': Place(P.QuestionOneUp, props, Centre(x, y)); break;
                    case 'o': Place(P.Coin, props, Centre(x, y)); break;

                    case 'k': Place(P.Kritter, actors, Floor(x, y)); break;
                    case 's': Place(P.Shellback, actors, Floor(x, y)); break;

                    case 'f':
                    {
                        // The 'f' marker sits one row above the pipe lip, so the
                        // lip's top edge is exactly at world y == this row.
                        // Park the plant below that, hidden inside the shaft.
                        Place(P.Piranha, actors, new Vector3(x + 1f, y - 1.55f, 0f));
                        break;
                    }

                    // Scenery is skipped underground and in the castle - there's no
                    // sky down there for a cloud to sit in.
                    case '^': if (look.Scenery) Decor(decor, "bush", Floor(x, y), "Mid", -2, 0.85f); break;
                    case 'H': if (look.Scenery) Decor(decor, "hill", Floor(x, y), "Mid", -6, 0.8f); break;
                    case 'c': if (look.Sky) Decor(decor, "cloud", Centre(x, y), "Far", -5, 0.9f); break;

                    case 'G': BuildFlagpole(root, x, y, cols); break;
                    case 'C': Decor(decor, "castle", Floor(x, y), "Mid", -1, 1f); break;
                }
            }
        }

        // ------------------------------------------------------------- player
        var player = (GameObject)PrefabUtility.InstantiatePrefab(P.Player);
        player.transform.position = spawn;

        // ------------------------------------------------------------- camera
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 7.5f;          // ~15 tiles tall
        cam.backgroundColor = look.Background;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.transform.position = new Vector3(spawn.x, 7f, -10f);
        camGo.AddComponent<UniversalAdditionalCameraData>();

        var rig = camGo.AddComponent<CameraRig>();
        rig.target = player.transform;
        rig.minX = 0f;
        rig.maxX = cols;
        rig.groundY = 2f;
        rig.yOffset = 5.4f;   // puts the ground on the bottom edge of frame

        // ------------------------------------------------------------ lighting
        var globalLight = new GameObject("Global Light 2D");
        var gl = globalLight.AddComponent<Light2D>();
        gl.lightType = Light2D.LightType.Global;
        gl.color = look.Light;
        gl.intensity = look.LightIntensity;

        // A raking second global light gives the normal-mapped tiles something
        // to catch. Underground/castle keep it dim so the point lights (coins,
        // lava, fireballs) do the heavy lifting and actually read as sources.
        var sun = new GameObject("Sun");
        var sl = sun.AddComponent<Light2D>();
        sl.lightType = Light2D.LightType.Global;
        sl.color = look.Sky ? new Color(1f, 0.86f, 0.6f) : new Color(0.5f, 0.6f, 0.9f);
        sl.intensity = look.Sky ? 0.35f : 0.18f;
        EnableNormalMaps(sl, 4f);
        EnableNormalMaps(gl, 3f);

        // --------------------------------------------------------- background
        if (look.Sky) BuildBackground(root, cam);

        // ------------------------------------------------- post-processing
        var volumeGo = new GameObject("Post Processing");
        var volume = volumeGo.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 10f;
        volume.sharedProfile = BuildVolumeProfile();

        // ------------------------------------------------------------ killzone
        var kz = new GameObject("KillZone");
        kz.transform.SetParent(root.transform);
        var kzc = kz.AddComponent<BoxCollider2D>();
        kzc.isTrigger = true;
        kzc.size = new Vector2(cols * 2f, 2f);
        kz.transform.position = new Vector3(cols * 0.5f, -4f, 0f);
        kz.AddComponent<KillZone>();

        // ----------------------------------------------------------------- HUD
        BuildHUD();

        Directory.CreateDirectory(SceneRoot);
        string path = $"{SceneRoot}/{def.Scene}.unity";
        EditorSceneManager.SaveScene(scene, path);

        Debug.Log($"[Mario] {def.Scene} ({def.Theme}): {cols} tiles, " +
                  $"{props.transform.childCount} props, {actors.transform.childCount} enemies" +
                  $"{(string.IsNullOrEmpty(def.Next) ? " -> ENDING" : " -> " + def.Next)}");
        return path;
    }

    /// <summary>Swap a placed block's sprite for the themed variant.</summary>
    static void Reskin(GameObject go, string spriteName)
    {
        if (go == null) return;
        var sprite = S(spriteName);
        if (sprite == null) return;

        var sr = go.GetComponentInChildren<SpriteRenderer>();
        if (sr != null) sr.sprite = sprite;
    }

    static GameObject Place(GameObject prefab, GameObject parent, Vector3 pos)
    {
        if (prefab == null) return null;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.transform.SetParent(parent.transform);
        go.transform.position = pos;
        return go;
    }

    static void Decor(GameObject parent, string sprite, Vector3 pos, string layer, int order, float alpha)
    {
        var go = NewSprite(sprite, S(sprite), layer, order, lit: false);
        go.transform.SetParent(parent.transform);
        go.transform.position = pos;
        var sr = go.GetComponent<SpriteRenderer>();
        sr.color = new Color(1f, 1f, 1f, alpha);
    }

    static void BuildFlagpole(GameObject root, int x, int y, int cols)
    {
        var pole = new GameObject("Flagpole");
        pole.transform.SetParent(root.transform);
        pole.transform.position = new Vector3(x + 0.5f, y, 0f);

        const int height = 9;
        for (int i = 0; i < height; i++)
        {
            var seg = NewSprite("Pole", S(i == height - 1 ? "pole_top" : "pole"), "Default", 1, lit: false);
            seg.transform.SetParent(pole.transform);
            seg.transform.position = new Vector3(x + 0.5f, y + i + 0.5f, 0f);
        }

        var flag = NewSprite("Flag", S("flag"), "Default", 3, lit: false);
        flag.transform.SetParent(pole.transform);
        flag.transform.position = new Vector3(x + 0.1f, y + height - 1.2f, 0f);

        var bottom = new GameObject("Bottom");
        bottom.transform.SetParent(pole.transform);
        bottom.transform.position = new Vector3(x + 0.5f, y + 0.4f, 0f);

        var top = new GameObject("Top");
        top.transform.SetParent(pole.transform);
        top.transform.position = new Vector3(x + 0.5f, y + height - 1f, 0f);

        var door = new GameObject("CastleDoor");
        door.transform.SetParent(pole.transform);
        door.transform.position = new Vector3(x + 9.5f, y, 0f);

        // Generous trigger: the whole pole is grabbable.
        var trigger = pole.AddComponent<BoxCollider2D>();
        trigger.isTrigger = true;
        trigger.size = new Vector2(0.6f, height);
        trigger.offset = new Vector2(0f, height * 0.5f);

        var fp = pole.AddComponent<Flagpole>();
        fp.flag = flag.transform;
        fp.poleBottom = bottom.transform;
        fp.poleTop = top.transform;
        fp.castleDoor = door.transform;
    }

    static void BuildBackground(GameObject root, Camera cam)
    {
        var bg = new GameObject("Background");
        bg.transform.SetParent(root.transform);

        // Sky: a tall gradient locked to the camera.
        var sky = NewSprite("Sky", S("sky"), "Sky", -100, lit: false);
        sky.transform.SetParent(bg.transform);
        sky.transform.position = new Vector3(0f, 7f, 20f);
        // The sky sprite is 4x16 world units; stretch rather than tile, or the
        // gradient would repeat partway up the screen.
        sky.transform.localScale = new Vector3(15f, 1.45f, 1f);
        var skyPx = sky.AddComponent<Parallax>();
        skyPx.factor = 1f;          // fully locked to the camera
        skyPx.tileHorizontally = false;

        // Distant ridge.
        var mtn = NewSprite("Mountains", S("mountains"), "Sky", -90, lit: false);
        mtn.transform.SetParent(bg.transform);
        mtn.transform.position = new Vector3(0f, 5.2f, 15f);
        var mtnSr = mtn.GetComponent<SpriteRenderer>();
        mtnSr.color = new Color(1f, 1f, 1f, 0.45f);   // haze, not a wall
        var mtnPx = mtn.AddComponent<Parallax>();
        mtnPx.factor = 0.82f;       // barely moves relative to the world
        mtnPx.tileHorizontally = true;
    }

    static VolumeProfile BuildVolumeProfile()
    {
        const string path = MatRoot + "/MarioPost.asset";
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
        }

        // Rebuild from scratch so re-running the builder doesn't stack overrides.
        // VolumeProfile.Remove is generic-only, so the list is cleared by hand and
        // the orphaned sub-assets destroyed.
        foreach (var c in profile.components.ToList())
        {
            profile.components.Remove(c);
            Object.DestroyImmediate(c, true);
        }

        var bloom = profile.Add<Bloom>(true);
        bloom.threshold.Override(0.82f);
        bloom.intensity.Override(1.15f);
        bloom.scatter.Override(0.62f);
        bloom.tint.Override(new Color(1f, 0.95f, 0.85f));

        var vignette = profile.Add<Vignette>(true);
        vignette.intensity.Override(0.28f);
        vignette.smoothness.Override(0.45f);

        var colour = profile.Add<ColorAdjustments>(true);
        colour.saturation.Override(12f);
        colour.contrast.Override(10f);
        colour.postExposure.Override(0.15f);

        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        return profile;
    }

    static void BuildHUD()
    {
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var canvasGo = new GameObject("HUD Canvas");
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(960f, 540f);
        canvasGo.AddComponent<GraphicRaycaster>();

        var hud = canvasGo.AddComponent<HUD>();

        Text Label(string name, Vector2 anchor, Vector2 pos, int size, TextAnchor align)
        {
            var go = new GameObject(name);
            go.transform.SetParent(canvasGo.transform, false);
            var t = go.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.fontStyle = FontStyle.Bold;
            t.color = Color.white;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;

            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(200f, 60f);

            // Cheap drop shadow so the HUD stays legible over the sky.
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.75f);
            sh.effectDistance = new Vector2(2f, -2f);
            return t;
        }

        var TL = new Vector2(0f, 1f);
        var TR = new Vector2(1f, 1f);

        hud.scoreText = Label("Score", TL, new Vector2(24f, -16f), 22, TextAnchor.UpperLeft);
        hud.coinText = Label("Coins", TL, new Vector2(180f, -16f), 22, TextAnchor.UpperLeft);
        hud.worldText = Label("World", TR, new Vector2(-180f, -16f), 22, TextAnchor.UpperRight);
        hud.timeText = Label("Time", TR, new Vector2(-24f, -16f), 22, TextAnchor.UpperRight);
        hud.livesText = Label("Lives", TL, new Vector2(320f, -16f), 22, TextAnchor.UpperLeft);

        var banner = Label("Banner", new Vector2(0.5f, 0.5f), Vector2.zero, 44, TextAnchor.MiddleCenter);
        banner.rectTransform.sizeDelta = new Vector2(600f, 100f);
        banner.enabled = false;
        hud.bannerText = banner;

        // ------------------------------------------------- level intro card
        var intro = FullScreenPanel(canvasGo, "IntroCard", new Color(0f, 0f, 0f, 1f));
        hud.introPanel = intro;
        hud.introTitle = PanelLabel(intro, font, "IntroTitle", new Vector2(0f, 40f), 46);
        hud.introSub = PanelLabel(intro, font, "IntroSub", new Vector2(0f, -30f), 30);
        intro.SetActive(false);

        // ------------------------------------------------------- game over
        var over = FullScreenPanel(canvasGo, "GameOver", new Color(0f, 0f, 0f, 0.92f));
        hud.gameOverPanel = over;
        hud.gameOverTitle = PanelLabel(over, font, "GameOverTitle", new Vector2(0f, 90f), 56);
        hud.gameOverTitle.color = new Color(1f, 0.35f, 0.32f);
        hud.gameOverHint = PanelLabel(over, font, "GameOverHint", new Vector2(0f, -50f), 24);
        over.SetActive(false);

        var es = new GameObject("EventSystem");
        es.AddComponent<UnityEngine.EventSystems.EventSystem>();
        es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
    }

    // ------------------------------------------------------------ UI helpers
    static GameObject FullScreenPanel(GameObject canvas, string name, Color colour)
    {
        var go = new GameObject(name);
        go.transform.SetParent(canvas.transform, false);

        var img = go.AddComponent<Image>();
        img.color = colour;
        img.raycastTarget = false;

        var rt = img.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        return go;
    }

    static Text PanelLabel(GameObject panel, Font font, string name, Vector2 pos, int size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(panel.transform, false);

        var t = go.AddComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.fontStyle = FontStyle.Bold;
        t.color = Color.white;
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;

        var rt = t.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(820f, 200f);
        return t;
    }

    /// <summary>Bare camera + canvas shared by the title and ending screens.</summary>
    static (GameObject canvas, Font font) MenuScaffold(Color background)
    {
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 7.5f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = background;
        cam.transform.position = new Vector3(0f, 0f, -10f);
        camGo.AddComponent<UniversalAdditionalCameraData>();

        var light = new GameObject("Global Light 2D");
        var gl = light.AddComponent<Light2D>();
        gl.lightType = Light2D.LightType.Global;
        gl.intensity = 1f;

        var canvasGo = new GameObject("Canvas");
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(960f, 540f);
        canvasGo.AddComponent<GraphicRaycaster>();

        var es = new GameObject("EventSystem");
        es.AddComponent<UnityEngine.EventSystems.EventSystem>();
        es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();

        return (canvasGo, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
    }

    static string BuildTitleScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var (canvas, font) = MenuScaffold(new Color(0.36f, 0.58f, 0.93f));

        var panel = FullScreenPanel(canvas, "Title", new Color(0f, 0f, 0f, 0f));
        var ts = canvas.AddComponent<TitleScreen>();

        var title = PanelLabel(panel, font, "Name", new Vector2(0f, 150f), 84);
        title.text = "PICO";
        title.color = new Color(1f, 0.86f, 0.25f);
        title.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(4f, -4f);

        var sub = PanelLabel(panel, font, "Sub", new Vector2(0f, 82f), 26);
        sub.text = "A PLATFORMING ADVENTURE";
        sub.color = Color.white;

        // The hero stands on the title screen, bobbing.
        var hero = new GameObject("Hero");
        hero.transform.SetParent(panel.transform, false);
        var img = hero.AddComponent<Image>();
        var heroSprite = S("hero_big_idle");
        img.sprite = heroSprite;
        img.raycastTarget = false;
        img.preserveAspect = true;
        var hrt = img.rectTransform;
        hrt.anchorMin = hrt.anchorMax = new Vector2(0.5f, 0.5f);
        hrt.pivot = new Vector2(0.5f, 0.5f);
        hrt.anchoredPosition = new Vector2(0f, -30f);
        hrt.sizeDelta = new Vector2(96f, 192f);
        ts.heroSprite = hero.transform;

        var prompt = PanelLabel(panel, font, "Prompt", new Vector2(0f, -170f), 30);
        prompt.text = "PRESS SPACE TO START";
        ts.promptText = prompt;

        var credit = PanelLabel(panel, font, "Credit", new Vector2(0f, -228f), 16);
        credit.text = "ARROWS / WASD — MOVE      SHIFT — RUN      SPACE — JUMP";
        credit.color = new Color(1f, 1f, 1f, 0.65f);

        Directory.CreateDirectory(SceneRoot);
        string path = $"{SceneRoot}/Title.unity";
        EditorSceneManager.SaveScene(scene, path);
        return path;
    }

    static string BuildEndingScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var (canvas, font) = MenuScaffold(new Color(0.05f, 0.05f, 0.12f));

        var panel = FullScreenPanel(canvas, "Ending", new Color(0f, 0f, 0f, 0f));
        var es = canvas.AddComponent<EndingScreen>();

        es.titleText = PanelLabel(panel, font, "Title", new Vector2(0f, 150f), 48);
        es.scoreText = PanelLabel(panel, font, "Score", new Vector2(0f, -20f), 28);

        var prompt = PanelLabel(panel, font, "Prompt", new Vector2(0f, -200f), 24);
        prompt.text = "PRESS SPACE FOR THE TITLE SCREEN";
        es.promptText = prompt;

        Directory.CreateDirectory(SceneRoot);
        string path = $"{SceneRoot}/Ending.unity";
        EditorSceneManager.SaveScene(scene, path);
        return path;
    }
}
