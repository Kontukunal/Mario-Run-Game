# Pico — a Super Mario Bros.-style platformer

A complete 2D platformer for Unity 6 (URP 2D). Original art and code — it plays like
SMB 1-1 but contains none of Nintendo's assets or characters.

Open `Assets/Scenes/Level1-1.unity` and press **Play**.

## Controls

| Action | Keyboard | Gamepad |
|---|---|---|
| Move | `A` / `D` or `←` / `→` | Left stick / D-pad |
| Run *(hold)* | `Shift` or `X` | West button (□ / X) |
| Jump *(hold higher)* | `Space`, `W`, `Z` or `↑` | South button (✕ / A) |
| Duck *(big only)* | `S` or `↓` | Down |
| Fireball *(fire form)* | `Shift` or `X` | West button |

## What's in it

**Movement** — separate walk (5.6) and run (9.2) top speeds, a hard skid state when you
reverse at speed, momentum carried into the air, coyote time (0.09s) and jump buffering
(0.11s). Jump height scales with both run speed and how long you hold the button. Gravity
is integrated by hand so ascent and descent use different rates — that asymmetry is what
makes the jump feel right, and it isn't expressible with a single `gravityScale`.

**Power states** — Small → Big (mushroom) → Fire (flower, throws bouncing fireballs).
Taking a hit drops you one step; a hit while Small kills. Star grants ~11s of invincibility.

**Enemies** — *Kritter* (walks, flattens when stomped), *Shellback* (stomp → shell; touch
the shell → it rockets off killing everything it hits, including you on the rebound),
*Piranha* (rises from pipes, can't be stomped, won't emerge while you stand on its pipe).

**World** — question blocks (coin / mushroom / flower / star / 1-up), breakable bricks
(only when Big), coin bricks, pipes, pits, the flagpole (score scales with grab height)
and the castle. 100 coins = 1-up. Enemies standing on a block you punch get flipped.

**Presentation** — URP 2D lights with normal-mapped tiles, bloom, vignette and colour
grading; three parallax layers; screen shake; and chiptune SFX synthesised at runtime
(no audio files — see `Sfx.cs`).

## How it's built

Nothing in the scene is hand-placed. The whole game is *generated* from two sources:

- `Assets/Art/**.png` — the sprites
- `Assets/Levels/1-1.txt` — the level, as an ASCII map

`Assets/Editor/GameBuilder.cs` turns those into layers, sprite import settings, materials,
prefabs, the level, the lighting rig, the HUD and the scene. Run it any time with:

> **Mario → Rebuild Game**  (`Cmd+Shift+M`)

### Editing the level

`Assets/Levels/1-1.txt` is the level. One character per tile, bottom row = ground:

```
X ground      # stone        B brick       b coin brick
? coin block  M mushroom     F flower      S star        1 one-up
o coin        P Q pipe lip   p q pipe shaft
k Kritter     s Shellback    f Piranha
^ bush        c cloud        H hill
G flagpole    C castle       @ player spawn      . empty
```

Edit it, hit **Mario → Rebuild Game**, and the level is rebuilt. Add new levels by
dropping another `.txt` in and pointing `LevelMap` at it.

### Tuning the feel

Every physics constant is a public field on `PlayerController` — `walkMaxSpeed`,
`runAccel`, `skidDecel`, `holdGravityScale`, `coyoteTime`, `stompBounce` and so on. Tweak
them on the Player prefab and they take effect immediately in play mode.

## Layout

```
Assets/
  Art/            generated sprites (+ _n normal maps for tiles)
  Levels/1-1.txt  the level map
  Editor/
    GameBuilder.cs   builds everything; Mario > Rebuild Game
    AutoBuild.cs     runs the build once on first compile
  Scripts/
    Core/     GameManager, Progress, Layers, SpriteAnimator, CameraRig, Parallax, Sfx
    Player/   PlayerController
    Enemies/  EnemyBase, Kritter, Shellback, Piranha
    Items/    PowerUp, Fireball, Coin, CoinPop
    World/    Bumpable, QuestionBlock, BrickBlock, SolidBlock, Shard, Flagpole, KillZone
    UI/       HUD, FloatingScore
```

Note: every `MonoBehaviour` lives in a file named after its class. Unity resolves scripts
by filename when deserialising — putting two `MonoBehaviour`s in one file silently turns
them into "missing script" references on every prefab and scene that uses them.
