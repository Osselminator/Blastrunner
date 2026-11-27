# Blastrunner code review

**Date:** 27 Nov 2026
**Scope:** all 42 scripts in `Assets/Scrips/`, the input actions file, `ProjectSettings/`, `Packages/manifest.json`
**Method:** read-only. Nothing in the project was changed except adding this file. I also asked the open Unity editor some read-only questions, for example "which scripts are on the player prefab?" and "what Update Mode does each Animator use?". Findings checked that way are marked **(checked in editor)**. Everything else comes from reading the code.

Line numbers are for the files as they were on 27 Nov 2026.

---

## The short version

1. **Two things would block a Steam release.** Keyboard players have no pause button, so they can't leave a match without Alt+F4. The in-game controls are bound only to Xbox-style (XInput) pads, so a PlayStation or Switch pad can move through the menus but can't move the character.
2. **The stale-state bugs share one cause.** The whole player prefab, including the camera, the fade screen and all 4 characters, is kept alive between scenes (DontDestroyOnLoad). Nothing in the game needs that, and it's why stale state keeps coming back.
3. **The editor-vs-build animator bugs have several causes, and all of them are timing.** Frank's Animator uses a different Update Mode from the other three characters. Character swaps wait a fixed number of frames, and three different scripts write the "LevelStart" state.
4. **Pause doesn't fully pause.** The timer, the results screen and the hint button all keep reading buttons behind the pause menu.
5. **Performance is not your main problem.** There is one hitch while a level is being built, plus a few small things.

---

## 1. Architecture overview (which script owns what)

### Start screen scene (`StartScreen.unity`)

| Script | What it owns |
|---|---|
| `StartScreen` | Every menu (main, Create Your World, How to Play, player count, character select). It saves every setting to PlayerPrefs and loads `Level_01`. |
| `MenuBackdrop` + `LevelGenerator` (background mode) + `ColourManager` + `CloudSpawner` | The falling-blocks city behind the menu. |
| `CameraDrift` | The slow camera sway on the menu. |
| `CharacterPreview` | Shows the highlighted character on the select screen. |
| `MenuAudio` | Menu click sounds. |
| `MusicManager` (prefab, **kept alive across scenes**) | All music: the menu loop, the gameplay playlist and the fades. |
| `AudioManager` (**kept alive across scenes**) | Nothing. Nobody calls it (see section 3). |
| `UILetterbox` | Black bars that force 16:9. |

### Game scene (`Level_01.unity`)

| Script | What it owns |
|---|---|
| `TurnManager` | The whole match flow: sets, turns, scores, results text and game over. It also teleports the player, swaps characters and reloads the scene for each new set. |
| `PauseManager` (on the same object as TurnManager) | The pause menu, Regenerate Level and Exit to Menu. |
| `LevelGenerator` | Builds the level: floor, blocks, towers, ramps, step stones, grass, bomb parts, coffin and exit. It also runs the block-drop animation and the player's glide-in. |
| `GameTimer` | The inspection countdown and the run timer. It also picks the spawn point, nudges it away from bomb parts and plays the spawn particles. |
| `HintSystem` | The hint beam, the eye icons and the time penalty. |
| `ColourManager` | Picks a colour scheme per set and paints the blocks, floor, stones and grass. |
| `ScreenFlash`, `ExplosionLight`, `CameraShake` | Explosion effects. `CameraShake` is never called. |
| `AspectRatioEnforcer` (Main Camera) + `UILetterbox` | Two separate ways of forcing 16:9. |

### Player prefab `🦇PlayerManager_Frank` (**kept alive across scenes**) (checked in editor)

- Root: `PlayerManager`, the "keep me alive" singleton.
- `Player` object:
  - `PlayerController`: movement, jump, glide, look, ground and edge checks
  - `PlayerInput`
  - `PlayerAnimatorController`: feeds the Animator. It also starts the gameplay music on first landing.
  - `FallRespawn`
  - `BombAssembler`
  - `CharacterSelector`: shows one of the 4 meshes and swaps the Animator controller
  - `CharacterDissolve`
- Frank, Ginny, BARLEY and INO each have an `Animator` and a `CharacterAudio`. **Ginny has two `CharacterAudio` components.**
- Also inside the prefab: `HeadPoint` (`HeadPointAnimation`), `FadeCanvas` (`SceneFader`), `PlayerFollowCam` (Cinemachine) and **Main Camera**.

### Spawned at runtime

- `BombPart` ×3
- `DeliveryZone_Prefab` (`DeliveryZone` + `CoffinExplode`)
- `Exit` (`LevelExit`)
- `LevelSpawnPoint` (only a position marker)
- Step stones
- Grass cubes (`CubeGrassWiggle` is added in code)
- Shattered coffin (`ShardFade` is added in code)
- `SetCarrier` (created by TurnManager between sets)

### How data moves between scenes

- **PlayerPrefs** (the Windows registry): every menu setting, the player count, and each player's character.
- **SetCarrier**: scores and time history from one set to the next.
- **The DontDestroyOnLoad objects**: the player prefab, MusicManager and AudioManager.

### Game loop in one line

StartScreen → load Level_01 → `TurnManager.StartSet` → `LevelGenerator.GenerateLevel` (blocks drop, player glides in) → `TurnManager.OnLevelReady` → `StartTurn` → `GameTimer` inspection, then run → `BombPart` → `BombAssembler` → `DeliveryZone` → `CoffinExplode` + `LevelExit.UnlockExit` → `LevelExit` → `TurnManager.OnPlayerFinished` → next turn (same scene) or next set (scene reload with `SetCarrier`) → Game Over.

---

## 2. Bugs and risky code, ranked by severity

### Critical: would block or badly hurt a Steam release

**C1. Keyboard players can't pause, and nobody can leave the Game Over screen.**
- *Where:* `PlayerInputActions.inputactions`, where the Pause action has one binding, `<XInputController>/select`. Also `TurnManager.cs:434-449`, where the Update only handles the results screens, and `TurnManager.cs:549-606`, where Game Over has no "continue" input.
- *What happens:* On keyboard, Esc does nothing in-game. When the match ends, the Game Over screen stays up forever. A gamepad player has to know to press View/Select and pick "Exit to Menu". A keyboard player can only Alt+F4. Steam reviewers will hit this in the first match.

**C2. In-game controls only work with Xbox-style pads.**
- *Where:* `PlayerInputActions.inputactions`. Move, Jump, Look, Sprint and Pause are all bound to `<XInputController>/…`.
- *What happens:* The menus read `Gamepad.current` directly, which works with any pad. Movement and jump go through the action map, which only listens to XInput devices. A PlayStation, Switch Pro or generic pad can therefore click "Press Start" and then can't move. It works when Steam Input happens to translate the pad to XInput, but that depends on each player's Steam settings, and your itch.io build has no Steam at all.

### High

**H1. The whole player prefab survives scene loads. This is the root of the stale-state bugs.**
- *Where:* `PlayerManager.cs:10-19`.
- *What happens:* `PlayerManager` calls DontDestroyOnLoad on the player root, so the player, the camera, the fade canvas and all 4 characters stay alive when a scene loads. When a second copy appears, the singleton **keeps the old copy and deletes the new, clean one**. That is how old animator state, old physics state and so on come back.
- *Why it only sometimes happens:* Today it only works because two places delete it by hand: `TurnManager.cs:542` (`ClearForReload` before a set reload) and `PauseManager.cs:220` (Exit to Menu). Any new path that loads a scene without that manual step brings the bug back, for example a "Play again" button, leaving from Game Over, or an error inside a coroutine.
- *Why it's unnecessary:* Nothing carries the player from one scene to another. The game reloads `Level_01` and spawns the player fresh each time.

**H2. Animator race conditions that show up in builds but not in the editor.** There are four causes, and all of them are about timing.
1. **Frank's Animator uses Update Mode "Animate Physics" (Fixed). Ginny, Barley and Ino use "Normal"** (checked in editor). Frank's animator only updates on physics steps, every 0.02 s, while the code sets its parameters every frame. In a fast build, many frames pass between two physics steps. A bool that is set and then cleared within that window, like `IsLevelStart`, can be missed entirely, and damped floats behave differently. In the slower editor you rarely see it.
2. **Fixed frame-count waits.** `TurnManager.cs:206-208` and `221-223` each wait "3 frames" for `CharacterSelector`'s swap coroutine (`CharacterSelector.cs:54-77`) to finish. Three frames is about 50 ms in the editor but can be about 5 ms in a build, so Frank's physics-step animator may not have updated even once yet. When `ResetLevelStart()` then sets its parameters, the new controller can throw them away.
3. **Awake order on the same GameObject.** `PlayerAnimatorController.Awake` (`PlayerAnimatorController.cs:86-87`) only sets `IsLevelStart` if the mesh is already active. The meshes are saved inactive and `CharacterSelector.Awake` (`CharacterSelector.cs:25-28`) turns one on, but Unity doesn't guarantee which of the two Awakes runs first. In the editor it often follows component order, but builds can differ.
4. **Three scripts write the LevelStart state.** These are `PlayerController.StartGlide` (`PlayerController.cs:115-117`, which forces `anim.Play("root_LevelStart")` on "whichever animator is active"), `TurnManager.ReleasePlayer` (`TurnManager.cs:623-624`) and `PlayerAnimatorController` (`:102-114`, `240-268`). Whichever runs last wins, and the order can change with frame timing.

**H3. Gameplay keeps reading buttons while paused.**
- *Where:* `TurnManager.cs:434-449`, `GameTimer.cs:72-83` and `104-109`, `HintSystem.cs:70`. None of them check `PauseManager.IsPaused`, which exists (`PauseManager.cs:279`) but nobody reads.
- *What happens:* Update still runs when `Time.timeScale = 0`. If you pause on a results screen and press Start, the next turn begins behind the pause menu. If you pause during inspection and press Y (or Enter), the run starts under the pause menu.

**H4. Pressing Continue twice on the set results can flash the Game Over screen.**
- *Where:* `TurnManager.cs:496-535`.
- *What happens:* The first press runs `_currentSet++` and starts a 1.5 s wait before the reload, but the state stays "BetweenSets". A second press inside that 1.5 s runs the code again. For example, with 4 sets you finish set 3 and press twice: `_currentSet` is now 4, so the second press goes down the **Game Over** branch. The Game Over screen shows wrong totals, and then the scene reloads into set 4 anyway. Excited party players mash buttons, so this will happen.

**H5. Backing out of player count can give players the wrong names and characters.**
- *Where:* `StartScreen.cs:500-501` changes `_totalPlayers` while you scroll left and right, `:512` (Back) doesn't undo it, and `:674` saves it when the game starts. Then `CharacterSelector.cs:32` falls back to "Frank" while `TurnManager.cs:24` and `64-68` fall back to "Barley" / "Ino".
- *What happens:* You pick 2 players and characters. Later you open player count, scroll to 4, press Back and press Start. You now get 4 players. Players 3 and 4 show up with whatever names were saved before, or with the fallback names "Barley" and "Ino", while their mesh is Frank's.

### Medium

**M1. The Exit to Menu fade is skipped.** `PauseManager.cs:220` deletes the player root first. The `SceneFader` lives inside that prefab (checked in editor), so on the next frame `sf.fadePanel` is gone, the loop at `:252` exits straight away and the scene cuts instead of fading.

**M2. Pausing on the "Pass controller to …" screen hides it for good.** `PauseManager.cs:166` hides the results panel, and `:187` only shows it again for set results (`IsShowingRoundResults` is true only for BetweenSets, see `TurnManager.cs:641`). After resume, players see an empty screen and don't know they should press Start or Enter.

**M3. Old scores can leak into a new match.** `SetCarrier` is kept alive across scenes (`SetCarrier.cs:29`) and created at `TurnManager.cs:516`. If you pause in the 1.5 s before a set reload and Exit to Menu, the carrier survives. The next match then starts at "Set 3" with the old scores. Nothing on the start screen cleans it up.

**M4. Bomb parts can respawn at the world centre.** `BombPart.cs:38-45` only records a part's "home" position 3 s after it spawns. On turn 2 and later, the run starts immediately while the parts are still dropping (`LevelGenerator.cs:1320-1337`). If a player grabs a part and falls off within those 3 s, `DropBack` (`BombPart.cs:103`) sends it to (0,0,0), which may be inside a block.

**M5. The "World Style" menu option does nothing.** `LevelGenerator.cs:234` stores it, but no generation code reads `levelStyle`. Players will notice that Chaotic and Structured look the same.

**M6. The default arena size disagrees between menu and game.** On a fresh install, the menu shows "Cozy" (`StartScreen.cs:127`, default 0) but the game builds "City" (`LevelGenerator.cs:161`, default 1), until the player opens Create Your World and closes it once.

**M7. Ginny plays every footstep and glide sound twice.** The Ginny object has two `CharacterAudio` components (checked in editor). Both run `HandleFootsteps` and `HandleGlideSound` (`CharacterAudio.cs:101-105`).

**M8. Every second music track loses its last 3 seconds.** `MusicManager.cs:112-130`: after the "upcoming" track has played for (length − 3 s), the loop goes round again and starts a new track straight away, which cuts the end off the upcoming one.

**M9. Mouse look feels inconsistent.** `PlayerController.cs:164-166` decides "mouse or stick?" by the size of the input. A slow mouse movement (under 1 pixel per frame) is treated as a stick and multiplied by frame time, so slow aiming feels different at 60 fps and at 144 fps. Keyboard and mouse players on Steam will notice. There is also no sensitivity option.

**M10. A stuck player can soft-lock the set.** No timer runs out and there is no give-up option: GameTimer only counts up. Only the turn-1 player may Regenerate (`PauseManager.cs:103-118`), so a player on turn 2 or later who can't find a part has no way out except Exit to Menu. Your loop description says "before the timer ends", but the code has no time limit.

### Low

- **L1.** `DeliveryZone.cs:77` is named `Reset()`. That's a special Unity name: Unity calls it in the editor when you click "Reset" on the component. Rename it to something like `ResetZone()`.
- **L2.** `PlayerAnimatorController.cs:71-73` and `185-186` remember the mesh rotation of the first character only and apply it to every character. It's fine today because all 4 are at 0,0,0 (checked in editor), but a new character with a rotated mesh would be twisted.
- **L3.** Ties always go to the lower player number (`TurnManager.cs:387-396`, `505-508`).
- **L4.** The on-screen prompts say "PRESS Y TO GO!" (`GameTimer.cs:95`), "B to exit" (`StartScreen.cs:284`) and "A confirm / B change" (`StartScreen.cs:546`). Those are wrong for PlayStation and keyboard players.
- **L5.** There are no display options: no resolution, windowed/fullscreen or VSync setting. The build starts in borderless fullscreen (`ProjectSettings.asset` `fullscreenMode: 1`), which is OK, but Steam players expect at least window mode and VSync options. A Steam Deck (16:10) gets thin black bars, which is acceptable.
- **L6.** Leftover `Debug.Log` calls write to the player log in release builds: `LevelExit.cs:182, 252`, `ColourManager.cs:146`, `HintSystem.cs:99`.
- **L7.** `Packages/manifest.json` pulls `com.coplaydev.unity-mcp` from a git **#beta** branch and includes preview AI packages (`com.unity.ai.assistant 2.9.0-pre.2`, `ai.inference`). They're editor tools, but a moving git branch means two builds made a week apart can differ. Pin them or remove them for release builds.
- **L8.** Save data only covers settings, stored in PlayerPrefs (the Windows registry). That's fine for Early Access because there's no progress to save. Steam Cloud can't sync registry entries, but you don't need that yet.
- **L9.** The Steamworks SDK isn't in the project. That's not required to launch Early Access, but you'll want it later for achievements and the Steam Input API.

---

## 3. Dead code, duplicated logic, scripts doing too much

### Dead code (safe to delete after a quick check)

| What | Where | Why it's dead |
|---|---|---|
| `AudioManager` (whole script) | `AudioManager.cs` | It's in StartScreen and kept alive across scenes, but nothing ever calls `AudioManager.Instance`. Every sound reads `"SFXVolume"` itself. Its comment says AudioListener.volume is "never touched", but PauseManager sets it to 0. |
| `CameraShake` (whole script) | `CameraShake.cs` | It's on the `FX` object, but nothing calls it. `CoffinExplode` uses its own impulse source. |
| `IdleVariation` | `IdleVariation.cs` | It isn't on any object (checked in editor). If you bring it back, note that it only knows Frank's animator. |
| `PlayerCountSelector` | `PlayerCountSelector.cs` | It isn't on any object, and StartScreen does this job. If you ever add it back, its `Start()` overwrites PlayerCount with 2 (`:34`, `:56`). |
| `DeathZone` + `RespawnController` | `DeathZone.cs`, `RespawnController.cs` | `DeathZone.prefab` isn't placed in any scene and `RespawnController` isn't on anything. `FallRespawn` does the real job. Two respawn systems would fight if someone placed the prefab. |
| `SceneFader.FadeToScene` (both versions) | `SceneFader.cs:54-91` | Never called. |
| `LevelGenerator.SetStyleChaotic/Structured`, `IsIntroSkipped`, and the `levelStyle` field itself | `LevelGenerator.cs:12-15, 56, 675-676` | Nothing reads them. |
| `PlaceExit`'s whole search | `LevelGenerator.cs:917-964` | `LevelExit.UnlockExit` always moves the exit to a new random place (`LevelExit.cs:104`), so the careful placement is thrown away. |
| Exit and delivery "reservations" | `LevelGenerator.cs:796-813` | The comments say PlaceExit and PlaceDeliveryZone read them. They don't; both pick their own random spots. The reservations still act as "keep clear" zones, so keep them and fix the comments. |
| `PlayerController.EnableMovement`, `CurrentSpeed` | `PlayerController.cs:151-154, 386` | Never used. |
| `MusicManager.PlayRandomTrack`, `StopMusic`, `FadeOut` | `MusicManager.cs:273-295` | Never used. |
| The Sprint input action | `PlayerInputActions` | `PlayerController.cs:84-86` reads Shift and the right trigger directly, so the action is ignored. |

### Duplicated logic

- **The `"SFXVolume"` key** is spelled out by hand in `LevelExit.cs:115, 186`, `CharacterAudio.cs:156, 312`, `CoffinExplode.cs:68` and `AudioManager.cs:38, 46`. `"BlockDensity"`, `"TowerChance"` and `"InspectionTime"` are also typed by hand (`LevelGenerator.cs:214, 228, 788`, `GameTimer.cs:42`), even though `StartScreen` already has constants for them. One typo means a setting silently stops working.
- **Starting a set and restarting a set** do nearly the same thing in two places (`TurnManager.cs:142-173` and `454-486`), and they've already drifted apart. One drops the player from Y=75 and the other from Y=65 (`:161` vs `:474`), and only one freezes movement.
- **Delivery zone and exit placement** are almost the same 40-line search (`LevelGenerator.cs:850-915` and `917-964`).
- **The "boing" curve** is written out three times (`LevelGenerator.cs:624-629`, `1266-1271`, `LevelExit.cs:30-35`).
- **`GetBlockHeight`** exists in both `LevelGenerator.cs:280` and `ColourManager.cs:149`.
- **Two letterbox systems** do the same job: `AspectRatioEnforcer` (camera) and `UILetterbox` (UI). Also note that AspectRatioEnforcer uses `[ExecuteAlways]`, so it changes the camera even while you're editing.
- **Two separate menu input systems**: `StartScreen.cs:179-227` and `PauseManager.cs:79-87`. They behave slightly differently (Pause repeats while you hold; StartScreen responds per press).

### Scripts doing too much

- **`LevelGenerator` (1,370 lines)** builds the level, but also animates the blocks dropping, flies the player in (`GlidePlayerIn`), resets bomb parts between turns, picks exit positions and owns the intro-skip. Splitting it into "build", "animate" and "place gameplay objects" would make bugs much easier to find.
- **`TurnManager`** runs the rules, writes all the results text, teleports the player, swaps characters, resets the animator, dissolve and audio, and reloads the scene.
- **`GameTimer`** is supposed to be a clock, but it also moves the player (`:274-278`), moves the spawn point, plays particles, triggers grass and step stones (`:202-207`) and handles the intro-skip button.
- **`StartScreen` (700 lines)** holds every menu in one script.
- **`PlayerAnimatorController`** starts the gameplay music (`:208-212`). Music has nothing to do with animation, so it'll surprise you later.

---

## 4. Performance

Overall this is fine for a game this size. Here's what's worth knowing:

1. **There's a hitch while the level is being built.** `PlaceDeliveryZone` and `PlaceExit` can each run up to 40 × 40 = 1,600 physics box checks in a single frame (`LevelGenerator.cs:864-893`, `929-955`). On the "Insane" arena that can show up as a stutter right when the bomb parts drop in. The `PlaceExit` result is thrown away anyway (see section 3), so removing that search is free speed.
2. **Some objects search the scene every frame.** `LevelExit.cs:89` and `DeliveryZone.cs:35-38` call `FindWithTag("Player")` (plus `GetComponent`) every frame. It's cheap with this few objects, but it's an easy fix: find the player once and keep it.
3. **Every sound reads PlayerPrefs** (`CharacterAudio.cs:312`, and on every footstep). It's small, but reading the volume once and caching it is cleaner.
4. **Each explosion makes material copies.** `ShardFade.cs:31` uses `r.material`, which creates a copy of the material for every shard and never deletes it. The scene reload each set cleans them up, so this is minor.
5. **There's no frame-rate cap if VSync is off.** The PC quality level has VSync on, which is good. If a player's graphics driver forces it off, though, the menu will run at hundreds of fps, heating up laptops and Steam Decks. Set `Application.targetFrameRate` as a fallback.
6. **Big arenas lose shadows in the distance.** Shadow distance is 40 m and the Insane arena is 120 m across, so far-away blocks have no shadows. That's a look issue, not a speed issue.

---

## 5. Top-5 fix list (each sliced into small, testable steps)

Do these in order. After each step, make one build and check the "Test" line before moving on. Small steps mean that if something breaks, you know exactly which change did it.

### Fix 1: Controls that work for everyone (C1, C2, L4)

| # | Step | Test |
|---|---|---|
| 1 | In `PlayerInputActions`, change every `<XInputController>/…` binding to `<Gamepad>/…` (leftStick, buttonSouth, rightStick, rightTrigger, select). | Close Steam, plug in a PlayStation pad: you can run, jump and look in a build. Then do the same with the Xbox pad. |
| 2 | Add a keyboard binding to the Pause action: **Escape** (and P if you like). | In a build, Esc opens pause, the arrows move, Enter confirms. |
| 3 | `HintSystem.cs:70`: also accept a keyboard key (for example H or Q). | Set hints to 1 and use one with the keyboard. |
| 4 | `TurnManager.cs:440-442`: also accept gamepad **A** (South) to continue from results. | Continue from both results screens with A. |
| 5 | Game Over: add "Press Start / Enter for menu", and in `TurnManager.Update` handle GameOver by calling `PauseManager.ExitToMenu()`. | Finish a 2-set game using only the keyboard and get back to the menu. |
| 6 | Change the "Y / A / B" texts to neutral words for now, for example "JUMP TO GO", "CONFIRM" and "BACK". Device-specific icons can come later. | Read every prompt with a PlayStation pad in hand. |

### Fix 2: Stop the player surviving scene loads (H1, M1, M3)

| # | Step | Test |
|---|---|---|
| 1 | `PlayerManager.cs:19`: delete the `DontDestroyOnLoad(gameObject);` line. Leave `ClearForReload` in place for now; it becomes harmless. | Press Play and play through to set 2. In the Hierarchy there should be **no** player under the "DontDestroyOnLoad" section. |
| 2 | Re-test the two old bugs. | Set 2 starts with the right character and the glide-in pose. Game Over time history shows all sets. |
| 3 | `PauseManager.cs:220`: delete the line that destroys the player (loading the menu now cleans it up). | Exit to Menu now **fades** to black instead of cutting (fixes M1). |
| 4 | `StartScreen.Start()`: if a `SetCarrier` exists, destroy it. | Pause during the 1.5 s between sets, Exit to Menu, start a new match: you get set 1 and every score is 0. |
| 5 | Write down the rule: "Only MusicManager may use DontDestroyOnLoad." Delete `AudioManager` (unused). | The game still has sound everywhere. |

### Fix 3: Make the animator behave the same in editor and build (H2, M7)

| # | Step | Test |
|---|---|---|
| 1 | On the player prefab, set **Frank's Animator Update Mode to Normal** to match the other three. This one change may fix most of it. | In a build, start 5 sets with Frank as the set starter: the glide-in and landing look right every time. |
| 2 | Remove the second `CharacterAudio` from Ginny. | Ginny's footsteps sound single, like the others. |
| 3 | `CharacterSelector`: make the swap happen immediately instead of in a coroutine. Turn on the mesh, assign the controller, call `anim.Rebind()` and `anim.Update(0f)`, then hand the animator to `PlayerAnimatorController`. | Swap through all 4 characters on turns 1 and 2: no T-pose or stuck pose. |
| 4 | Delete the "wait 3 frames" coroutines in `TurnManager.cs:204-231` and call `ResetLevelStart()` / `SkipLevelStart()` directly after `SelectCharacter`. | Same test as step 3, in a build. |
| 5 | Give LevelStart **one owner**: remove the `anim.Play("root_LevelStart")` in `PlayerController.cs:115-117` (or keep only that and remove the others), so only `PlayerAnimatorController` sets it. | Glide-in still plays the LevelStart animation for all 4 characters. |
| 6 | Stress test: make a Development Build and try it with `Application.targetFrameRate = 30` and again with it unlimited. | No difference in animation between the two. |

### Fix 4: A pause that really pauses (H3, H4, M2)

| # | Step | Test |
|---|---|---|
| 1 | Add "if the game is paused, do nothing" at the top of `TurnManager.Update`, `GameTimer.Update` and `HintSystem.Update` (make `PauseManager.IsPaused` easy to reach, for example a static). | Pause on a results screen and press Start: nothing happens behind the menu. Pause during inspection and press Y: still paused. |
| 2 | `PauseManager.cs:187`: also bring the results panel back when the state is BetweenTurns. | Pause on "Pass controller to…", resume, and the text is still there. |
| 3 | `TurnManager.cs:~533`: when a set reload starts, switch to a new "Loading" state right away so further presses are ignored. | Mash Enter on set results: no Game Over flash, and you land on the correct next set. |
| 4 | Optional: pause when the window loses focus (`OnApplicationFocus(false)`, only while a run is going). | Alt+Tab and Shift+Tab (Steam overlay) pause the game. |

### Fix 5: Steam-ready menu and settings (H5, M5, M6, M9, L5)

| # | Step | Test |
|---|---|---|
| 1 | `StartScreen.cs:500-501`: don't change `_totalPlayers` while scrolling; only change it on Confirm (`:508` already does). | Scroll to 4, press Back, press Start: you still get the players you picked. |
| 2 | `StartScreen.cs:127`: change the arena default from 0 to 1 to match the generator. | In the editor, run `PlayerPrefs.DeleteAll()` once and start fresh: the menu says "City" and you get a City-sized level. |
| 3 | World Style: either hide the row, or make the generator actually use it. | The menu only offers options that change something. |
| 4 | Add display rows: Window Mode (Fullscreen/Windowed), Resolution and VSync, saved in PlayerPrefs and applied with `Screen.SetResolution` / `QualitySettings.vSyncCount`. Add `Application.targetFrameRate` as a fallback cap. | Switch modes in a build, quit, relaunch: your choice is remembered. Also try a second monitor and a Steam Deck. |
| 5 | Mouse look: tell mouse and stick apart by the device that sent the input, not by how big the number is (`PlayerController.cs:164-166`), and add a sensitivity row. | Slow mouse aiming feels the same with VSync on and off. |

---

## Quick wins (each under 10 minutes)

- Remove Ginny's duplicate `CharacterAudio` (M7).
- Set Frank's Animator Update Mode to Normal (H2, part 1).
- Change the arena default to 1 in `StartScreen.cs:127` (M6).
- Rename `DeliveryZone.Reset()` to `ResetZone()` and update the one caller, `TurnManager.cs:295` (L1).
- Delete `AudioManager`, `CameraShake`, `IdleVariation`, `PlayerCountSelector`, `DeathZone` and `RespawnController` after checking nothing breaks (section 3).
- Remove the `Debug.Log` lines listed in L6.
