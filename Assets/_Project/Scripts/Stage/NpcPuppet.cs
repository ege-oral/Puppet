using Kukla;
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
