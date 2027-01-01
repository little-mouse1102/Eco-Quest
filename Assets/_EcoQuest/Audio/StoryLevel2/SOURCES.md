# Level 2 story sound effects

Background ambience (new, downloaded from Pixabay, Pixabay Content License - free for commercial use, no attribution required):
- ParkWindLoop.mp3: "Wind ambience" by freesound_community (Pixabay sound 7073 page family), 2:56, gentle hollow wind for the grey park (Before_Level2_Story). https://pixabay.com/sound-effects/search/wind-ambience/
- ParkFountainLoop.mp3: "small fountain" by freesound_community, 0:45, gentle fountain trickle for the waking park (After_Level2_Story). https://pixabay.com/sound-effects/nature-small-fountain-7073/

Reused without changing any file (same clips as the Level 1 story, so footsteps, dog bark and character voices stay identical):
- softStep (TayinSoftStep.wav), bark (Audio/Ashi/dog_barking_mono.wav), bubble (StoryLevel1/BubblePop.mp3), hmm (StoryLevel1/TayinHmm.mp3), oh (StoryLevel1/TayinSoftSurprise.wav), jump (KenneyPlatformer/sfx_jump.ogg), disappear/bubble, grow (KenneyPlatformer/sfx_magic.ogg), magic (story/519415__iridiuss__magical-focus-energy.wav), sparkle (story/880770__qvantor__cartoon-wink-sparkle.wav), birds (StoryLevel1/TownBirds.mp3), leaves (StoryLevel1/SummerLeaves.mp3), splash (Water/splash_01.ogg).
- Music: Before_Level2_Story reuses story/i_want_to_go_home.wav and After_Level2_Story reuses Resources/003_Vaporware.mp3, the same tracks as the Level 1 stories. Original project music credit applies. No music downloaded, composed or generated.

Cue map (story clock, seconds):
- Before: wind bed all through; 10 grass footsteps 0.43 + n*0.30 (stop 3.45); turn 3.72; thinking bubble 4.3 + "hmm" 4.5 + dots 4.72/4.99; first line 5.7 + soft "hmm" 5.75; magic 7.5; sparkle 10.1; woof 8.8 + two dog hops 8.8/9.2; second line 10.2 + soft "oh" 10.25; last line 12.5 (brighter).
- After: greeting 0.9 + "hmm" 1.02; turn 2.8; magic 2.8; garbage pops follow the same distance formula as TownStory.LoadGarbage (TX 735, start 3.0, span 1.4, +0.22 s); grow 5.4/8.0/10.4; sparkle 5.6; fountain splash 6.9 and fountain bed fades in from 6.9; leaves fade in from 6.0; birds fade in 7.8-10.5; woof 7.2 + bark 7.2; pose turns 5.1/5.4/6.95/7.6/8.7/9.0/9.3; girl jumps 2.85/7.0/7.6/9.5/10.15/10.95; dog jumps 7.25/7.65/9.65/10.3/11.05; last line 11.5 + bright "oh" 11.6.

Playback only: quiet gain, story-clock cue timing, Music slider support, and fade on Skip/end.

## Dialogue and bark refinement (Level 2 only)
New CC0 recordings, downloaded as HQ previews:
- ParkConcernSource.mp3: esperar, "Oh-disappointed.wav", https://freesound.org/people/esperar/sounds/170765/ . ParkConcern.wav trims initial silence, keeps up to .72 s, peak .42, 12 ms attack / 70 ms release.
- ParkHappySource.mp3: tomattka, "Girl's Laugh", https://freesound.org/people/tomattka/sounds/402395/ . ParkHappy.wav uses the first gentle .95 s, peak .42, 12 ms attack / 70 ms release.
- Encouraging line uses existing KenneyInterface/confirmation_002.ogg, a light positive notification rather than the questioning voice. Existing project Kenney credits apply.
Before: thinking = hmm; nobody plays here = soft concerned oh; dry fountain = soft disappointed oh (gain .60, pitch .98), no questioning inflection; let's wake up the park = brighter affirmative notification. After: wake-up call = affirmative notification; restored park = brief soft laugh. Dialogue appearance tones also vary in pitch and gain. Text and artwork unchanged.
Bark: level .34 (was .20), preserves both opening woofs, fades .82-1.02 seconds after cue and stops before later barks. All other layers (including fountain/music) duck to 15%, with 160 ms lead-in and 420 ms smooth recovery. Before bark at 8.8 s; After bark at 7.2 s. No Level 1 changes.

## Before Level 2 natural delivery revision
Only Before_Level2_Story changed; the After story, bark ducking, ambience, action cues, music, text and visual timing are unchanged.
- ParkSighSource.mp3: lemigoga, "04. Suspiro nina.wav", CC0, https://freesound.org/people/lemigoga/sounds/427715/ (small sigh by a little girl). HQ preview retained as source. ParkGentleSigh.wav excerpt 0.62-1.84 s.
- ParkAffirmSource.mp3: esperar, "Hmms various 2.wav", CC0, https://freesound.org/people/esperar/sounds/170766/ (recorded female vocal reactions). HQ preview retained as source. ParkThoughtful.wav excerpt 25.14-25.96 s; ParkResolved.wav excerpt 2.78-3.57 s. Uses falling, settled vocal cadences rather than the old questioning clip; natural playback pitch 1.0.
- Excerpts converted to mono PCM WAV, gently filtered 100-6500 Hz, peak-limited by normalization (.28 sigh, .32 other reactions), with 18 ms attack / 65 ms release. No synthesized voice.
- Thinking dots at 4.3/4.72/4.99: very quiet bubble cues only, no forced vocal reaction. "Nobody plays here anymore..." at 5.83: brief reflective murmur. "Even the fountain is dry." at 10.34: soft breathy sigh rather than repeated "oh". "Let's wake up the park!" at 12.64: short affirmative murmur rather than a confirmation notification.
- Girl dialogue bubble gains reduced to .22-.30; dot gains .10. Voice gains .60 / .55 / .65 through the existing .26 voice bus. Ashi's bubble and bark unchanged.
