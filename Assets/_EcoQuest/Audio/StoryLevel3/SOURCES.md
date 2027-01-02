# Level 3 (beach) story sound effects

New Before Level 3 beach footsteps:
- TayinSandStep.mp3: "Short sharp footstep on sand" from Soundinator, source "Fantozzi's Footsteps (Grass/Sand & Stone)" by qubodup on OpenGameArt, CC0 1.0. 0.3 s, used only for Tayin's walk-in in Before_Level3_Story.

New background beds, downloaded from Pixabay (Pixabay Content License - free for commercial use, no attribution required):
- BeachSeaGentle.mp3: "Sea gently lapping waves far away" by JonathanSlatterM, 1:15. Gentle, warm sea for both beach stories; quiet and a little dull in Before_Level3_Story, fuller in After_Level3_Story, with a swell under the big wave.
- BeachSeagulls.mp3: "Seagulls by the sea", 3:14. Soft distant gulls that come in with the clean blue sea in After_Level3_Story.

Reused without changing any file (shared with Level 1 and Level 2, so the characters sound the same in every story):
- softStep (TayinSoftStep.wav), bark (Audio/Ashi/dog_barking_mono.wav), bubble (StoryLevel1/BubblePop.mp3), hmm (StoryLevel1/TayinHmm.mp3), oh (StoryLevel1/TayinSoftSurprise.wav), jump (KenneyPlatformer/sfx_jump.ogg), grow (KenneyPlatformer/sfx_magic.ogg), magic (story/519415__iridiuss__magical-focus-energy.wav), sparkle (story/880770__qvantor__cartoon-wink-sparkle.wav).
- Water: wash (Audio/Water/wave_02_cc0-11505__transitking__wavesound.flac) for the small waves, splash (Audio/Water/splash_01.ogg) for the big wave.
- Music: Before_Level3_Story uses Audio/BGM/With%20the%20Sea.mp3 by Kevin MacLeod, CC BY 4.0. After_Level3_Story uses Audio/BGM/P203A_Ramune_and_Marbles.mp3 by 無料BGM音楽堂 (free BOOTH download; commercial use OK; credit optional; AI-generated). Before_Level4_Story uses Audio/BGM/Heartbreaking.mp3 and After_Level4_Story uses Audio/BGM/Heartwarming.mp3, both by Kevin MacLeod, CC BY 4.0. All play with Music-slider support and fade-in/fade-out; see Docs/Asset_Credits.md. The original beforeMusic/afterMusic tracks remain in the bank as fallback.

Cue map (story clock, seconds):
- Before (End 14.8): sea bed all through, soft wind, small wave washes follow the same formula as TownStory.SmallWaves (from -4, every 2.7 s, 4.2 s travel) -> washes at 0.2 / 3.17 / 5.2 / 8.62 / 10.93 / 13.49. Ten grass footsteps 0.43 + n*0.30 (stop 3.45), turn 3.72, thinking bubble 4.3 + "hmm" 4.5 + dots 4.72/4.99, first line 5.7 + soft "hmm" 5.75, magic 7.5, sparkle 10.1, woof 8.8 + two dog hops, second line 10.2 + soft "oh" 10.25, last line 12.5.
- After (End 14.2): greeting 0.9 + light happy voice (Audio/StoryAfter/AfterYipee.mp3) 1.02, magic 2.8, garbage pops follow TownStory.LoadGarbage (TX 820, start 3.0, span 1.4, +0.22 s), grow 5.4/8.0/10.4, big wave swells 5.6-7.3 and crashes 7.3, follow waves 10.4 and 13.3, small waves 11.7 and 14.67, sparkle 7.9 when the sea starts to shine, gulls fade in 7.3-9.5, woof 7.3 + bark 7.3, last line 11.1 + bright "oh" 11.2.

Playback only: quiet gain, story-clock cue timing, Music slider support, and fade on Skip/end.

## Before first two lines: warm falling reactions (no question tone)
- First line "Nobody plays here anymore..." (5.83 s) now plays Audio/StoryBefore/BeforeAww.mp3: "disappointed aww" by kanyonwyvern, CC0, 1.58 s, https://freesound.org/people/kanyonwyvern/sounds/727358/ (preview https://cdn.freesound.org/previews/727/727358_15125504-hq.mp3). Replaces the rising "hmm" excerpt (ParkThoughtful).
- Second line "Even the fountain is dry." (10.34 s) has only the soft bubble pop (no voice clip).
- Both are soft and falling, so the grey park sounds sad and warm instead of asking a question. ParkConcern / ParkResolved / ParkHappy are unchanged.

## After bark louder
- After_Level2_Story: bark source volume .34 -> .52, and every other layer ducks to 7% around the bark (was 15%), 160 ms lead-in and the same smooth recovery. Bark still stops before the recording's later barks.

## Before_Level3_Story / Before_Level4_Story first two lines
- First line at 5.83 s: Audio/StoryBefore/BeforeAww.mp3 ("disappointed aww", kanyonwyvern, CC0, https://freesound.org/people/kanyonwyvern/sounds/727358/).
- Second line at 10.34 s: no voice clip - only the soft bubble pop.
- The questioning "hmm" and the startle "oh" are no longer used on these two lines (the "hmm" stays on the thinking dots and "Let's go, Ashi!").

## After stories: bark louder
- After_Level3_Story (7.3 s), After_Level4_Story (13.2 s and 19.2 s): bark source volume .20 -> .48, all other layers duck to 7% around each bark (was 25%), and the 13.2 s bark now gets the same ducking as the 19.2 s one.

## Full review of Level 3 and Level 4 (before + after)
Replaced every voice cue that did not fit the gentle, warm tone:
- Before_Level3_Story / Before_Level4_Story: the thinking dots no longer play the questioning "hmm" (4.5 s removed); dots are very quiet bubbles only (.25/.10/.10), matching Before_Level2_Story. First line 5.83 s = BeforeAww.mp3; the second line has only the bubble pop (no voice clip).
- After_Level4_Story 22.7 s "Let's go, Ashi!": was the questioning "hmm" -> now AfterWoohoo.mp3 ("little girl saying woo hoo" by LadyImperatrix, CC0, https://freesound.org/people/LadyImperatrix/sounds/620397/). Lively and playful.
- After_Level4_Story 9.3 s "My power... it is back!" and After_Level3_Story 11.2 s "The sea is blue again!": were the startled "oh" -> now AfterYay.mp3 ("Yey happy girl" by gerynh, CC0, https://freesound.org/people/gerynh/sounds/624847/).
- After_Level4_Story 20.5 s "Now our worlds are connected!": was the startled "oh" -> now AfterWow.mp3 ("Kids Say Wow" by NicknameLarry, CC0, https://freesound.org/people/NicknameLarry/sounds/487519/).
- All three new voices play through the cheer bus (volume .24, gains .55-.62) and duck the music while they sound.

Kept because they fit and match Level 1 and Level 2:
- footsteps / landings / turns (TayinSoftStep), bubbles (BubblePop), dog bark (dog_barking_mono, louder in the after-stories with the rest ducked to 7%), jumps (sfx_jump), garbage pops (BubblePop), growth glints (sfx_magic), magic (magical-focus-energy), sparkles (cartoon-wink-sparkle).
- Beach: gentle sea bed (BeachSeaGentle), soft wind (ParkWindLoop), small waves (wave_02), big wave (splash_01), gulls (BeachSeagulls).
- Portal: wind (ParkWindLoop), warm birds (ForestBirdsAmbience), falling lights (MeteorImpact), rising stones (EndingStonesGlow), portal opening (EndingPortalOut), the two jumps into the hole (EndingJump).
- Music: Before_Level3_Story and After_Level3_Story use their own tracks; Before_Level4_Story now uses Heartbreaking.mp3 and After_Level4_Story uses Heartwarming.mp3 (see the music line above).


- After_Level4_Story: Tayin's happy voices are louder - the cheer bus is raised from .24 to .38 in this story only, and the cue gains are .88 (Goodbye, garbage!), .84 (My power... it is back!), .82 (Now our worlds are connected!), .90 (Let's go, Ashi!). After_Level3_Story and the before-stories keep .24.
