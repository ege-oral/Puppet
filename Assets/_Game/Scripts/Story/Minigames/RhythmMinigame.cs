using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PuppetGame.Story
{
    /// <summary>
    /// Minigame 2: Sokak çalgıcısı (yön tuşları). Notalar düşer, doğru anda doğru oka bas.
    /// Hata hakkı biterse baştan ve "Bu notalar güzel olmadı".
    /// </summary>
    public static class RhythmMinigame
    {
        class Note { public float T; public int Lane; public RectTransform Rt; public bool Judged; }

        static readonly Key[] LaneKeys = { Key.LeftArrow, Key.DownArrow, Key.UpArrow, Key.RightArrow };
        static readonly string[] Glyph = { "←", "↓", "↑", "→" };
        static readonly Color[] LaneCol =
        {
            new Color(1f, 0.55f, 0.6f), new Color(0.55f, 0.8f, 1f), new Color(0.6f, 1f, 0.6f), new Color(1f, 0.85f, 0.45f),
        };
        static readonly float[] LaneX = { -270f, -90f, 90f, 270f };
        const float HitY = -320f, SpawnY = 470f;

        public static IEnumerator Run(StoryUI ui, StoryScreen screen)
        {
            while (true)
            {
                bool won = false;
                yield return Play(ui, screen, r => won = r);
                if (won) yield break;
                yield return ui.Say("Edmund", "Bu notalar güzel olmadı...");
                yield return ui.Say("Çalgıcı", "Bir daha. Baştan alalım.");
                StoryUI.Clear(screen.Area);
                yield return null;
            }
        }

        static List<Note> Chart()
        {
            var notes = new List<Note>();
            float beat = 60f / StoryTuning.RhythmBpm;
            var rng = new System.Random(12);
            int prev = -1;
            for (float b = 4f; b * beat < StoryTuning.RhythmSeconds;)
            {
                float prog = b * beat / StoryTuning.RhythmSeconds;
                int lane = rng.Next(4);
                if (lane == prev && rng.NextDouble() < 0.6) lane = (lane + 1 + rng.Next(3)) % 4;
                prev = lane;
                notes.Add(new Note { T = b * beat, Lane = lane });
                b += prog < 0.25f ? 2f : prog < 0.6f ? 1f : (rng.NextDouble() < 0.3 ? 0.5f : 1f);
            }
            return notes;
        }

        static IEnumerator Play(StoryUI ui, StoryScreen screen, System.Action<bool> result)
        {
            var area = screen.Area;
            var ink = StoryUI.Cream;
            var title = ui.Txt(area, "Çalgıcıyla çal!  Ok tuşlarıyla notalara tam çizgide bas.", 34, ink, new Vector2(1400, 50), new Vector2(0, 410));
            title.outlineWidth = 0.2f; title.outlineColor = Color.black;
            var lives = ui.Txt(area, "", 34, new Color(1f, 0.55f, 0.5f), new Vector2(420, 50), new Vector2(560, 340), TextAlignmentOptions.Right);
            lives.outlineWidth = 0.2f; lives.outlineColor = Color.black;
            var countdown = ui.Txt(area, "", 140, ink, new Vector2(600, 200), new Vector2(0, 60));
            countdown.fontStyle = FontStyles.Bold;
            countdown.outlineWidth = 0.2f; countdown.outlineColor = Color.black;
            var barBg = StoryUI.Img(area, "ProgressBg", new Color(0, 0, 0, 0.4f), new Vector2(18, 700), new Vector2(420, 20));
            var bar = StoryUI.Img(barBg.transform, "Progress", new Color(1f, 0.8f, 0.4f), new Vector2(18, 0), new Vector2(0, -350));
            bar.rectTransform.pivot = new Vector2(0.5f, 0f);
            bar.rectTransform.anchoredPosition = new Vector2(0, -350);

            var receptors = new Image[4];
            var flash = new float[4];
            var bad = new float[4];
            for (int i = 0; i < 4; i++)
            {
                StoryUI.Img(area, "Lane" + i, new Color(0.05f, 0.03f, 0.08f, 0.55f), new Vector2(150, 860), new Vector2(LaneX[i], 0));
                receptors[i] = StoryUI.Img(area, "Recv" + i, new Color(1, 1, 1, 0.15f), new Vector2(130, 130), new Vector2(LaneX[i], HitY));
                ui.Txt(receptors[i].transform, Glyph[i], 80, new Color(1, 1, 1, 0.55f), new Vector2(130, 130), Vector2.zero);
            }
            StoryUI.Img(area, "HitLine", new Color(1, 1, 1, 0.3f), new Vector2(720, 4), new Vector2(0, HitY));

            var notes = Chart();
            float last = notes[notes.Count - 1].T;
            int mistakes = 0, spawnIdx = 0;

            for (int c = 3; c > 0; c--)
            {
                countdown.text = c.ToString();
                StorySfx.Play("tick");
                for (float t = 0; t < 0.6f; t += Time.deltaTime)
                {
                    if (StoryInput.Skip) { result(true); yield break; }
                    yield return null;
                }
            }
            countdown.text = "";

            float song = 0f, beat = 60f / StoryTuning.RhythmBpm;
            int lastBeat = -1;
            while (true)
            {
                float dt = Time.deltaTime;
                song += dt;
                if (StoryInput.Skip) { result(true); yield break; }

                int bi = Mathf.FloorToInt(song / beat);
                if (bi != lastBeat) { lastBeat = bi; StorySfx.Play("tick", 0.4f); }

                while (spawnIdx < notes.Count && notes[spawnIdx].T - song <= StoryTuning.RhythmFallTime)
                {
                    var n = notes[spawnIdx++];
                    var img = StoryUI.Img(area, "Note", LaneCol[n.Lane], new Vector2(120, 120), new Vector2(LaneX[n.Lane], SpawnY));
                    var g = ui.Txt(img.transform, Glyph[n.Lane], 80, new Color(0.15f, 0.05f, 0.1f), new Vector2(120, 120), Vector2.zero);
                    g.fontStyle = FontStyles.Bold;
                    n.Rt = img.rectTransform;
                }

                for (int i = 0; i < spawnIdx; i++)
                {
                    var n = notes[i];
                    if (n.Rt == null) continue;
                    n.Rt.anchoredPosition = new Vector2(LaneX[n.Lane], HitY + (n.T - song) / StoryTuning.RhythmFallTime * (SpawnY - HitY));
                    if (n.Judged)
                    {
                        var img = n.Rt.GetComponent<Image>();
                        var c = img.color;
                        c.a -= dt * 3f;
                        img.color = c;
                        if (c.a <= 0f) { Object.Destroy(n.Rt.gameObject); n.Rt = null; }
                    }
                }

                for (int lane = 0; lane < 4; lane++)
                {
                    if (!StoryInput.Pressed(LaneKeys[lane])) continue;
                    flash[lane] = 0.15f;
                    Note best = null;
                    float bestD = float.MaxValue;
                    for (int i = 0; i < spawnIdx; i++)
                    {
                        var n = notes[i];
                        if (n.Judged || n.Lane != lane) continue;
                        float d = Mathf.Abs(n.T - song);
                        if (d <= StoryTuning.RhythmWindow && d < bestD) { bestD = d; best = n; }
                    }
                    if (best != null)
                    {
                        best.Judged = true;
                        StorySfx.Note(lane);
                        if (best.Rt != null) { Object.Destroy(best.Rt.gameObject); best.Rt = null; }
                    }
                    else { mistakes++; bad[lane] = 0.3f; StorySfx.Play("error"); }
                }

                for (int i = 0; i < spawnIdx; i++)
                {
                    var n = notes[i];
                    if (n.Judged || song - n.T <= StoryTuning.RhythmWindow) continue;
                    n.Judged = true;
                    mistakes++;
                    bad[n.Lane] = 0.3f;
                    StorySfx.Play("error");
                    if (n.Rt != null) n.Rt.GetComponent<Image>().color = new Color(0.6f, 0.1f, 0.1f, 1f);
                }

                for (int i = 0; i < 4; i++)
                {
                    flash[i] = Mathf.Max(0f, flash[i] - dt);
                    bad[i] = Mathf.Max(0f, bad[i] - dt);
                    Color c = new Color(1, 1, 1, 0.15f);
                    if (flash[i] > 0f) c = Color.Lerp(c, LaneCol[i], flash[i] / 0.15f);
                    if (bad[i] > 0f) c = Color.Lerp(c, new Color(1f, 0.1f, 0.1f, 0.8f), bad[i] / 0.3f);
                    receptors[i].color = c;
                }

                int left = Mathf.Max(0, StoryTuning.RhythmMistakes - mistakes);
                lives.text = "Hata hakkı: " + left + "/" + StoryTuning.RhythmMistakes;
                bar.rectTransform.sizeDelta = new Vector2(18, 700f * Mathf.Clamp01(song / (last + 1f)));

                if (mistakes >= StoryTuning.RhythmMistakes)
                {
                    StorySfx.Play("deny");
                    countdown.fontSize = 70;
                    countdown.text = "<color=#ff6666>" + StoryTuning.RhythmMistakes + " hata!</color>";
                    yield return new WaitForSeconds(1f);
                    result(false);
                    yield break;
                }
                if (song > last + 1f)
                {
                    StorySfx.Play("win");
                    countdown.fontSize = 80;
                    countdown.text = "Harika!";
                    yield return new WaitForSeconds(1.2f);
                    result(true);
                    yield break;
                }
                yield return null;
            }
        }
    }
}
