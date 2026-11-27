using System.Collections.Generic;
using Kukla;
using UnityEngine;

namespace Puppet.Apartment
{
    /// <summary>
    /// Habbo-style isometric apartment: one tile grid (1 unit per tile), the far walls drawn
    /// (x = Width and z = Depth), low half-walls with doorways between the four rooms.
    /// Built at runtime from Deniz's Kukla.Prims boxes (his colours, his bedroom furniture).
    ///
    ///   z 5..9  | bedroom  (x 0..6)  | bathroom (x 7..13) |   ← back (far walls)
    ///   z 0..4  | kitchen  (x 0..6)  | living   (x 7..13) |   ← front
    ///
    /// Tiles are addressed by integer (x, z); the centre of tile (x, z) is world (x + 0.5, 0, z + 0.5).
    /// </summary>
    public class IsoApartment : MonoBehaviour
    {
        public const int Width = 14, Depth = 10;
        public const float WallH = 3f, HalfWallH = 0.9f;
        // Interior walls: between columns 6|7 (x = 7) and rows 4|5 (z = 5), with doorways.
        const int SplitX = 7, SplitZ = 5;
        static readonly int[] DoorsInSplitX = { 7, 2 };   // rows where you can cross x = 7
        static readonly int[] DoorsInSplitZ = { 3, 10 };  // columns where you can cross z = 5

        public Light sun;
        public Camera cam;
        public Transform frontDoor;

        readonly HashSet<Vector2Int> blocked = new();

        public static Vector3 TileCenter(Vector2Int t) => new(t.x + 0.5f, 0f, t.y + 0.5f);
        public static Vector2Int TileOf(Vector3 p) => new(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.z));

        /// <summary>Can Edmund step from tile a to the neighbouring tile b?</summary>
        public bool CanStep(Vector2Int a, Vector2Int b)
        {
            if (b.x < 0 || b.y < 0 || b.x >= Width || b.y >= Depth) return false;
            if (blocked.Contains(b)) return false;
            // Crossing an interior wall only through a doorway.
            if ((a.x < SplitX) != (b.x < SplitX) && System.Array.IndexOf(DoorsInSplitX, a.y) < 0) return false;
            if ((a.y < SplitZ) != (b.y < SplitZ) && System.Array.IndexOf(DoorsInSplitZ, a.x) < 0) return false;
            return true;
        }

        /// <summary>Mark the tiles under a footprint (world-space rectangle) as solid.</summary>
        public void Block(float x0, float z0, float x1, float z1)
        {
            for (int x = Mathf.FloorToInt(Mathf.Min(x0, x1)); x <= Mathf.FloorToInt(Mathf.Max(x0, x1) - 0.01f); x++)
            for (int z = Mathf.FloorToInt(Mathf.Min(z0, z1)); z <= Mathf.FloorToInt(Mathf.Max(z0, z1) - 0.01f); z++)
                blocked.Add(new Vector2Int(x, z));
        }

        public void BlockTile(Vector2Int t) => blocked.Add(t);

        void Awake()
        {
            // Deniz's Home lighting.
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.5f, 0.47f, 0.55f);
            if (cam != null) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.08f, 0.07f, 0.1f); }
            if (sun != null)
            {
                sun.type = LightType.Directional;
                sun.color = new Color(1f, 0.9f, 0.78f);
                sun.intensity = 1f;
                sun.shadows = LightShadows.Soft;
                sun.transform.rotation = Quaternion.Euler(50f, 20f, 0f);
            }

            var r = transform;
            var wood = new Color(0.42f, 0.3f, 0.22f);

            // ---- Floors: checkered tiles, one palette per room (Habbo floors) ----
            for (int x = 0; x < Width; x++)
            for (int z = 0; z < Depth; z++)
            {
                Color a, b;
                if (z >= SplitZ && x < SplitX) { a = wood; b = Prims.Shade(wood, 0.9f); }                                    // bedroom
                else if (z >= SplitZ) { a = new Color(0.82f, 0.85f, 0.85f); b = new Color(0.62f, 0.7f, 0.74f); }             // bathroom
                else if (x < SplitX) { a = new Color(0.85f, 0.8f, 0.7f); b = new Color(0.55f, 0.35f, 0.25f); }               // kitchen
                else { a = new Color(0.55f, 0.4f, 0.3f); b = Prims.Shade(new Color(0.55f, 0.4f, 0.3f), 0.88f); }             // living
                Prims.Box(r, "Tile", new Vector3(x + 0.5f, -0.05f, z + 0.5f), new Vector3(0.98f, 0.1f, 0.98f), (x + z) % 2 == 0 ? a : b);
            }
            Prims.Box(r, "Base", new Vector3(Width * 0.5f, -0.2f, Depth * 0.5f), new Vector3(Width + 0.2f, 0.2f, Depth + 0.2f), new Color(0.2f, 0.16f, 0.15f));

            // ---- Far walls (Habbo shows the two back walls) ----
            var bedWall = new Color(0.52f, 0.58f, 0.68f);   // Deniz's bedroom wall
            var bathWall = new Color(0.78f, 0.8f, 0.78f);
            var kitWall = new Color(0.85f, 0.78f, 0.6f);
            var livWall = new Color(0.6f, 0.5f, 0.45f);
            // Wall along z = Depth (behind bedroom + bathroom).
            BackWallZ(r, 0f, SplitX, bedWall);
            BackWallZ(r, SplitX, Width, bathWall);
            // Wall along x = Width (behind bathroom + living room).
            BackWallX(r, SplitZ, Depth, bathWall);
            BackWallX(r, 0f, SplitZ, livWall);
            Prims.Box(r, "Corner", new Vector3(Width + 0.1f, WallH * 0.5f, Depth + 0.1f), new Vector3(0.22f, WallH, 0.22f), Prims.Shade(bathWall, 0.7f));

            // ---- Low interior walls with doorways ----
            for (int z = 0; z < Depth; z++)
                if (System.Array.IndexOf(DoorsInSplitX, z) < 0)
                    Prims.Box(r, "HalfWall", new Vector3(SplitX, HalfWallH * 0.5f, z + 0.5f), new Vector3(0.16f, HalfWallH, 1f), Prims.Shade(z >= SplitZ ? bedWall : kitWall, 0.85f));
            for (int x = 0; x < Width; x++)
                if (System.Array.IndexOf(DoorsInSplitZ, x) < 0)
                    Prims.Box(r, "HalfWall", new Vector3(x + 0.5f, HalfWallH * 0.5f, SplitZ), new Vector3(1f, HalfWallH, 0.16f), Prims.Shade(x < SplitX ? bedWall : livWall, 0.85f));

            // ---- Bedroom: Deniz's furniture, against the back wall ----
            Prims.Box(r, "BedFrame", new Vector3(2.2f, 0.25f, 8.8f), new Vector3(1.4f, 0.5f, 2.4f), new Color(0.4f, 0.27f, 0.18f));
            Prims.Box(r, "BedHead", new Vector3(2.2f, 0.7f, 9.95f), new Vector3(1.4f, 1.4f, 0.12f), new Color(0.4f, 0.27f, 0.18f));
            Prims.Box(r, "Mattress", new Vector3(2.2f, 0.55f, 8.8f), new Vector3(1.3f, 0.2f, 2.3f), new Color(0.95f, 0.95f, 0.92f));
            Prims.Box(r, "Pillow", new Vector3(2.2f, 0.72f, 9.6f), new Vector3(0.9f, 0.15f, 0.5f), Color.white);
            Prims.Box(r, "Blanket", new Vector3(2.2f, 0.67f, 8.3f), new Vector3(1.35f, 0.06f, 1.5f), new Color(0.3f, 0.4f, 0.65f));
            Block(1.5f, 7.6f, 2.9f, 10f);
            Prims.Box(r, "Nightstand", new Vector3(0.6f, 0.35f, 9.5f), new Vector3(0.6f, 0.7f, 0.6f), new Color(0.4f, 0.27f, 0.18f));
            Prims.Box(r, "Clock", new Vector3(0.6f, 0.8f, 9.45f), new Vector3(0.36f, 0.2f, 0.15f), new Color(0.15f, 0.15f, 0.15f));
            Label(r, "07:00", new Vector3(0.6f, 0.8f, 9.36f), 0.02f, new Color(1f, 0.3f, 0.2f), 0f);
            BlockTile(new Vector2Int(0, 9));
            // Window + calendar on the back wall.
            Prims.Box(r, "WindowFrame", new Vector3(4.6f, 1.7f, Depth - 0.03f), new Vector3(1.8f, 1.2f, 0.05f), new Color(0.9f, 0.9f, 0.88f));
            Prims.GlowBox(r, "WindowGlass", new Vector3(4.6f, 1.7f, Depth - 0.06f), new Vector3(1.6f, 1.0f, 0.04f), new Color(0.72f, 0.85f, 1f));
            Prims.Box(r, "WindowBar", new Vector3(4.6f, 1.7f, Depth - 0.09f), new Vector3(0.05f, 1.0f, 0.03f), new Color(0.9f, 0.9f, 0.88f));
            Prims.Box(r, "Calendar", new Vector3(6.2f, 1.8f, Depth - 0.03f), new Vector3(0.6f, 0.7f, 0.02f), Color.white);
            Label(r, "PZT", new Vector3(6.2f, 1.93f, Depth - 0.05f), 0.024f, new Color(0.8f, 0.1f, 0.1f), 0f);
            Label(r, "1", new Vector3(6.2f, 1.68f, Depth - 0.05f), 0.042f, Color.black, 0f);
            Prims.Box(r, "Rug", new Vector3(4.2f, 0.01f, 6.6f), new Vector3(2.2f, 0.02f, 1.4f), new Color(0.62f, 0.3f, 0.2f));

            // ---- Bathroom extras: sink + mirror on the right wall ----
            Prims.Box(r, "Mirror", new Vector3(Width - 0.03f, 1.6f, 6.0f), new Vector3(0.03f, 0.8f, 0.6f), new Color(0.75f, 0.85f, 0.9f));
            Prims.Box(r, "Sink", new Vector3(Width - 0.35f, 0.85f, 6.0f), new Vector3(0.6f, 0.15f, 0.7f), Color.white);
            Prims.Box(r, "SinkLeg", new Vector3(Width - 0.3f, 0.4f, 6.0f), new Vector3(0.15f, 0.8f, 0.15f), new Color(0.9f, 0.9f, 0.88f));
            BlockTile(new Vector2Int(Width - 1, 6));

            // ---- Kitchen extras: fridge ----
            Prims.Box(r, "Fridge", new Vector3(0.55f, 1.0f, 4.0f), new Vector3(0.9f, 2.0f, 0.9f), new Color(0.92f, 0.92f, 0.9f));
            Prims.Box(r, "FridgeHandle", new Vector3(1.03f, 1.2f, 3.8f), new Vector3(0.05f, 0.5f, 0.05f), new Color(0.5f, 0.5f, 0.5f));
            BlockTile(new Vector2Int(0, 4));

            // ---- Living room: picture + lamp on the right wall, front door ----
            Prims.Box(r, "Frame", new Vector3(Width - 0.03f, 1.8f, 3.3f), new Vector3(0.03f, 0.7f, 0.9f), new Color(0.8f, 0.65f, 0.3f));
            Prims.Box(r, "Picture", new Vector3(Width - 0.05f, 1.8f, 3.3f), new Vector3(0.02f, 0.55f, 0.75f), new Color(0.45f, 0.55f, 0.5f));
            Prims.Box(r, "LampPole", new Vector3(Width - 0.5f, 0.8f, 4.5f), new Vector3(0.05f, 1.6f, 0.05f), new Color(0.15f, 0.15f, 0.15f));
            Prims.GlowBox(r, "LampShade", new Vector3(Width - 0.5f, 1.75f, 4.5f), new Vector3(0.45f, 0.3f, 0.45f), new Color(1f, 0.9f, 0.7f), PrimitiveType.Cylinder);
            Prims.PointLight(r, new Vector3(Width - 0.8f, 1.6f, 4.2f), new Color(1f, 0.85f, 0.6f), 4f, 1.2f);
            BlockTile(new Vector2Int(Width - 1, 4));

            if (frontDoor != null) BuildDoor(frontDoor);
        }

        // Wall running along x at z = Depth.
        static void BackWallZ(Transform r, float x0, float x1, Color c)
        {
            float w = x1 - x0;
            Prims.Box(r, "WallZ", new Vector3(x0 + w * 0.5f, WallH * 0.5f, Depth + 0.1f), new Vector3(w, WallH, 0.2f), c);
            Prims.Box(r, "Skirt", new Vector3(x0 + w * 0.5f, 0.08f, Depth - 0.02f), new Vector3(w, 0.16f, 0.05f), Prims.Shade(c, 0.65f));
        }

        // Wall running along z at x = Width.
        static void BackWallX(Transform r, float z0, float z1, Color c)
        {
            float d = z1 - z0;
            Prims.Box(r, "WallX", new Vector3(Width + 0.1f, WallH * 0.5f, z0 + d * 0.5f), new Vector3(0.2f, WallH, d), Prims.Shade(c, 0.88f));
            Prims.Box(r, "Skirt", new Vector3(Width - 0.02f, 0.08f, z0 + d * 0.5f), new Vector3(0.05f, 0.16f, d), Prims.Shade(c, 0.6f));
        }

        /// <summary>Deniz's door, on the right wall (x = Width), facing into the room. Plus a "Glow" for when it's time to leave.</summary>
        static void BuildDoor(Transform d)
        {
            var c = new Color(0.5f, 0.35f, 0.25f);
            Prims.Box(d, "DoorFrame", new Vector3(-0.03f, 1.15f, 0f), new Vector3(0.06f, 2.35f, 1.2f), Prims.Shade(c, 0.6f));
            Prims.Box(d, "Door", new Vector3(-0.06f, 1.1f, 0f), new Vector3(0.06f, 2.2f, 1.0f), c);
            Prims.Box(d, "Knob", new Vector3(-0.1f, 1.05f, -0.35f), Vector3.one * 0.08f, new Color(0.85f, 0.75f, 0.3f), PrimitiveType.Sphere);
            var glow = InkArt.Add("Glow", d, InkArt.Glow(), new Vector3(-0.15f, 1.2f, 0f), 0, new Color(1f, 0.85f, 0.5f, 0f));
            glow.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            glow.transform.localScale = Vector3.one * 2.6f;
        }

        static void Label(Transform r, string text, Vector3 pos, float size, Color c, float yaw)
        {
            var tm = Prims.Label(r, text, pos, size, c);
            tm.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        }
    }
}
