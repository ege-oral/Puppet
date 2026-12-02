# UNSTRUNG

<p align="center">
  <img src="Cover.jpg" alt="Cover art: Edmund the marionette under a theater spotlight, a hand holding his strings, three pairs of scissors in the wings" width="720">
</p>

<p align="center">
  <a href="https://efe-oral.itch.io/unstrung"><strong>Play in the browser</strong></a>
  &nbsp;·&nbsp;
  Windows and Mac builds on the same page
  &nbsp;·&nbsp;
  <a href="https://itch.io/jam/41-playlab-2026">41 PlayLab 2026</a>
</p>

Every string can be cut.

Edmund is an office worker by day and a street accordionist by night. He is also a puppet. A giant hand works him on three strings, bronze, silver and gold, and its shadow follows him out of bed, into the office, and onto the street. You are that hand. Your job is to help him get free.

We made Unstrung in 48 hours for [41 PlayLab 2026](https://itch.io/jam/41-playlab-2026), hosted by the Kocaeli University Software Club at Kocaeli Teknopark. The theme was **controlling**. Three of us, sixteen games, **2nd place**. The jury kept coming back to the control scheme: almost the entire game is your fingers holding letters down.

<p align="center">
  <img src="Docs/images/menu.jpg" alt="Main menu on a puppet-theater stage. The banner reads: Do you believe you ever had a choice?" width="100%">
</p>
&nbsp;
<p align="center">
  <img src="Docs/images/home.jpg" alt="Edmund in his apartment, lifted over the bed by the hand" width="49%">
  &nbsp;
  <img src="Docs/images/office.jpg" alt="The office. Edmund and a coworker, each on their own strings" width="49%">
</p>
&nbsp;
<p align="center">
  <img src="Docs/images/chord.jpg" alt="One letter to press and hold, with the keyboard waiting underneath" width="49%">
  &nbsp;
  <img src="Docs/images/chord-held.jpg" alt="Three keys held at once: Q, T and A, marked on the keyboard" width="49%">
</p>

![Puppet gameplay demo](Docs/images/gameplay.gif)


## Three days, three pairs of scissors

Ashworth is a small Victorian town. Each day is the apartment, then the office, then the street. The scissors for each string are a different kind of trouble.

| String | How you get the scissors |
| --- | --- |
| Bronze | Busk on the street and earn the coins. |
| Silver | Forge Mr. Grimsby's signature, from memory, and open his cabinet. |
| Gold | Pay the entry fee and win the town's street music contest. |

Cut a string and Edmund's look changes. The keyboard does not get easier. When the last string comes off, the hand fights back.

## How it plays

It is a rhythm game. Fail a task and you retry on the next beat. The music keeps going. Nothing on screen tells you the rules. You learn by doing.

- **Balloon keys.** Letters float up and inflate. Hold them. A red DON'T means leave that key alone.
- **Command words.** Hold a whole word as a chord (`OBEY`, `NOD`, `SIT`) and Edmund acts it out.
- **Signature.** Trace a path across the keyboard like a pen. The next key has to go down before the last one comes up.
- **Bellows.** Hold and release Space on the beat to work the accordion, while the melody keys play.
- **Simon Says.** The arrow keys drag Edmund around.
- **The cursor.** A few moments need the mouse. One of them is a cursor that does not want to stay on the screen.

Letter keys, Space, and the arrows do almost all of the work. A full-size keyboard is the best way to play it. Laptop keyboards drop chords sooner.

## Six keys, and then the keyboard gives up

The mechanic is "hold these letters." A normal keyboard is bad at that.

The switches sit on a grid of wires. Press enough of them, or the wrong three, and another key never arrives at the computer. Six held keys is about as far as a regular keyboard will report, and plenty of combinations fail with fewer. Hold three corners of a rectangle on the key matrix and the fourth corner is invisible. Some boards lose a letter with only two keys down. We hit that limit in the jam, on the keyboards we actually had, and a player on a cheap membrane keyboard would hit the same wall.

Buying gaming keyboards was not a fix. The game had to stay inside what a normal keyboard can see.

- Tasks never ask for more than **four** letters held at once.
- A signature can cross five keys, but only the last two need to stay down. An older key still held gets a **let go** mark, because a fourth key often will not register while three are down.
- If the keyboard reports the next key a frame late, after the previous one has already lifted, a short grace period keeps the pen from blotting.
- Paper shapes skip the classic ghost rectangles, and letters that vanish on a lot of boards (F is a regular offender) are left out of the paths.
- When a balloon times out while other keys are already down, the first miss is treated as the keyboard. That balloon moves to a nearby letter and the timer starts again, with no fail. The same miss a second time is saved on that machine (`PlayerPrefs`), and the game stops asking for that combination.

The result is a finger-twister that still finishes on the keyboard it is being played on.

## Running the project

Unity **6000.6.8f1**. Open this folder as a project and press Play. The first scene in the build is `Assets/_Project/Scenes/MainMenu.unity`.

The playable build, including the browser version, is on [itch.io](https://efe-oral.itch.io/unstrung).

## Team

[Deniz](https://itch.io/profile/ddenizea), [Ege](https://github.com/ege-oral), and [Efe](https://efe-oral.itch.io).

Made with Unity for [41 PlayLab 2026](https://itch.io/jam/41-playlab-2026).
