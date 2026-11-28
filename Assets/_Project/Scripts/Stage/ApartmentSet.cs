using Kukla;
using UnityEngine;

namespace Puppet.Apartment
{
    /// <summary>
    /// Edmund's apartment as a side-view stage set (Deniz's Kukla.Prims boxes, lighting and colours).
    /// Laid out so Edmund lands in the middle (his bed) and the tasks sit on both sides:
    ///   living room -20..-13 (accordion, front door) | bathroom -13..-6.5 (shower)
    ///   | bedroom -6.5..1.8 (bed = landing) | kitchen 1.8..10 (coffee, breakfast)
    /// Floor y = 0, back wall z = 2.6, puppets walk on z = 0, foreground posts at z = -1.4.
    /// Built at runtime, like Deniz's sets.
    /// </summary>
    public class ApartmentSet : StageSet
    {
        public Light sun;
        public Camera cam;

        static readonly Color Bg = new(0.08f, 0.07f, 0.1f);
        static readonly Color Ambient = new(0.45f, 0.42f, 0.5f);
        static readonly Color SunColor = new(1f, 0.9f, 0.78f);
        static readonly Color WoodFloor = new(0.42f, 0.3f, 0.22f);
        static readonly Color Wood = new(0.4f, 0.27f, 0.18f);
        const float WallH = 4.6f;

        public Transform FrontDoor { get; private set; }

        void Reset() { minX = -20f; maxX = 10f; landingX = -2.2f; }

        protected override void Build()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Ambient;
            if (cam != null) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Bg; }
            if (sun != null)
            {
                sun.type = LightType.Directional;
                sun.color = SunColor;
                sun.intensity = 1f;
                sun.shadows = LightShadows.Soft;
                sun.transform.rotation = Quaternion.Euler(45f, -30f, 0f);
            }

            var r = transform;

            Room(r, -20f, -13f, WoodFloor, new Color(0.6f, 0.5f, 0.45f));               // living room
            Room(r, -13f, -6.5f, new Color(0.6f, 0.62f, 0.6f), new Color(0.78f, 0.8f, 0.78f)); // bathroom
            Room(r, -6.5f, 1.8f, WoodFloor, new Color(0.52f, 0.58f, 0.68f));            // bedroom (Deniz's colours)
            Room(r, 1.8f, 10f, WoodFloor, new Color(0.85f, 0.78f, 0.6f));               // kitchen
            SideWall(r, -20f);
            SideWall(r, 10f);
            foreach (float x in new[] { -13f, -6.5f, 1.8f }) Divider(r, x);

            // ---- Bedroom: Deniz's Home set (bed in the middle = where the hand lowers Edmund) ----
            Prims.Box(r, "WindowFrame", new Vector3(-0.6f, 2.6f, 2.48f), new Vector3(2.0f, 1.4f, 0.05f), new Color(0.9f, 0.9f, 0.88f));
            Prims.GlowBox(r, "WindowGlass", new Vector3(-0.6f, 2.6f, 2.45f), new Vector3(1.8f, 1.2f, 0.04f), new Color(0.72f, 0.85f, 1f));
            Prims.Box(r, "WindowBar", new Vector3(-0.6f, 2.6f, 2.42f), new Vector3(0.05f, 1.2f, 0.03f), new Color(0.9f, 0.9f, 0.88f));

            Prims.Box(r, "BedFrame", new Vector3(-3.2f, 0.25f, 1.2f), new Vector3(2.4f, 0.5f, 1.4f), Wood);
            Prims.Box(r, "BedHead", new Vector3(-4.45f, 0.7f, 1.2f), new Vector3(0.12f, 1.4f, 1.4f), Wood);
            Prims.Box(r, "Mattress", new Vector3(-3.2f, 0.55f, 1.2f), new Vector3(2.3f, 0.2f, 1.3f), new Color(0.95f, 0.95f, 0.92f));
            Prims.Box(r, "Pillow", new Vector3(-4.0f, 0.72f, 1.2f), new Vector3(0.5f, 0.15f, 0.9f), Color.white);
            Prims.Box(r, "Blanket", new Vector3(-2.7f, 0.67f, 1.15f), new Vector3(1.5f, 0.06f, 1.35f), new Color(0.3f, 0.4f, 0.65f));

            Prims.Box(r, "Nightstand", new Vector3(-5.3f, 0.35f, 1.6f), new Vector3(0.6f, 0.7f, 0.6f), Wood);
            Prims.Box(r, "Clock", new Vector3(-5.3f, 0.8f, 1.5f), new Vector3(0.36f, 0.2f, 0.15f), new Color(0.15f, 0.15f, 0.15f));
            Prims.Label(r, "07:00", new Vector3(-5.3f, 0.8f, 1.42f), 0.02f, new Color(1f, 0.3f, 0.2f));

            Prims.Box(r, "Calendar", new Vector3(1.0f, 2.3f, 2.47f), new Vector3(0.7f, 0.8f, 0.02f), Color.white);
            Prims.Label(r, "MON", new Vector3(1.0f, 2.45f, 2.44f), 0.028f, new Color(0.8f, 0.1f, 0.1f));
            Prims.Label(r, "1", new Vector3(1.0f, 2.15f, 2.44f), 0.05f, Color.black);

            // ---- Bathroom: mirror + sink (the shower station adds itself) ----
            Prims.Box(r, "Mirror", new Vector3(-7.8f, 2.2f, 2.47f), new Vector3(0.7f, 0.9f, 0.03f), new Color(0.75f, 0.85f, 0.9f));
            Prims.Box(r, "Sink", new Vector3(-7.8f, 0.85f, 2.2f), new Vector3(0.7f, 0.15f, 0.5f), Color.white);
            Prims.Box(r, "SinkLeg", new Vector3(-7.8f, 0.4f, 2.3f), new Vector3(0.15f, 0.8f, 0.15f), new Color(0.9f, 0.9f, 0.88f));

            // ---- Kitchen: wall cabinets, fridge ----
            for (int i = 0; i < 3; i++)
                Prims.Box(r, "Cabinet", new Vector3(3.2f + i * 1.0f, 2.9f, 2.3f), new Vector3(0.9f, 0.8f, 0.5f), new Color(0.9f, 0.88f, 0.82f));
            Prims.Box(r, "Fridge", new Vector3(9.2f, 1.0f, 2.0f), new Vector3(0.9f, 2.0f, 0.8f), new Color(0.92f, 0.92f, 0.9f));
            Prims.Box(r, "FridgeHandle", new Vector3(8.85f, 1.2f, 1.58f), new Vector3(0.05f, 0.5f, 0.05f), new Color(0.5f, 0.5f, 0.5f));

            // ---- Living room: picture, lamp, front door on the far left ----
            Prims.Box(r, "Frame", new Vector3(-15.5f, 2.5f, 2.47f), new Vector3(1.0f, 0.75f, 0.03f), new Color(0.8f, 0.65f, 0.3f));
            Prims.Box(r, "Picture", new Vector3(-15.5f, 2.5f, 2.45f), new Vector3(0.85f, 0.6f, 0.02f), new Color(0.45f, 0.55f, 0.5f));
            Prims.Box(r, "LampPole", new Vector3(-13.8f, 0.8f, 2.0f), new Vector3(0.05f, 1.6f, 0.05f), new Color(0.15f, 0.15f, 0.15f));
            Prims.GlowBox(r, "LampShade", new Vector3(-13.8f, 1.75f, 2.0f), new Vector3(0.5f, 0.35f, 0.5f), new Color(1f, 0.9f, 0.7f), PrimitiveType.Cylinder);
            Prims.PointLight(r, new Vector3(-13.8f, 1.7f, 1.5f), new Color(1f, 0.85f, 0.6f), 4f, 1.2f);

            FrontDoor = new GameObject("FrontDoor").transform;
            FrontDoor.SetParent(r, false);
            FrontDoor.localPosition = new Vector3(-18.6f, 0f, 0f);
            Door(FrontDoor);

            Foreground(r);
        }

        // ---- Close-up foreground: dark silhouettes right in front of the camera ----
        // At z = ForeZ (about 6 units from the camera) they sweep past ~2x faster than Edmund,
        // the strongest parallax layer. They hug the bottom edge (top of the shape at y < 1.8) or
        // hang into the top edge (bottom at y > 3.6) so they frame Edmund without covering him.
        const float ForeZ = -8f;
        static readonly Color ForeDark = new(0.1f, 0.075f, 0.065f);
        static readonly Color ForeLeaf = new(0.07f, 0.1f, 0.07f);

        static void Foreground(Transform r)
        {
            var f = new GameObject("Foreground (close-up)").transform;
            f.SetParent(r, false);
            f.gameObject.AddComponent<ForegroundFollow>();

            // Living room: armchair back (bottom) + hanging lamp (top).
            Fore(f, "ArmchairBack", new Vector3(-15.6f, 0.8f, ForeZ), new Vector3(1.7f, 1.9f, 0.6f), ForeDark);
            Fore(f, "ArmchairArmL", new Vector3(-16.55f, 0.65f, ForeZ + 0.1f), new Vector3(0.35f, 1.5f, 0.7f), ForeDark);
            Fore(f, "ArmchairArmR", new Vector3(-14.65f, 0.65f, ForeZ + 0.1f), new Vector3(0.35f, 1.5f, 0.7f), ForeDark);
            Fore(f, "LampCord", new Vector3(-12.4f, 5.6f, ForeZ), new Vector3(0.03f, 3f, 0.03f), ForeDark);
            Fore(f, "LampShade", new Vector3(-12.4f, 4.0f, ForeZ), new Vector3(0.9f, 0.45f, 0.9f), ForeDark, PrimitiveType.Cylinder);

            // Bathroom: laundry basket with a towel (bottom).
            Fore(f, "Basket", new Vector3(-10.2f, 0.75f, ForeZ), new Vector3(1.0f, 1.0f, 0.8f), ForeDark, PrimitiveType.Cylinder);
            Fore(f, "Towel", new Vector3(-9.95f, 1.45f, ForeZ - 0.1f), new Vector3(0.6f, 0.5f, 0.15f), new Color(0.12f, 0.12f, 0.16f));

            // Bedroom: big potted plant (bottom left) + hanging plant (top right).
            Fore(f, "Pot", new Vector3(-6f, 0.55f, ForeZ), new Vector3(0.8f, 1.1f, 0.8f), ForeDark, PrimitiveType.Cylinder);
            Fore(f, "Leaf1", new Vector3(-6.3f, 1.4f, ForeZ), new Vector3(0.9f, 0.45f, 0.5f), ForeLeaf, PrimitiveType.Sphere);
            Fore(f, "Leaf2", new Vector3(-5.6f, 1.5f, ForeZ - 0.1f), new Vector3(0.8f, 0.4f, 0.5f), ForeLeaf, PrimitiveType.Sphere);
            Fore(f, "Leaf3", new Vector3(-6f, 1.6f, ForeZ + 0.1f), new Vector3(0.6f, 0.5f, 0.5f), ForeLeaf, PrimitiveType.Sphere);
            Fore(f, "PlantRope", new Vector3(0.6f, 5.4f, ForeZ), new Vector3(0.03f, 2.6f, 0.03f), ForeDark);
            Fore(f, "PlantBasket", new Vector3(0.6f, 4.0f, ForeZ), new Vector3(0.7f, 0.35f, 0.7f), ForeDark, PrimitiveType.Cylinder);
            Fore(f, "Trail1", new Vector3(0.35f, 3.75f, ForeZ - 0.1f), new Vector3(0.25f, 0.6f, 0.25f), ForeLeaf, PrimitiveType.Sphere);
            Fore(f, "Trail2", new Vector3(0.85f, 3.8f, ForeZ - 0.1f), new Vector3(0.25f, 0.45f, 0.25f), ForeLeaf, PrimitiveType.Sphere);

            // Kitchen: chair back (bottom) + hanging pans (top).
            Fore(f, "ChairPostL", new Vector3(3.9f, 0.8f, ForeZ), new Vector3(0.12f, 1.8f, 0.12f), ForeDark);
            Fore(f, "ChairPostR", new Vector3(4.8f, 0.8f, ForeZ), new Vector3(0.12f, 1.8f, 0.12f), ForeDark);
            Fore(f, "ChairRail", new Vector3(4.35f, 1.6f, ForeZ), new Vector3(1.0f, 0.18f, 0.12f), ForeDark);
            Fore(f, "ChairRail2", new Vector3(4.35f, 1.25f, ForeZ), new Vector3(0.9f, 0.1f, 0.1f), ForeDark);
            Fore(f, "PanRail", new Vector3(5.9f, 4.3f, ForeZ), new Vector3(1.8f, 0.07f, 0.07f), ForeDark);
            Fore(f, "Pan1", new Vector3(5.4f, 3.85f, ForeZ), new Vector3(0.55f, 0.04f, 0.55f), ForeDark, PrimitiveType.Cylinder).localRotation = Quaternion.Euler(90f, 0f, 0f);
            Fore(f, "Pan2", new Vector3(6.4f, 3.9f, ForeZ), new Vector3(0.45f, 0.04f, 0.45f), ForeDark, PrimitiveType.Cylinder).localRotation = Quaternion.Euler(90f, 0f, 0f);
            Fore(f, "Ladle", new Vector3(5.9f, 3.95f, ForeZ), new Vector3(0.05f, 0.6f, 0.05f), ForeDark);
        }

        // Measured at z = -8 with the walk camera: the frame's bottom edge is y ≈ 1.33 and its top
        // edge y ≈ 4.0; Edmund's feet sit at 18% of the screen height. Bottom shapes are pushed
        // down so they reach ~14% of the screen, just under his feet (tops ≈ y 1.75), and hanging shapes are
        // kept where they dip ~15% into the top of the frame (bottoms ≈ y 3.5).
        const float BottomShift = -0.2f, TopShift = 0f;

        static Transform Fore(Transform parent, string name, Vector3 pos, Vector3 size, Color c, PrimitiveType type = PrimitiveType.Cube)
        {
            pos.y += pos.y > 3f ? TopShift : BottomShift;
            // Unlit flat colour: reads as a matte theater silhouette, never a shiny 3D blob.
            var t = Prims.GlowBox(parent, name, pos, size, c, type);
            // No shadows: a shape this close to the light would throw huge blots across the set.
            foreach (var rend in t.GetComponentsInChildren<Renderer>())
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return t;
        }

        static void Room(Transform r, float minX, float maxX, Color floor, Color wall)
        {
            float w = maxX - minX, cx = (minX + maxX) * 0.5f;
            // Runs well past the walk line towards the camera, so no edge shows at the bottom of the frame.
            Prims.Box(r, "Floor", new Vector3(cx, -0.05f, -1f), new Vector3(w, 0.1f, 12f), floor);
            Prims.Box(r, "Wall", new Vector3(cx, WallH * 0.5f, 2.6f), new Vector3(w, WallH, 0.2f), wall);
            Prims.Box(r, "Baseboard", new Vector3(cx, 0.08f, 2.48f), new Vector3(w, 0.16f, 0.05f), Prims.Shade(wall, 0.65f));
        }

        static void SideWall(Transform r, float x) =>
            Prims.Box(r, "SideWall", new Vector3(x, WallH * 0.5f, 1.5f), new Vector3(0.2f, WallH, 2.4f), new Color(0.35f, 0.33f, 0.36f));

        static void Divider(Transform r, float x)
        {
            // Door frame between rooms, plus a dark post in the foreground: it slides past the
            // camera faster than the walls behind it, which is what sells the depth (parallax).
            var c = new Color(0.45f, 0.33f, 0.25f);
            Prims.Box(r, "PostBack", new Vector3(x, WallH * 0.5f, 2.35f), new Vector3(0.25f, WallH, 0.3f), c);
            Prims.Box(r, "Header", new Vector3(x, 2.55f, 2.2f), new Vector3(0.25f, 0.2f, 0.6f), c);
            Prims.Box(r, "PostFront", new Vector3(x, WallH * 0.5f, -1.4f), new Vector3(0.3f, WallH + 1f, 0.3f), Prims.Shade(c, 0.35f));
        }

        static void Door(Transform d)
        {
            var c = new Color(0.5f, 0.35f, 0.25f);
            Prims.Box(d, "DoorFrame", new Vector3(0f, 1.15f, 2.47f), new Vector3(1.2f, 2.35f, 0.06f), Prims.Shade(c, 0.6f));
            Prims.Box(d, "Door", new Vector3(0f, 1.1f, 2.44f), new Vector3(1.0f, 2.2f, 0.06f), c);
            Prims.Box(d, "Knob", new Vector3(0.35f, 1.05f, 2.4f), Vector3.one * 0.08f, new Color(0.85f, 0.75f, 0.3f), PrimitiveType.Sphere);
            var glow = InkArt.Add("Glow", d, InkArt.Glow(), new Vector3(0f, 1.2f, 2.3f), 0, new Color(1f, 0.85f, 0.5f, 0f));
            glow.transform.localScale = Vector3.one * 3f;
        }
    }
}
