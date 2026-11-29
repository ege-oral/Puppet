using System.Collections.Generic;
using UnityEngine;

namespace Puppet.Apartment
{
    /// <summary>
    /// The final environment: a bare puppet-theatre stage, everything pulled away. Long, so Phase 1
    /// (run right, dodging the shadow fists) has room; the little door at the far right is where
    /// the real hand waits (Phase 2).
    ///   landing 0 | the long run 0..48 | the door at 50
    /// </summary>
    public class FinaleSet : StageSet
    {
        static readonly Color Plank = new(0.3f, 0.2f, 0.13f);
        static readonly Color PlankDark = new(0.24f, 0.16f, 0.1f);
        static readonly Color Velvet = new(0.22f, 0.05f, 0.07f);      // deep red stage velvet
        static readonly Color VelvetFold = new(0.3f, 0.07f, 0.09f);
        static readonly Color FlatWood = new(0.55f, 0.45f, 0.32f);
        static readonly Color Canvas = new(0.72f, 0.66f, 0.55f);
        static readonly Color Rope = new(0.6f, 0.52f, 0.38f);
        static readonly Color Footlight = new(1f, 0.85f, 0.55f);

        [Header("Painted theatre (Assets/_Game/Art): the proscenium where he lands, valances, door curtains")]
        public Sprite theatreSprite;
        public Sprite curtainLSprite, curtainRSprite, valanceSprite;

        [Header("Drawn finale (Assets/_Game/Art/Finale): replaces the boxes; empty = the box stays")]
        [Tooltip("Velvet back curtain, repeated along the whole run (Finale_BackCurtain).")]
        public Texture2D backCurtainTexture;
        [Tooltip("Plank stage floor, tiled (Finale_StageFloor).")]
        public Texture2D stageFloorTexture;
        [Tooltip("The old scenery flats leaning on the curtain: the back of one, a torn apartment wall.")]
        public Sprite flatASprite, flatBSprite;
        [Tooltip("Pieces of his old life left on the empty stage.")]
        public Sprite oldBedSprite, lampPostSprite, crateSprite;
        [Tooltip("Fly rope with its sandbag, hanging from the dark.")]
        public Sprite sandbagSprite;
        [Tooltip("One footlight along the front edge (repeated).")]
        public Sprite footlightSprite;
        [Tooltip("The little door at the end: closed (light under it), and open onto light (when he's free).")]
        public Sprite doorClosedSprite, doorOpenSprite;
        [Tooltip("Close-up silhouette: the orchestra pit rail, music stand and cello (in place of the footlight silhouettes).")]
        public Sprite foregroundRailSprite;

        /// <summary>The door at the end of the run (Phase 2 waits behind it).</summary>
        [field: SerializeField, HideInInspector] public Transform EndDoor { get; private set; }

        void Reset()
        {
            minX = -4f; maxX = 52f; landingX = 0f;
            background = new Color(0.01f, 0.01f, 0.02f);
            ambient = new Color(0.22f, 0.18f, 0.2f);
            sunColor = new Color(1f, 0.85f, 0.65f);
            sunIntensity = 0.45f;
        }

        protected override void Awake()
        {
            base.Awake();
            DressFinale();
        }

        // ---------- Drawn finale over the box placeholders ----------

        /// <summary>
        /// Swaps the finale's box placeholders for the drawings that are assigned. Works on the set
        /// already baked into the scene (the boxes are only switched off), and only adds what's
        /// missing, so it's safe to run again (also at Play).
        /// </summary>
        [ContextMenu("Dress Finale (bake the drawn art into the scene)")]
        public void DressFinale()
        {
            var r = transform;

            // Floor and back curtain: the drawn textures repeated over the long boxes (unlit, like the street road).
            if (stageFloorTexture != null && Tile(r.Find("Stage"), stageFloorTexture, "Finale Stage Floor",
                    s => new Vector2(s.x / 2.6f, s.z / 2.6f * 0.5f), new Color(0.78f, 0.78f, 0.78f)))
                foreach (Transform c in r) if (c.name == "Seam") Hide(c);
            if (backCurtainTexture != null && Tile(r.Find("Curtain"), backCurtainTexture, "Finale Back Curtain",
                    s => new Vector2(s.x / (s.y * backCurtainTexture.width / backCurtainTexture.height), 1f), new Color(0.85f, 0.85f, 0.85f)))
                foreach (Transform c in r) if (c.name == "Fold") Hide(c);

            // The old scenery flats (alternating the two drawings), with their braces and battens.
            int flat = 0;
            foreach (var t in Children("Flat"))
            {
                var sp = flat++ % 2 == 0 ? flatASprite : flatBSprite;
                if (sp == null || !Hide(t)) continue;
                float x = t.localPosition.x;
                foreach (Transform c in r) if ((c.name is "Brace" or "Batten") && Mathf.Abs(c.localPosition.x - x) < 0.2f) Hide(c);
                Place(r, "FlatArt", sp, x, 0f, 3.5f, 2.2f, -30);
            }
            // Pieces of his old life.
            ByWidth("OldBed", oldBedSprite, 2.6f, 1.6f);
            ByHeight("OldPost", lampPostSprite, 3.6f, 1.8f);
            ByWidth("OldCrate", crateSprite, 1.0f, 1.4f);

            // Fly ropes with their sandbags.
            if (sandbagSprite != null)
                foreach (var t in Children("Sandbag"))
                {
                    if (!Hide(t)) continue;
                    float x = t.localPosition.x;
                    foreach (Transform c in r) if (c.name == "FlyRope" && Mathf.Abs(c.localPosition.x - x) < 0.1f) Hide(c);
                    Place(r, "SandbagArt", sandbagSprite, x, 2.7f, 4.6f, 1.8f, -32);
                }
            // Footlights along the front edge (the point lights stay).
            if (footlightSprite != null)
                foreach (var t in Children("Hood"))
                {
                    if (!Hide(t)) continue;
                    float x = t.localPosition.x;
                    foreach (Transform c in r) if (c.name == "Footlight" && Mathf.Abs(c.localPosition.x - x) < 0.1f) Hide(c);
                    Place(r, "FootlightArt", footlightSprite, x, 0f, 0.5f, -5.6f, 30);
                }

            // The little door at the end (its curtains stay in front of it).
            if (doorClosedSprite != null && EndDoor != null && EndDoor.Find("DoorArt") == null)
            {
                foreach (var n in new[] { "DoorFrame", "Door", "Knob", "Sliver" }) { var c = EndDoor.Find(n); if (c != null) Hide(c); }
                Place(EndDoor, "DoorArt", doorClosedSprite, 0f, 0f, 2.5f, 2.42f, -26);
            }

            // Close-up foreground: the orchestra pit rail in place of the footlight silhouettes.
            var sil = r.Find("Foreground (close-up)/Silhouettes");
            if (foregroundRailSprite != null && sil != null)
                foreach (Transform c in sil)
                {
                    if (c.name != "Footlights" || !c.gameObject.activeSelf) continue;
                    c.gameObject.SetActive(false);
                    Sil(sil, "PitRail", foregroundRailSprite, c.localPosition.x, new Rect(8, 120, 1984, 547), 0.9f, 1.95f);
                }
        }

        /// <summary>He's free: the little door swings open onto light.</summary>
        public void OpenDoor()
        {
            if (EndDoor == null) return;
            var art = EndDoor.Find("DoorArt")?.GetComponent<SpriteRenderer>();
            if (art != null && doorOpenSprite != null) art.sprite = doorOpenSprite; // same canvas: swaps in place
            var light = EndDoor.Find("Light")?.GetComponent<Light>();
            if (light != null) { light.intensity *= 2.5f; light.range *= 1.5f; }
        }

        List<Transform> Children(string name)
        {
            var list = new List<Transform>();
            foreach (Transform c in transform) if (c.name == name) list.Add(c);
            return list;
        }

        void ByWidth(string box, Sprite sp, float width, float z)
        {
            var t = transform.Find(box);
            if (sp == null || t == null || !Hide(t)) return;
            Place(transform, box + "Art", sp, t.localPosition.x, 0f, width * sp.rect.height / sp.rect.width, z, -28);
        }

        void ByHeight(string box, Sprite sp, float height, float z)
        {
            var t = transform.Find(box);
            if (sp == null || t == null || !Hide(t)) return;
            Place(transform, box + "Art", sp, t.localPosition.x, 0f, height, z, -28);
        }

        // A drawn texture repeated on a flat quad laid over a long box (a cube's faces map textures
        // sideways), the box switched off. False if it was already done (or there's no box).
        static bool Tile(Transform box, Texture2D tex, string name, System.Func<Vector3, Vector2> repeats, Color tint)
        {
            if (box == null || box.parent.Find(box.name + "Art") != null) return false;
            var s = box.localScale;
            bool flat = s.y < s.z; // the floor lies flat; the curtain stands up
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = box.name + "Art";
            var col = q.GetComponent<Collider>();
            if (Application.isPlaying) Destroy(col); else DestroyImmediate(col);
            var t = q.transform;
            t.SetParent(box.parent, false);
            if (flat)
            {
                t.localPosition = new Vector3(box.localPosition.x, box.localPosition.y + s.y * 0.5f + 0.001f, box.localPosition.z);
                t.localRotation = Quaternion.Euler(90f, 0f, 0f); // facing up
                t.localScale = new Vector3(s.x, s.z, 1f);
            }
            else
            {
                t.localPosition = new Vector3(box.localPosition.x, box.localPosition.y, box.localPosition.z - s.z * 0.5f - 0.001f);
                t.localScale = new Vector3(s.x, s.y, 1f); // a quad faces the camera (-z) as it is
            }
            var m = new Material(Prims.Glow(Color.white)) { name = name };
            m.SetTexture("_BaseMap", tex);
            m.SetTextureScale("_BaseMap", repeats(s));
            m.SetColor("_BaseColor", tint);
            var rend = q.GetComponent<Renderer>();
            rend.sharedMaterial = m;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Hide(box);
            return true;
        }

        // Switches a placeholder's renderers off (kept in the scene). False if it was already off.
        static bool Hide(Transform t)
        {
            bool any = false;
            foreach (var rend in t.GetComponentsInChildren<Renderer>(true))
            {
                if (rend is SpriteRenderer) continue;
                any |= rend.enabled;
                rend.enabled = false;
            }
            return any;
        }

        protected override void Build()
        {
            var r = transform;
            float len = maxX - minX, mid = (minX + maxX) * 0.5f;

            // Bare plank stage floor, extended toward the camera; an orchestra-pit drop in front.
            Prims.Box(r, "Stage", new Vector3(mid, -0.05f, -1.5f), new Vector3(len, 0.1f, 9f), Plank);
            for (float x = minX; x < maxX; x += 1.2f)
                Prims.Box(r, "Seam", new Vector3(x, 0.001f, -1.5f), new Vector3(0.03f, 0.005f, 9f), PlankDark);
            Prims.Box(r, "StageLip", new Vector3(mid, -0.3f, -6f), new Vector3(len, 0.5f, 0.15f), PlankDark);

            // The black back curtain, in folds.
            Prims.Box(r, "Curtain", new Vector3(mid, 3.5f, 2.6f), new Vector3(len, 7f, 0.1f), Velvet);
            for (float x = minX + 0.6f; x < maxX; x += 1.4f)
                Prims.Box(r, "Fold", new Vector3(x, 3.5f, 2.5f), new Vector3(0.35f, 7f, 0.12f), VelvetFold);
            // Dark wings at both ends (unlit, so they stay black).
            foreach (float x in new[] { minX, maxX })
                Prims.GlowBox(r, "Wing", new Vector3(x, 3.5f, 1.5f), new Vector3(0.2f, 7f, 2.6f), new Color(0.03f, 0.02f, 0.02f));

            // Stripped scenery: the old sets, leaning against the curtain with their backs to us.
            float[] flats = { 6f, 15f, 27f, 38f };
            for (int i = 0; i < flats.Length; i++)
            {
                float x = flats[i];
                var flat = Prims.Box(r, "Flat", new Vector3(x, 1.6f, 2.2f), new Vector3(2.2f, 3.2f, 0.06f), Canvas);
                flat.localRotation = Quaternion.Euler(-8f, i % 2 == 0 ? 6f : -6f, 0f);
                Prims.Box(r, "Brace", new Vector3(x, 1.6f, 2.15f), new Vector3(0.12f, 3.0f, 0.08f), FlatWood);
                Prims.Box(r, "Batten", new Vector3(x, 1.6f, 2.15f), new Vector3(2.1f, 0.1f, 0.08f), FlatWood);
            }
            // A dusty piece of Edmund's old life: a bed frame, a lamp post, a crate.
            Prims.Box(r, "OldBed", new Vector3(10.5f, 0.35f, 1.6f), new Vector3(2.2f, 0.4f, 1.0f), new Color(0.32f, 0.26f, 0.22f));
            Prims.Box(r, "OldPost", new Vector3(21f, 1.7f, 1.8f), new Vector3(0.1f, 3.4f, 0.1f), new Color(0.12f, 0.12f, 0.13f));
            Prims.Box(r, "OldCrate", new Vector3(33f, 0.3f, 1.4f), new Vector3(0.7f, 0.6f, 0.6f), new Color(0.4f, 0.3f, 0.18f));

            // Fly ropes and sandbags hanging from the dark above.
            for (float x = minX + 3f; x < maxX - 2f; x += 4.5f)
            {
                Prims.Box(r, "FlyRope", new Vector3(x, 6f, 1.8f), new Vector3(0.03f, 6f, 0.03f), Rope);
                Prims.Box(r, "Sandbag", new Vector3(x, 3.1f, 1.8f), new Vector3(0.35f, 0.45f, 0.3f), new Color(0.45f, 0.38f, 0.28f), PrimitiveType.Sphere);
            }

            // Footlights along the front edge: the only warm light, low and theatrical.
            for (float x = minX + 1f; x < maxX; x += 2.5f)
            {
                Prims.Box(r, "Hood", new Vector3(x, 0.12f, -5.6f), new Vector3(0.5f, 0.24f, 0.3f), new Color(0.1f, 0.09f, 0.08f));
                Prims.GlowBox(r, "Footlight", new Vector3(x, 0.15f, -5.42f), new Vector3(0.38f, 0.1f, 0.04f), Footlight);
            }
            for (float x = minX + 4f; x < maxX; x += 9f)
                Prims.PointLight(r, new Vector3(x, 0.8f, -3.5f), Footlight, 9f, 1.6f);

            // The little door at the end: plain wood, a sliver of light under it.
            EndDoor = Door(r, "EndDoor", maxX - 2f, new Color(0.3f, 0.22f, 0.15f));
            Prims.GlowBox(EndDoor, "Sliver", new Vector3(0f, 0.02f, 2.38f), new Vector3(0.9f, 0.03f, 0.02f), new Color(1f, 0.9f, 0.7f));
            Prims.PointLight(EndDoor, new Vector3(0f, 1.2f, 1.2f), new Color(1f, 0.85f, 0.6f), 4f, 1.2f);

            Painted(r);

            // Close-up foreground: the dark edge of the proscenium and a hanging rope.
            var f = ForegroundRoot(r);
            Fore(f, "ProsceniumL", new Vector3(minX + 1.5f, 3f, ForeZ), new Vector3(1.6f, 6f, 0.3f), ForeDark);
            Fore(f, "PitRail", new Vector3(14f, 0.9f, ForeZ), new Vector3(3f, 0.1f, 0.1f), ForeDark);
            Fore(f, "HangingRope", new Vector3(25f, 4f, ForeZ), new Vector3(0.06f, 4f, 0.06f), ForeDark);
            Fore(f, "Stool", new Vector3(36f, 0.6f, ForeZ), new Vector3(0.7f, 1.2f, 0.7f), ForeDark, PrimitiveType.Cylinder);
        }

        // ---------- Painted theatre ----------

        static SpriteRenderer Place(Transform r, string name, Sprite sp, float x, float bottomY, float height, float z, int order)
        {
            float k = height / (sp.rect.height / sp.pixelsPerUnit);
            var sr = InkArt.Add(name, r, sp, new Vector3(x, bottomY + height * 0.5f, z), order);
            sr.transform.localScale = Vector3.one * k;
            return sr;
        }

        void Painted(Transform r)
        {
            // Where he lands: the old proscenium arch with its spotlight. Its painted stage floor
            // (row 700 of 941) sits on the real floor; everything below that hides under the planks.
            if (theatreSprite != null)
            {
                const float floorRow = 700f, aboveFloor = 5.6f;
                float h = aboveFloor * theatreSprite.rect.height / floorRow;
                Place(r, "Proscenium", theatreSprite, landingX, aboveFloor - h, h, 2.3f, -40); // in front of the velvet folds
            }
            // Swagged valances along the top of the whole run (overlapping, so the ends tuck in).
            if (valanceSprite != null)
                for (float x = 9.5f; x < maxX + 3f; x += 5.4f)
                    Place(r, "Valance", valanceSprite, x, 4.15f, 1.3f, 2.25f, -35);
            // The little door at the end, between a pair of tied-back curtains.
            if (curtainLSprite != null) Place(r, "DoorCurtainL", curtainLSprite, maxX - 2.7f, 0f, 4.8f, 2.0f, -24);
            if (curtainRSprite != null) Place(r, "DoorCurtainR", curtainRSprite, maxX - 1.3f, 0f, 4.8f, 2.0f, -24);
        }
    }
}
