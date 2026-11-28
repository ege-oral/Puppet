using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PuppetGame.Story
{
    /// <summary>
    /// Minigame 3: Kaçak imleç (fare). Sahte imleç fareyle oynar. Önce "Sen patronum değilsin!" uyarısı,
    /// sonra yukarıdan engeller düşer; çarpan imleç alta döner. El ara ara imleci çeker, titretir ya da ters çevirir.
    /// Masaüstü görselindeki klasöre ulaşıp tıklayınca kasa şifresi görünür.
    /// </summary>
    public static class CursorMinigame
    {
        class Block { public RectTransform Rt; public Vector2 Size; public float Speed; }
        enum Meddle { None, Drift, Jitter, Reverse, Heavy }

        static readonly Vector2 Start = new Vector2(0f, -360f);
        static readonly Vector2 Bounds = new Vector2(780f, 430f);

        /// <summary>Masaüstü görselindeki piksel (1672x941) → ekran koordinatı (görsel tam ekran 1920x1080).</summary>
        static Vector2 ArtPx(float px, float py) => new Vector2((px / 1672f - 0.5f) * 1920f, (0.5f - py / 941f) * 1080f);

        public static IEnumerator Run(StoryUI ui, StoryScreen screen, string safeCode)
        {
            var area = screen.Area;
            bool art = ui.desktopBackground != null;
            Vector2 filePos = art ? ArtPx(830, 195) : new Vector2(0f, 330f);

            if (art)
            {
                // Görseldeki imleci arka plan rengiyle kapat (ekranda iki imleç olmasın)
                StoryUI.Img(area, "HidePaintedCursor", new Color(0.096f, 0.19f, 0.447f), new Vector2(72, 108), ArtPx(892, 255));
            }
            else
            {
                var folderBox = StoryUI.Img(area, "File", new Color(1f, 0.85f, 0.35f), new Vector2(100, 76), filePos);
                StoryUI.Img(folderBox.transform, "Tab", new Color(0.95f, 0.75f, 0.25f), new Vector2(44, 14), new Vector2(-28, 44));
            }
            var folder = StoryUI.Img(area, "FileGlow", new Color(1f, 0.95f, 0.6f, 0f), new Vector2(150, 130), filePos);
            var fileLabel = ui.Txt(area, "GİZLİ.txt", 24, Color.white, new Vector2(200, 30), filePos + new Vector2(0, -75));
            fileLabel.outlineWidth = 0.25f; fileLabel.outlineColor = Color.black;
            var fileRect = new Rect(filePos - new Vector2(75, 70), new Vector2(150, 140));

            var warn = ui.Txt(area, "", 64, new Color(1f, 0.2f, 0.15f), new Vector2(1500, 100), new Vector2(0, 60));
            warn.fontStyle = FontStyles.Bold;
            warn.outlineWidth = 0.2f; warn.outlineColor = Color.black;
            var meddleText = ui.Txt(area, "", 32, new Color(1f, 0.7f, 0.65f), new Vector2(900, 40), new Vector2(0, -400));
            meddleText.outlineWidth = 0.2f; meddleText.outlineColor = Color.black;
            var redFlash = StoryUI.Img(screen.Inner, "RedFlash", new Color(1f, 0f, 0f, 0f), Vector2.zero, Vector2.zero);
            StoryUI.Stretch(redFlash.rectTransform);

            var cursor = StoryUI.Rect(area, "Cursor", new Vector2(4, 4), Start);
            var arrow = StoryUI.Img(cursor, "Arrow", Color.white, new Vector2(20, 32), Vector2.zero);
            arrow.rectTransform.pivot = new Vector2(0f, 1f);
            arrow.rectTransform.anchoredPosition = Vector2.zero;
            arrow.rectTransform.localRotation = Quaternion.Euler(0, 0, 22f);
            var outline = arrow.gameObject.AddComponent<Outline>();
            outline.effectColor = Color.black;
            outline.effectDistance = new Vector2(2, -2);

            Cursor.visible = false;
            Cursor.lockState = CursorLockMode.Locked;
            Vector2 pos = Start;
            bool won = false;

            // 1. aşama: dosyaya yaklaşınca uyarı
            while (true)
            {
                if (StoryInput.Skip) { won = true; break; }
                pos = Move(pos, StoryInput.MouseDelta / ui.ScaleFactor * StoryTuning.CursorSensitivity);
                cursor.anchoredPosition = pos;
                if ((pos - filePos).magnitude < 260f) break;
                yield return null;
            }
            if (!won)
            {
                StorySfx.Play("alarm");
                for (float t = 0; t < 1.6f; t += Time.deltaTime)
                {
                    bool on = ((int)(t / 0.15f)) % 2 == 0;
                    warn.text = on ? "SEN PATRONUM DEĞİLSİN!" : "";
                    redFlash.color = new Color(1f, 0f, 0f, on ? 0.25f : 0f);
                    pos = Vector2.Lerp(pos, Start, 1f - Mathf.Exp(-4f * Time.deltaTime));
                    cursor.anchoredPosition = pos;
                    yield return null;
                }
                warn.text = "";
                redFlash.color = Color.clear;
                pos = Start;
                cursor.anchoredPosition = pos;
                yield return ui.Say("Edmund", "O dosyaya ulaşmam lazım.");
                warn.fontSize = 30;
                warn.rectTransform.anchoredPosition = new Vector2(0, 200);
            }

            // 2. aşama: engeller ve el müdahalesi
            var blocks = new List<Block>();
            float spawnT = 0.3f, time = 0f, invuln = 0.8f, meddleT = 3.5f, meddleLeft = 0f, flashT = 0f;
            Meddle meddle = Meddle.None;
            Vector2 drift = Vector2.zero;

            while (!won)
            {
                float dt = Time.deltaTime;
                time += dt;
                if (StoryInput.Skip) { won = true; break; }

                meddleT -= dt;
                if (meddleT <= 0f && meddle == Meddle.None)
                {
                    meddle = (Meddle)Random.Range(1, 5);
                    meddleLeft = 1.6f;
                    drift = Random.insideUnitCircle.normalized * 300f;
                    drift.y = -Mathf.Abs(drift.y);
                    meddleText.text = meddle == Meddle.Drift ? "El imleci çekiyor!" :
                        meddle == Meddle.Jitter ? "El titriyor!" :
                        meddle == Meddle.Reverse ? "El yönleri ters çevirdi!" : "El imleci ağırlaştırdı!";
                    StorySfx.Play("deny", 0.5f);
                }
                if (meddle != Meddle.None && (meddleLeft -= dt) <= 0f)
                {
                    meddle = Meddle.None;
                    meddleText.text = "";
                    meddleT = Random.Range(3.5f, 6f);
                }

                Vector2 d = StoryInput.MouseDelta / ui.ScaleFactor * StoryTuning.CursorSensitivity;
                switch (meddle)
                {
                    case Meddle.Drift: d += drift * dt; break;
                    case Meddle.Jitter: d += Random.insideUnitCircle * 9f; break;
                    case Meddle.Reverse: d = -d; break;
                    case Meddle.Heavy: d *= 0.35f; break;
                }
                pos = Move(pos, d);
                cursor.anchoredPosition = pos;
                invuln -= dt;
                arrow.enabled = invuln <= 0f || ((int)(invuln / 0.08f)) % 2 == 0;

                if ((spawnT -= dt) <= 0f)
                {
                    float diff = Mathf.Clamp01(time / 40f);
                    spawnT = Mathf.Lerp(0.6f, 0.32f, diff) * Random.Range(0.8f, 1.2f);
                    var size = new Vector2(Random.Range(140f, 380f), Random.Range(36f, 56f));
                    var img = StoryUI.Img(area, "Block", new Color(0.85f, 0.15f, 0.15f), size, new Vector2(Random.Range(-720f, 720f), 500f));
                    ui.Txt(img.transform, "ERİŞİM YOK", 20, Color.white, size, Vector2.zero);
                    blocks.Add(new Block { Rt = img.rectTransform, Size = size, Speed = Random.Range(220f, 420f) * (1f + diff * 0.5f) });
                    cursor.SetAsLastSibling();
                }

                bool hit = false;
                for (int i = blocks.Count - 1; i >= 0; i--)
                {
                    var b = blocks[i];
                    b.Rt.anchoredPosition += Vector2.down * b.Speed * dt;
                    if (invuln <= 0f && new Rect(b.Rt.anchoredPosition - b.Size / 2f, b.Size).Contains(pos)) hit = true;
                    if (b.Rt.anchoredPosition.y < -520f) { Object.Destroy(b.Rt.gameObject); blocks.RemoveAt(i); }
                }
                if (hit)
                {
                    StorySfx.Play("error");
                    pos = Start;
                    invuln = 1f;
                    flashT = 0.25f;
                }
                flashT = Mathf.Max(0f, flashT - dt);
                redFlash.color = new Color(1f, 0f, 0f, flashT);
                warn.text = ((int)(time / 0.5f)) % 2 == 0 ? "ERİŞİM ENGELLENDİ" : "";

                bool over = fileRect.Contains(pos);
                if (over && StoryInput.Click) won = true;
                folder.color = new Color(1f, 0.95f, 0.6f, over ? 0.35f : 0f);
                yield return null;
            }

            foreach (var b in blocks) if (b.Rt != null) Object.Destroy(b.Rt.gameObject);
            warn.text = "";
            meddleText.text = "";
            redFlash.color = Color.clear;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            cursor.gameObject.SetActive(false);

            StorySfx.Play("win");
            var win = ui.Window(area, "Notepad", new Vector2(780, 440), new Vector2(0, 20));
            ui.Txt(win.transform, "GİZLİ.txt", 28, StoryUI.Cream, new Vector2(400, 50), new Vector2(30, 220 - 35)).fontStyle = FontStyles.Bold;
            ui.Txt(win.transform, "Kasa şifresi:\n\n" + string.Join(" ", safeCode.ToCharArray()), 56, StoryUI.Ink, new Vector2(700, 300), new Vector2(0, -30));
            yield return new WaitForSeconds(0.4f);
            yield return ui.Say("Edmund", "Kasa şifresi: " + safeCode + ". Bunu unutmamalıyım.");
        }

        static Vector2 Move(Vector2 pos, Vector2 d)
        {
            pos += d;
            pos.x = Mathf.Clamp(pos.x, -Bounds.x, Bounds.x);
            pos.y = Mathf.Clamp(pos.y, -Bounds.y, Bounds.y);
            return pos;
        }
    }
}
