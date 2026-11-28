using UnityEngine;

namespace Puppet.Apartment
{
    /// <summary>
    /// Placeholder NPC marionettes (box style). Every NPC is a puppet too: their strings go up out
    /// of frame, desaturated, and they cast no hand shadow (only Edmund's hand does).
    /// </summary>
    public static class NpcPuppet
    {
        static readonly Color StringGrey = new(0.72f, 0.72f, 0.7f);

        /// <summary>Mr. Thaddeus Grimsby: broad, black frock coat, top hat, red face, moustache.</summary>
        public static Transform Grimsby(Transform parent, Vector3 localPos)
        {
            var root = Root("Mr. Grimsby", parent, localPos);
            Prims.Box(root, "Legs", new Vector3(0f, 0.4f, 0f), new Vector3(0.45f, 0.8f, 0.3f), new Color(0.12f, 0.12f, 0.14f));
            Prims.Box(root, "Coat", new Vector3(0f, 1.15f, 0f), new Vector3(0.95f, 0.95f, 0.45f), new Color(0.1f, 0.1f, 0.12f));
            Prims.Box(root, "Waistcoat", new Vector3(0f, 1.15f, -0.23f), new Vector3(0.3f, 0.7f, 0.02f), new Color(0.45f, 0.08f, 0.1f));
            Prims.Box(root, "Watch", new Vector3(0.1f, 1.1f, -0.25f), new Vector3(0.08f, 0.08f, 0.02f), new Color(0.9f, 0.75f, 0.3f));
            Prims.Box(root, "Head", new Vector3(0f, 1.85f, 0f), new Vector3(0.48f, 0.48f, 0.4f), new Color(0.86f, 0.55f, 0.48f));
            Prims.Box(root, "Moustache", new Vector3(0f, 1.76f, -0.21f), new Vector3(0.42f, 0.08f, 0.04f), new Color(0.2f, 0.15f, 0.12f));
            Prims.Box(root, "HatBrim", new Vector3(0f, 2.12f, 0f), new Vector3(0.62f, 0.04f, 0.5f), new Color(0.08f, 0.08f, 0.09f));
            Prims.Box(root, "HatTop", new Vector3(0f, 2.4f, 0f), new Vector3(0.42f, 0.55f, 0.38f), new Color(0.08f, 0.08f, 0.09f));
            Strings(root, new[] { -0.35f, 0f, 0.35f }, 2.7f);
            return root;
        }

        /// <summary>The contest judge: plum coat, a gold mayoral chain, white side-whiskers, bowler hat.</summary>
        public static Transform Judge(Transform parent, Vector3 localPos)
        {
            var root = Root("The Judge", parent, localPos);
            Prims.Box(root, "Legs", new Vector3(0f, 0.38f, 0f), new Vector3(0.38f, 0.76f, 0.28f), new Color(0.18f, 0.16f, 0.2f));
            Prims.Box(root, "Coat", new Vector3(0f, 1.1f, 0f), new Vector3(0.75f, 0.85f, 0.4f), new Color(0.38f, 0.16f, 0.32f));
            Prims.Box(root, "Chain", new Vector3(0f, 1.3f, -0.21f), new Vector3(0.5f, 0.06f, 0.02f), new Color(0.95f, 0.78f, 0.3f));
            Prims.Box(root, "Medal", new Vector3(0f, 1.18f, -0.22f), new Vector3(0.14f, 0.14f, 0.02f), new Color(0.95f, 0.78f, 0.3f), PrimitiveType.Cylinder)
                .localRotation = Quaternion.Euler(90f, 0f, 0f);
            Prims.Box(root, "Head", new Vector3(0f, 1.75f, 0f), new Vector3(0.42f, 0.44f, 0.36f), new Color(0.9f, 0.74f, 0.62f));
            Prims.Box(root, "WhiskerL", new Vector3(-0.23f, 1.66f, -0.05f), new Vector3(0.08f, 0.22f, 0.2f), new Color(0.95f, 0.95f, 0.93f));
            Prims.Box(root, "WhiskerR", new Vector3(0.23f, 1.66f, -0.05f), new Vector3(0.08f, 0.22f, 0.2f), new Color(0.95f, 0.95f, 0.93f));
            Prims.Box(root, "HatBrim", new Vector3(0f, 2.0f, 0f), new Vector3(0.56f, 0.03f, 0.46f), new Color(0.12f, 0.1f, 0.1f));
            Prims.Box(root, "HatCrown", new Vector3(0f, 2.12f, 0f), new Vector3(0.4f, 0.22f, 0.36f), new Color(0.12f, 0.1f, 0.1f), PrimitiveType.Sphere);
            Strings(root, new[] { -0.3f, 0f, 0.3f }, 2.3f);
            return root;
        }

        /// <summary>Old Mortimer: a stooped grey pawnbroker with spectacles and a beard.</summary>
        public static Transform Mortimer(Transform parent, Vector3 localPos)
        {
            var root = Root("Old Mortimer", parent, localPos);
            var coat = new Color(0.32f, 0.3f, 0.3f);
            Prims.Box(root, "Legs", new Vector3(0f, 0.35f, 0f), new Vector3(0.35f, 0.7f, 0.25f), new Color(0.2f, 0.19f, 0.2f));
            Prims.Box(root, "Coat", new Vector3(0f, 1.0f, 0f), new Vector3(0.6f, 0.8f, 0.35f), coat);
            var head = Prims.Box(root, "Head", new Vector3(0.08f, 1.6f, 0f), new Vector3(0.36f, 0.4f, 0.32f), new Color(0.78f, 0.7f, 0.62f));
            head.localRotation = Quaternion.Euler(0f, 0f, -12f); // stooped
            Prims.Box(root, "Beard", new Vector3(0.12f, 1.42f, -0.12f), new Vector3(0.3f, 0.22f, 0.1f), new Color(0.85f, 0.85f, 0.82f));
            Prims.Box(root, "Spectacles", new Vector3(0.1f, 1.65f, -0.17f), new Vector3(0.28f, 0.06f, 0.02f), new Color(0.85f, 0.75f, 0.3f));
            foreach (float sx in new[] { -0.2f, 0.25f })
                Prims.Box(root, "String", new Vector3(sx, 4.5f, 0f), new Vector3(0.015f, 5.6f, 0.015f), StringGrey);
            return root;
        }

        static Transform Root(string name, Transform parent, Vector3 localPos)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localPosition = localPos;
            return root;
        }

        // Strings straight up and out of frame.
        static void Strings(Transform root, float[] xs, float from)
        {
            foreach (float x in xs)
                Prims.Box(root, "String", new Vector3(x, from + 3f, 0f), new Vector3(0.015f, 6f, 0.015f), StringGrey);
        }
    }
}
