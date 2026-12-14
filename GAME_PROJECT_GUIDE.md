# AFTER CLOSING — Project and Gameplay Guide

This guide describes the Unity project as it is currently implemented. It is both a project orientation document and a practical explanation of how the game systems connect.

## 1. Game at a glance

**Title:** AFTER CLOSING  
**Genre:** 2D top-down survival horror with light shopping and exploration  
**Player fantasy:** Finish a late-night shopping errand, survive the transformed cashier, reach a safe room, and escape.

The current playable loop is:

1. The supplied title screen appears first.
2. Press **Play** to begin a new run in `MainSupermarket` and start the 20-minute run clock.
3. Collect the five listed groceries: apples, milk, bread, cereal, and coffee. Their positions are randomized for each new run and remain stable while changing rooms.
4. Interact with the checkout. This changes the game from day to night, transforms the cashier, and starts the 20-second encounter countdown.
5. Reach the safe room. Its trigger resolves the encounter countdown, ends the current monster encounter, and enables the key card pickup.
6. Collect the key card and use it to unlock the supermarket exit.
7. If the player is caught, the run clock expires, or the encounter timer reaches zero while the monster is within catch range, the Game Over artwork provides **Try Again** and **Return to Menu** actions.

The story is currently communicated through the setting, HUD copy, and artwork. A journal, interconnected story puzzles, branching narrative, and save system are not implemented in this foundation.

## 2. Unity project structure

### Main folders

| Folder | Purpose |
|---|---|
| `Assets/Scripts/NightShift/` | Runtime gameplay, UI, world generation, input, AI, audio, and camera code. |
| `Assets/Scenes/` | Menu, supermarket, and individual room scenes. Most room geometry is created at runtime. |
| `Assets/Art/Sprites/` | Original supplied artwork, reference art, and source contact sheets. |
| `Assets/Resources/NightShiftArt/` | Runtime-loadable cropped art, product/room sprites, generated animation frames, controller, health bar art, and loss screen. |
| `Assets/Resources/MainMenu/` | Runtime-loadable title-screen artwork used by the menu. |
| `Assets/Animations/Monster/` | Generated Unity animation clips for the monster. |
| `Assets/Prefabs/` | Reusable prefabs, including the fire projectile. |
| `Assets/Editor/` | Editor-only asset generation and gameplay validation helpers. These scripts are not attached to runtime scene objects. |
| `ProjectSettings/EditorBuildSettings.asset` | Scene build list and startup/build configuration. |

The project uses the Unity Input System, URP 2D lights, Tilemap, and Unity's built-in 2D physics. Packages are recorded in `Packages/manifest.json`; the game does not require an additional third-party runtime package for its core loop.

### Scenes in the build list

- `MainMenu`
- `MainSupermarket`
- `StorageRoom`
- `StaffRoom`
- `ManagersOffice`
- `SecurityRoom`
- `FreezerRoom`
- `SafeRoom`
- `SampleScene` (legacy/template scene; runtime bootstrap redirects a non-menu startup to the menu)

Room scenes are loaded one at a time. The player, manager, cashier, camera, global light, and HUD live under a persistent root; floor tiles, walls, props, and doors are generated for the active scene.

## 3. Runtime hierarchy

The main runtime hierarchy is created by `SceneBootstrap`, rather than stored as a fully-authored static scene tree. Names below are representative runtime object names.

```text
MainMenu or current room scene
├── room scene objects (scene-owned; recreated for each room)
│   ├── Retail floor Grid / Room floor grid
│   │   └── Tilemap
│   ├── Walls and solid store fixtures
│   ├── Grocery / room props / products / doors
│   └── Room lights and triggers
└── Persistent Game Systems (DontDestroyOnLoad)
    ├── GameManager
    ├── ShoppingList
    ├── Inventory
    ├── CountdownTimer (20-second encounter timer)
    ├── GameRunTimer (20-minute run timer)
    ├── AudioSourcePool
    ├── AudioManager
    ├── Main Camera
    │   └── CameraFollow
    ├── Global 2D Light
    ├── Cashier
    │   ├── Rigidbody2D / CapsuleCollider2D
    │   ├── Cashier Visual (SpriteRenderer)
    │   ├── Animator
    │   ├── Monster eyes / sight origin
    │   ├── CashierAI
    │   ├── EyeContactDetector
    │   └── Cashier Patrol Route
    │       └── Patrol Points
    ├── Player
    │   ├── Player Visual (SpriteRenderer)
    │   ├── Rigidbody2D / CapsuleCollider2D
    │   ├── InputController (MobileInputController instance)
    │   ├── PlayerController
    │   ├── PlayerInteractor
    │   ├── PlayerHealth
    │   └── Flashlight cone (Light2D + FlashlightAim)
    └── HUDController
```

When `MainMenu` is active, the persistent player, cashier, HUD, and camera follow are disabled; `MainMenuController` draws the supplied home page and handles Play. When a room is active, only its scene-owned environment is visible. The persistent gameplay systems survive the scene load.

## 4. Architecture and communication

The runtime code uses a light component-oriented architecture:

- **Contracts and shared state — `GameContracts.cs`:** game/monster enums, `IInteractable`, `ItemData`, `Inventory`, `ShoppingList`, `GameManager`, day/night presentation, and the encounter countdown.
- **Procedural assembly — `SceneBootstrap.cs`:** creates persistent systems, adopts the scene camera/light, creates the player/cashier, connects references, builds the active environment, and handles scene load callbacks.
- **World construction — `StoreLayoutBuilder.cs` and `RoomLayoutBuilder.cs`:** create floors, obstacles, fixtures, interactables, room props, and trigger volumes at runtime.
- **Feature scripts — `PlayerSystems.cs`, `ShoppingWorld.cs`, `MonsterCombat.cs`, `RoomSceneDoor.cs`:** input/movement, pickups/doors/detection/AI, health/projectiles, and room transitions.
- **Presentation — `Presentation.cs`, `CharacterArt.cs`, `MainMenuController.cs`:** HUD, audio, lighting helpers, sprite animation, title screen, and camera feedback.

`GameManager` is the run coordinator and is a singleton on the persistent object. It owns the current high-level state and references to the day/night controller, both timers, player health, and inventory/list components. Systems communicate through direct references and C# events (`StateChanged`, shopping/inventory change events, and timer expiration) rather than querying every frame for most state changes.

### State enums

`GameState`: `Day`, `Night`, `Escaped`, `GameOver`, `Paused`.  
`MonsterState`: original CRC states (`Patrol`, `Suspicious`, `EyeContact`, `Hyper`, `Attack`) plus `Detect`, `Chase`, `Search`, and `ReturnToPatrol` used by the current AI.

The state enum describes intent; actual movement, detection, and animation are handled by `CashierAI`, `EyeContactDetector`, `Rigidbody2D`, and the Animator.

## 5. MDA: mechanics, dynamics, aesthetics

MDA is a design lens for connecting rules to player experience.

### Mechanics — the explicit rules

- Move in 2D, sprint using stamina, and interact at close range.
- Collect unique grocery items and complete the shopping list.
- Check out once the list is complete.
- Change the lighting and transform the cashier at night.
- Use line of sight, a detection cone, close-range awareness, pursuit, searching, and ranged fire attacks.
- Lose health on valid projectile hits; lose at zero health, a run-clock timeout, or when the encounter timer expires while the monster is close enough to catch the player.
- Enter another room to suspend the supermarket encounter; the monster stays in the supermarket.
- Enter the safe-zone trigger to resolve the encounter timer and enable the key card.
- Use the key card at the exit to complete the level.

### Dynamics — what happens as rules combine

- Shopping routes the player through multiple aisles and toward the checkout.
- The checkout is a clear transition from a routine task to a timed threat.
- Walls and shelf runs create sight breaks; the monster uses a 2D A* route rather than walking through solid fixtures.
- Facing the monster supports the eye-contact mechanic; looking away can accelerate the monster into Hyper behavior.
- Leaving the store trades chase pressure for a room transition. The 20-second encounter clock pauses outside the supermarket and resumes on return. The separate run timer continues across scenes.
- The cashier's pursuit and projectiles create a reason to break sight and use room transitions.

### Aesthetics — intended player experience

The art, cold night lighting, short transition from shopping to danger, limited stamina, looming cashier, warning audio, and minimalist objective HUD aim for unease, vulnerability, and urgency. The current project establishes these through playable systems and supplied art; it is not yet a fully authored multi-chapter narrative horror game.

## 6. Player, controls, physics, and interaction

### Input mapping

`InputController` reads the Unity Input System and provides a common input surface. `MobileInputController` inherits it and accepts touch values from the HUD.

| Action | Keyboard / mouse |
|---|---|
| Move | WASD or arrow keys |
| Sprint | Shift while moving |
| Interact | E, Space, or left mouse click |
| Pause | Escape |
| Inventory panel | Tab |
| Aim/facing | Mouse direction; falls back to movement direction when no aim exists |

The character art stays upright. Facing drives the flashlight and gaze systems rather than rotating the body sprite.

### 2D physics

- The player uses a dynamic `Rigidbody2D`, zero gravity, frozen rotation, and a capsule collider. Movement sets `linearVelocity` in `FixedUpdate`.
- The cashier uses a `Rigidbody2D` and capsule collider; its movement is velocity-driven.
- Solid walls, shelves, counters, and props use `BoxCollider2D` on the obstacle layer (layer index 2 in runtime builders).
- The floor is a `Tilemap` used for rendering and has no floor collider. That keeps walkable tiles open.
- The player interactor uses `Physics2D.OverlapCircleAll` and searches hit objects for `IInteractable` components.
- Sight uses `Physics2D.Raycast`; the obstacle mask blocks visibility through solid objects.
- The monster projectile uses a kinematic `Rigidbody2D`, trigger circle, swept `Physics2D.CircleCast`, lifetime, and wall/player masks. It is cleared when leaving the store.

### Movement and stamina

`PlayerController` has walking and sprint speeds, consumes stamina while sprinting, and recovers it otherwise. It refuses player movement after Game Over/Escaped. The HUD exposes stamina as a bar. Input includes an on-screen touch control mode on mobile platforms.

## 7. Shopping, inventory, doors, and rooms

- `ShoppingList` tracks required/completed names using sets, so completing an item twice does not increase progress twice.
- At `BeginRun`, `ShoppingList` shuffles the five product names among safe spawn points in the aisle crossways. Its position map lives on the persistent manager, so returning from a room does not reshuffle groceries.
- `ProductPickup` adds an item to both the shopping list and inventory once.
- `CheckoutCounter` validates completion and submits once, then calls `GameManager.StartNight()`.
- `Inventory` is persistent across room scenes and supports the key-card check.
- `RoomSceneDoor` implements `IInteractable`; it requests a destination scene and spawn position from `SceneBootstrap.TransitionTo`.
- `ExitDoor` remains locked without the key card and calls `CompleteLevel()` when unlocked.
- `SafeZone` is a 2D trigger in `SafeRoom`. It resolves the encounter timer, tells the cashier to stop the encounter, and enables `KeyCardPickup`.
- The player object, health, inventory, list, and timers are parented under `Persistent Game Systems`; scene geometry is not.

Room camera bounds are smaller than the supermarket bounds. Every room scene contains a return doorway back to the supermarket. The cashier is deactivated outside the supermarket, and projectiles are cleared at the transition.

## 8. Monster AI and combat

`CashierAI` is a finite-state controller updated in `Update` for decisions and `FixedUpdate` for movement.

| State | Current behavior |
|---|---|
| Patrol | Follows real patrol point Transforms using the 2D pathfinder. |
| Detect | Stops, faces the player, and waits for the configured reaction delay. |
| Chase | Follows a visible or recently detected player. |
| EyeContact | Slower pursuit while the player's gaze is confirmed. |
| Hyper | Faster pursuit after the player looks away during a pursuit. |
| Attack | Plays the fire-spit clip and launches a projectile on an animation event. |
| Search | Visits offsets around the last known position for a limited duration. |
| ReturnToPatrol | Finds a nearby patrol point and navigates back naturally. |

The current default detection radius is 5 units, detection-loss radius 6.5 units, and close-range awareness radius 2.5 units (close awareness still requires line of sight). The view cone is 120 degrees. Line of sight is blocked by obstacle colliders. Detection is not omniscient: on losing sight, the monster investigates its last known position.

### Pathfinding

`GridPathfinder2D` samples the walkable area into a grid, marks cells blocked using `Physics2D.OverlapCapsule`, and runs A*. It avoids diagonal corner cutting. `CashierAI` refreshes paths periodically and uses its current body position and movement clearance to avoid walls and fixtures.

### Attack and health

- The attack is ranged: a projectile launches from a mouth offset toward the player's current position.
- Fire release is synchronized by the `AnimationFireRelease` animation event. Attack completion and transformation completion also use clip events; a fallback timer covers missing animation-event playback.
- The projectile's starting values are 20 damage, 5 units/second, and 3-second lifetime. The current attack cooldown is 2 seconds, making five successful hits possible in roughly ten seconds, depending on projectile travel and whether the shots connect.
- Player health starts at 100 HP. A valid projectile hit applies 20 HP, and one-second invulnerability prevents rapid repeat damage.
- Health persists between room scenes. Damage is accepted only during the night in the supermarket. Zero health uses the existing Game Over flow.
- The provided fire art is part of the monster attack/contact sheet, not a standalone detached projectile. The projectile prefab therefore uses particle and 2D light effects instead of a falsely cropped sprite.

## 9. Timers, pause, and game states

Two clocks exist and serve different purposes:

1. **Run timer:** 20 minutes (1200 seconds by default) from `GameRunSettings`/`GameRunTimer`. It starts only on Play and continues across room scenes. It stops on Game Over or escape.
2. **Encounter timer:** 20 seconds from `CountdownTimer`. It starts at checkout/nightfall, pauses outside the supermarket, resumes when returning, and is resolved by entering the safe-zone trigger. At zero, it causes Game Over only if the transformed monster is within its configurable 1.25-unit catch radius and has clear line of sight. If the player is farther away, the timer ends and gameplay continues while the monster remains active.

Pause sets `Time.timeScale` to zero and stores the previous state. Resuming restores that state. Timers use `Time.deltaTime`, so they pause with gameplay.

## 10. UI: HUD, title, and game over

The runtime HUD currently uses Unity's immediate-mode GUI (`OnGUI` in `HUDController` and `MainMenuController`). It is **not built with a Unity `Canvas` hierarchy**, even though the UGUI package is installed. The GUI renders labels, boxes, bars, prompt text, and clickable rectangles over the camera view.

- The title screen uses the supplied home-page and Play artwork; the active Play region is a transparent GUI button over the art.
- The gameplay HUD displays the title/objective, shopping checklist, run clock, encounter countdown, stamina, health, interaction prompt, and optional inventory panel.
- The loss screen uses `Resources/NightShiftArt/lose_page.jpeg`. Transparent hit regions over its baked-in buttons call `RestartLevel()` or `ReturnToMenu()`.
- The escaped state uses a simple overlay and restart action.
- On mobile platforms, the HUD can show move, sprint, interact, and pause controls.

If a future UI redesign requires responsive layouts, navigation, accessibility, or animations per widget, replace the current IMGUI presentation with Canvas/RectTransform components. That is a future architecture choice, not a current dependency.

## 11. Art, sprite sorting, and animation

- `ArtSprites` loads art from `Resources/NightShiftArt`, caches runtime `Sprite.Create` results, and uses point filtering for crisp pixel art.
- Original supplied sprite sheets and references stay in `Assets/Art/Sprites`.
- `MonsterArtPipeline` is an Editor tool that extracts individual frames from the supplied monster and fire-attack contact sheets in a known order, imports them as point-filtered sprites with consistent pixels-per-unit, then creates clips, an Animator Controller, health-bar crops, and the fire projectile prefab.
- Generated frame images are in `Assets/Resources/NightShiftArt/MonsterFrames`; generated clips are in `Assets/Animations/Monster`; the controller is `Assets/Resources/NightShiftArt/MonsterAnimator.controller`.
- Current clips include idle, directional patrol, directional chase, stare, search, transformation, fire attacks, and melee attack art. The one-off transformation and attack events coordinate gameplay actions.
- `CharacterArt` builds separate player/cashier visual child objects. `YSort` sets sorting order from world Y, and renderers use pivot sorting so actors can pass visually in front of or behind objects.
- Player idle/walk/sprint uses lightweight procedural bob/breathing. The cashier uses a small daytime idle scale animation; the Animator handles extracted monster frame sequences at night.
- The provided artwork does not contain a full dedicated directional stare and transformation sequence; existing still art and extracted frames are used where those sequences are absent.

## 12. Lighting, screen feedback, and “juice”

- `DayNightController` runs a coroutine for the brief color/intensity transition. The cashier transforms at night, the global `Light2D` darkens, and store fluorescents flicker.
- The player's `Light2D` flashlight cone follows player facing through `FlashlightAim`.
- `CameraFollow` uses `Vector3.SmoothDamp`, room bounds, and a decaying shake pulse. The camera pulse is updated in `LateUpdate`; it is not a coroutine.
- Health damage flashes player sprite renderers red/white through a short coroutine.
- `PickupBob` animates collectables with a sine-wave offset and subtle color glint.
- The HUD applies a generated vignette pulse near the encounter deadline and while Hyper is active.
- These feedback layers reinforce state changes without changing core collision or timer rules.

## 13. Audio concepts

- `AudioManager` creates a small set of synthesized ambience/cue clips with `AudioClip.Create` if authored clips are not assigned. These are runtime-generated tones/hums, not recordings or a full authored sound library.
- `AudioSourcePool` creates six reusable `AudioSource` components. One source is reserved for looping ambience; the others are recycled for non-looping effects, avoiding a new AudioSource allocation per cue.
- Day and night ambience are controlled by game-state changes. Store audio stops when leaving the supermarket; it starts again on return.
- Hyper alert/heartbeat cues are gated by the transformed monster actively being in Hyper while it has the player in view. Alert effects stop when that condition ends or the player leaves the supermarket.
- The night transition no longer plays an automatic alarm-like cue. Footsteps play based on movement while the player is in the store.

## 14. Current scripts and responsibilities

| Script | Responsibility |
|---|---|
| `ArtSprites.cs` | Resource texture loading, runtime sprite creation/caching, named prop map. |
| `CharacterArt.cs` | Player/cashier visual children, Y sorting, idle presentation, facing/Animator parameter sync. |
| `GameContracts.cs` | Enums/interfaces, inventory/list, GameManager, day-night transition, encounter timer. |
| `GameRunSettings.cs` | Configurable run title/duration asset type. |
| `GameRunTimer.cs` | Persistent 20-minute timer, display formatting, expiration. |
| `GridPathfinder2D.cs` | Grid sampling, obstacle checks, A* route generation. |
| `MainMenuController.cs` | Supplied home-page art and Play-button interaction. |
| `MonsterCombat.cs` | Player health/damage feedback and fire projectile implementation. |
| `PixelArtFactory.cs` | Small fallback procedural pixel-art sprites when art is unavailable. |
| `PlayerSystems.cs` | Keyboard/mouse/touch input, movement, stamina, interaction query. |
| `Presentation.cs` | HUD, loss/escape/pause UI, audio pool/manager, flashlight, flickering lights, pickup bob. |
| `RoomLayoutBuilder.cs` | Per-room floor, walls, furniture, lights, return door, safe-zone content. |
| `RoomSceneDoor.cs` | Interactable scene portal. |
| `SceneBootstrap.cs` | Persistent hierarchy creation, scene lifecycle, camera follow/shake, references, obstacles, flashlight. |
| `ShoppingWorld.cs` | Products, checkout, safe zone, key card, exit, gaze detector, cashier finite-state AI. |
| `StoreLayoutBuilder.cs` | Main retail tilemap, boundaries, shelves, checkout, products, fixtures, doors. |

Editor-only files: `MonsterArtPipeline.cs` extracts artwork and generates animation/prefab assets; `MonsterGameplayPlayValidator.cs` is an automated integration-validation harness; `NightShiftArtImporter.cs` imports/crops supplied game artwork for runtime use.

## 15. Iteration and asset workflow

1. Keep original user artwork in `Assets/Art/Sprites`; do not edit source contact sheets in place.
2. Use the Editor menu item **Night Shift → Build Monster Art, Animations and Projectile Prefab** to regenerate extracted frames, clips, controller, health bar art, and projectile prefab from source art.
3. Runtime prop lookups use the named files in `Resources/NightShiftArt`. If an art asset is renamed or moved out of `Resources`, update its `ArtSprites` mapping or the relevant `Resources.Load` path.
4. Procedural map changes belong in `StoreLayoutBuilder` or `RoomLayoutBuilder`; avoid manually editing runtime-created objects in Play Mode because they are rebuilt when the scene loads.
5. Gameplay tuning values are exposed as public fields on components where applicable. The main core is currently spawned procedurally, so to tune runtime-created values, edit the defaults in `SceneBootstrap`/component declarations or add serialized scene/prefab authoring in a future pass.
6. After code/art changes, let Unity finish script compilation and asset import before pressing Play. Check Console for compilation errors and test the menu-to-ending path.

## 16. Boundaries and known scope

Implemented: separate scenes, procedural 2D environments, movement/collision, shopping checklist, scene transitions, two timers, day/night, flashlight, monster patrol/detection/search/chase/attack, projectiles, persistent health, safe-zone behavior, key-card exit, HUD, loss/retry/menu flow, pixel frame animation, and pooled audio.

Not currently implemented: a Unity Canvas-based UI, settings/options screen, persistent save/load, journal, authored clue/puzzle chain, full dialogue/cutscenes, hiding spots, true room-to-room monster navigation, dedicated standalone fireball artwork, recorded/fully authored sound design, and complete directional animation for every character state. These should be treated as future work rather than assumed existing behavior.

The automated Play Mode integration validator exists, but a full end-to-end run should be completed in the Unity Editor on the target machine after the current changes compile. The game is procedural at runtime, so inspect it in Play Mode rather than expecting every generated prop to be present in the saved scene file.


Continue work on my existing Unity project at I:\unitygames\NightShift_2D. Inspect the current files and Unity Console before editing; preserve the existing map, scenes, and working systems. Don’t ask for approval—make the requested changes, compile/check them, and report what you changed and what still needs an in-Editor play test.

The project is a Unity 6 2D top-down horror game called AFTER CLOSING. Read GAME_PROJECT_GUIDE.md first for the architecture, hierarchy, gameplay flow, and current scope.

Important architecture:
- SceneBootstrap creates the persistent runtime hierarchy and procedural scene objects.
- StoreLayoutBuilder creates the supermarket; RoomLayoutBuilder creates each separate room.
- GameManager, player, health, inventory, shopping list, timers, cashier, camera, HUD, and audio pool persist across room scene transitions.
- The UI currently uses OnGUI, not a Unity Canvas hierarchy.
- Do not rebuild or redesign the map unless specifically asked.

Current gameplay:
- Play starts a new run, resets progress, and starts the 20-minute run timer.
- The five grocery pickup locations are randomized from clear aisle locations on each new run and remain fixed during room transitions.
- Checkout starts Night, transforms the cashier, and starts a separate 20-second encounter timer.
- The encounter timer pauses outside MainSupermarket and resumes when returning. At zero, it should cause Game Over only if the transformed monster is within its 1.25-unit catch range and has clear line of sight; otherwise gameplay continues.
- The separate 20-minute run timer continues across rooms.
- Entering the SafeRoom safe-zone resolves the encounter, stops the current encounter, and enables the key card. The key card unlocks the supermarket exit.
- Game Over uses Assets/Resources/NightShiftArt/lose_page.jpeg; Try Again restarts and Return to Menu loads MainMenu.

Monster and audio:
- CashierAI uses patrol points, 2D pathfinding, LOS, detection cone, close-range detection, chase/search/return, fire projectiles, and the supplied extracted frame animations.
- Current detection radius is 5, loss radius 6.5, close-range awareness radius 2.5, view cone 120 degrees, fire attack cooldown 2 seconds.
- Monster art frames/clips/controller are generated from the supplied artwork. No standalone projectile art exists; the fire projectile uses particle and 2D light effects.
- Monster is only active in MainSupermarket. Projectiles and alert effects should stop when leaving the store.
- The automatic night-transition alarm-like cue was removed. Hyper alert/heartbeat should only play while the transformed monster is visibly tracking the player, and should stop when it loses sight/leaves/ends the run.

Recent work compiled in Unity, but complete end-to-end Play Mode verification has not been consistently completed. Verify in the Editor that: groceries randomize per retry but not per room return; the monster actually chases when it sees/gets close to the player; alert audio starts/stops correctly; encounter timer expiry outside catch range does not cause Game Over; and retry/menu buttons work.

Keep the existing CRC systems. Don’t add journals, puzzles, or other new systems unless I ask. I prefer quick, direct progress and concise updates.

The longer reference is GAME_PROJECT_GUIDE.md (/I:/unitygames/NightShift_2D/GAME_PROJECT_GUIDE.md).
  Worked for 23s • 