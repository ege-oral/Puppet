using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Kukla
{
    /// <summary>
    /// Minigame 3: Kaçak imleç (fare).
    /// Sahte bir imleç fareyle oynar. Önce "Sen patronum değilsin!" uyarısı, sonra yukarıdan engeller düşer.
    /// Engele çarpan imleç ekranın altına döner. El ara ara imleci çeker, titretir ya da ters çevirir.
    /// Dosyaya ulaşıp tıklayınca kasa şifresi görünür.
    /// </summary>
    public static class CursorGame
    {
        class Block { public RectTransform Rt; public Vector2 Size; public float Speed; }

        enum Meddle { None, Drift, Jitter, Reverse, Heavy }

        static readonly Vector2 Start = new Vector2(0f, -360f);
        static readonly Vector2 Bounds = new Vector2(780f, 430f);

        public static IEnumerator Run(Game g, UiScreen screen, string safeCode)
        {
            var area = screen.Area;
            var ui = g.Ui;

            // Masaüstü. Görsel varsa klasör ve görev çubuğu zaten çizili: tıklama alanı çizili klasöre hizalanır.
            bool art = KuklaArt.I.mgDesktop != null;
            Vector2 FilePos = art ? new Vector2(-6f, 263f) : new Vector2(0f, 330f);
            Image folder;
            Color folderIdle, folderHover;
            if (art)
            {
                // Görseldeki imleci arka plan rengiyle kapat (ekranda iki imleç olmasın)
                UiKit.Img(area, "HidePaintedCursor", new Color(0.096f, 0.19f, 0.447f), new Vector2(62, 92), new Vector2(54, 206));
                folderIdle = new Color(1f, 0.95f, 0.6f, 0f);
                folderHover = new Color(1f, 0.95f, 0.6f, 0.35f);
                folder = UiKit.Img(area, "FileGlow", folderIdle, new Vector2(140, 120), FilePos);
            }
            else
            {
                var taskbar = UiKit.Img(screen.Inner, "Taskbar", new Color(0.12f, 0.12f, 0.16f, 0.95f), new Vector2(0, 46), Vector2.zero);
                taskbar.rectTransform.anchorMin = new Vector2(0, 0);
                taskbar.rectTransform.anchorMax = new Vector2(1, 0);
                taskbar.rectTransform.pivot = new Vector2(0.5f, 0f);
                taskbar.rectTransform.anchoredPosition = Vector2.zero;
                UiKit.Txt(taskbar.transform, "  BAŞLAT", 22, Color.white, new Vector2(200, 46), new Vector2(-820, 0), TextAnchor.MiddleLeft);
                folderIdle = new Color(1f, 0.85f, 0.35f);
                folderHover = new Color(1f, 0.95f, 0.6f);
                folder = UiKit.Img(area, "File", folderIdle, new Vector2(100, 76), FilePos);
                UiKit.Img(folder.transform, "Tab", new Color(0.95f, 0.75f, 0.25f), new Vector2(44, 14), new Vector2(-28, 44));
            }
            UiKit.Txt(area, "Kullanıcı: YÖNETİCİ", 22, new Color(1, 1, 1, 0.6f), new Vector2(400, 30), new Vector2(-560, 410), TextAnchor.MiddleLeft);
            var fileLabel = UiKit.Txt(area, "GİZLİ.txt", 24, Color.white, new Vector2(200, 30), FilePos + new Vector2(0, -68));
            UiKit.Outline(fileLabel, Color.black, 2f);
            var fileRect = new Rect(FilePos - new Vector2(70, 70), new Vector2(140, 140));

            var warn = UiKit.Txt(area, "", 64, new Color(1f, 0.15f, 0.15f), new Vector2(1500, 100), new Vector2(0, 60));
            warn.fontStyle = FontStyle.Bold;
            UiKit.Outline(warn, Color.black, 3f);
            var meddleText = UiKit.Txt(area, "", 30, new Color(1f, 0.6f, 0.6f), new Vector2(900, 40), new Vector2(0, -420));
            var redFlash = UiKit.Img(screen.Inner, "RedFlash", new Color(1f, 0f, 0f, 0f), Vector2.zero, Vector2.zero);
            UiKit.Stretch(redFlash.rectTransform);

            // İmleç (ucu = konum)
            var cursor = UiKit.Rect(area, "Cursor", new Vector2(4, 4), Start);
            var arrow = UiKit.Img(cursor, "Arrow", Color.white, new Vector2(18, 30), new Vector2(9, -15));
            arrow.rectTransform.pivot = new Vector2(0f, 1f);
            arrow.rectTransform.anchoredPosition = Vector2.zero;
            arrow.rectTransform.localRotation = Quaternion.Euler(0, 0, 22f);
            UiKit.Outline(arrow, Color.black, 2f);

            Cursor.visible = false;
            Cursor.lockState = CursorLockMode.Locked;

            Vector2 pos = Start;
            bool won = false;

            // 1. aşama: dosyaya yaklaşınca uyarı
            while (true)
            {
                if (Inputs.Skip) { won = true; break; }
                pos = Move(pos, Inputs.MouseDelta / ui.ScaleFactor * Tuning.CursorSensitivity);
                cursor.anchoredPosition = pos;
                if ((pos - FilePos).magnitude < 260f) break;
                yield return null;
            }

            if (!won)
            {
                Sfx.Play("alarm");
                for (float t = 0; t < 1.6f; t += Time.deltaTime)
                {
                    warn.text = ((int)(t / 0.15f)) % 2 == 0 ? "SEN PATRONUM DEĞİLSİN!" : "";
                    redFlash.color = new Color(1f, 0f, 0f, ((int)(t / 0.15f)) % 2 == 0 ? 0.25f : 0f);
                    pos = Vector2.Lerp(pos, Start, 1f - Mathf.Exp(-4f * Time.deltaTime));
                    cursor.anchoredPosition = pos;
                    yield return null;
                }
                warn.text = "";
                redFlash.color = Color.clear;
                pos = Start;
                cursor.anchoredPosition = pos;
                yield return ui.Say("Sen", "O dosyaya ulaşmam lazım.");
                warn.fontSize = 30;
                warn.rectTransform.anchoredPosition = new Vector2(0, 240);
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
                if (Inputs.Skip) { won = true; break; }

                // El müdahalesi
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
                    Sfx.Play("deny", 0.5f);
                }
                if (meddle != Meddle.None)
                {
                    meddleLeft -= dt;
                    if (meddleLeft <= 0f)
                    {
                        meddle = Meddle.None;
                        meddleText.text = "";
                        meddleT = Random.Range(3.5f, 6f);
                    }
                }

                Vector2 d = Inputs.MouseDelta / ui.ScaleFactor * Tuning.CursorSensitivity;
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

                // Engelleri doğur
                spawnT -= dt;
                if (spawnT <= 0f)
                {
                    float diff = Mathf.Clamp01(time / 40f);
                    spawnT = Mathf.Lerp(0.6f, 0.32f, diff) * Random.Range(0.8f, 1.2f);
                    var size = new Vector2(Random.Range(140f, 380f), Random.Range(36f, 56f));
                    var img = UiKit.Img(area, "Block", new Color(0.85f, 0.15f, 0.15f), size, new Vector2(Random.Range(-720f, 720f), 500f));
                    UiKit.Outline(img, new Color(0.3f, 0f, 0f), 3f);
                    UiKit.Txt(img.transform, "ERİŞİM YOK", 20, Color.white, size, Vector2.zero);
                    blocks.Add(new Block { Rt = img.rectTransform, Size = size, Speed = Random.Range(220f, 420f) * (1f + diff * 0.5f) });
                    cursor.SetAsLastSibling();
                }

                // Engeller
                bool hit = false;
                for (int i = blocks.Count - 1; i >= 0; i--)
                {
                    var b = blocks[i];
                    b.Rt.anchoredPosition += Vector2.down * b.Speed * dt;
                    var r = new Rect(b.Rt.anchoredPosition - b.Size / 2f, b.Size);
                    if (invuln <= 0f && r.Contains(pos)) hit = true;
                    if (b.Rt.anchoredPosition.y < -520f)
                    {
                        Object.Destroy(b.Rt.gameObject);
                        blocks.RemoveAt(i);
                    }
                }
                if (hit)
                {
                    Sfx.Play("error");
                    pos = Start;
                    invuln = 1f;
                    flashT = 0.25f;
                    g.Player.Jerk();
                }
                flashT = Mathf.Max(0f, flashT - dt);
                redFlash.color = new Color(1f, 0f, 0f, flashT);
                warn.text = ((int)(time / 0.5f)) % 2 == 0 ? "ERİŞİM ENGELLENDİ" : "";

                if (fileRect.Contains(pos) && Inputs.Click) won = true;
                folder.color = fileRect.Contains(pos) ? folderHover : folderIdle;
                yield return null;
            }

            foreach (var b in blocks) if (b.Rt != null) Object.Destroy(b.Rt.gameObject);
            warn.text = "";
            meddleText.text = "";
            redFlash.color = Color.clear;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            cursor.gameObject.SetActive(false);

            // Dosya açılır
            Sfx.Play("win");
            var win = UiKit.Img(area, "Notepad", new Color(0.95f, 0.95f, 0.95f), new Vector2(760, 420), new Vector2(0, 20));
            UiKit.Outline(win, Color.black, 2f);
            var titleBar = UiKit.Img(win.transform, "TitleBar", new Color(0.2f, 0.35f, 0.65f), new Vector2(760, 44), new Vector2(0, 188));
            UiKit.Txt(titleBar.transform, "  GİZLİ.txt", 24, Color.white, new Vector2(740, 44), Vector2.zero, TextAnchor.MiddleLeft);
            UiKit.Txt(win.transform, "Kasa şifresi:\n\n" + string.Join(" ", safeCode.ToCharArray()), 54, Color.black, new Vector2(700, 300), new Vector2(0, -20), TextAnchor.MiddleCenter, UiKit.Mono);
            yield return new WaitForSeconds(0.4f);
            yield return ui.Say("Sen", "Kasa şifresi: " + safeCode + ". Bunu unutmamalıyım.");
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
