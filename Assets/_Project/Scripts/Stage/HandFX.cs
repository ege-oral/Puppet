using UnityEngine;

namespace Puppet.Apartment
{
    /// <summary>
    /// One-shot particle bursts for the hand's interventions, built at runtime (no prefabs):
    ///  - Flare: angry streaks + a shock ring bursting out of the hand when it grabs the strings;
    ///  - Dust: puffs kicked up off the floor (lift-off and landing);
    ///  - Streak: a speed line left behind something being dragged.
    /// Each burst is its own little ParticleSystem that destroys itself when done.
    /// </summary>
    public static class HandFX
    {
        static Material dotMat, ringMat;

        public static void Flare(Vector3 at, float dir, Color streak, Color ring, int sortingOrder = 30)
        {
            // Streaks: mostly up and toward the pull, a few everywhere, so it reads as "the hand did that".
            var ps = Make("Hand Flare", at, Dot(), sortingOrder, gravity: 0f, drag: 6f, stretch: true);
            for (int i = 0; i < 16; i++)
            {
                float a = Random.Range(0f, Mathf.PI * 2f);
                var v = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                v = Vector2.Lerp(v, new Vector2(dir * 0.6f, 0.8f).normalized, i < 9 ? 0.55f : 0f).normalized;
                Emit(ps, at + (Vector3)(v * 0.15f), v * Random.Range(5f, 9f), Random.Range(0.08f, 0.14f), Random.Range(0.25f, 0.4f), streak);
            }
            // A quick shock ring around the grip.
            var r = Make("Hand Flare Ring", at, Ring(), sortingOrder - 1, gravity: 0f, drag: 0f, stretch: false, grow: 3.2f);
            Emit(r, at, Vector3.zero, 0.7f, 0.3f, ring);
        }

        public static void Dust(Vector3 feet, float dir, int count, Color color, int sortingOrder = 18)
        {
            var ps = Make("Hand Dust", feet, Dot(), sortingOrder, gravity: -0.15f, drag: 4f, stretch: false, grow: 2.2f);
            for (int i = 0; i < count; i++)
            {
                // Out along the floor both ways, more of it thrown back against the pull.
                float side = Random.value < 0.7f ? -dir : dir;
                var v = new Vector3(side * Random.Range(1.2f, 3.5f), Random.Range(0.2f, 1.4f), 0f);
                var p = feet + new Vector3(Random.Range(-0.25f, 0.25f), Random.Range(0f, 0.12f), -0.1f);
                var c = color;
                c.a *= Random.Range(0.6f, 1f);
                Emit(ps, p, v, Random.Range(0.25f, 0.5f), Random.Range(0.45f, 0.8f), c);
            }
        }

        /// <summary>One speed line (call every frame or two while something is dragged).</summary>
        public static void Streak(Vector3 at, Vector3 velocity, Color color, int sortingOrder = 16)
        {
            var ps = Make("Drag Streak", at, Dot(), sortingOrder, gravity: 0f, drag: 3f, stretch: true);
            Emit(ps, at, velocity, Random.Range(0.05f, 0.09f), Random.Range(0.2f, 0.32f), color);
        }

        // ---------- plumbing ----------

        static ParticleSystem Make(string name, Vector3 at, Material mat, int sortingOrder, float gravity, float drag, bool stretch, float grow = 0f)
        {
            var go = new GameObject(name);
            go.transform.position = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); // configure before it runs

            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 0.1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravity;
            main.stopAction = ParticleSystemStopAction.Destroy;
            main.maxParticles = 64;

            var emission = ps.emission;
            emission.enabled = false; // everything comes from Emit()
            var shape = ps.shape;
            shape.enabled = false;

            if (drag > 0f)
            {
                var limit = ps.limitVelocityOverLifetime;
                limit.enabled = true;
                limit.limit = 0f;
                limit.dampen = Mathf.Clamp01(drag * 0.02f);
                limit.drag = drag;
            }

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.4f), new GradientAlphaKey(0f, 1f) });
            col.color = fade;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = grow > 0f
                ? new ParticleSystem.MinMaxCurve(grow, AnimationCurve.EaseInOut(0f, 1f / grow, 1f, 1f)) // grows from 1x to grow x
                : new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = mat;
            rend.sortingOrder = sortingOrder;
            if (stretch)
            {
                rend.renderMode = ParticleSystemRenderMode.Stretch;
                rend.velocityScale = 0.09f;
                rend.lengthScale = 1.5f;
            }
            ps.Play();
            return ps;
        }

        static void Emit(ParticleSystem ps, Vector3 pos, Vector3 vel, float size, float life, Color color)
        {
            var e = new ParticleSystem.EmitParams
            {
                position = pos,
                velocity = vel,
                startSize = size,
                startLifetime = life,
                startColor = color,
                applyShapeToPosition = false,
            };
            ps.Emit(e, 1);
        }

        static Material Dot() => dotMat != null ? dotMat : dotMat = MakeMat(SoftDot(), "Hand FX Dot");
        static Material Ring() => ringMat != null ? ringMat : ringMat = MakeMat(RingTex(), "Hand FX Ring");

        static Material MakeMat(Texture2D tex, string name)
        {
            var m = new Material(Shader.Find("Sprites/Default")) { name = name, mainTexture = tex };
            return m;
        }

        static Texture2D SoftDot()
        {
            const int N = 64;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float d = new Vector2(x + 0.5f - N * 0.5f, y + 0.5f - N * 0.5f).magnitude / (N * 0.5f);
                float a = Mathf.Clamp01(1f - d);
                px[y * N + x] = new Color(1f, 1f, 1f, a * a * (3f - 2f * a));
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        static Texture2D RingTex()
        {
            const int N = 128;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float d = new Vector2(x + 0.5f - N * 0.5f, y + 0.5f - N * 0.5f).magnitude / (N * 0.5f);
                float a = Mathf.Exp(-Mathf.Pow((d - 0.82f) / 0.07f, 2f)); // a soft inked band
                px[y * N + x] = new Color(1f, 1f, 1f, a);
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }
    }
}
