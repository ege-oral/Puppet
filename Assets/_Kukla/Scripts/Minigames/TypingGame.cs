using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Kukla
{
    /// <summary>
    /// Minigame 1: Klavye koruma (tüm klavye).
    /// Kelimeyi doğru yaz, harfler klavyeye saldıran canavarlara fırlasın. Yanlış tuş = kelimeyi baştan yaz.
    /// Canavar bir tuşa ulaşırsa o tuş "yenmiş" görünür (sadece görsel ceza).
    /// </summary>
    public static class TypingGame
    {
        static readonly string[] Words =
        {
            "ip", "kaç", "uyan", "hayat", "kukla", "rutin", "mesai", "özgür", "patron", "kontrol", "pazartesi", "bağımsızlık",
        };

        static readonly string[] Rows = { "qwertyuıopğü", "asdfghjklşi", "zxcvbnmöç" };

        static readonly Color Fg = new Color(0.45f, 1f, 0.55f);
        static readonly Color Dim = new Color(0.2f, 0.5f, 0.28f);
        static readonly Color KeyCol = new Color(0.07f, 0.16f, 0.1f);
        static readonly Color EatenCol = new Color(0.03f, 0.03f, 0.03f);

        class KeyView { public char C; public Image Img; public Text Label; public bool Eaten; public float Flash; public Vector2 Pos; }
        class Monster { public RectTransform Rt; public KeyView Target; public float Speed; public bool Dead; public bool Claimed; public float Wob; }
        class Shot { public RectTransform Rt; public Monster Target; public Vector2 Vel; public float Life; }
        class Pop { public RectTransform Rt; public float T; }

        public static IEnumerator Run(UiScreen screen)
        {
            var area = screen.Area;
            var mono = UiKit.Mono;

            UiKit.Txt(area, "> KLAVYEYİ KORU: kelimeyi yaz, harfler canavarlara saldırsın", 26, Dim, new Vector2(1500, 40), new Vector2(0, 420), TextAnchor.MiddleCenter, mono);
            var wordText = UiKit.Txt(area, "", 92, Color.white, new Vector2(1400, 130), new Vector2(0, 300), TextAnchor.MiddleCenter, mono);
            var status = UiKit.Txt(area, "", 30, new Color(1f, 0.35f, 0.3f), new Vector2(1000, 40), new Vector2(0, 210), TextAnchor.MiddleCenter, mono);
            var info = UiKit.Txt(area, "", 28, Fg, new Vector2(500, 40), new Vector2(-540, 380), TextAnchor.MiddleLeft, mono);
            var timer = UiKit.Txt(area, "", 28, Fg, new Vector2(500, 40), new Vector2(540, 380), TextAnchor.MiddleRight, mono);

            // Ekrandaki klavye
            var keys = new Dictionary<char, KeyView>();
            var keyList = new List<KeyView>();
            const float kw = 92f, kh = 82f, gap = 10f;
            float[] rowOffset = { 0f, 24f, 70f };
            for (int r = 0; r < Rows.Length; r++)
            {
                float startX = -(12 * (kw + gap)) / 2f + kw / 2f + rowOffset[r];
                for (int i = 0; i < Rows[r].Length; i++)
                {
                    char c = Rows[r][i];
                    var pos = new Vector2(startX + i * (kw + gap), -60f - r * (kh + gap));
                    var img = UiKit.Img(area, "Key_" + c, KeyCol, new Vector2(kw, kh), pos);
                    UiKit.Outline(img, Dim, 2f);
                    var label = UiKit.Txt(img.transform, Inputs.UpperTr(c).ToString(), 36, Fg, new Vector2(kw, kh), Vector2.zero, TextAnchor.MiddleCenter, mono);
                    var kv = new KeyView { C = c, Img = img, Label = label, Pos = pos };
                    keys[c] = kv;
                    keyList.Add(kv);
                }
            }

            var monsters = new List<Monster>();
            var shots = new List<Shot>();
            var pops = new List<Pop>();

            float time = 0f, spawnT = 2f, statusT = 0f;
            int wordIdx = 0, progress = 0, eatenCount = 0;
            Inputs.ClearText();

            while (true)
            {
                float dt = Time.deltaTime;
                time += dt;
                if (Inputs.Skip) break;
                if (wordIdx >= Tuning.TypingWords || time >= Tuning.TypingSeconds) break;

                string word = Words[wordIdx % Words.Length];

                // Girdi
                while (Inputs.TryTake(out char ch))
                {
                    if (!char.IsLetter(ch)) continue;
                    char lower = Inputs.LowerTr(ch);
                    if (keys.TryGetValue(lower, out var pressed)) pressed.Flash = 0.15f;
                    else if (keys.TryGetValue(Inputs.Fold(ch), out pressed)) pressed.Flash = 0.15f;

                    if (Inputs.Fold(ch) == Inputs.Fold(word[progress]))
                    {
                        progress++;
                        Sfx.Play("key");
                        if (progress >= word.Length)
                        {
                            Fire(area, word, monsters, shots, mono);
                            Sfx.Play("pop");
                            wordIdx++;
                            progress = 0;
                            Inputs.ClearText();
                            break;
                        }
                    }
                    else
                    {
                        progress = 0;
                        status.text = "Yanlış tuş! Baştan yaz.";
                        statusT = 1.2f;
                        Sfx.Play("error");
                        if (Game.I != null) Game.I.Ui.StartCoroutine(Game.I.Ui.Shake(wordText.rectTransform, 0.3f, 12f));
                    }
                }

                // Kelime gösterimi
                word = Words[wordIdx % Words.Length];
                string done = word.Substring(0, Mathf.Min(progress, word.Length));
                string rest = word.Substring(Mathf.Min(progress, word.Length));
                wordText.text = "<color=#" + UiKit.Hex(Fg) + ">" + done + "</color>" + rest;
                info.text = "KELİME " + Mathf.Min(wordIdx + 1, Tuning.TypingWords) + "/" + Tuning.TypingWords;
                float left = Mathf.Max(0f, Tuning.TypingSeconds - time);
                timer.text = ((int)left / 60) + ":" + ((int)left % 60).ToString("00");
                if (statusT > 0f) { statusT -= dt; if (statusT <= 0f) status.text = ""; }

                // Tuş renkleri: sıradaki harfin tuşu hafif parlar
                char next = progress < word.Length ? word[progress] : '\0';
                foreach (var k in keyList)
                {
                    k.Flash = Mathf.Max(0f, k.Flash - dt);
                    Color baseC = k.Eaten ? EatenCol : KeyCol;
                    if (!k.Eaten && k.C == next) baseC = Color.Lerp(KeyCol, Fg, 0.25f + Mathf.Sin(time * 8f) * 0.08f);
                    if (k.Flash > 0f) baseC = Color.Lerp(baseC, Fg, k.Flash / 0.15f);
                    k.Img.color = baseC;
                }

                // Canavar doğur
                spawnT -= dt;
                if (spawnT <= 0f)
                {
                    float prog = time / Tuning.TypingSeconds;
                    spawnT = Mathf.Lerp(2.4f, 0.9f, prog) * Random.Range(0.8f, 1.2f);
                    monsters.Add(SpawnMonster(area, keyList, prog));
                }

                // Canavarlar
                for (int i = monsters.Count - 1; i >= 0; i--)
                {
                    var m = monsters[i];
                    if (m.Dead) { monsters.RemoveAt(i); continue; }
                    m.Wob += dt * 10f;
                    Vector2 to = m.Target.Pos - m.Rt.anchoredPosition;
                    if (to.magnitude < 30f)
                    {
                        if (!m.Target.Eaten) { m.Target.Eaten = true; eatenCount++; AddBite(m.Target); }
                        Sfx.Play("crunch");
                        status.text = "Bir tuş yenildi!";
                        statusT = 1f;
                        pops.Add(new Pop { Rt = m.Rt, T = 0f });
                        m.Dead = true;
                        monsters.RemoveAt(i);
                        continue;
                    }
                    m.Rt.anchoredPosition += to.normalized * m.Speed * dt;
                    float s = 1f + Mathf.Sin(m.Wob) * 0.1f;
                    m.Rt.localScale = new Vector3(s, 2f - s, 1f);
                }

                // Harf mermileri
                for (int i = shots.Count - 1; i >= 0; i--)
                {
                    var sh = shots[i];
                    sh.Life += dt;
                    if (sh.Target != null && !sh.Target.Dead)
                    {
                        Vector2 to = sh.Target.Rt.anchoredPosition - sh.Rt.anchoredPosition;
                        if (to.magnitude < 34f)
                        {
                            sh.Target.Dead = true;
                            pops.Add(new Pop { Rt = sh.Target.Rt, T = 0f });
                            Sfx.Play("pop", 0.6f);
                            Object.Destroy(sh.Rt.gameObject);
                            shots.RemoveAt(i);
                            continue;
                        }
                        sh.Vel = Vector2.Lerp(sh.Vel, to.normalized * 1500f, 1f - Mathf.Exp(-8f * dt));
                    }
                    else sh.Vel += Vector2.up * 1200f * dt;
                    sh.Rt.anchoredPosition += sh.Vel * dt;
                    sh.Rt.localRotation = Quaternion.Euler(0, 0, sh.Life * 540f);
                    if (sh.Life > 2.5f || sh.Rt.anchoredPosition.y > 520f)
                    {
                        Object.Destroy(sh.Rt.gameObject);
                        shots.RemoveAt(i);
                    }
                }

                // Patlama efekti
                for (int i = pops.Count - 1; i >= 0; i--)
                {
                    var p = pops[i];
                    p.T += dt;
                    if (p.Rt == null) { pops.RemoveAt(i); continue; }
                    p.Rt.localScale = Vector3.one * (1f + p.T * 5f);
                    foreach (var g in p.Rt.GetComponentsInChildren<Graphic>())
                    {
                        var c = g.color;
                        c.a = Mathf.Clamp01(1f - p.T / 0.25f);
                        g.color = c;
                    }
                    if (p.T > 0.25f) { Object.Destroy(p.Rt.gameObject); pops.RemoveAt(i); }
                }

                yield return null;
            }

            // Bitiş: kalan canavarları temizle
            foreach (var m in monsters) if (m.Rt != null) Object.Destroy(m.Rt.gameObject);
            foreach (var sh in shots) if (sh.Rt != null) Object.Destroy(sh.Rt.gameObject);
            foreach (var p in pops) if (p.Rt != null) Object.Destroy(p.Rt.gameObject);
            Sfx.Play("win");
            wordText.text = "<color=#" + UiKit.Hex(Fg) + ">KLAVYE KORUNDU</color>";
            status.text = eatenCount > 0 ? eatenCount + " tuş yenildi ama hâlâ yazabiliyorsun." : "";
            yield return new WaitForSeconds(1.2f);
        }

        static Monster SpawnMonster(RectTransform area, List<KeyView> keys, float prog)
        {
            Vector2 pos;
            int side = Random.Range(0, 3);
            if (side == 0) pos = new Vector2(Random.Range(-760f, 760f), 470f);
            else pos = new Vector2(side == 1 ? -830f : 830f, Random.Range(-50f, 380f));

            var free = keys.FindAll(k => !k.Eaten);
            var target = free.Count > 0 ? free[Random.Range(0, free.Count)] : keys[Random.Range(0, keys.Count)];

            var body = UiKit.Img(area, "Monster", new Color(0.75f, 0.15f, 0.45f), new Vector2(60, 56), pos);
            UiKit.Outline(body, new Color(0.2f, 0f, 0.1f), 3f);
            UiKit.Img(body.transform, "EyeL", Color.white, new Vector2(16, 16), new Vector2(-12, 8));
            UiKit.Img(body.transform, "EyeR", Color.white, new Vector2(16, 16), new Vector2(12, 8));
            UiKit.Img(body.transform, "PupilL", Color.black, new Vector2(7, 7), new Vector2(-10, 5));
            UiKit.Img(body.transform, "PupilR", Color.black, new Vector2(7, 7), new Vector2(14, 5));
            UiKit.Img(body.transform, "Mouth", new Color(0.2f, 0f, 0.05f), new Vector2(30, 8), new Vector2(0, -14));
            return new Monster { Rt = body.rectTransform, Target = target, Speed = Mathf.Lerp(70f, 135f, prog) * Random.Range(0.85f, 1.15f), Wob = Random.value * 6f };
        }

        static void AddBite(KeyView k)
        {
            k.Label.color = new Color(0.2f, 0.35f, 0.25f);
            var bite = UiKit.Img(k.Img.transform, "Bite", new Color(0.02f, 0.07f, 0.04f), new Vector2(40, 40), new Vector2(32, 28));
            bite.rectTransform.localRotation = Quaternion.Euler(0, 0, 45f);
            UiKit.Img(k.Img.transform, "Crack", new Color(0f, 0f, 0f, 0.7f), new Vector2(4, 60), new Vector2(-10, -4)).rectTransform.localRotation = Quaternion.Euler(0, 0, 25f);
        }

        static void Fire(RectTransform area, string word, List<Monster> monsters, List<Shot> shots, Font mono)
        {
            float startX = -(word.Length - 1) * 28f;
            for (int i = 0; i < word.Length; i++)
            {
                var from = new Vector2(startX + i * 56f, 300f);
                Monster best = null;
                float bestD = float.MaxValue;
                foreach (var m in monsters)
                {
                    if (m.Dead || m.Claimed) continue;
                    float d = (m.Rt.anchoredPosition - from).sqrMagnitude;
                    if (d < bestD) { bestD = d; best = m; }
                }
                if (best != null) best.Claimed = true;
                var t = UiKit.Txt(area, Inputs.UpperTr(word[i]).ToString(), 54, Fg, new Vector2(70, 70), from, TextAnchor.MiddleCenter, mono);
                UiKit.Outline(t, Color.black, 2f);
                shots.Add(new Shot
                {
                    Rt = t.rectTransform,
                    Target = best,
                    Vel = new Vector2(Random.Range(-300f, 300f), 500f),
                });
            }
        }
    }
}
