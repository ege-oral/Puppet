# Main menu: art to request from ChatGPT

The menu works now with placeholders. Save each image under the file name given, in
`Assets/_Game/Art/UI/Menu/`, then run **Puppet ▸ Build Main Menu** again. The builder picks the
files up by name. You can also drag them straight into the slots on the `Main Menu` object in
`MainMenu.unity`.

The Start and Music buttons already use the existing `UI_Button` / `UI_ButtonPressed` frames, so
no button art is needed.

Shared style line (it's already included in every prompt below):
> hand-inked illustration, dark brown ink linework with cross-hatching, warm sepia and cream aged-paper palette (cream #F7E6C7, paper #E6CCA3, ink #291C17, rust #DB662E, wood #8C5C38, brass #D9A84D), old puppet-theatre look, slightly rough hand-drawn edges, no gradients, no photorealism

---

## 1. Title logo: `UI_MenuTitle.png` (needed most)
**Size:** 1600 × 640 px, **transparent background** (PNG with alpha).

> A hanging wooden theatre sign that reads "PUPPET" in large, bold, old-fashioned decorative serif lettering, hand-inked in dark brown with cross-hatched shading. The sign is cream aged paper inside a carved wooden frame with curly baroque corners, small brass nails, and a little fleur-de-lis ornament above and below the word. Two thin ropes rise straight up from the top corners and leave the top edge of the image, as if the sign is a marionette hanging from strings. Same style as a vintage puppet-theatre poster. Hand-inked illustration, dark brown ink linework with cross-hatching, warm sepia and cream aged-paper palette, slightly rough hand-drawn edges, no gradients, no photorealism. Centered, fully transparent background, no shadow on the background, 1600×640 PNG.

## 2. Menu backdrop: `UI_MenuBackdrop.png`
**Size:** 1920 × 1080 px, **opaque** (no transparency).

> A small old puppet-theatre stage seen straight on, empty, for a game title screen. Heavy dark-red velvet curtains drawn open on both sides with rope tie-backs, a carved wooden proscenium arch at the top with a brass ornament in the middle, worn wooden stage floor boards at the bottom, and a soft warm spotlight pool in the centre. The middle of the image is calm and dark so a title sign and two buttons can sit on top of it; keep the centre free of detail. Hand-inked illustration, dark brown ink linework with heavy cross-hatching in the shadows, warm sepia and cream aged-paper palette with muted rust-red curtains, slightly rough hand-drawn edges, no gradients, no photorealism, no text, no characters. 1920×1080, 16:9.

## 3. Music on icon: `UI_MusicOn.png`
**Size:** 256 × 256 px, **transparent background**.

> A small icon of an old brass gramophone horn (or a speaker) with three curved sound lines coming out of it, hand-inked in dark brown with cross-hatched shading, brass-yellow and cream fill. Simple, bold and readable at small size, thick ink outline. Hand-inked illustration style, sepia and cream palette, old puppet-theatre look, no gradients, no text. Centered on a fully transparent background, 256×256 PNG.

## 4. Music off icon: `UI_MusicOff.png`
**Size:** 256 × 256 px, **transparent background**. Generate it right after #3, in the same chat, so the two match.

> The same brass gramophone horn icon as before, same size, angle and style, but with no sound lines and a bold hand-inked rust-red X (or a diagonal slash) next to it to show the music is off. Thick dark brown ink outline, cross-hatched shading, sepia and cream palette. Centered on a fully transparent background, 256×256 PNG.

## 5. Opening curtain: `UI_CurtainLeft.png` (for the Start transition)
**Size:** 1024 × 1188 px (portrait), **opaque** is fine. The game mirrors it for the right side,
so one image is enough. If you also want a different right panel, save it as `UI_CurtainRight.png`.

> One single panel of a heavy theatre stage curtain, hanging straight down and filling the whole image edge to edge, for a puppet theatre. Deep muted rust-red velvet with many vertical folds, the folds gathered slightly tighter at the top, a gold-brass tasselled fringe running along the bottom edge, and a clean vertical hem along the right edge (the side where it meets the other curtain). Hand-inked illustration, dark brown ink linework, cross-hatching in the deep creases, warm sepia and cream aged-paper palette (velvet red #9A2619, brass #D9A84D, ink #291C17), slightly rough hand-drawn edges, matching an old puppet-theatre poster. No rope tie-back, no stage, no background, no text, not drawn open: the curtain fills the frame. 1024×1188, portrait.

---

### Tips
- ChatGPT often draws a checkerboard instead of real transparency. If that happens, say "make the background actually transparent (alpha), not a checkerboard pattern", or remove the background afterwards.
- If the lettering comes out wrong, ask again with "the word must be exactly PUPPET, spelled P-U-P-P-E-T".
- Import settings: the builder switches the textures to Sprite (2D and UI) on its own.
