using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace PuppetGame.Story
{
    /// <summary>
    /// Final: sağa akan kaçış. Arkadan dev el yaklaşır, engellerden zıplayarak kaç.
    /// Engeller Corridor mekânında Props/Obstacles altındaki sprite'lar (sahnede düzenlenebilir).
    /// Engele çarpınca tökezlersin, el yaklaşır; el yakalarsa kısa bir cezayla baştan.
    /// </summary>
    public static class EscapeRun
    {
        struct Obstacle { public float X, HalfWidth, Height; }

        public static IEnumerator Run(StoryDirector d)
        {
            while (true)
            {
                bool won = false;
                yield return Attempt(d, r => won = r);
                if (won) yield break;
                StorySfx.Play("thud");
                d.cam.Shake(0.5f, 0.3f);
                yield return d.ui.Banner("EL SENİ YAKALADI!", "Bir daha dene", new Color(1f, 0.35f, 0.3f), 0.9f, true);
            }
        }

        static IEnumerator Attempt(StoryDirector d, System.Action<bool> result)
        {
            yield return d.ui.Fade(1f, 0.25f);
            var loc = d.Goto(LocationId.Corridor, "start");
            var e = d.edmund;
            e.HandFollows = false;
            e.Hand.localScale = Vector3.one * 1.5f;
            e.Hand.rotation = Quaternion.Euler(0, 0, -20f);
            e.HandShake = 0.08f;
            d.cam.leadX = 4f;
            d.cam.Snap();

            var hud = d.ui.Txt(d.ui.BannerLayer, "BOŞLUK / W / ↑ : zıpla      A-D / ← → : hız", 30, Color.white, new Vector2(1200, 40), new Vector2(0, -490));
            hud.outlineWidth = 0.2f; hud.outlineColor = Color.black;
            var bar = StoryUI.Img(d.ui.BannerLayer, "RunBar", new Color(1, 1, 1, 0.25f), new Vector2(800, 14), new Vector2(0, 480));
            var fill = StoryUI.Img(bar.transform, "Fill", new Color(0.4f, 1f, 0.45f), new Vector2(0, 14), new Vector2(-400, 0));
            fill.rectTransform.pivot = new Vector2(0f, 0.5f);

            var obstacles = new List<Obstacle>();
            var group = loc.Prop("Obstacles");
            if (group != null)
                foreach (var sr in group.GetComponentsInChildren<SpriteRenderer>())
                    obstacles.Add(new Obstacle { X = sr.bounds.center.x, HalfWidth = sr.bounds.extents.x * 0.75f, Height = sr.bounds.size.y * 0.9f });
            var hit = new bool[obstacles.Count];

            float floor = loc.Point("start").y;
            float startX = loc.Point("start").x, endX = loc.Point("exit").x;
            float x = startX, y = 0f, vy = 0f, handX = x - 11f, stumble = 0f;
            bool grounded = true, won = false;

            yield return d.ui.Fade(0f, 0.25f);

            while (true)
            {
                float dt = Time.deltaTime;
                if (StoryInput.Skip) { won = true; break; }

                float speed = StoryTuning.RunSpeed + (StoryInput.RightHeld ? 3f : 0f) - (StoryInput.LeftHeld ? 4f : 0f);
                if (stumble > 0f) { stumble -= dt; speed = 2.5f; }

                if (grounded && StoryInput.JumpPressed) { vy = 14f; grounded = false; StorySfx.Play("blip"); }
                vy -= 40f * dt;
                y += vy * dt;
                if (y <= 0f) { y = 0f; vy = 0f; grounded = true; }
                x += speed * dt;

                for (int i = 0; i < obstacles.Count; i++)
                {
                    if (hit[i]) continue;
                    var o = obstacles[i];
                    if (Mathf.Abs(x - o.X) < o.HalfWidth + 0.35f && y < o.Height - 0.05f)
                    {
                        hit[i] = true;
                        stumble = 0.7f;
                        StorySfx.Play("thud");
                        d.cam.Shake(0.25f, 0.15f);
                        e.Jerk();
                    }
                }

                // El: sabit hızla gelir, çok geride kalırsa yetişir
                handX += StoryTuning.HandChaseSpeed * dt;
                if (x - handX > 15f) handX = x - 15f;
                float gap = x - handX;
                float handY = floor + Mathf.Lerp(4.2f, 7.5f, Mathf.Clamp01((gap - 1.5f) / 6f)) + Mathf.Sin(Time.time * 5f) * 0.25f;
                e.SetHandPosition(new Vector3(handX, handY, 0f));

                e.transform.position = new Vector3(x, floor + y, e.transform.position.z);
                e.Walking = grounded;
                e.WalkAnimSpeed = speed / 5f;
                fill.rectTransform.sizeDelta = new Vector2(800f * Mathf.Clamp01((x - startX) / (endX - startX)), 14);

                if (gap < 1.8f) break;
                if (x >= endX - 0.5f) { won = true; break; }
                yield return null;
            }

            e.Walking = false;
            e.HandShake = 0f;
            d.cam.leadX = 0f;
            Object.Destroy(hud.gameObject);
            Object.Destroy(bar.gameObject);
            result(won);
        }
    }
}
