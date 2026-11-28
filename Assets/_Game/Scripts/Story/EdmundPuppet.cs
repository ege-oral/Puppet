using System.Collections;
using UnityEngine;

namespace PuppetGame.Story
{
    /// <summary>
    /// Hikâyedeki Edmund: Ege'nin parçalı çizimleri, Efe'nin PuppetRig eklem ölçüleriyle Awake'te birleştirilir.
    /// Tepesinde dev el ve 5 ip (2 kol, kafa, 2 diz). İp kesilince ilgili uzuv sarkar ve ip yukarı çekilir.
    /// Kök nesne ayakların altındadır.
    /// </summary>
    public class EdmundPuppet : MonoBehaviour
    {
        [System.Serializable]
        public class Art
        {
            public Sprite torso, armLeft, armRight, legLeft, legRight;
            public Sprite faceSad, faceHappy, faceSurprised, faceWorried, faceDizzy, faceAmazed;
            public Sprite hand, rope;
            [Tooltip("Sandalyede oturan Edmund (1024x1536, Edmund_Full ile aynı tuval). Yoksa bacaklar kısalır.")]
            public Sprite sitting;
            public Sprite shadow;
            [Tooltip("El çiziminin kol şeridi; kol ekranın tepesine kadar bununla uzatılır.")]
            public Sprite sleeve;
        }

        public Art art = new Art();
        [Tooltip("Halkalar başın kaç birim üstünde dursun.")]
        public float handHeightAboveHead = 1.4f;
        public Color ropeColor = new Color(0.95f, 0.88f, 0.75f);

        public Transform Body { get; private set; }
        public Transform Hand { get; private set; }

        public bool Walking, Sitting, HandFollows = true, StringsVisible = true;
        public float WalkAnimSpeed = 1f, HeadLook, HandShake;

        // Edmund ölçüleri: Efe'nin PuppetRig'i ile aynı (gövde parçaları 335 px = 1 birim)
        const float Ppu = 335f, HipY = 1.5f, HeadWidth = 1.55f;
        static readonly Vector2 JArmL = new Vector2(0.601f, 0.091f), JArmR = new Vector2(0.393f, 0.091f);
        static readonly Vector2 JLegL = new Vector2(0.554f, 0.064f), JLegR = new Vector2(0.471f, 0.064f);
        static readonly Vector2 JNeck = new Vector2(0.52f, 0.952f);
        // Dev el çizimindeki halkalar (x soldan, y üstten, 0-1)
        static readonly Vector2 RingL = new Vector2(0.109f, 0.773f), RingR = new Vector2(0.886f, 0.775f), RingB = new Vector2(0.494f, 0.95f);
        const float LyingScale = 0.85f;
        // Karakter tuvali: 1536 px = 4.11 birim (Edmund_Full'da Edmund 1457 px ≈ 3.9 birim)
        const float CanvasUnits = 1536f * 3.9f / 1457f;
        // Oturan çizimde iplerin bağlandığı yerler (x soldan, y üstten): sol bilek, sağ bilek, kafa, sol diz, sağ diz
        static readonly Vector2[] SitPoints =
        {
            new Vector2(0.42f, 0.628f), new Vector2(0.586f, 0.628f), new Vector2(0.5f, 0.13f), new Vector2(0.43f, 0.70f), new Vector2(0.576f, 0.70f),
        };
        const float SitFeet = 34f / 1536f;   // sandalye ayaklarının alt kenarı

        Transform neck, armL, armR, legL, legR, handRoot, stringsRoot, sitRoot;
        readonly Transform[] tips = new Transform[5];   // 0 sol el, 1 sağ el, 2 kafa, 3 sol diz, 4 sağ diz
        readonly Transform[] sitTips = new Transform[5];
        SpriteRenderer shadow;
        bool visible = true;
        bool SitArt => sitRoot != null && Sitting;
        readonly Transform[] rings = new Transform[5];
        readonly SpriteRenderer[] ropes = new SpriteRenderer[5];
        float ropeScale;
        SpriteRenderer face;
        readonly bool[] cut = new bool[3];
        readonly float[] snap = new float[5];
        float walkPhase, sitT, jerk, spread = 20f, spreadVel, headTilt, headVel, sitDrop = 0.7f, halfWidth = 0.42f, headTop = 3.9f;
        Vector3 handPos, handKick, handOffset;
        bool built;
        float baseScale = 1f;

        /// <summary>Mekâna göre ölçek (derin odalarda küçük). El ve ipler de ölçeklenir.</summary>
        public void SetBaseScale(float s)
        {
            baseScale = s;
            transform.localScale = Vector3.one * s;
            if (handRoot != null) handRoot.localScale = Vector3.one * s;
        }

        public float WalkDir { get; private set; } = 1f;
        public bool IsCut(StringGroup g) => cut[(int)g];
        static int GroupOf(int line) => line < 2 ? 0 : line == 2 ? 1 : 2;

        void Awake() => Build();

        void OnDestroy()
        {
            if (handRoot != null) Destroy(handRoot.gameObject);
            if (stringsRoot != null) Destroy(stringsRoot.gameObject);
        }

        // ---------------------------------------------------------------- Kurulum

        void Build()
        {
            if (built || art.torso == null) return;
            built = true;
            Body = NewChild(transform, "Body", Vector3.zero);

            float torsoH = art.torso.rect.height / Ppu;
            float torsoTop = HipY + torsoH;
            AddSprite(NewChild(Body, "Torso", new Vector3(0f, HipY + torsoH * 0.5f, 0f)), art.torso, 12, Vector2.one * 0.5f, Ppu);

            neck = NewChild(Body, "Neck", new Vector3(0f, torsoTop - 0.12f, 0f));
            face = AddSprite(neck, art.faceSad, 11, JNeck, art.faceSad.rect.width / HeadWidth).GetComponent<SpriteRenderer>();
            tips[2] = NewChild(neck, "TipHead", new Vector3(0f, HeadWidth * 0.8f, 0f));
            headTop = torsoTop - 0.12f + HeadWidth * 0.85f;

            var sprites = new[] { art.armLeft, art.armRight, art.legLeft, art.legRight };
            var joints = new[] { JArmL, JArmR, JLegL, JLegR };
            var names = new[] { "ArmL", "ArmR", "LegL", "LegR" };
            var pivots = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                bool isArm = i < 2;
                float side = i % 2 == 0 ? -1f : 1f;
                var pos = isArm ? new Vector3(0.3f * side, torsoTop - 0.17f, 0f) : new Vector3(0.19f * side, HipY + 0.12f, 0f);
                pivots[i] = NewChild(Body, names[i], pos);
                AddSprite(pivots[i], sprites[i], isArm ? 13 : 10, joints[i], Ppu);
                float length = sprites[i].rect.height * (1f - joints[i].y) / Ppu;
                tips[isArm ? i : i + 1] = NewChild(pivots[i], isArm ? "Hand" : "Knee",
                    new Vector3(0f, isArm ? -length * 0.86f : -length * 0.48f, 0f));
                if (i == 2) sitDrop = length * 0.5f;
            }
            armL = pivots[0]; armR = pivots[1]; legL = pivots[2]; legR = pivots[3];
            halfWidth = art.torso.rect.width / Ppu * 0.5f;

            if (art.sitting != null)
            {
                // Oturan çizim: kök noktası sandalye ayaklarının altında
                sitRoot = NewChild(transform, "Sitting", Vector3.zero);
                var s = art.sitting;
                float h = CanvasUnits, w = h * s.rect.width / s.rect.height;
                var sr = new GameObject(s.name).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(sitRoot, false);
                sr.sprite = s;
                sr.sortingOrder = 12;
                float scale = h / (s.rect.height / s.pixelsPerUnit);
                sr.transform.localScale = Vector3.one * scale;
                var anchorPx = new Vector2(0.5f * s.rect.width, SitFeet * s.rect.height);
                sr.transform.localPosition = (Vector3)((s.pivot - anchorPx) / s.pixelsPerUnit * scale);
                for (int i = 0; i < 5; i++)
                    sitTips[i] = NewChild(sitRoot, "Tip" + i, new Vector3((SitPoints[i].x - 0.5f) * w, (1f - SitPoints[i].y - SitFeet) * h, 0f));
                sitRoot.gameObject.SetActive(false);
            }
            if (art.shadow != null)
            {
                shadow = new GameObject("Shadow").AddComponent<SpriteRenderer>();
                shadow.transform.SetParent(transform, false);
                shadow.sprite = art.shadow;
                shadow.sortingOrder = -50;
                float sw = art.shadow.rect.width / art.shadow.pixelsPerUnit;
                shadow.transform.localScale = Vector3.one * (1.7f / sw);
            }

            BuildHand();
            SnapHand();
        }

        void BuildHand()
        {
            handRoot = new GameObject(name + " Hand").transform;
            handRoot.SetParent(transform.parent, false);
            Hand = handRoot;

            float w = 2.7f / 0.96f, h = 3f;
            if (art.hand != null)
            {
                float ppu = art.hand.rect.width * 0.96f / 2.7f; // kontrol çubuğu ~2.7 birim
                w = art.hand.rect.width / ppu;
                h = art.hand.rect.height / ppu;
                var sr = AddSprite(handRoot, art.hand, 16, Vector2.one * 0.5f, ppu).GetComponent<SpriteRenderer>();
                sr.name = "GiantHand";
                // Kol çizimin üstünde kesik bitiyor: ekranın tepesine kadar uzat
                AddSleeve(handRoot, art.sleeve, new Vector3(((0.449f + 0.827f) * 0.5f - 0.5f) * w, h * 0.5f - 0.02f, 0f), 0.378f * w, 16);
            }
            Vector3 P(Vector2 n) => new Vector3((n.x - 0.5f) * w, (0.5f - n.y) * h, 0f);
            rings[0] = NewChild(handRoot, "RingL", P(RingL));
            rings[1] = NewChild(handRoot, "RingR", P(RingR));
            rings[2] = NewChild(handRoot, "RingB", P(RingB));
            rings[3] = NewChild(handRoot, "RingB_L", P(RingB) + new Vector3(-0.06f, 0f, 0f));
            rings[4] = NewChild(handRoot, "RingB_R", P(RingB) + new Vector3(0.06f, 0f, 0f));
            handOffset = new Vector3(0f, headTop + handHeightAboveHead - P(RingL).y, 0f);

            stringsRoot = new GameObject(name + " Strings").transform;
            stringsRoot.SetParent(transform.parent, false);
            for (int i = 0; i < 5; i++)
            {
                var sr = new GameObject("String" + i).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(stringsRoot, false);
                sr.sortingOrder = 14;
                sr.color = ropeColor;
                if (art.rope != null)
                {
                    sr.sprite = art.rope;
                    sr.drawMode = SpriteDrawMode.Tiled;
                    sr.tileMode = SpriteTileMode.Continuous;
                    float natural = art.rope.rect.width / art.rope.pixelsPerUnit;
                    ropeScale = (i == 2 ? 0.075f : 0.065f) / natural;
                    sr.transform.localScale = Vector3.one * ropeScale;
                    sr.size = new Vector2(natural, 1f);
                }
                else
                {
                    sr.sprite = WhiteSprite;
                    ropeScale = 1f;
                    sr.transform.localScale = new Vector3(0.03f, 1f, 1f);
                }
                ropes[i] = sr;
            }
        }

        /// <summary>Kolu, el çiziminin üst kenarından yukarı doğru dokulu şeritle uzatır (yoksa düz renk).</summary>
        public static void AddSleeve(Transform parent, Sprite sleeve, Vector3 bottomCenter, float width, int order, float length = 9f)
        {
            var sr = new GameObject("SleeveUp").AddComponent<SpriteRenderer>();
            sr.transform.SetParent(parent, false);
            sr.sortingOrder = order;
            if (sleeve != null)
            {
                sr.sprite = sleeve;
                sr.drawMode = SpriteDrawMode.Tiled;
                sr.tileMode = SpriteTileMode.Continuous;
                float natW = sleeve.rect.width / sleeve.pixelsPerUnit;
                float scale = width / natW;
                sr.transform.localScale = Vector3.one * scale;
                sr.size = new Vector2(natW, length / scale);
                sr.transform.localPosition = bottomCenter + Vector3.up * length * 0.5f;
            }
            else
            {
                sr.sprite = WhiteSprite;
                sr.color = new Color(0.257f, 0.193f, 0.158f);
                sr.transform.localScale = new Vector3(width, length, 1f);
                sr.transform.localPosition = bottomCenter + Vector3.up * length * 0.5f;
            }
        }

        static Sprite white;
        public static Sprite WhiteSprite
        {
            get
            {
                if (white == null) white = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
                return white;
            }
        }

        static Transform NewChild(Transform parent, string n, Vector3 pos)
        {
            var t = new GameObject(n).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }

        /// <summary>Sprite'ı, eklem pikseli ebeveynin orijinine gelecek şekilde koyar (PuppetRig.PlaceOnJoint ile aynı).</summary>
        static Transform AddSprite(Transform joint, Sprite sprite, int order, Vector2 jointNormalized, float pixelsPerUnit)
        {
            var go = new GameObject(sprite.name);
            go.transform.SetParent(joint, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            Place(go.transform, sprite, jointNormalized, pixelsPerUnit);
            return go.transform;
        }

        static void Place(Transform t, Sprite sprite, Vector2 jointNormalized, float pixelsPerUnit)
        {
            t.localScale = Vector3.one * (sprite.pixelsPerUnit / pixelsPerUnit);
            var size = sprite.rect.size;
            var jointPx = new Vector2(jointNormalized.x * size.x, (1f - jointNormalized.y) * size.y);
            t.localPosition = (Vector3)((sprite.pivot - jointPx) / pixelsPerUnit);
        }

        // ---------------------------------------------------------------- Kontrol

        public void SnapHand()
        {
            if (handRoot == null) return;
            handPos = transform.position + handOffset;
            handRoot.position = handPos;
        }

        public void SetHandPosition(Vector3 p) => handPos = p;

        public void SetHandVisible(bool v)
        {
            if (handRoot != null) handRoot.gameObject.SetActive(v);
            if (stringsRoot != null) stringsRoot.gameObject.SetActive(v);
        }

        public void SetVisible(bool v)
        {
            visible = v;
            ApplyVisibility();
            SetHandVisible(v);
        }

        void ApplyVisibility()
        {
            if (Body != null && Body.gameObject.activeSelf != (visible && !SitArt)) Body.gameObject.SetActive(visible && !SitArt);
            if (sitRoot != null && sitRoot.gameObject.activeSelf != (visible && SitArt)) sitRoot.gameObject.SetActive(visible && SitArt);
            if (shadow != null)
            {
                // Yatarken/bayılınca gölge yok; sandalyede daha geniş
                bool upright = Quaternion.Angle(transform.rotation, Quaternion.identity) < 5f;
                shadow.enabled = visible && upright;
                shadow.transform.localScale = Vector3.one * (1.7f / (art.shadow.rect.width / art.shadow.pixelsPerUnit)) * (SitArt ? 1.35f : 1f);
            }
        }

        public void SetSitInstant(bool sit)
        {
            Sitting = sit;
            sitT = sit ? 1f : 0f;
        }

        /// <summary>Yüz ifadesi (null = üzgün varsayılan).</summary>
        public void SetFace(Sprite s)
        {
            if (face == null) return;
            var sprite = s != null ? s : art.faceSad;
            if (sprite == null) return;
            face.sprite = sprite;
            Place(face.transform, sprite, JNeck, sprite.rect.width / HeadWidth);
        }

        /// <summary>El kuklayı sarsar (kilitli seçenek, zorlama).</summary>
        public void Jerk()
        {
            jerk = 1f;
            handKick = new Vector3(Random.Range(-0.8f, 0.8f), 1f, 0);
        }

        public void Cut(StringGroup g)
        {
            int gi = (int)g;
            if (cut[gi]) return;
            cut[gi] = true;
            jerk = 1f;
            handKick = new Vector3(0, 2f, 0);
            if (g == StringGroup.Head) headVel = 160f;
            if (g == StringGroup.Arms) spreadVel = -60f;
            StorySfx.Play("twang");
        }

        public void SetCuts(bool arms, bool head, bool legs)
        {
            cut[0] = arms; cut[1] = head; cut[2] = legs;
            for (int i = 0; i < 5; i++) snap[i] = cut[GroupOf(i)] ? 1f : 0f;
            if (arms) { spread = 0f; spreadVel = 0f; }
            if (head) { headTilt = 10f; headVel = 0f; }
        }

        public void ResetState()
        {
            StopAllCoroutines();
            SetCuts(false, false, false);
            spread = 20f;
            headTilt = 0f;
            Walking = false;
            SetSitInstant(false);
            HeadLook = 0f;
            HandShake = 0f;
            HandFollows = true;
            StringsVisible = true;
            transform.rotation = Quaternion.identity;
            SetBaseScale(1f);
            SetFace(null);
            if (handRoot != null)
            {
                handRoot.localScale = Vector3.one;
                handRoot.rotation = Quaternion.identity;
            }
            SetVisible(true);
            SnapHand();
        }

        Transform Tip(int i) => SitArt ? sitTips[i] : tips[i];

        public Vector3 StringMid(StringGroup g)
        {
            int i = g == StringGroup.Arms ? 1 : g == StringGroup.Head ? 2 : 4;
            return Vector3.Lerp(rings[i].position, Tip(i).position, 0.55f);
        }

        // ---------------------------------------------------------------- Animasyon

        void Update()
        {
            if (!built) return;
            ApplyVisibility();
            float dt = Time.deltaTime;
            float t = Time.time;
            float drop = SitArt ? 0f : sitDrop * sitT;   // oturan çizim kendi sandalyesinde: gövde inmez
            bool armsFree = cut[0], headFree = cut[1], legsFree = cut[2];

            if (Walking) walkPhase += dt * 8.5f * WalkAnimSpeed;
            float swing = Walking ? Mathf.Sin(walkPhase) : 0f;
            sitT = Mathf.MoveTowards(sitT, Sitting ? 1f : 0f, dt * 3f);
            jerk = Mathf.MoveTowards(jerk, 0f, dt * 2.5f);

            // Bacaklar: yürürken sallanır, ipe bağlıyken sarkar, oturunca kısalır
            float legSwing = swing * 24f * (1f - sitT);
            float dangle = (!legsFree && !Walking) ? Mathf.Sin(t * 2.3f) * 5f : 0f;
            legL.localRotation = Quaternion.Euler(0, 0, legSwing + dangle);
            legR.localRotation = Quaternion.Euler(0, 0, -legSwing - dangle * 0.6f);
            var ls = new Vector3(1f, Mathf.Lerp(1f, 0.5f, sitT), 1f);
            legL.localScale = ls;
            legR.localScale = ls;

            float bob = Walking ? Mathf.Abs(Mathf.Sin(walkPhase)) * 0.12f : 0f;
            float floatY = (!legsFree && sitT < 0.01f) ? Mathf.Sin(t * 1.6f) * 0.05f + 0.05f : 0f;
            Body.localPosition = new Vector3(0, -drop + bob + floatY + jerk * 0.2f, 0);
            if (sitRoot != null) sitRoot.localPosition = new Vector3(0, jerk * 0.15f, 0);

            // Kollar: ipe bağlıyken havada, kesilince sarkaç gibi düşer
            if (!armsFree)
            {
                spread = 20f + Mathf.Sin(t * 2.1f) * 7f + jerk * 30f + (Walking ? swing * 10f : 0f);
                spreadVel = 0f;
            }
            else
            {
                spreadVel += (-spread * 45f - spreadVel * 3.2f) * dt;
                spread += spreadVel * dt;
            }
            float armSwing = armsFree && Walking ? swing * 14f : 0f;
            armL.localRotation = Quaternion.Euler(0, 0, -spread + armSwing);
            armR.localRotation = Quaternion.Euler(0, 0, spread + armSwing);

            // Kafa
            if (!headFree)
            {
                headTilt = Mathf.Sin(t * 1.3f) * 4f + jerk * 10f;
                headVel = 0f;
            }
            else
            {
                headVel += ((10f - headTilt) * 30f - headVel * 3f) * dt;
                headTilt += headVel * dt;
            }
            neck.localRotation = Quaternion.Euler(0, 0, headTilt + HeadLook * 0.3f);

            // El
            if (handRoot != null)
            {
                handKick = Vector3.Lerp(handKick, Vector3.zero, 1f - Mathf.Exp(-5f * dt));
                if (HandFollows)
                {
                    float lead = Walking ? 0.5f * Mathf.Sign(WalkDir) : 0f;
                    Vector3 target = transform.position + handOffset * transform.localScale.y
                                     + new Vector3(Mathf.Sin(t * 0.7f) * 0.25f + lead, Mathf.Sin(t * 1.1f) * 0.15f - drop, 0);
                    handPos = Vector3.Lerp(handPos, target, 1f - Mathf.Exp(-6f * dt));
                }
                handRoot.position = handPos + handKick + (HandShake > 0f ? (Vector3)(Random.insideUnitCircle * HandShake) : Vector3.zero);
                for (int i = 0; i < 5; i++)
                    if (cut[GroupOf(i)]) snap[i] = Mathf.MoveTowards(snap[i], 1f, dt * 2.2f);
            }
        }

        void LateUpdate()
        {
            if (!built || handRoot == null) return;
            bool on = StringsVisible && visible && handRoot.gameObject.activeSelf;
            for (int i = 0; i < 5; i++)
            {
                bool vis = on && snap[i] < 1f;
                ropes[i].enabled = vis;
                if (!vis) continue;
                Vector3 a = rings[i].position;
                Vector3 b = Tip(i).position;
                if (cut[GroupOf(i)]) b = Vector3.Lerp(b, a, snap[i]);
                Vector3 d = b - a;
                var tr = ropes[i].transform;
                tr.position = (a + b) * 0.5f;
                tr.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f);
                if (art.rope != null) ropes[i].size = new Vector2(ropes[i].size.x, Mathf.Max(0.01f, d.magnitude / ropeScale));
                else tr.localScale = new Vector3(0.03f, d.magnitude, 1f);
            }
        }

        // ---------------------------------------------------------------- Hareketler (coroutine)

        public IEnumerator WalkTo(Vector3 target, float speed = StoryTuning.WalkSpeed)
        {
            target.z = transform.position.z;
            Walking = true;
            WalkAnimSpeed = speed / StoryTuning.WalkSpeed;
            while ((transform.position - target).sqrMagnitude > 0.0004f)
            {
                float dx = target.x - transform.position.x;
                if (Mathf.Abs(dx) > 0.01f) WalkDir = Mathf.Sign(dx);
                transform.position = Vector3.MoveTowards(transform.position, target, speed * Time.deltaTime);
                yield return null;
            }
            transform.position = target;
            Walking = false;
            WalkAnimSpeed = 1f;
        }

        public IEnumerator SitDown()
        {
            Sitting = true;
            yield return new WaitForSeconds(0.4f);
        }

        public IEnumerator StandUp()
        {
            Sitting = false;
            yield return new WaitForSeconds(0.35f);
        }

        IEnumerator RotateMove(Quaternion toRot, Vector3 toPos, float dur, bool easeIn, float toScale)
        {
            Quaternion fromRot = transform.rotation;
            Vector3 fromPos = transform.position;
            Vector3 fromScale = transform.localScale, endScale = Vector3.one * toScale * baseScale;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float e = t / dur;
                e = easeIn ? e * e : 1f - (1f - e) * (1f - e);
                transform.rotation = Quaternion.Slerp(fromRot, toRot, e);
                transform.position = Vector3.Lerp(fromPos, toPos, e);
                transform.localScale = Vector3.Lerp(fromScale, endScale, e);
                yield return null;
            }
            transform.rotation = toRot;
            transform.position = toPos;
            transform.localScale = endScale;
        }

        /// <summary>Yatağa uzanır. bed = ayakların yeri, gövde -x yönüne yatar.</summary>
        public IEnumerator LieDown(Vector3 bed, float dur = 0.6f)
        {
            yield return RotateMove(Quaternion.Euler(0, 0, 90f), bed + Vector3.up * halfWidth * LyingScale * baseScale, dur, false, LyingScale);
        }

        public void LieInstant(Vector3 bed)
        {
            transform.rotation = Quaternion.Euler(0, 0, 90f);
            transform.localScale = Vector3.one * LyingScale * baseScale;
            transform.position = bed + Vector3.up * halfWidth * LyingScale * baseScale;
            SnapHand();
        }

        /// <summary>El, ipleri çekerek kuklayı yataktan kaldırır.</summary>
        public IEnumerator WakeUp(Vector3 stand)
        {
            Jerk();
            yield return RotateMove(Quaternion.identity, stand, 0.9f, false, 1f);
            Jerk();
        }

        public IEnumerator Faint()
        {
            yield return RotateMove(Quaternion.Euler(0, 0, -90f), transform.position + new Vector3(0, halfWidth * baseScale, 0), 0.7f, true, 1f);
            StorySfx.Play("thud");
        }
    }
}
