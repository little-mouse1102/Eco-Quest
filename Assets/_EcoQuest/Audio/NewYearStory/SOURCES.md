# New Year Story audio

Only New_Year_Story uses these three clips. The picture master is New_Year_Film.mp4, 1728 frames at 24 fps. The two film tracks start at frame zero. Rendered locally with an AI-assisted Python script using NumPy and SciPy. No commercial recording or music generation service was used.

## RooftopMidnight.wav

Lanterns at Midnight. Original AI-assisted procedural score in D major, 6/8, with plucked strings, felt keys, a flute-like sustained voice, soft drum and celesta. The second phrase group starts at 36.42 s. Music dips under actions, cheers and the phone cues.

## RooftopFoley.wav

The stereo mix combines filtered and trimmed copies of existing project effects with synthesised air, card and pastry transients, bubble pops, firework tails, vibration and chimes. Conversation is caption-only with soft pops at the start of two exchanges. Vocal reactions include a laugh after the cupcake, disappointment during cards, midnight cheers and a quiet surprise. The film countdown uses three short beeps and a higher midnight tone. The source clips remain unchanged.

- Audio/StoryLevel1: TayinSoftSurprise. See ../StoryLevel1/SOURCES.md (esperar and jburunet).
- Audio/StoryLevel2: ParkConcern and ParkHappy. See ../StoryLevel2/SOURCES.md (esperar and tomattka).
- Audio/StoryAfter: AfterYaySynced and AfterWoohooSynced. See ../StoryAfter/SOURCES.md (gerynh and LadyImperatrix).
- Existing project effects: MapScrollOpen, ButtonClick, FireworkLaunch, FireworkPop, VictorySparkle and CreditsPoseSparkle. Retain the original project credits.

Main cue positions in film seconds
- 3.33 / 6.21: wish and response
- 12.29 / 14.46 / 16.38: bites, then Yummy at 16.63
- 19.89-21.95: cards, then reactions at 22.08 and 24.58
- 33.75 / 34.90 / 36.05: fireworks open as 3, 2, 1, then Happy / New / Year / 2027 at 37.20 / 37.65 / 38.10 / 38.60 (FireworkLaunch, FireworkPop, CreditsPoseSparkle and mixkit-magic-sparkle-whoosh-2350)
- 44.19 / 44.51: vibration, then notification at 44.85
- 51.13: surprise and eye sparkles
- 54.04 / 57.83 / 61.21 / 63.63 / 66.21 / 68.63: invitation and replies

## ChallengeTick.wav

A short synthesised electronic countdown beep. The separate gameplay countdown plays it once per number after loading, including when the player skips the film.

## Sound effects in the game

The film sounds are placed one by one in Stories/New_Year_Story/Resources/New_Year_Story/New_Year_Sounds.asset (time, clip, volume, pitch). They use existing project clips: FireworkLaunch, FireworkPop, CreditsPoseSparkle, mixkit-magic-sparkle-whoosh-2350, ChallengeTick and the phone part of NewYearFoley.
