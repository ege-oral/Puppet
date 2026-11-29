# Final fight: art to request from ChatGPT

The finale stage (`FinaleSet`) is still mostly grey boxes. Already drawn and in use: the
proscenium where he lands (`BG_Theatre`), the valances, the door curtains, the cage hand, the
grabbing hands and the cage states. Everything below replaces a box placeholder.

**How to use**
1. Open a **new ChatGPT chat**. Send the **style lock** first, and attach these as reference:
   `Characters/Coworker1.png`, `Backgrounds/BG_Street.png`, `UI/Menu/UI_MenuTitle.png` (the UNSTRUNG sign).
2. Then send the prompts **one per message**. Save each image under its file name in
   `Assets/_Game/Art/Finale/`, or just send them to me and I'll put them in.
3. If you get a checkerboard instead of transparency: *"make the background actually transparent
   (alpha), not a checkerboard pattern."*

---

## Style lock (first message)
```
We are making art for the final level of a 2D side-view puppet-theatre game. Match the attached images
EXACTLY: hand-drawn ink illustration with heavy cross-hatching, slightly wobbly brown-black outlines,
muted vintage palette (sepia, cream, deep velvet red, brass, dark wood), aged paper grain, storybook /
Edwardian look, flat straight-on side view (no perspective tilt, camera at eye level). The level is an
empty, abandoned puppet-theatre stage at night, everything stripped away, lit only by warm footlights
from below: moody and dark, but every object must still read clearly against a near-black background.
No text, no letters, no watermark, no frame/border in any image. Reply only "OK" and wait for my requests.
```

---

## 1. Back curtain (the whole length of the run) — `Finale_BackCurtain.png`
**1920 × 1080, opaque, must tile left-right** (it repeats along the 56-unit-long stage).
```
1920x1080. A heavy deep-red velvet theatre back curtain filling the entire image edge to edge, hanging
straight down in many tall vertical folds, seen straight on. Darker toward the top (lost in shadow),
warmer at the bottom where the footlights catch the folds. Faint dust and a few worn, threadbare patches.
Cross-hatching in the deep creases. It MUST tile seamlessly left-right: the left and right edges match
exactly. No stage floor, no rope, no tie-back, no text.
```

## 2. Stage floor — `Finale_StageFloor.png`
**1024 × 1024, opaque, must tile in both directions.**
```
1024x1024 seamless tileable texture, seen from straight above: old worn wooden theatre stage planks running
left to right, dark brown with scuffs, nail heads, chalk marks and faded tape marks, ink linework and
cross-hatching, sepia palette. Must tile seamlessly in both directions. No objects, no text.
```

## 3. Old scenery flats, leaning against the curtain (2 images)
**1024 × 1536 each, transparent.** These are the sets of Edmund's old life, turned around.

`Finale_Flat_A.png`
```
1024x1536, transparent background. A tall wooden theatre scenery flat seen FROM THE BACK, leaning slightly:
bare stretched canvas on a wooden frame with diagonal braces, a stage weight on its foot, a few paint drips
showing through and a faded chalk label scribble (no readable letters). Dusty, abandoned. Same ink style.
```
`Finale_Flat_B.png`
```
1024x1536, transparent background. Another theatre scenery flat, this time seen FROM THE FRONT but torn and
faded: a painted piece of a small apartment wall with a window (like a stage set of a cosy flat), the
canvas ripped at one corner showing the wooden frame behind it, paint peeling. Leaning slightly. Same style.
```

## 4. Pieces of his old life (props left on the empty stage)
All **transparent**, standing on the floor (bottom of the image = floor).

`Finale_OldBed.png` — 1536 × 768
```
1536x768, transparent background. A small wooden bed frame from a puppet-theatre set, seen from the side,
abandoned: bare mattress with a thin crumpled blanket half fallen off, dust, a cobweb in one corner,
a broken slat. Same ink/cross-hatch style.
```
`Finale_LampPost.png` — 512 × 1536
```
512x1536, transparent background. A stage-prop gas street lamp post, wooden and painted to look like iron,
seen from the side, slightly crooked, its glass panes cracked and the lamp unlit. Same style.
```
`Finale_Crate.png` — 768 × 768
```
768x768, transparent background. An old wooden prop crate, lid ajar, with a few things spilling out:
a tangle of marionette strings, a tiny wooden puppet hand, a rolled-up poster. Same style.
```

## 5. Fly rope with sandbag — `Finale_Sandbag.png`
**384 × 1536, transparent.**
```
384x1536, transparent background. A single theatre fly rope hanging straight down from the very top edge
of the image, with a heavy canvas sandbag tied on near the bottom with a knotted loop, and a short frayed
tail of rope below it. Side view, same ink/cross-hatch style.
```

## 6. Footlight — `Finale_Footlight.png`
**512 × 256, transparent.** Repeated along the front edge of the stage.
```
512x256, transparent background. One old brass theatre footlight seen from the audience side: a curved
metal hood shading a glowing warm bulb, the light spilling upward in a soft warm glow. Same style.
```

## 7. The little door at the end of the run (2 images)
**600 × 900, transparent.** Same size and framing for both, so they swap cleanly.

`Finale_Door_Closed.png`
```
600x900, transparent background. A small, plain wooden stage door in a simple wooden frame, closed, seen
straight on, a round brass knob, a bright sliver of warm light shining out from the gap underneath and
around its edges. It looks like the way out. Same ink/cross-hatch style.
```
`Finale_Door_Open.png`
```
The same door, same frame, same size and position, now swung open inward: the doorway is filled with
bright warm white-gold light, rays spilling out onto the floor. Transparent background, 600x900.
```

## 8. Foreground silhouette (close to the camera, very dark) — `Finale_ForegroundRail.png`
**1920 × 540, transparent.** Optional: the existing `Silhouette_*` drawings can also be reused here.
```
1920x540, transparent background. A near-black silhouette in the very front of a theatre: the edge of the
orchestra pit with a wooden rail, a music stand and the scroll of a cello sticking up, a coil of rope.
Almost solid dark brown-black with only faint ink edge highlights, so it frames the scene. No text.
```

---

### Priority
If you only do a few, do these first; they cover most of the screen: **1 (back curtain)**,
**2 (floor)**, **7 (door)**, then **4 (old-life props)**.
