using Kukla;
using UnityEngine;

namespace Puppet.Apartment
{
    /// <summary>
    /// The apartment in Deniz's 2.5D style (his Kukla.Prims boxes, lighting and colours).
    /// The bedroom is his Home set (bed, nightstand + 07:00 clock, window, calendar), extended
    /// to the right with a bathroom, kitchen and living room built the same way.
    /// Floor y = 0, back wall z = 2.6, puppets walk on z = 0. Built at runtime like his sets.
    ///   bedroom -6.5..1.8 | bathroom 1.8..7 | kitchen 7..14 | living room 14..20.5
    /// </summary>
    public class DenizApartmentDecor : MonoBehaviour
    {
        public Transform door;
        public Light sun;
        public Camera cam;

        // Deniz's Home set values.
        static readonly Color Bg = new(0.08f, 0.07f, 0.1f);
        static readonly Color Ambient = new(0.45f, 0.42f, 0.5f);
        static readonly Color SunColor = new(1f, 0.9f, 0.78f);
        static readonly Color WoodFloor = new(0.42f, 0.3f, 0.22f);
        static readonly Color Wood = new(0.4f, 0.27f, 0.18f);
        const float WallH = 4.6f;

        void Awake()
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

            // Rooms (same construction as Deniz's Room(): floor, back wall, baseboard).
            Room(r, -6.5f, 1.8f, WoodFloor, new Color(0.52f, 0.58f, 0.68f));        // bedroom (his colours)
            Room(r, 1.8f, 7f, new Color(0.6f, 0.62f, 0.6f), new Color(0.78f, 0.8f, 0.78f)); // bathroom
            Room(r, 7f, 14f, WoodFloor, new Color(0.85f, 0.78f, 0.6f));              // kitchen
            Room(r, 14f, 20.5f, WoodFloor, new Color(0.6f, 0.5f, 0.45f));            // living room
            SideWall(r, -6.5f);
            SideWall(r, 20.5f);
            foreach (float x in new[] { 1.8f, 7f, 14f }) Divider(r, x);

            // ---- Bedroom: Deniz's Home set, as he built it ----
            Prims.Box(r, "WindowFrame", new Vector3(-0.6f, 2.6f, 2.48f), new Vector3(2.0f, 1.4f, 0.05f), new Color(0.9f, 0.9f, 0.88f));
            Prims.GlowBox(r, "WindowGlass", new Vector3(-0.6f, 2.6f, 2.45f), new Vector3(1.8f, 1.2f, 0.04f), new Color(0.72f, 0.85f, 1f));
            Prims.Box(r, "WindowBar", new Vector3(-0.6f, 2.6f, 2.42f), new Vector3(0.05f, 1.2f, 0.03f), new Color(0.9f, 0.9f, 0.88f));

            Prims.Box(r, "BedFrame", new Vector3(-3.2f, 0.25f, 0.4f), new Vector3(2.4f, 0.5f, 1.4f), Wood);
            Prims.Box(r, "BedHead", new Vector3(-4.45f, 0.7f, 0.4f), new Vector3(0.12f, 1.4f, 1.4f), Wood);
            Prims.Box(r, "Mattress", new Vector3(-3.2f, 0.55f, 0.4f), new Vector3(2.3f, 0.2f, 1.3f), new Color(0.95f, 0.95f, 0.92f));
            Prims.Box(r, "Pillow", new Vector3(-4.0f, 0.72f, 0.4f), new Vector3(0.5f, 0.15f, 0.9f), Color.white);
            Prims.Box(r, "Blanket", new Vector3(-2.7f, 0.67f, 0.35f), new Vector3(1.5f, 0.06f, 1.35f), new Color(0.3f, 0.4f, 0.65f));

            Prims.Box(r, "Nightstand", new Vector3(-5.1f, 0.35f, 0.6f), new Vector3(0.6f, 0.7f, 0.6f), Wood);
            Prims.Box(r, "Clock", new Vector3(-5.1f, 0.8f, 0.5f), new Vector3(0.36f, 0.2f, 0.15f), new Color(0.15f, 0.15f, 0.15f));
            Prims.Label(r, "07:00", new Vector3(-5.1f, 0.8f, 0.42f), 0.02f, new Color(1f, 0.3f, 0.2f));

            Prims.Box(r, "Calendar", new Vector3(1.0f, 2.3f, 2.47f), new Vector3(0.7f, 0.8f, 0.02f), Color.white);
            Prims.Label(r, "PZT", new Vector3(1.0f, 2.45f, 2.44f), 0.028f, new Color(0.8f, 0.1f, 0.1f));
            Prims.Label(r, "1", new Vector3(1.0f, 2.15f, 2.44f), 0.05f, Color.black);

            // ---- Bathroom: mirror + sink ----
            Prims.Box(r, "Mirror", new Vector3(2.8f, 2.2f, 2.47f), new Vector3(0.7f, 0.9f, 0.03f), new Color(0.75f, 0.85f, 0.9f));
            Prims.Box(r, "Sink", new Vector3(2.8f, 0.85f, 2.2f), new Vector3(0.7f, 0.15f, 0.5f), Color.white);
            Prims.Box(r, "SinkLeg", new Vector3(2.8f, 0.4f, 2.3f), new Vector3(0.15f, 0.8f, 0.15f), new Color(0.9f, 0.9f, 0.88f));

            // ---- Kitchen: wall cabinets, fridge ----
            for (int i = 0; i < 3; i++)
                Prims.Box(r, "Cabinet", new Vector3(8f + i * 1.0f, 2.9f, 2.3f), new Vector3(0.9f, 0.8f, 0.5f), new Color(0.9f, 0.88f, 0.82f));
            Prims.Box(r, "Fridge", new Vector3(13.2f, 1.0f, 2.0f), new Vector3(0.9f, 2.0f, 0.8f), new Color(0.92f, 0.92f, 0.9f));
            Prims.Box(r, "FridgeHandle", new Vector3(12.85f, 1.2f, 1.58f), new Vector3(0.05f, 0.5f, 0.05f), new Color(0.5f, 0.5f, 0.5f));

            // ---- Living room: picture, lamp ----
            Prims.Box(r, "Frame", new Vector3(15.3f, 2.5f, 2.47f), new Vector3(1.0f, 0.75f, 0.03f), new Color(0.8f, 0.65f, 0.3f));
            Prims.Box(r, "Picture", new Vector3(15.3f, 2.5f, 2.45f), new Vector3(0.85f, 0.6f, 0.02f), new Color(0.45f, 0.55f, 0.5f));
            Prims.Box(r, "LampPole", new Vector3(18.2f, 0.8f, 2.0f), new Vector3(0.05f, 1.6f, 0.05f), new Color(0.15f, 0.15f, 0.15f));
            Prims.GlowBox(r, "LampShade", new Vector3(18.2f, 1.75f, 2.0f), new Vector3(0.5f, 0.35f, 0.5f), new Color(1f, 0.9f, 0.7f), PrimitiveType.Cylinder);
            Prims.PointLight(r, new Vector3(18.2f, 1.7f, 1.5f), new Color(1f, 0.85f, 0.6f), 4f, 1.2f);

            if (door != null) Door(door);
        }

        static void Room(Transform r, float minX, float maxX, Color floor, Color wall)
        {
            float w = maxX - minX, cx = (minX + maxX) * 0.5f;
            Prims.Box(r, "Floor", new Vector3(cx, -0.05f, 1.5f), new Vector3(w, 0.1f, 7f), floor);
            Prims.Box(r, "Wall", new Vector3(cx, WallH * 0.5f, 2.6f), new Vector3(w, WallH, 0.2f), wall);
            Prims.Box(r, "Baseboard", new Vector3(cx, 0.08f, 2.48f), new Vector3(w, 0.16f, 0.05f), Prims.Shade(wall, 0.65f));
        }

        static void SideWall(Transform r, float x) =>
            Prims.Box(r, "SideWall", new Vector3(x, WallH * 0.5f, 1.5f), new Vector3(0.2f, WallH, 2.4f), new Color(0.35f, 0.33f, 0.36f));

        static void Divider(Transform r, float x)
        {
            // Door frame between rooms: two posts + a header, open in the middle.
            var c = new Color(0.45f, 0.33f, 0.25f);
            Prims.Box(r, "PostBack", new Vector3(x, WallH * 0.5f, 2.35f), new Vector3(0.25f, WallH, 0.3f), c);
            Prims.Box(r, "Header", new Vector3(x, 2.55f, 2.2f), new Vector3(0.25f, 0.2f, 0.6f), c);
        }

        static void Door(Transform d)
        {
            // Deniz's Door(): frame, leaf, knob. Plus a "Glow" the apartment lights up when it's time to go.
            var c = new Color(0.5f, 0.35f, 0.25f);
            Prims.Box(d, "DoorFrame", new Vector3(0f, 1.15f, 2.47f), new Vector3(1.2f, 2.35f, 0.06f), Prims.Shade(c, 0.6f));
            Prims.Box(d, "Door", new Vector3(0f, 1.1f, 2.44f), new Vector3(1.0f, 2.2f, 0.06f), c);
            Prims.Box(d, "Knob", new Vector3(0.35f, 1.05f, 2.4f), Vector3.one * 0.08f, new Color(0.85f, 0.75f, 0.3f), PrimitiveType.Sphere);
            var glow = InkArt.Add("Glow", d, InkArt.Glow(), new Vector3(0f, 1.2f, 2.3f), 0, new Color(1f, 0.85f, 0.5f, 0f));
            glow.transform.localScale = Vector3.one * 3f;
        }
    }
}
