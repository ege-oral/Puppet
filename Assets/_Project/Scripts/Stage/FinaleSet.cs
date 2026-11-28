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
