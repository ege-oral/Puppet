using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Kukla
{
    /// <summary>
    /// Minigame 2: Sokak çalgıcısı ritmi (yön tuşları).
    /// Notalar düşer, doğru anda doğru oka bas. Hata hakkı biterse baştan ve "Bu notalar güzel olmadı".
    /// </summary>
    public static class RhythmGame
    {
        class Note { public float T; public int Lane; public RectTransform Rt; public bool Judged; }

        static readonly Key[] LaneKeys = { Key.LeftArrow, Key.DownArrow, Key.UpArrow, Key.RightArrow };
        static readonly string[] Glyph = { "←", "↓", "↑", "→" };
        static readonly Color[] LaneCol =
        {
            new Color(1f, 0.45f, 0.55f), new Color(0.45f, 0.8f, 1f), new Color(0.55f, 1f, 0.55f), new Color(1f, 0.8f, 0.35f),
        };
        static readonly float[] LaneX = { -270f, -90f, 90f, 270f };
        const float HitY = -320f, SpawnY = 470f;

        public static IEnumerator Run(Game g, UiScreen screen)
        {
            while (true)
            {
                bool won = false;
                yield return Play(screen, r => won = r);
                if (won) yield break;
                yield return g.Ui.Say("Sen", "Bu notalar güzel olmadı...");
                yield return g.Ui.Say("Çalgıcı", "Bir daha. Baştan alalım.");
                UiKit.Clear(screen.Area);
                yield return null;
            }
        }

        static List<Note> Chart()
        {
            var notes = new List<Note>();
            float beat = 60f / Tuning.RhythmBpm;
            var rng = new System.Random(12);
            int prev = -1;
            for (float b = 4f; b * beat < Tuning.RhythmSeconds; )
            {
                float prog = b * beat / Tuning.RhythmSeconds;
                int lane = rng.Next(4);
                if (lane == prev && rng.NextDouble() < 0.6) lane = (lane + 1 + rng.Next(3)) % 4;
                prev = lane;
                notes.Add(new Note { T = b * beat, Lane = lane });
                float step = prog < 0.25f ? 2f : prog < 0.6f ? 1f : (rng.NextDouble() < 0.3 ? 0.5f : 1f);
                b += step;
            }
            return notes;
        }

        static IEnumerator Play(UiScreen screen, System.Action<bool> result)
        {
            var area = screen.Area;
            var ink = new Color(1f, 0.92f, 0.8f);

            UiKit.Txt(area, "Çalgıcıyla çal!  Ok tuşlarıyla notalara tam çizgide bas.", 32, ink, new Vector2(1400, 50), new Vector2(0, 410));
            var lives = UiKit.Txt(area, "", 34, new Color(1f, 0.5f, 0.5f), new Vector2(400, 50), new Vector2(-560, 340), TextAnchor.MiddleLeft);
            var countdown = UiKit.Txt(area, "", 140, ink, new Vector2(400, 200), new Vector2(0, 60));
            countdown.fontStyle = FontStyle.Bold;
            var barBg = UiKit.Img(area, "ProgressBg", new Color(1, 1, 1, 0.12f), new Vector2(18, 700), new Vector2(560, 20));
            var bar = UiKit.Img(barBg.transform, "Progress", new Color(1f, 0.8f, 0.4f), new Vector2(18, 0), new Vector2(0, -350));
            bar.rectTransform.pivot = new Vector2(0.5f, 0f);
            bar.rectTransform.anchoredPosition = new Vector2(0, -350);

            // Çalgıcı (sağda, çizgi film tarzı)
            // Arka plan görselinde çalgıcı zaten çizili; yoksa basit bir yer tutucu çiz
            bool art = KuklaArt.I.mgRhythm != null;
            var busk = UiKit.Img(area, "Busker", art ? new Color(0, 0, 0, 0) : new Color(0.25f, 0.45f, 0.3f), new Vector2(120, 170), new Vector2(-640, -200));
            if (!art)
            {
                UiKit.Img(busk.transform, "Head", new Color(0.93f, 0.8f, 0.68f), new Vector2(80, 80), new Vector2(0, 125));
                var guitar = UiKit.Img(busk.transform, "Guitar", new Color(0.6f, 0.35f, 0.15f), new Vector2(110, 70), new Vector2(10, -10));
                guitar.rectTransform.localRotation = Quaternion.Euler(0, 0, -30f);
            }

            var receptors = new Image[4];
            var flash = new float[4];
            var bad = new float[4];
            for (int i = 0; i < 4; i++)
            {
                // Boyalı arka plan üstünde notalar okunsun: şeritler koyu ve yarı saydam
                UiKit.Img(area, "Lane" + i, art ? new Color(0.05f, 0.03f, 0.08f, 0.55f) : new Color(LaneCol[i].r, LaneCol[i].g, LaneCol[i].b, 0.07f),
                    new Vector2(150, 860), new Vector2(LaneX[i], 0));
                receptors[i] = UiKit.Img(area, "Recv" + i, new Color(1, 1, 1, 0.12f), new Vector2(130, 130), new Vector2(LaneX[i], HitY));
                UiKit.Outline(receptors[i], LaneCol[i], 3f);
                UiKit.Txt(receptors[i].transform, Glyph[i], 80, new Color(1, 1, 1, 0.5f), new Vector2(130, 130), Vector2.zero);
            }
            UiKit.Img(area, "HitLine", new Color(1, 1, 1, 0.25f), new Vector2(720, 4), new Vector2(0, HitY));

            var notes = Chart();
            float last = notes[notes.Count - 1].T;
            int mistakes = 0, spawnIdx = 0, hits = 0;
            lives.text = LivesText(0);

            // Geri sayım
            for (int c = 3; c > 0; c--)
            {
                countdown.text = c.ToString();
                Sfx.Play("tick", 1f);
                for (float t = 0; t < 0.6f; t += Time.deltaTime)
                {
                    if (Inputs.Skip) { result(true); yield break; }
                    yield return null;
                }
            }
            countdown.text = "";

            float song = 0f, beat = 60f / Tuning.RhythmBpm;
            int lastBeat = -1;
            while (true)
            {
                float dt = Time.deltaTime;
                song += dt;
                if (Inputs.Skip) { result(true); yield break; }

                int bi = Mathf.FloorToInt(song / beat);
                if (bi != lastBeat) { lastBeat = bi; Sfx.Play("tick", 0.5f); busk.rectTransform.localScale = new Vector3(1.05f, 0.95f, 1f); }
                busk.rectTransform.localScale = Vector3.Lerp(busk.rectTransform.localScale, Vector3.one, 1f - Mathf.Exp(-10f * dt));

                // Doğur
                while (spawnIdx < notes.Count && notes[spawnIdx].T - song <= Tuning.RhythmFallTime)
                {
                    var n = notes[spawnIdx++];
                    var img = UiKit.Img(area, "Note", LaneCol[n.Lane], new Vector2(120, 120), new Vector2(LaneX[n.Lane], SpawnY));
                    UiKit.Outline(img, new Color(0.15f, 0.05f, 0.1f), 4f);
                    UiKit.Txt(img.transform, Glyph[n.Lane], 80, new Color(0.15f, 0.05f, 0.1f), new Vector2(120, 120), Vector2.zero).fontStyle = FontStyle.Bold;
                    n.Rt = img.rectTransform;
                }

                // Konumlar
                for (int i = 0; i < spawnIdx; i++)
                {
                    var n = notes[i];
                    if (n.Rt == null) continue;
                    float k = (n.T - song) / Tuning.RhythmFallTime;
                    n.Rt.anchoredPosition = new Vector2(LaneX[n.Lane], HitY + k * (SpawnY - HitY));
                    if (n.Judged)
                    {
                        // Kaçan nota kırmızıya döner ve kaybolur
                        var img = n.Rt.GetComponent<Image>();
                        var c = img.color;
                        c.a -= dt * 3f;
                        img.color = c;
                        if (c.a <= 0f) { Object.Destroy(n.Rt.gameObject); n.Rt = null; }
                    }
                }

                // Basışlar
                for (int lane = 0; lane < 4; lane++)
                {
                    if (!Inputs.Pressed(LaneKeys[lane])) continue;
                    flash[lane] = 0.15f;
                    Note best = null;
                    float bestD = float.MaxValue;
                    for (int i = 0; i < spawnIdx; i++)
                    {
                        var n = notes[i];
                        if (n.Judged || n.Lane != lane) continue;
                        float d = Mathf.Abs(n.T - song);
                        if (d <= Tuning.RhythmWindow && d < bestD) { bestD = d; best = n; }
                    }
                    if (best != null)
                    {
                        best.Judged = true;
                        hits++;
                        Sfx.Note(lane);
                        if (best.Rt != null) { Object.Destroy(best.Rt.gameObject); best.Rt = null; }
                    }
                    else
                    {
                        mistakes++;
                        bad[lane] = 0.3f;
                        Sfx.Play("error");
                    }
                }

                // Kaçırılanlar
                for (int i = 0; i < spawnIdx; i++)
                {
                    var n = notes[i];
                    if (n.Judged || song - n.T <= Tuning.RhythmWindow) continue;
                    n.Judged = true;
                    mistakes++;
                    bad[n.Lane] = 0.3f;
                    Sfx.Play("error");
                    if (n.Rt != null) n.Rt.GetComponent<Image>().color = new Color(0.6f, 0.1f, 0.1f, 1f);
                }

                for (int i = 0; i < 4; i++)
                {
                    flash[i] = Mathf.Max(0f, flash[i] - dt);
                    bad[i] = Mathf.Max(0f, bad[i] - dt);
                    Color c = new Color(1, 1, 1, 0.12f);
                    if (flash[i] > 0f) c = Color.Lerp(c, LaneCol[i], flash[i] / 0.15f);
                    if (bad[i] > 0f) c = Color.Lerp(c, new Color(1f, 0.1f, 0.1f, 0.8f), bad[i] / 0.3f);
                    receptors[i].color = c;
                }

                lives.text = LivesText(mistakes);
                bar.rectTransform.sizeDelta = new Vector2(18, 700f * Mathf.Clamp01(song / (last + 1f)));

                if (mistakes >= Tuning.RhythmMistakes)
                {
                    Sfx.Play("deny");
                    countdown.fontSize = 60;
                    countdown.text = "<color=#ff6666>" + Tuning.RhythmMistakes + " hata!</color>";
                    yield return new WaitForSeconds(1f);
                    result(false);
                    yield break;
                }
                if (song > last + 1f)
                {
                    Sfx.Play("win");
                    countdown.fontSize = 70;
                    countdown.text = "Harika!";
                    yield return new WaitForSeconds(1.2f);
                    result(true);
                    yield break;
                }
                yield return null;
            }
        }

        static string LivesText(int mistakes)
        {
            int left = Mathf.Max(0, Tuning.RhythmMistakes - mistakes);
            return "Hata hakkı: " + new string('●', left) + new string('○', Tuning.RhythmMistakes - left);
        }
    }
}
