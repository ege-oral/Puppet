using UnityEngine;

namespace Puppet.Apartment
{
    /// <summary>
    /// One stage set (apartment, office, street). All sets live in the same scene side by side;
    /// the hand carries Edmund between them (<see cref="StageDirector"/>). Extents are local to the
    /// set's transform. Builds its art at runtime (placeholders until Ege's art arrives) and owns
    /// its lighting, applied when Edmund arrives.
    /// </summary>
    public abstract class StageSet : MonoBehaviour
    {
        [Header("Stage extents (local x)")]
        [Tooltip("Left / right edge of the set: the walls. The camera never shows past these.")]
        public float minX = -10f, maxX = 10f;
        [Tooltip("How close to the walls Edmund can walk (his strings stick out past his body).")]
        public float wallPadding = 1.6f;
        [Tooltip("Where the hand lowers Edmund into this set.")]
        public float landingX;

        [Header("Exit (walk into this wall to leave)")]
        public bool exitOnLeft;
        [Tooltip("Set by gameplay (e.g. all morning tasks done).")]
        public bool exitOpen = true;
        [Tooltip("Next set in this scene (the hand carries him there)...")]
        public StageSet exitTo;
        [Tooltip("...or a scene to load once he is lifted out (placeholder for sets not built yet).")]
        public string exitScene;

        [Tooltip("Leaving this set ends the day: the hand carries him home for the night.")]
        public bool endsDay;

        [Header("Lighting")]
        public Color background = new(0.08f, 0.07f, 0.1f);
        public Color ambient = new(0.45f, 0.42f, 0.5f);
        public Color sunColor = new(1f, 0.9f, 0.78f);
        public float sunIntensity = 1f;

        public float X0 => transform.position.x;
        public float WorldMinX => X0 + minX;
        public float WorldMaxX => X0 + maxX;
        public float WalkMinX => WorldMinX + wallPadding;
        public float WalkMaxX => WorldMaxX - wallPadding;
        public float LandingX => X0 + landingX;
        /// <summary>Where he's lowered when coming home in the evening (defaults to the normal landing).</summary>
        public virtual float EveningLandingX => LandingX;

        [SerializeField, HideInInspector] bool built;
        /// <summary>The set's geometry exists (baked into the scene by the builder, or built at Play).</summary>
        public bool Built => built;

        protected virtual void Awake()
        {
            EnsureBuilt();
            Prims.UseWorldText(transform); // labels respect depth (no text through door posts)
        }

        public void EnsureBuilt()
        {
            if (built) return;
            built = true;
            Build();
        }

        protected abstract void Build();

        /// <summary>Called when Edmund arrives in this set.</summary>
        public virtual void ApplyLighting(Light sun, Camera cam)
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = ambient;
            if (cam != null) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = background; }
            if (sun != null)
            {
                sun.type = LightType.Directional;
                sun.color = sunColor;
                sun.intensity = sunIntensity;
                sun.shadows = LightShadows.Soft;
                sun.transform.rotation = Quaternion.Euler(45f, -30f, 0f);
            }
        }

        // ---------- Shared set-building helpers (Deniz's Prims boxes) ----------

        protected const float WallH = 4.6f;

        protected static void Room(Transform r, float minX, float maxX, Color floor, Color wall)
        {
            float w = maxX - minX, cx = (minX + maxX) * 0.5f;
            // Runs well past the walk line towards the camera, so no edge shows at the bottom of the frame.
            Prims.Box(r, "Floor", new Vector3(cx, -0.05f, -1f), new Vector3(w, 0.1f, 12f), floor);
            Prims.Box(r, "Wall", new Vector3(cx, WallH * 0.5f, 2.6f), new Vector3(w, WallH, 0.2f), wall);
            Prims.Box(r, "Baseboard", new Vector3(cx, 0.08f, 2.48f), new Vector3(w, 0.16f, 0.05f), Prims.Shade(wall, 0.65f));
        }

        /// <summary>A dark theatre wing at the end of a painted set (unlit, so it stays black).</summary>
        protected static void Wing(Transform r, float x) =>
            Prims.GlowBox(r, "Wing", new Vector3(x, WallH * 0.5f, 1.5f), new Vector3(0.2f, WallH + 1f, 2.6f), new Color(0.06f, 0.045f, 0.04f));

        protected static void SideWall(Transform r, float x) =>
            Prims.Box(r, "SideWall", new Vector3(x, WallH * 0.5f, 1.5f), new Vector3(0.2f, WallH, 2.4f), new Color(0.35f, 0.33f, 0.36f));

        protected static void Divider(Transform r, float x, Color c)
        {
            // Door frame between rooms, plus a dark post in the foreground: it slides past the
            // camera faster than the walls behind it, which is what sells the depth (parallax).
            Prims.Box(r, "PostBack", new Vector3(x, WallH * 0.5f, 2.35f), new Vector3(0.25f, WallH, 0.3f), c);
            Prims.Box(r, "Header", new Vector3(x, 2.55f, 2.2f), new Vector3(0.25f, 0.2f, 0.6f), c);
            Prims.Box(r, "PostFront", new Vector3(x, WallH * 0.5f, -1.4f), new Vector3(0.3f, WallH + 1f, 0.3f), Prims.Shade(c, 0.35f));
        }

        // ---- Close-up foreground: dark silhouettes right in front of the camera ----
        // At z = ForeZ (about 6 units from the camera) they sweep past ~2x faster than Edmund. Only x
        // within ~2.3 of where the camera can go is ever seen. Measured at z = -8 with the walk camera:
        // the frame's bottom edge is y ≈ 1.33 and its top edge y ≈ 4.0; Edmund's feet sit at 18% of the
        // screen. Bottom shapes reach ~14% of the screen (tops ≈ y 1.75), hanging shapes dip ~15% into
        // the top (bottoms ≈ y 3.5).
        protected const float ForeZ = -8f;
        protected static readonly Color ForeDark = new(0.1f, 0.075f, 0.065f);
        protected static readonly Color ForeLeaf = new(0.07f, 0.1f, 0.07f);
        const float BottomShift = -0.2f, TopShift = 0f;

        /// <summary>
        /// The drawn close-up silhouettes (theatre seats, footlights, a fern below; fly ropes above)
        /// in place of the box shapes. Works on a set that is already in the scene: the old shapes are
        /// switched off (kept), the silhouettes go in a "Silhouettes" child, re-running replaces them.
        /// </summary>
        public void ApplySilhouettes(Sprite seats, Sprite lamp, Sprite plant, Sprite ropes)
        {
            Transform f = transform.Find("Foreground (close-up)");
            if (f == null) f = ForegroundRoot(transform);
            var old = f.Find("Silhouettes");
            if (old != null) DestroyImmediate(old.gameObject);
            foreach (Transform c in f) c.gameObject.SetActive(false);
            var s = new GameObject("Silhouettes").transform;
            s.SetParent(f, false);

            // Content boxes of the drawings (px, top-left origin) and the world rows they span.
            // Frame at z = ForeZ: bottom edge y ≈ 1.33, top edge y ≈ 4.0 (see above).
            int i = 0;
            for (float x = minX - 1f; x <= maxX + 2f; x += 5.5f, i++)
            {
                switch (i % 4)
                {
                    case 0: Sil(s, "Seats", seats, x, new Rect(67, 118, 1402, 815), 0.9f, 1.85f); break;
                    case 1: Sil(s, "Footlights", lamp, x, new Rect(8, 844, 1520, 180), 1.15f, 1.55f); break;
                    case 2: Sil(s, "Fern", plant, x, new Rect(7, 11, 625, 1004), 0.9f, 2.05f); break;
                    case 3: Sil(s, "Footlights", lamp, x, new Rect(8, 844, 1520, 180), 1.15f, 1.55f); break;
                }
                if (i % 2 == 1) Sil(s, "FlyRopes", ropes, x + 1.5f, new Rect(86, 0, 1450, 980), 3.7f, 5.0f);
            }
        }

        protected static void Sil(Transform parent, string name, Sprite sp, float centreX, Rect content, float bottomY, float topY)
        {
            if (sp == null) return;
            float wpp = (topY - bottomY) / content.height; // world units per drawing pixel
            float cx = content.x + content.width * 0.5f, cy = content.y + content.height * 0.5f;
            var pos = new Vector3(centreX + (sp.rect.width * 0.5f - cx) * wpp,
                                  bottomY + content.height * 0.5f * wpp + (cy - sp.rect.height * 0.5f) * wpp, ForeZ);
            var sr = InkArt.Add(name, parent, sp, pos, 40); // over everything: it's right in front of the camera
            sr.transform.localScale = Vector3.one * (wpp * sp.pixelsPerUnit);
        }

        protected static Transform ForegroundRoot(Transform r)
        {
            var f = new GameObject("Foreground (close-up)").transform;
            f.SetParent(r, false);
            f.gameObject.AddComponent<ForegroundFollow>();
            return f;
        }

        protected static Transform Fore(Transform parent, string name, Vector3 pos, Vector3 size, Color c, PrimitiveType type = PrimitiveType.Cube)
        {
            pos.y += pos.y > 3f ? TopShift : BottomShift;
            // Unlit flat colour: reads as a matte theater silhouette, never a shiny 3D blob.
            var t = Prims.GlowBox(parent, name, pos, size, c, type);
            // No shadows: a shape this close to the light would throw huge blots across the set.
            foreach (var rend in t.GetComponentsInChildren<Renderer>())
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return t;
        }

        protected static Transform Door(Transform parent, string name, float x, Color c)
        {
            var d = new GameObject(name).transform;
            d.SetParent(parent, false);
            d.localPosition = new Vector3(x, 0f, 0f);
            Prims.Box(d, "DoorFrame", new Vector3(0f, 1.15f, 2.47f), new Vector3(1.2f, 2.35f, 0.06f), Prims.Shade(c, 0.6f));
            Prims.Box(d, "Door", new Vector3(0f, 1.1f, 2.44f), new Vector3(1.0f, 2.2f, 0.06f), c);
            Prims.Box(d, "Knob", new Vector3(0.35f, 1.05f, 2.4f), Vector3.one * 0.08f, new Color(0.85f, 0.75f, 0.3f), PrimitiveType.Sphere);
            var glow = InkArt.Add("Glow", d, InkArt.Glow(), new Vector3(0f, 1.2f, 2.3f), 0, new Color(1f, 0.85f, 0.5f, 0f));
            glow.transform.localScale = Vector3.one * 3f;
            return d;
        }
    }
}
