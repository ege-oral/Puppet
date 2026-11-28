# Puppet — Game Design (living doc)

Game jam, theme **"controlling"**. WebGL on itch.io. Finger-twister fun first, story second.

## Pillars
- **Momentum.** It plays like a rhythm game. Failing means an instant retry, never a harsh punishment, and the music never stops.
- **Minimal text, teach by doing.** No instructions on screen. "DON'T" and speech bubbles are the exceptions.
- **Not linear.** Free order, overlapping tasks and choices inside every set. Momentum ≠ a corridor.

## Story
Edmund, a 9-to-5 office worker and street musician (accordion), is a puppet. A visible hand controls him with **bronze, silver and gold strings**, and its shadow is always upon him. The hand stands for the player.

**Goal:** get three scissors and cut the three strings.

All three pairs sit in **Old Mortimer's** pawnshop window. Bronze is cheap; silver and gold are priced absurdly on purpose, so the player thinks they can never afford them.

| String | How you get the scissors | Where |
|---|---|---|
| Bronze | **Bought** with busking coins (that pair leaves the window) | Street, Day 1 |
| Silver | **Forged**: trace Mr. Grimsby's signature from memory to open his cabinet (his own T.G. shears) | Office, Day 2 |
| Gold | **Won** at the street music contest (a trophy pair). The entry fee is paid with saved coins | Street, Day 3 |

The scissors you obtain must look clearly different from the ones in the window.

**Boss fight** (to be designed): phase 1 is the hand's shadow from above, phase 2 is the hand itself (rings, brass knuckles).

**Ending** (the word is to be decided with the team): Edmund is free, walks into Mortimer's puppet shop and picks up an old puppet. He turns to the camera (4th wall), and the keys press themselves, spelling **OBEY** or **DANCE**.

**Names** are Victorian: Edmund, Mr. Thaddeus Grimsby (boss), Old Mortimer (pawnbroker), the town of Ashworth.

## Structure: 3 days × (apartment → office → street)
A cutscene takes you back home between days. Every revisit must add something new.

| | Apartment | Office | Street |
|---|---|---|---|
| Day 1 | Balloon tasks (shower, coffee, breakfast, accordion), Simon Says (getting dressed) | Command words (OBEY, NOD, SIT), Signature (your contract) | Bellows performance → coins → buy bronze, cut |
| Day 2 | Simon Says, but the hand yanks the wrong way. More DON'Ts | Crueler words, Deniz's cursor escape, forged signature, type **NO** → cut silver | Bellows with the shadow covering keys. Contest poster |
| Day 3 | Tug of war to get out of bed | Your own words (resignation), sign it | Contest → gold scissors → cut → boss |

## Mechanics
1. **Balloon keys** (core): hold the letters as they inflate, never press the DON'T letters. Swaps, beat-perfect grabs.
2. **Simon Says**: the arrow keys drag Edmund in that direction.
3. **Cursor escape** (Deniz): steer the mouse cursor out of the files.
4. **Signature**: trace a path across the keyboard. At least one key on the path must be held at all times.
5. **Bellows**: hold and release **Space** on the beat to keep the air meter in the healthy zone while the melody keys play.
6. **Command words**: real words, with every letter held as a chord. Edmund acts them out.

**Hand escalation:** *Guide* (Day 1, it points the way) is decided. Yank, shadow, tangle and poke are modifiers to playtest, and each must be switchable on and off. The hand looks angrier each day (lower, bigger shadow, accessories).

Cutting a string changes **only Edmund's look**, never the keyboard.

**NPCs are puppets too:** their hands are small, desaturated, cropped by the top of the screen and cast no shadow. Only Edmund's hand casts a shadow.

## Presentation
- **2.5D side view, a puppet theater.** Ege's 2D sprites sit on layered sets, with a low-FOV perspective camera.
- **Movement:** hold **Left/Right**; the hand drags Edmund. Stations come in **free order** (the hand's Guide glows on the order it prefers). **Overlapping timed tasks** (the kettle boils while you shower). Up enters a door into a back room. 1–2 optional interactions per set, and each day remixes the set.
- **Entering a set:** the hand lifts Edmund up into the fly space, the set swaps, and he's lowered into the **middle** of the next set, with stations on both sides.
- **Camera (Cinemachine 3):**
  - Following: dead zone, lookahead with eased turnarounds, critically damped motion, and a vertical lock that ignores hops.
  - Framing: a soft confiner at the set edges, and "station magnetism" that drifts the frame toward a nearby station.
  - Tasks: one ease-in-out blend into the task framing, with the keyboard sliding in on the same curve.
  - Set changes: a continuous crane move, never a cut.

## Economy (first guesses, tune in playtests)
| Item | Price |
|---|---|
| Street performance | about 8–15 coins, scaled by score |
| Bronze scissors | 12 |
| Silver scissors | 999 |
| Gold scissors | 9999 |
| Contest entry fee | 15 |

## Project layout (Efe's part)
- `Assets/_Project/Scripts/Core`: beat clock, music, shake, events, audio, key layout
- `Assets/_Project/Scripts/Puppet`: Edmund's rig
- `Assets/_Project/Scripts/Mechanics/<Mechanic>`: one folder per mechanic (Balloons for now)
- `Assets/_Project/Scripts/Stage`: sets, stations, walking, set changes
- `Assets/_Game` (Ege: keyboard UI, art, font) and `Assets/_Kukla` (Deniz: story prototype, cursor escape) are left as they are.
