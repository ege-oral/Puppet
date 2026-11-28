using System.Collections.Generic;
using Puppet.Prototype;
using UnityEngine;

namespace Puppet.Apartment
{
    /// <summary>
    /// Little ink-drawn effects around Edmund's accordion while he busks (and in the contest):
    ///  - music notes drift up from the bellows while air moves: more and golder the better the
    ///    bellows follow the beat, fewer and paler when they're off;
    ///  - puffs of air wheeze out of the bellows when they're choked (held at an end);
    ///  - a fan of gold notes when a phrase is finished;
    ///  - a few dark, crooked notes tumble down when the bellows burst or a letter pops.
    /// Added at runtime by <see cref="StreetPerformance"/>: no scene setup needed.
    /// </summary>
    public class AccordionFX : MonoBehaviour
    {
        [Header("Notes while playing")]
        [Tooltip("Notes per second at perfect / poor bellows timing.")]
        public float notesPerSecondGood = 2f, notesPerSecondPoor = 0.6f;
        public float noteSize = 0.4f;
        [Tooltip("Notes popped out for every letter he grabs (the melody).")]
        public int notesPerLetter = 1;
        public float riseSpeed = 0.9f;
        public float noteLife = 1.6f;

        [Header("Colours")]
        public Color goodColor = new(1f, 0.82f, 0.35f);
        public Color poorColor = new(0.95f, 0.72f, 0.45f);
        public Color sourColor = new(0.3f, 0.22f, 0.2f);
        public Color puffColor = new(0.9f, 0.87f, 0.8f, 0.7f);

        public int sortingOrder = 26;

        StreetPerformance perf;
        Bellows bellows;
        ApartmentRoutine routine;
        PuppetRig edmund;
        float emitT, puffT;
        static Sprite[] noteSprites;
        static Sprite puffSprite;

        class P
        {
            public SpriteRenderer sr;
            public Vector3 vel;
            public float age, life, spin, sway, phase, size, gravity;
            public Color color;
            public bool fadeIn;
        }

        readonly List<P> live = new();
        readonly Stack<SpriteRenderer> pool = new();

        public void Init(StreetPerformance p, Bellows b, ApartmentRoutine r, PuppetRig e, BalloonGame game)
        {
            perf = p; bellows = b; routine = r; edmund = e;
            EnsureSprites();
            game.TaskSucceeded += t => { if (perf.Playing) Fan(); };
            game.BalloonPopped += _ => { if (perf.Playing) Sour(3); };
            game.BalloonGrabbed += _ =>
            {
                if (!perf.Playing) return;
                float acc = bellows != null ? Mathf.Clamp01(bellows.Accuracy) : 1f;
                for (int i = 0; i < notesPerLetter; i++) Note(goodColor, 1.25f, 1f); // the melody: always bright
            };
            if (b != null) b.Burst += () => Sour(5);
        }

        // Where the sound comes from: the bellows of the accordion he carries (or his chest).
        Vector3 Source()
        {
            var acc = routine != null ? routine.HeldAccordion : null;
            if (acc != null) return acc.position + new Vector3(0f, 0.1f, -0.2f);
            return edmund.transform.position + new Vector3(0f, 1.2f * edmund.transform.lossyScale.y, -0.3f);
        }

        void Update()
        {
            EnsureSprites(); // before anything picks a sprite (they may be stale after a Play without domain reload)
            float dt = Time.deltaTime;
            if (perf != null && perf.Playing && bellows != null)
            {
                // Notes while air moves through the reeds.
                float acc = Mathf.Clamp01(bellows.Accuracy), air = Mathf.Clamp01(bellows.Airflow);
                float rate = Mathf.Lerp(notesPerSecondPoor, notesPerSecondGood, acc) * Mathf.Lerp(0.35f, 1f, air); // never fully silent
                emitT += dt * rate;
                while (emitT >= 1f)
                {
                    emitT -= 1f;
                    Note(Color.Lerp(poorColor, goodColor, acc * acc), Mathf.Lerp(0.8f, 1.15f, acc), acc);
                }
                // Choked: puffs wheeze out at the sides.
                if (air < 0.5f)
                {
                    puffT -= dt;
                    if (puffT <= 0f) { puffT = 0.3f; Puff(); }
                }
            }
            Step(dt);
        }

        void Note(Color c, float scale, float acc)
        {
            var p = Spawn(noteSprites[Random.Range(0, noteSprites.Length)], c);
            p.sr.transform.position = Source() + new Vector3(Random.Range(-0.35f, 0.35f), Random.Range(0f, 0.2f), 0f);
            float side = Random.value < 0.5f ? -1f : 1f;
            p.vel = new Vector3(side * Random.Range(0.15f, 0.5f), riseSpeed * Random.Range(0.8f, 1.2f), 0f);
            p.life = noteLife * Random.Range(0.8f, 1.2f);
            p.size = noteSize * scale * Random.Range(0.8f, 1.15f);
            p.spin = Random.Range(-40f, 40f) * (1.6f - acc); // off-beat notes wobble more
            p.sway = Random.Range(0.25f, 0.5f);
            p.phase = Random.value * 6.28f;
            p.fadeIn = true;
        }

        void Fan()
        {
            var src = Source();
            for (int i = 0; i < 5; i++)
            {
                var p = Spawn(noteSprites[i % noteSprites.Length], goodColor);
                p.sr.transform.position = src;
                float a = Mathf.Lerp(40f, 140f, i / 4f) * Mathf.Deg2Rad; // a fan, upward
                p.vel = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * Random.Range(1.6f, 2.2f);
                p.gravity = 1.2f;
                p.life = 1.3f;
                p.size = noteSize * 1.1f;
                p.spin = Random.Range(-120f, 120f);
            }
        }

        void Sour(int n)
        {
            var src = Source();
            for (int i = 0; i < n; i++)
            {
                var p = Spawn(noteSprites[Random.Range(0, noteSprites.Length)], sourColor);
                p.sr.transform.position = src + new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(0f, 0.3f), 0f);
                p.sr.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(140f, 220f)); // upside down: off-key
                p.vel = new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(0.6f, 1.2f), 0f);
                p.gravity = 4f;
                p.life = 1.1f;
                p.size = noteSize * Random.Range(0.8f, 1f);
                p.spin = Random.Range(-200f, 200f);
            }
        }

        void Puff()
        {
            var src = Source();
            for (int s = -1; s <= 1; s += 2)
            {
                var p = Spawn(puffSprite, puffColor);
                p.sr.transform.position = src + new Vector3(s * 0.45f, Random.Range(-0.1f, 0.15f), 0f);
                p.vel = new Vector3(s * Random.Range(0.4f, 0.8f), Random.Range(0.1f, 0.4f), 0f);
                p.life = 0.6f;
                p.size = Random.Range(0.14f, 0.22f);
                p.gravity = -0.3f; // drifts up a touch
            }
        }

        P Spawn(Sprite sp, Color c)
        {
            EnsureSprites();
            var sr = pool.Count > 0 ? pool.Pop() : NewRenderer();
            sr.gameObject.SetActive(true);
            sr.sprite = sp;
            sr.color = new Color(c.r, c.g, c.b, 0f);
            sr.transform.rotation = Quaternion.identity;
            var p = new P { sr = sr, color = c };
            live.Add(p);
            return p;
        }

        SpriteRenderer NewRenderer()
        {
            var sr = new GameObject("FX").AddComponent<SpriteRenderer>();
            sr.transform.SetParent(transform, false);
            sr.sortingOrder = sortingOrder;
            return sr;
        }

        void Step(float dt)
        {
            for (int i = live.Count - 1; i >= 0; i--)
            {
                var p = live[i];
                p.age += dt;
                float k = p.age / p.life;
                if (k >= 1f)
                {
                    p.sr.gameObject.SetActive(false);
                    pool.Push(p.sr);
                    live.RemoveAt(i);
                    continue;
                }
                p.vel.y -= p.gravity * dt;
                var t = p.sr.transform;
                // A gentle side-to-side sway as notes float up.
                float swayX = p.sway > 0f ? Mathf.Cos(p.age * 4f + p.phase) * p.sway * dt * 4f : 0f;
                t.position += p.vel * dt + new Vector3(swayX, 0f, 0f);
                t.Rotate(0f, 0f, p.spin * dt);
                float pop = p.fadeIn ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(p.age / 0.15f)) : 1f;
                t.localScale = Vector3.one * p.size * Mathf.Lerp(0.6f, 1f, pop);
                float a = pop * (1f - k * k) * p.color.a;
                p.sr.color = new Color(p.color.r, p.color.g, p.color.b, a);
            }
        }

        // ---------- ink-drawn sprites (made once) ----------

        static void EnsureSprites()
        {
            // Play mode without a domain reload keeps statics but destroys what they point to: rebuild then.
            if (noteSprites != null && noteSprites[0] != null && noteSprites[1] != null && puffSprite != null) return;
            noteSprites = new[] { MakeNote(false), MakeNote(true) };
            puffSprite = InkArt.Blob(0.5f, 0.42f, Color.white, 0f);
        }

        // An eighth note (or two beamed): filled oval head, stem, flag; tinted at runtime, ink outline baked in.
        static Sprite MakeNote(bool beamed)
        {
            const int n = 96;
            var fill = new bool[n * n];
            void Oval(float cx, float cy)
            {
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x - cx, dy = y - cy;
                    // Tilted ellipse.
                    float rx = dx * 0.87f + dy * 0.5f, ry = -dx * 0.5f + dy * 0.87f;
                    if (rx * rx / (13f * 13f) + ry * ry / (9f * 9f) <= 1f) fill[y * n + x] = true;
                }
            }
            void Rect(int x0, int y0, int x1, int y1)
            {
                for (int y = Mathf.Max(0, y0); y < Mathf.Min(n, y1); y++)
                for (int x = Mathf.Max(0, x0); x < Mathf.Min(n, x1); x++) fill[y * n + x] = true;
            }
            if (!beamed)
            {
                Oval(32f, 22f);
                Rect(42, 22, 47, 82);                               // stem
                for (int i = 0; i < 26; i++)                        // flag, curling down to the right
                {
                    float t = i / 25f;
                    int fx = 46 + (int)(t * 16f), fy = 82 - (int)(t * 26f + Mathf.Sin(t * 3f) * 4f);
                    Rect(fx - 3, fy - 4, fx + 3, fy + 3);
                }
            }
            else
            {
                Oval(22f, 20f);
                Oval(64f, 28f);
                Rect(31, 20, 36, 78);
                Rect(73, 28, 78, 86);
                for (int x = 31; x < 78; x++)                        // the beam
                {
                    float t = (x - 31) / 47f;
                    int y = 76 + (int)(t * 8f);
                    Rect(x, y, x + 1, y + 8);
                }
            }
            // Ink outline: 3 px around the shape.
            var px = new Color32[n * n];
            var ink = new Color32(40, 28, 22, 255);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int i = y * n + x;
                if (fill[i]) { px[i] = new Color32(255, 255, 255, 255); continue; }
                bool near = false;
                for (int oy = -3; oy <= 3 && !near; oy++)
                for (int ox = -3; ox <= 3 && !near; ox++)
                {
                    int xx = x + ox, yy = y + oy;
                    if (xx >= 0 && yy >= 0 && xx < n && yy < n && ox * ox + oy * oy <= 9 && fill[yy * n + xx]) near = true;
                }
                px[i] = near ? ink : new Color32(0, 0, 0, 0);
            }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        }
    }
}
