using UnityEngine;

namespace Puppet.Apartment
{
    /// <summary>
    /// Builds the apartment's placeholder rooms at runtime (generated sprites can't be saved
    /// into the scene). Floor is y = 0, ceiling y = 7. Left to right:
    /// bedroom 0-10 | bathroom 10-20 | kitchen 20-32 | living room 32-43 (+ front door).
    /// Edmund draws at sorting 9-15, so decor stays below that.
    /// </summary>
    public class ApartmentDecor : MonoBehaviour
    {
        public float width = 43f, height = 7f;
        [Tooltip("The front door object (decor adds its art + a 'Glow' child the game lights up).")]
        public Transform door;

        void Awake()
        {
            var t = transform;

            // Rooms: back walls in slightly different tones of Ege's browns.
            Wall(t, 0f, 10f, InkArt.Wall);                              // bedroom
            Wall(t, 10f, 20f, new Color(0.5f, 0.46f, 0.41f));           // bathroom
            Wall(t, 20f, 32f, new Color(0.47f, 0.34f, 0.26f));          // kitchen
            Wall(t, 32f, width, new Color(0.4f, 0.31f, 0.27f));         // living room

            // Floor, skirting, ceiling.
            InkArt.Rect("Floor", t, width, 1.6f, InkArt.Floor, new Vector3(width * 0.5f, -0.8f, 1f), -18);
            InkArt.Rect("FloorInk", t, width, 0.06f, InkArt.Ink, new Vector3(width * 0.5f, 0f, 0.9f), -17);
            InkArt.Rect("Skirting", t, width, 0.22f, InkArt.DarkWood, new Vector3(width * 0.5f, 0.13f, 0.9f), -17);
            InkArt.Rect("Ceiling", t, width, 2f, new Color(0.1f, 0.07f, 0.06f), new Vector3(width * 0.5f, height + 1f, 0.9f), -17);

            // Door frames between rooms (open doorways).
            foreach (float x in new[] { 10f, 20f, 32f }) Doorway(t, x);

            // Bedroom: bed, nightstand + alarm clock, window, little rug.
            InkArt.Add("BedFrame", t, InkArt.Box(3.2f, 0.75f, InkArt.Wood, 0.25f, 0.05f), new Vector3(3f, 0.45f, 0.5f), -8);
            InkArt.Add("Headboard", t, InkArt.Box(0.3f, 1.8f, InkArt.Wood, 0.1f, 0.05f), new Vector3(1.4f, 1.1f, 0.5f), -9);
            InkArt.Add("Mattress", t, InkArt.Box(2.9f, 0.32f, InkArt.Cream, 0f, 0.08f), new Vector3(3.05f, 0.98f, 0.45f), -7);
            InkArt.Add("Blanket", t, InkArt.Box(1.9f, 0.36f, InkArt.Rust, 0.2f, 0.1f), new Vector3(3.6f, 1.02f, 0.4f), -6);
            InkArt.Add("Pillow", t, InkArt.Box(0.7f, 0.3f, Color.white, 0f, 0.12f), new Vector3(1.95f, 1.22f, 0.4f), -6);
            InkArt.Add("Nightstand", t, InkArt.Box(0.8f, 0.8f, InkArt.DarkWood, 0.2f, 0.04f), new Vector3(0.75f, 0.4f, 0.5f), -8);
            InkArt.Add("Clock", t, InkArt.Box(0.5f, 0.32f, InkArt.Ink, 0f, 0.06f), new Vector3(0.75f, 0.98f, 0.45f), -7);
            InkArt.Add("ClockFace", t, InkArt.Box(0.36f, 0.16f, new Color(1f, 0.55f, 0.2f), 0f, 0.03f, 0f), new Vector3(0.75f, 0.98f, 0.4f), -6);
            Window(t, 6.8f, 4.3f);
            InkArt.Add("Rug", t, InkArt.Blob(2.6f, 0.25f, new Color(0.62f, 0.3f, 0.2f)), new Vector3(6.5f, 0.02f, 0.4f), -7);

            // Bathroom: sink + mirror.
            InkArt.Add("Sink", t, InkArt.Box(1.1f, 0.35f, Color.white, 0f, 0.1f), new Vector3(12.4f, 1.6f, 0.5f), -7);
            InkArt.Add("SinkStand", t, InkArt.Box(0.3f, 1.4f, new Color(0.85f, 0.83f, 0.78f), 0.1f, 0.05f), new Vector3(12.4f, 0.7f, 0.55f), -8);
            InkArt.Add("Mirror", t, InkArt.Box(0.9f, 1.2f, new Color(0.72f, 0.82f, 0.86f), 0f, 0.3f), new Vector3(12.4f, 3.1f, 0.5f), -7);

            // Kitchen: wall cabinets, fridge.
            for (int i = 0; i < 4; i++)
                InkArt.Add("Cabinet", t, InkArt.Box(1.3f, 1.1f, new Color(0.8f, 0.72f, 0.58f), 0.15f, 0.05f), new Vector3(22.3f + i * 1.45f, 4.6f, 0.5f), -7);
            InkArt.Add("Fridge", t, InkArt.Box(1.4f, 3.4f, new Color(0.88f, 0.86f, 0.8f), 0.1f, 0.12f), new Vector3(31f, 1.7f, 0.5f), -8);
            InkArt.Rect("FridgeLine", t, 1.3f, 0.05f, InkArt.Ink, new Vector3(31f, 2.4f, 0.45f), -7);

            // Living room: picture frame, lamp.
            InkArt.Add("Frame", t, InkArt.Box(1.3f, 1f, InkArt.Brass, 0f, 0.04f, 0.08f), new Vector3(34f, 4.2f, 0.5f), -8);
            InkArt.Add("Picture", t, InkArt.Box(1f, 0.7f, new Color(0.45f, 0.55f, 0.5f), 0.3f, 0.02f), new Vector3(34f, 4.2f, 0.45f), -7);
            InkArt.Rect("LampPole", t, 0.08f, 2.8f, InkArt.Ink, new Vector3(38.6f, 1.4f, 0.5f), -8);
            InkArt.Add("LampShade", t, InkArt.Box(0.9f, 0.6f, InkArt.Cream, 0.2f, 0.06f), new Vector3(38.6f, 3f, 0.45f), -7);

            if (door != null) Door(door);
        }

        void Wall(Transform t, float x0, float x1, Color c) =>
            InkArt.Rect("Wall", t, x1 - x0, height, c, new Vector3((x0 + x1) * 0.5f, height * 0.5f, 1f), -20);

        void Doorway(Transform t, float x)
        {
            InkArt.Add("Post", t, InkArt.Box(0.3f, height - 2.2f, InkArt.DarkWood, 0f, 0.03f), new Vector3(x, 2.2f + (height - 2.2f) * 0.5f, 0.8f), -15);
            InkArt.Add("Header", t, InkArt.Box(1.6f, 0.25f, InkArt.Wood, 0f, 0.03f), new Vector3(x, 5.2f, 0.75f), -14);
        }

        void Window(Transform t, float x, float y)
        {
            InkArt.Add("WindowFrame", t, InkArt.Box(2.2f, 1.8f, InkArt.Cream, 0f, 0.04f, 0.07f), new Vector3(x, y, 0.6f), -12);
            InkArt.Add("Glass", t, InkArt.Box(1.9f, 1.5f, new Color(0.7f, 0.82f, 0.9f), 0f, 0.02f, 0.03f), new Vector3(x, y, 0.55f), -11);
            InkArt.Rect("BarV", t, 0.07f, 1.5f, InkArt.Cream, new Vector3(x, y, 0.5f), -10);
            InkArt.Rect("BarH", t, 1.9f, 0.07f, InkArt.Cream, new Vector3(x, y, 0.5f), -10);
        }

        void Door(Transform d)
        {
            var glow = InkArt.Add("Glow", d, InkArt.Glow(), new Vector3(0f, 1.4f, 0.2f), -6, new Color(1f, 0.85f, 0.5f, 0f));
            glow.transform.localScale = Vector3.one * 4.5f;
            InkArt.Add("DoorFrame", d, InkArt.Box(1.7f, 3.2f, InkArt.DarkWood, 0f, 0.04f), new Vector3(0f, 1.6f, 0.15f), -5);
            InkArt.Add("DoorLeaf", d, InkArt.Box(1.35f, 2.95f, InkArt.Wood, 0.12f, 0.03f), new Vector3(0f, 1.48f, 0.1f), -4);
            InkArt.Add("Knob", d, InkArt.Blob(0.16f, 0.16f, InkArt.Brass), new Vector3(0.45f, 1.4f, 0.05f), -3);
        }
    }
}
