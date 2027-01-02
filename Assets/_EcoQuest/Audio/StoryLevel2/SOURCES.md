# Level 2 story sound effects

Background ambience (new, downloaded from Pixabay, Pixabay Content License - free for commercial use, no attribution required):
- ParkWindLoop.mp3: "Wind ambience" by freesound_community (Pixabay sound 7073 page family), 2:56, gentle hollow wind for the grey park (Before_Level2_Story). https://pixabay.com/sound-effects/search/wind-ambience/
- ParkFountainLoop.mp3: "small fountain" by freesound_community, 0:45, gentle fountain trickle for the waking park (After_Level2_Story). https://pixabay.com/sound-effects/nature-small-fountain-7073/
- ParkFountain.wav: "water fountain_SF.wav" by tec_studio, Freesound 361926, CC BY 4.0 (https://creativecommons.org/licenses/by/4.0/), about 10 s loop used as the waking-park fountain (replaces ParkFountainLoop.mp3 playback). https://freesound.org/people/tec_studio/sounds/361926/
- ParkChildLaugh.wav: "Happy child laughing" from Mixkit, sound 2265, Mixkit Sound Effects Free License, about 2.4 s. Used quietly twice in After_Level2_Story at 8.6 s and 11.0 s for a little playground laughter; no attribution required. https://mixkit.co/free-sound-effects/children/
- After_Level2_Story now reuses the existing ParkWindLoop.mp3 as a very quiet wind layer; the Before_Level2_Story wind is unchanged.

Reused without changing any file (the same sound effects as the Level 1 story, so footsteps, dog bark and character voices stay identical):
- softStep (TayinSoftStep.wav), bark (Audio/Ashi/dog_barking_mono.wav), bubble (StoryLevel1/BubblePop.mp3), hmm (StoryLevel1/TayinHmm.mp3), oh (StoryLevel1/TayinSoftSurprise.wav), jump (KenneyPlatformer/sfx_jump.ogg), disappear/bubble, grow (KenneyPlatformer/sfx_magic.ogg), magic (story/519415__iridiuss__magical-focus-energy.wav), sparkle (story/880770__qvantor__cartoon-wink-sparkle.wav), birds (StoryLevel1/TownBirds.mp3), leaves (StoryLevel1/SummerLeaves.mp3), splash (Water/splash_01.ogg).

Music (changed for the Level 2 stories):
- Before_Level2_Story: Audio/BGM/Calmant.mp3 by Kevin MacLeod, CC BY 4.0. Played with Music-slider support and fade-in/fade-out; see Docs/Asset_Credits.md.
- After_Level2_Story: Audio/BGM/Touching%20Moments%20Four%20-%20Melody.mp3 by Kevin MacLeod, CC BY 4.0. Played with Music-slider support and fade-in/fade-out; see Docs/Asset_Credits.md.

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

## After first line: light happy voice (replaces the notification / questioning tone)
- After_Level2_Story first bubble "Park, wake up!" (1.02 s) now plays Audio/StoryAfter/AfterYipee.mp3: "yipee" by freesound_community, Pixabay sound 45360, https://pixabay.com/sound-effects/film-special-effects-yipee-45360/ (file https://cdn.pixabay.com/audio/2022/03/10/audio_77417e67df.mp3). Pixabay Content License. 1 s, joyful cartoon voice; used unchanged, gain .62, source volume .24. The Kenney confirmation_002 clip stays in the bank for other uses.

## Before first two lines: warm falling reactions (no question tone)
- First line "Nobody plays here anymore..." (5.83 s) now plays Audio/StoryBefore/BeforeAww.mp3: "disappointed aww" by kanyonwyvern, CC0, 1.58 s, https://freesound.org/people/kanyonwyvern/sounds/727358/ (preview https://cdn.freesound.org/previews/727/727358_15125504-hq.mp3). Replaces the rising "hmm" excerpt (ParkThoughtful).
- Second line "Even the fountain is dry." (10.34 s) has no voice clip any more - only the soft bubble pop.
- The first line is soft and falling, so the grey park sounds sad and warm instead of asking a question. ParkConcern / ParkResolved / ParkHappy are unchanged.

## After bark louder
- After_Level2_Story: bark source volume .34 -> .52, and every other layer ducks to 7% around the bark (was 15%), 160 ms lead-in and the same smooth recovery. Bark still stops before the recording's later barks.

## Latest bark and first-line alignment
After Level 2 keeps the same Ashi/dog_barking_mono.wav used by the other after-stories, and now also matches their .45-.80 s fade window. Playback level .54 (previously .52; other later after-stories .48). Background duck timing matches those after-stories: 120 ms lead, recovery .8-1.2 s after bark; floor remains 7%. Before Level 2 bark settings are unchanged. Before Level 2 first-line reaction now shares ParkGentleSigh.wav with Before Levels 3 and 4, replacing the low "aww"; see Audio/StoryBefore/SOURCES.md. The second line remains bubble-only.
