using Kukla;
using UnityEngine;

namespace Puppet.Apartment
{
    /// <summary>
    /// Placeholder office (Deniz's box style, cold fluorescent light). No tasks yet: it exists so
    /// the set change can be tested. Edmund lands at his own desk in the middle; Grimsby's door is
    /// on the right, the exit door on the far right.
    ///   open-plan -14..6 | Grimsby's corner 6..14
    /// </summary>
    public class OfficeSet : StageSet
    {
        static readonly Color Carpet = new(0.33f, 0.35f, 0.4f);
        static readonly Color WallGreen = new(0.62f, 0.66f, 0.6f);
        static readonly Color Fabric = new(0.45f, 0.5f, 0.58f);
        static readonly Color DeskTop = new(0.72f, 0.66f, 0.56f);
        static readonly Color Metal = new(0.55f, 0.56f, 0.58f);
        static readonly Color Screen = new(0.55f, 0.85f, 0.7f);

        public Transform ExitDoor { get; private set; }
        /// <summary>Where Edmund stands to type Grimsby's memos (his own desk).</summary>
        public Transform TypewriterSpot { get; private set; }
        /// <summary>Where Edmund stands to sign Grimsby's papers (in front of the big desk).</summary>
        public Transform SignSpot { get; private set; }
        /// <summary>Grimsby stands behind his desk (local x).</summary>
        public float GrimsbyX => 10.3f;

        void Reset()
        {
            minX = -14f; maxX = 14f; landingX = 0f;
            background = new Color(0.05f, 0.06f, 0.07f);
            ambient = new Color(0.42f, 0.46f, 0.5f);
            sunColor = new Color(0.88f, 0.95f, 1f);
            sunIntensity = 0.9f;
        }

        protected override void Build()
        {
            var r = transform;
            Room(r, -14f, 6f, Carpet, WallGreen);
            Room(r, 6f, 14f, new Color(0.4f, 0.3f, 0.24f), new Color(0.55f, 0.45f, 0.38f)); // Grimsby's: wood + warmer
            SideWall(r, -14f);
            SideWall(r, 14f);
            Divider(r, 6f, new Color(0.4f, 0.42f, 0.45f));

            // Tall windows (grey morning light) and fluorescent tubes.
            foreach (float x in new[] { -11f, -6.5f, -2f })
            {
                Prims.Box(r, "WindowFrame", new Vector3(x, 2.7f, 2.48f), new Vector3(1.6f, 2.0f, 0.05f), Metal);
                Prims.GlowBox(r, "WindowGlass", new Vector3(x, 2.7f, 2.45f), new Vector3(1.45f, 1.85f, 0.04f), new Color(0.62f, 0.68f, 0.74f));
            }
            for (float x = -12f; x <= 4f; x += 4f)
                Prims.GlowBox(r, "Tube", new Vector3(x, 4.4f, 1.2f), new Vector3(2.2f, 0.08f, 0.25f), new Color(0.92f, 0.98f, 1f));

            // Clock: 09:00, Monday.
            Prims.Box(r, "Clock", new Vector3(2.2f, 3.6f, 2.47f), new Vector3(0.7f, 0.02f, 0.7f), Color.white, PrimitiveType.Cylinder)
                .localRotation = Quaternion.Euler(90f, 0f, 0f);
            Prims.Label(r, "09:00", new Vector3(2.2f, 3.6f, 2.4f), 0.022f, new Color(0.15f, 0.15f, 0.15f));

            // Cubicles along the back, each with a desk, a glowing monitor and a chair.
            foreach (float x in new[] { -10f, -5f, 0f })
            {
                Prims.Box(r, "Partition", new Vector3(x, 0.75f, 2.0f), new Vector3(3.6f, 1.5f, 0.1f), Fabric);
                Prims.Box(r, "PartitionSide", new Vector3(x - 1.8f, 0.75f, 1.4f), new Vector3(0.1f, 1.5f, 1.2f), Fabric);
                Prims.Box(r, "Desk", new Vector3(x, 0.78f, 1.4f), new Vector3(2.4f, 0.08f, 1.0f), DeskTop);
                Prims.Box(r, "DeskLeg", new Vector3(x - 1.1f, 0.38f, 1.4f), new Vector3(0.08f, 0.76f, 0.9f), Metal);
                Prims.Box(r, "DeskLeg", new Vector3(x + 1.1f, 0.38f, 1.4f), new Vector3(0.08f, 0.76f, 0.9f), Metal);
                Prims.Box(r, "Monitor", new Vector3(x, 1.2f, 1.7f), new Vector3(0.8f, 0.55f, 0.08f), new Color(0.15f, 0.15f, 0.16f));
                Prims.GlowBox(r, "Screen", new Vector3(x, 1.2f, 1.65f), new Vector3(0.7f, 0.45f, 0.02f), Screen);
                Prims.Box(r, "Stand", new Vector3(x, 0.92f, 1.75f), new Vector3(0.08f, 0.2f, 0.08f), new Color(0.15f, 0.15f, 0.16f));
            }
            // Edmund's own desk (the middle one): a typewriter with a memo in it, and a sad little plant.
            TypewriterSpot = Spot(r, "TypewriterSpot", 0f);
            Prims.Box(r, "Typewriter", new Vector3(-0.4f, 0.92f, 1.2f), new Vector3(0.7f, 0.22f, 0.5f), new Color(0.12f, 0.12f, 0.13f));
            Prims.Box(r, "Roller", new Vector3(-0.4f, 1.07f, 1.35f), new Vector3(0.75f, 0.08f, 0.08f), new Color(0.2f, 0.2f, 0.22f));
            Prims.Box(r, "MemoSheet", new Vector3(-0.4f, 1.25f, 1.38f), new Vector3(0.4f, 0.32f, 0.01f), new Color(0.96f, 0.92f, 0.82f));
            Prims.Box(r, "Pot", new Vector3(0.9f, 0.9f, 1.5f), new Vector3(0.18f, 0.18f, 0.18f), new Color(0.6f, 0.35f, 0.2f), PrimitiveType.Cylinder);
            Prims.Box(r, "Wilt", new Vector3(0.95f, 1.08f, 1.5f), new Vector3(0.22f, 0.12f, 0.12f), new Color(0.45f, 0.5f, 0.25f), PrimitiveType.Sphere);

            // Water cooler + filing cabinets.
            Prims.Box(r, "CoolerBase", new Vector3(-12.6f, 0.55f, 2.0f), new Vector3(0.5f, 1.1f, 0.5f), Metal);
            Prims.GlowBox(r, "CoolerJug", new Vector3(-12.6f, 1.35f, 2.0f), new Vector3(0.4f, 0.5f, 0.4f), new Color(0.6f, 0.8f, 0.95f), PrimitiveType.Cylinder);
            for (int i = 0; i < 2; i++)
                Prims.Box(r, "Filing", new Vector3(4.2f + i * 0.7f, 0.65f, 2.1f), new Vector3(0.6f, 1.3f, 0.6f), Metal);

            // Grimsby's corner: big desk, leather chair back, his door with a nameplate.
            Prims.Box(r, "BigDesk", new Vector3(10f, 0.8f, 1.5f), new Vector3(2.8f, 0.12f, 1.2f), new Color(0.35f, 0.22f, 0.14f));
            Prims.Box(r, "BigDeskFront", new Vector3(10f, 0.4f, 0.95f), new Vector3(2.8f, 0.8f, 0.08f), new Color(0.3f, 0.19f, 0.12f));
            Prims.Box(r, "Throne", new Vector3(10f, 1.4f, 2.1f), new Vector3(1.0f, 1.6f, 0.3f), new Color(0.25f, 0.1f, 0.1f));
            Prims.Box(r, "Frame", new Vector3(8f, 2.9f, 2.47f), new Vector3(1.1f, 0.8f, 0.03f), new Color(0.8f, 0.65f, 0.3f));
            Prims.Box(r, "Portrait", new Vector3(8f, 2.9f, 2.45f), new Vector3(0.95f, 0.65f, 0.02f), new Color(0.3f, 0.25f, 0.22f));
            SignSpot = Spot(r, "SignSpot", 8.9f);
            for (int i = 0; i < 4; i++) // a stack of papers waiting for his signature
                Prims.Box(r, "Papers", new Vector3(9.2f, 0.88f + i * 0.03f, 1.3f), new Vector3(0.45f, 0.02f, 0.32f), new Color(0.96f, 0.92f, 0.82f))
                    .localRotation = Quaternion.Euler(0f, i * 7f, 0f);
            Prims.Box(r, "InkPot", new Vector3(9.6f, 0.93f, 1.4f), new Vector3(0.12f, 0.12f, 0.12f), new Color(0.1f, 0.1f, 0.2f), PrimitiveType.Cylinder);
            Prims.Box(r, "Quill", new Vector3(9.62f, 1.08f, 1.4f), new Vector3(0.02f, 0.3f, 0.06f), new Color(0.95f, 0.95f, 0.92f))
                .localRotation = Quaternion.Euler(0f, 0f, -20f);
            Prims.Box(r, "Nameplate", new Vector3(10f, 0.95f, 0.88f), new Vector3(0.9f, 0.16f, 0.04f), new Color(0.85f, 0.7f, 0.3f));
            Prims.Label(r, "T. GRIMSBY", new Vector3(10f, 0.95f, 0.85f), 0.012f, new Color(0.2f, 0.12f, 0.05f));

            ExitDoor = Door(r, "ExitDoor", 12.7f, new Color(0.4f, 0.42f, 0.45f));

            // Close-up foreground.
            var f = ForegroundRoot(r);
            Fore(f, "PrinterBody", new Vector3(-9f, 0.8f, ForeZ), new Vector3(1.4f, 1.8f, 0.9f), ForeDark);
            Fore(f, "PrinterTray", new Vector3(-9f, 1.75f, ForeZ - 0.2f), new Vector3(1.0f, 0.06f, 0.6f), ForeDark);
            Fore(f, "TubeCord", new Vector3(-5f, 5.6f, ForeZ), new Vector3(0.03f, 3f, 0.03f), ForeDark);
            Fore(f, "CloseTube", new Vector3(-5f, 4.05f, ForeZ), new Vector3(2.2f, 0.14f, 0.3f), ForeDark);
            Fore(f, "ChairBack", new Vector3(-1.5f, 0.9f, ForeZ), new Vector3(1.2f, 1.6f, 0.3f), ForeDark);
            Fore(f, "PlantPot", new Vector3(3.5f, 0.55f, ForeZ), new Vector3(0.7f, 1.1f, 0.7f), ForeDark, PrimitiveType.Cylinder);
            Fore(f, "PlantLeaf", new Vector3(3.5f, 1.45f, ForeZ), new Vector3(1.0f, 0.5f, 0.5f), ForeLeaf, PrimitiveType.Sphere);
            Fore(f, "Fan", new Vector3(7.5f, 4.1f, ForeZ), new Vector3(1.6f, 0.06f, 0.25f), ForeDark);
        }
    
        static Transform Spot(Transform r, string name, float x)
        {
            var t = new GameObject(name).transform;
            t.SetParent(r, false);
            t.localPosition = new Vector3(x, 0f, 0f);
            return t;
        }
    }
}
