# Story audio synchronisation review

Scope: Before/After Levels 1-4. Visuals, dialogue strings, story clocks, gameplay and background music preserved.

- Before Level 4: removed orphan sparkle cues at 1.6, 6.2 and 11.2 seconds. The floating heart has no matching flash at those times. Kept colour-reveal sounds at 7.5 and 10.1.
- Dialogue reactions begin 60-140 ms after the corresponding bubble starts opening. Before Levels 2-4 share the gentle girl sigh at 5.84 seconds; quiet second lines remain quiet.
- Synced WAV copies remove leading/trailing silence and add short edge fades. No pitch shift, time stretching, synthesized voice or new music; original recordings and their source credits retained.
- Music ducking follows actual recording duration, including playback pitch. Each new reaction stops any stale reaction on its own voice channel.
- Jump/landing times compared against ArriveStory/CleanStory and the four clean directors. Ashi bark cues match visible Woof bubbles; the latest requested bark levels retained.

| Scene reaction | Audio start | Audio end | Bubble fade starts |
|---|---:|---:|---:|
| Before1 | 4.44 | 5.080 | 5.55 |
| Before2/3/4 | 5.84 | 7.060 | 7.40 |
| Before2 resolve | 12.64 | 13.430 | 14.00 |
| After1 | 1.04 | 1.660 | 2.50 |
| After2/3/4 opening | 1.04 | 2.380 | 2.50 |
| After2 happy | 11.64 | 12.553 | 13.60 |
| After3 yay | 11.24 | 12.230 | 13.20 |
| After4 power | 9.34 | 10.330 | 11.20 |
| After4 woohoo | 22.66 | 23.700 | 23.70 |

Source credits: StoryAfter/SOURCES.md (Yipee, Yay, Woohoo, Wow); StoryLevel1/SOURCES.md (Hmm); StoryBefore/SOURCES.md (girl sigh).

After Level 4 final adjustment: "Now our worlds are connected!" keeps its bubble cue at 20.4 s and existing background music; the 20.54 s Wow vocal cue is removed. Other cues and original source assets are unchanged.

## Worlds-connected line: background overlap correction
EndingPortalOut.wav lasts 5.2 s from its 18.5 s trigger. PCM inspection found its largest swell at story time approximately 20.5 s, overlapping the line at 20.4 s. PortalAfter alone now plays the opening at .13 (previously .24), smoothly fades it over 19.15-20.15 s and stops at 20.15 s, so the later swell cannot play beneath the line. The line's bubble gain is .28 at natural pitch 1.0 (previously 1.0 gain / 1.05 pitch). No Wow cue, new vocal, music change or visual change; jumps and their landings retain their original cues.
