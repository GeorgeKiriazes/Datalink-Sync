# Play Tunes: what the watch can do

## Which models
Only the **Data Link 150 and 150s** can receive new sounds. The 50 and 70 have fixed sounds, and the other supported
devices only let the PC switch chimes on and off. The button is grey for those.

## How it works
Sounds are sent as a *sound theme*, the same format as the original's `.SPC` files. A theme sets the sounds for ten
moments, such as an alarm or the hourly chime. Play Tunes takes the theme chosen in Watch Sounds and replaces the sounds
for the moments you tick with your melody.

| Bytes | Meaning |
|---|---|
| 1 | number of parts, *n* |
| 10 | for each of the ten moments, the position of its first part |
| *n* | how often each part repeats; the top bit marks the last part of a sound |
| *n* | position of each part's notes |
| rest | notes, one byte each: upper half the tone, lower half the length; 0 ends a part |
| 1 | a tone the watch uses itself |

Files start with four extra bytes, `25 04 19 69`. This was worked out from the ten themes that came with the original,
and agrees with John Toebes' published example of the default theme.

## Notes
The buzzer has 14 tones, one at a time. Each is the watch's 32,768 Hz crystal divided by a whole number, which is why
only C, D, F and G# exist.

| Code | Note | Hz | Code | Note | Hz |
|---|---|---|---|---|---|
| B | G#4 | 410 | 9 | G#6 | 1638 |
| E | D5 | 585 | 3 | C7 | 2048 |
| 7 | F5 | 683 | C | D7 | 2341 |
| A | G#5 | 819 | 5 | F7 | 2730 |
| 1 | C6 | 1024 | 8 | G#7 | 3276 |
| D | D6 | 1170 | 2 | C8 | 4096 |
| 6 | F6 | 1365 | 4 | F8 | 5461 |

Code F is a rest. The frequencies are the ones the original software passes to the PC speaker when it previews a theme.
They were recorded by running it with a test theme that contains every tone. Two other sources agree: John Toebes' tone
names, and the notes of the demo "Watch Out" by Pasi Toska, which plays music on an unmodified Data Link 150 and describes the
sound hardware as "capable of producing 14 different tones, one at a time".

## Length
A note lasts 1 to 15 steps. The original previews a step as 65 ms. The watch's exact speed has not been measured.

## Memory
- Positions are single bytes, so a theme can be at most 255 bytes: about 200 notes and rests.
- Themes share 804 bytes with the WristApp. With the Stopwatch (714 bytes) only 90 bytes are left.
- A long theme can overwrite the end of a large WristApp that is already in the watch. The app remembers the size of the
  last WristApp it sent and warns first.

## Importing ringtones
RTTTL ringtones are moved to the key in which most notes exist on the watch; the others become the nearest tone.
Melodies built on few notes survive this well, others change noticeably.
