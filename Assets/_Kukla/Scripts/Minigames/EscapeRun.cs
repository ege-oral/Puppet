using System.Collections;
using UnityEngine;

namespace Kukla
{
    /// <summary>
    /// Final: sağa akan 2.5D kaçış. Arkadan dev el yaklaşır, engellerden zıplayarak kaç.
    /// Engele çarpınca tökezlersin ve el yaklaşır. El yakalarsa kısa bir cezayla baştan.
    /// </summary>
    public static class EscapeRun
    {
        public static IEnumerator Run(Game g)
        {
            while (true)
            {
                bool won = false;
                yield return Attempt(g, r => won = r);
                if (won) yield break;
                Sfx.Play("thud");
                g.Cam.Shake(0.5f, 0.3f);
                yield return g.Ui.Banner("EL SENİ YAKALADI!", "Bir daha dene", new Color(1f, 0.3f, 0.3f), 0.9f, true);
            }
        }

        static IEnumerator Attempt(Game g, System.Action<bool> result)
        {
            yield return g.Ui.Fade(1f, 0.25f);
            var set = g.Goto(Location.EscapeRun, "start");
            var p = g.Player;
            p.HandFollows = false;
            p.Hand.localScale = Vector3.one * 1.5f;
            p.Hand.rotation = Quaternion.Euler(0, 0, -20f);
            p.HandShake = 0.06f;
            g.Cam.LeadX = 4f;
            g.Cam.Snap();

            var hud = UiKit.Txt(g.Ui.BannerLayer, "BOŞLUK / W / ↑ : zıpla      A-D / ← → : hız", 28, Color.white,
                new Vector2(1200, 40), new Vector2(0, -480));
            UiKit.Outline(hud, Color.black, 2f);
            var bar = UiKit.Img(g.Ui.BannerLayer, "RunBar", new Color(1, 1, 1, 0.2f), new Vector2(800, 14), new Vector2(0, 470));
            var fill = UiKit.Img(bar.transform, "Fill", new Color(0.3f, 1f, 0.4f), new Vector2(0, 14), new Vector2(-400, 0));
            fill.rectTransform.pivot = new Vector2(0f, 0.5f);

            yield return g.Ui.Fade(0f, 0.25f);

            float floor = set.FloorY;
            float x = set.P("start").x, y = 0f, vy = 0f, handX = x - 11f, stumble = 0f;
            bool grounded = true;
            var hitFlags = new bool[set.Obstacles.Count];
            bool won = false, caught = false;

            while (true)
            {
                float dt = Time.deltaTime;
                if (Inputs.Skip) { won = true; break; }

                float speed = Tuning.RunSpeed + (Inputs.RightHeld ? 3f : 0f) - (Inputs.LeftHeld ? 4f : 0f);
                if (stumble > 0f) { stumble -= dt; speed = 2.5f; }

                if (grounded && Inputs.JumpPressed) { vy = 14f; grounded = false; Sfx.Play("blip"); }
                vy -= 40f * dt;
                y += vy * dt;
                if (y <= 0f) { y = 0f; vy = 0f; grounded = true; }
                x += speed * dt;

                for (int i = 0; i < set.Obstacles.Count; i++)
                {
                    if (hitFlags[i]) continue;
                    var o = set.Obstacles[i];
                    if (Mathf.Abs(x - o.x) < o.y * 0.5f + 0.35f && y < o.z - 0.05f)
                    {
                        hitFlags[i] = true;
                        stumble = 0.7f;
                        Sfx.Play("thud");
                        g.Cam.Shake(0.25f, 0.12f);
                        p.Jerk();
                    }
                }

                // El: sabit hızla gelir, çok geride kalırsa yetişir
                handX += Tuning.HandChaseSpeed * dt;
                if (x - handX > 15f) handX = x - 15f;
                float gap = x - handX;
                float handY = floor + Mathf.Lerp(4.2f, 7.5f, Mathf.Clamp01((gap - 1.5f) / 6f)) + Mathf.Sin(Time.time * 5f) * 0.25f;
                p.SetHandPosition(new Vector3(handX, handY, -0.2f));

                p.transform.position = new Vector3(x, floor + y, 0f);
                p.Walking = grounded;
                p.WalkAnimSpeed = speed / 5f;

                fill.rectTransform.sizeDelta = new Vector2(800f * Mathf.Clamp01(x / set.EndX), 14);

                if (gap < 1.8f) { caught = true; break; }
                if (x >= set.EndX - 0.5f) { won = true; break; }
                yield return null;
            }

            p.Walking = false;
            p.HandShake = 0f;
            g.Cam.LeadX = 0f;
            Object.Destroy(hud.gameObject);
            Object.Destroy(bar.gameObject);
            result(won && !caught);
        }
    }
}
