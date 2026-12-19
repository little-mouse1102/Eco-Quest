# Achievements (12 badges)

Each level (1-4) has three badges: **Clear**, **Perfect Sort** (every trash in the right bin on the first try), **No Respawn** (never sent back to a checkpoint).
Badges are saved per account in the player profile. Locked = dark grey with a padlock; earned = full colour.

## Where it is hooked up (all in `Level1Game.cs`, shared by Levels 1-4)

| Call | Where | Meaning |
|---|---|---|
| `Achievements.WrongSort();` | `TrySort`, when the selected trash does not match the bin | no Perfect Sort for this level |
| `Achievements.Respawned();` | before each `Player.ReturnTo(checkpoint)` | no No Respawn for this level |
| `Achievements.LevelCleared(n);` | `TryFinish` (n = digit in the scene name, `Level1_...`) | gives Clear (+ Perfect Sort / No Respawn if still clean); also unlocks the avatars |

Retrying inside a level keeps the flags. They reset when `Home`, `Loading` or `Login` loads.
If a level adds its own respawn or its own bins, call the same lines there.

## Testing
Top menu `EcoQuest > Achievements > Unlock all badges (test)` / `Unlock level 1 and 2 badges (test)` / `Lock all badges (test)`.

Files: `Scripts/UI/Achievements.cs` (logic), `Scripts/UI/AchievementsPanel.cs` (page), `PlayerProfile.cs` (saved masks).
