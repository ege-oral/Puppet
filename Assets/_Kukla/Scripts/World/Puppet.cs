using System.Collections;
using UnityEngine;

namespace Kukla
{
    /// <summary>
    /// Kukla. İki görünüm:
    ///  - Edmund (sprite): Ege'nin parçalı Edmund çizimleri, Efe'nin ölçtüğü eklemlerle birleştirilir.
    ///  - Kutu (primitive): görseli henüz olmayan karakterler için yedek.
    /// İsteğe bağlı olarak tepesinde dev el ve 5 ip olur: 2 kol, 1 kafa, 2 bacak.
    /// İp kesilince ilgili uzuv sarkar ve ip yukarı çekilir. Kök nesne ayakların altındadır.
    /// </summary>
    public class Puppet : MonoBehaviour
    {
        public Transform Body { get; private set; }
        public Transform Hand { get; private set; }
        public bool HasHand => hasHand;
        public bool IsSprite { get; private set; }

        public bool StringsVisible = true;
        public bool HandFollows = true;
        public bool Walking;
        public bool Sitting;
        public float WalkAnimSpeed = 1f;
        public float MoveScale = 1f;  // yürüme hızı çarpanı (büyük kukla daha hızlı yürür)
        public float HeadLook;        // + yukarı bakar
        public float HandShake;       // final sarsıntısı
        public Vector3 HandOffset = new Vector3(0, 4.4f, 0);

        Transform neck, armL, armR, legL, legR, stringsRoot;
        readonly Transform[] tips = new Transform[5];    // 0 sol el, 1 sağ el, 2 kafa, 3 sol diz, 4 sağ diz
        readonly Transform[] barPts = new Transform[5];
        readonly Rope[] ropes = new Rope[5];
        readonly bool[] cut = new bool[3];
        readonly float[] snap = new float[5];
        bool hasHand;
        float walkPhase, sitT, jerk, spread = 20f, spreadVel, headTilt, headVel, seed;
        float sitDrop = 0.4f, halfWidth = 0.31f, k = 1f;
        Vector3 handPos, handKick, baseScale = Vector3.one;
        SpriteRenderer face;
        Sprite defaultFace;

        static int GroupOf(int line) => line < 2 ? 0 : line == 2 ? 1 : 2;

        public bool IsCut(StringGroup g) => cut[(int)g];

        // ---------------------------------------------------------------- Kurulum

        /// <summary>Oyuncu: Edmund sprite'larıyla. Görseller yoksa kutu kuklaya döner.</summary>
        public static Puppet CreateEdmund(string name, Transform parent, bool withHand)
        {
            var art = KuklaArt.I;
            if (!art.HasEdmund)
                return Create(name, parent, new Color(0.85f, 0.85f, 0.8f), new Color(0.22f, 0.24f, 0.32f),
                    new Color(0.95f, 0.82f, 0.7f), withHand, new Color(0.25f, 0.35f, 0.6f), null, 1.8f);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var p = go.AddComponent<Puppet>();
            p.BuildSprite(art, withHand);
            return p;
        }

        /// <summary>Kutu kukla (placeholder). scale: büyük sahnelere uysun diye.</summary>
        public static Puppet Create(string name, Transform parent, Color shirt, Color pants, Color skin, bool withHand,
            Color? accent = null, Color? hair = null, float scale = 1f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var p = go.AddComponent<Puppet>();
            p.BuildPrimitive(shirt, pants, skin, withHand, accent ?? Prims.Shade(shirt, 0.6f), hair ?? new Color(0.18f, 0.12f, 0.08f));
            p.baseScale = Vector3.one * scale;
            p.transform.localScale = p.baseScale;
            p.k = scale;
            p.MoveScale = scale;
            p.HandOffset *= scale;
            return p;
        }

        void BuildPrimitive(Color shirt, Color pants, Color skin, bool withHand, Color accent, Color hair)
        {
            const float LegLen = 0.85f, ArmLen = 0.72f, HipY = 0.9f, ShoulderY = 1.6f, NeckY = 1.7f, HeadSize = 0.46f;
            seed = Random.value * 10f;
            var dark = new Color(0.08f, 0.07f, 0.07f);
            Body = Prims.Empty(transform, "Body", Vector3.zero);

            legL = Prims.Empty(Body, "LegL", new Vector3(-0.14f, HipY, 0));
            legR = Prims.Empty(Body, "LegR", new Vector3(0.14f, HipY, 0));
            foreach (var leg in new[] { legL, legR })
            {
                Prims.Box(leg, "Leg", new Vector3(0, -LegLen / 2f, 0), new Vector3(0.17f, LegLen, 0.17f), pants);
                Prims.Box(leg, "Shoe", new Vector3(0, -LegLen + 0.04f, -0.04f), new Vector3(0.2f, 0.09f, 0.26f), dark);
            }
            Prims.Box(Body, "Torso", new Vector3(0, 1.27f, 0), new Vector3(0.62f, 0.8f, 0.22f), shirt);
            Prims.Box(Body, "Belt", new Vector3(0, 0.9f, 0), new Vector3(0.6f, 0.07f, 0.23f), dark);
            Prims.Box(Body, "Tie", new Vector3(0, 1.38f, -0.115f), new Vector3(0.08f, 0.42f, 0.02f), accent);

            neck = Prims.Empty(Body, "Neck", new Vector3(0, NeckY, 0));
            float h = HeadSize;
            Prims.Box(neck, "NeckPart", new Vector3(0, 0.02f, 0), new Vector3(0.12f, 0.1f, 0.12f), skin);
            Prims.Box(neck, "Head", new Vector3(0, h / 2f + 0.04f, 0), Vector3.one * h, skin);
            Prims.Box(neck, "Hair", new Vector3(0, h + 0.06f, 0.02f), new Vector3(h + 0.04f, 0.1f, h + 0.02f), hair);
            Prims.Box(neck, "EyeL", new Vector3(-0.1f, h / 2f + 0.09f, -h / 2f - 0.005f), new Vector3(0.07f, 0.07f, 0.01f), dark);
            Prims.Box(neck, "EyeR", new Vector3(0.1f, h / 2f + 0.09f, -h / 2f - 0.005f), new Vector3(0.07f, 0.07f, 0.01f), dark);
            Prims.Box(neck, "Mouth", new Vector3(0, h / 2f - 0.06f, -h / 2f - 0.005f), new Vector3(0.14f, 0.025f, 0.01f), Prims.Shade(skin, 0.5f));

            armL = Prims.Empty(Body, "ArmL", new Vector3(-0.4f, ShoulderY, 0));
            armR = Prims.Empty(Body, "ArmR", new Vector3(0.4f, ShoulderY, 0));
            foreach (var arm in new[] { armL, armR })
            {
                Prims.Box(arm, "Arm", new Vector3(0, -ArmLen / 2f, 0), new Vector3(0.15f, ArmLen, 0.15f), shirt);
                Prims.Box(arm, "Hand", new Vector3(0, -ArmLen - 0.05f, 0), Vector3.one * 0.15f, skin, PrimitiveType.Sphere);
            }

            tips[0] = Prims.Empty(armL, "TipL", new Vector3(0, -ArmLen - 0.05f, 0));
            tips[1] = Prims.Empty(armR, "TipR", new Vector3(0, -ArmLen - 0.05f, 0));
            tips[2] = Prims.Empty(neck, "TipHead", new Vector3(0, HeadSize + 0.08f, 0));
            tips[3] = Prims.Empty(legL, "KneeL", new Vector3(0, -LegLen * 0.5f, 0));
            tips[4] = Prims.Empty(legR, "KneeR", new Vector3(0, -LegLen * 0.5f, 0));
            sitDrop = 0.4f;
            halfWidth = 0.31f;

            hasHand = withHand;
            if (withHand) BuildPrimitiveHand();
        }

        // Edmund ölçüleri (Efe'nin PuppetRig'i ile aynı): gövde parçaları 335 px = 1 birim
        const float Ppu = 335f, EdHipY = 1.5f, EdHeadWidth = 1.55f;
        static readonly Vector2 JArmL = new Vector2(0.601f, 0.091f), JArmR = new Vector2(0.393f, 0.091f);
        static readonly Vector2 JLegL = new Vector2(0.554f, 0.064f), JLegR = new Vector2(0.471f, 0.064f);
        static readonly Vector2 JNeck = new Vector2(0.52f, 0.952f);

        void BuildSprite(KuklaArt art, bool withHand)
        {
            IsSprite = true;
            seed = Random.value * 10f;
            k = 1.8f;
            MoveScale = 1.7f;
            Body = Prims.Empty(transform, "Body", Vector3.zero);

            float torsoH = art.edTorso.rect.height / Ppu;
            float torsoTop = EdHipY + torsoH;
            var torso = Prims.Empty(Body, "Torso", new Vector3(0f, EdHipY + torsoH * 0.5f, 0f));
            AddSprite(torso, art.edTorso, 12, Vector2.one * 0.5f, Ppu);

            neck = Prims.Empty(Body, "Neck", new Vector3(0f, torsoTop - 0.12f, 0f));
            defaultFace = art.faceSad;
            face = AddSprite(neck, art.faceSad, 11, JNeck, art.faceSad.rect.width / EdHeadWidth).GetComponent<SpriteRenderer>();
            tips[2] = Prims.Empty(neck, "TipHead", new Vector3(0f, EdHeadWidth * 0.8f, 0f));

            var sprites = new[] { art.edArmLeft, art.edArmRight, art.edLegLeft, art.edLegRight };
            var joints = new[] { JArmL, JArmR, JLegL, JLegR };
            var pivots = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                bool isArm = i < 2;
                float side = i % 2 == 0 ? -1f : 1f;
                var pos = isArm ? new Vector3(0.3f * side, torsoTop - 0.17f, 0f) : new Vector3(0.19f * side, EdHipY + 0.12f, 0f);
                pivots[i] = Prims.Empty(Body, isArm ? (side < 0 ? "ArmL" : "ArmR") : (side < 0 ? "LegL" : "LegR"), pos);
                AddSprite(pivots[i], sprites[i], isArm ? 13 : 10, joints[i], Ppu);
                float length = sprites[i].rect.height * (1f - joints[i].y) / Ppu;
                var tip = Prims.Empty(pivots[i], isArm ? "Tip" : "Knee", new Vector3(0f, isArm ? -length * 0.86f : -length * 0.48f, 0f));
                tips[isArm ? i : i + 1] = tip;
                if (!isArm && i == 2) sitDrop = length * 0.5f;
            }
            armL = pivots[0]; armR = pivots[1]; legL = pivots[2]; legR = pivots[3];
            halfWidth = art.edTorso.rect.width / Ppu * 0.5f;

            hasHand = withHand;
            if (withHand) BuildSpriteHand(art);
        }

        static Transform AddSprite(Transform joint, Sprite sprite, int order, Vector2 jointNormalized, float pixelsPerUnit)
        {
            var go = new GameObject(sprite.name);
            go.transform.SetParent(joint, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            go.transform.localScale = Vector3.one * (sprite.pixelsPerUnit / pixelsPerUnit);
            var size = sprite.rect.size;
            var jointPx = new Vector2(jointNormalized.x * size.x, (1f - jointNormalized.y) * size.y);
            go.transform.localPosition = (Vector3)((sprite.pivot - jointPx) / pixelsPerUnit);
            return go.transform;
        }

        void BuildPrimitiveHand()
        {
            Hand = new GameObject(name + "_El").transform;
            Hand.SetParent(transform.parent, false);
            var skin = new Color(0.88f, 0.8f, 0.74f);
            var wood = new Color(0.45f, 0.3f, 0.17f);
            Prims.Box(Hand, "Bar", Vector3.zero, new Vector3(1.7f, 0.09f, 0.09f), wood);
            Prims.Box(Hand, "Joint", new Vector3(0, -0.1f, 0), new Vector3(0.07f, 0.2f, 0.07f), wood);
            Prims.Box(Hand, "LegBar", new Vector3(0, -0.2f, 0), new Vector3(0.95f, 0.07f, 0.07f), wood);
            Prims.Box(Hand, "Palm", new Vector3(0, 0.42f, 0.1f), new Vector3(1.0f, 0.45f, 0.75f), skin);
            for (int i = 0; i < 4; i++)
                Prims.Box(Hand, "Finger" + i, new Vector3(-0.36f + i * 0.24f, 0.14f, -0.22f), new Vector3(0.19f, 0.48f, 0.19f), skin);
            Prims.Box(Hand, "Sleeve", new Vector3(0, 3.0f, 0.1f), new Vector3(0.9f, 4.2f, 0.78f), new Color(0.12f, 0.12f, 0.16f));
            Vector3[] pts =
            {
                new Vector3(-0.8f, 0, 0), new Vector3(0.8f, 0, 0), new Vector3(0, -0.05f, 0),
                new Vector3(-0.44f, -0.2f, 0), new Vector3(0.44f, -0.2f, 0),
            };
            for (int i = 0; i < 5; i++) barPts[i] = Prims.Empty(Hand, "Pt" + i, pts[i]);
            BuildRopes(null);
            SnapHand();
        }

        // Dev el görselindeki halkalar (görsele göre normalize, x soldan, y üstten)
        static readonly Vector2 RingL = new Vector2(0.109f, 0.773f), RingR = new Vector2(0.886f, 0.775f), RingB = new Vector2(0.494f, 0.95f);

        void BuildSpriteHand(KuklaArt art)
        {
            Hand = new GameObject(name + "_El").transform;
            Hand.SetParent(transform.parent, false);
            if (art.giantHand == null) { BuildPrimitiveHand(); return; }

            var s = art.giantHand;
            float ppu = s.rect.width * 0.96f / 2.7f;     // kontrol çubuğu ~2.7 birim
            float w = s.rect.width / ppu, h = s.rect.height / ppu;
            var vis = new GameObject("GiantHand").AddComponent<SpriteRenderer>();
            vis.transform.SetParent(Hand, false);
            vis.sprite = s;
            vis.sortingOrder = 16;
            vis.transform.localScale = Vector3.one * (s.pixelsPerUnit / ppu);
            vis.transform.localPosition = (Vector3)((s.pivot - s.rect.size * 0.5f) / ppu);

            // Kol görselin üstünde kesik bitiyor: ekranın tepesine kadar uzat
            var sleeve = Prims.SpriteBox(Hand, "SleeveUp", new Vector3((0.449f + 0.827f) * 0.5f * w - w * 0.5f, h * 0.5f + 4f - 0.02f, 0f),
                new Vector2(0.378f * w, 8f), new Color(0.257f, 0.193f, 0.158f), 16);

            Vector3 P(Vector2 n) => new Vector3((n.x - 0.5f) * w, (0.5f - n.y) * h, 0f);
            barPts[0] = Prims.Empty(Hand, "RingL", P(RingL));
            barPts[1] = Prims.Empty(Hand, "RingR", P(RingR));
            barPts[2] = Prims.Empty(Hand, "RingB", P(RingB));
            barPts[3] = Prims.Empty(Hand, "RingB_L", P(RingB) + new Vector3(-0.06f, 0f, 0f));
            barPts[4] = Prims.Empty(Hand, "RingB_R", P(RingB) + new Vector3(0.06f, 0f, 0f));
            // Halkalar başın ~1.5 birim üstünde dursun
            HandOffset = new Vector3(0f, 4.0f + 1.5f - P(RingL).y, -0.05f);
            BuildRopes(art.rope);
            SnapHand();
        }

        void BuildRopes(Sprite rope)
        {
            stringsRoot = new GameObject(name + "_Ipler").transform;
            stringsRoot.SetParent(transform.parent, false);
            for (int i = 0; i < 5; i++) ropes[i] = new Rope(stringsRoot, rope, i == 2 ? 0.07f : 0.06f);
        }

        void OnDestroy()
        {
            if (Hand != null) Destroy(Hand.gameObject);
            if (stringsRoot != null) Destroy(stringsRoot.gameObject);
        }

        // ---------------------------------------------------------------- Kontrol

        public void SnapHand()
        {
            if (!hasHand) return;
            handPos = transform.position + HandOffset;
            Hand.position = handPos;
        }

        public void SetHandPosition(Vector3 p) => handPos = p;

        public void SetHandVisible(bool v)
        {
            if (!hasHand) return;
            Hand.gameObject.SetActive(v);
            if (stringsRoot != null) stringsRoot.gameObject.SetActive(v);
        }

        public void SetVisible(bool v)
        {
            Body.gameObject.SetActive(v);
            SetHandVisible(v);
        }

        public void SetSitInstant(bool sit)
        {
            Sitting = sit;
            sitT = sit ? 1f : 0f;
        }

        /// <summary>Edmund'un yüz ifadesi (null = varsayılan üzgün yüz).</summary>
        public void SetFace(Sprite s)
        {
            if (face == null) return;
            var sprite = s != null ? s : defaultFace;
            if (sprite == null) return;
            face.sprite = sprite;
            float ppu = sprite.rect.width / EdHeadWidth;
            face.transform.localScale = Vector3.one * (sprite.pixelsPerUnit / ppu);
            var jointPx = new Vector2(JNeck.x * sprite.rect.width, (1f - JNeck.y) * sprite.rect.height);
            face.transform.localPosition = (Vector3)((sprite.pivot - jointPx) / ppu);
        }

        /// <summary>El kuklayı sarsar (kilitli seçenek, zorlama).</summary>
        public void Jerk()
        {
            jerk = 1f;
            handKick = new Vector3(Random.Range(-0.5f, 0.5f), 0.6f, 0) * k;
        }

        public void Cut(StringGroup g)
        {
            int gi = (int)g;
            if (cut[gi]) return;
            cut[gi] = true;
            jerk = 1f;
            handKick = new Vector3(0, 1.2f, 0) * k;
            if (g == StringGroup.Head) headVel = 160f;
            if (g == StringGroup.Arms) spreadVel = -60f;
            Sfx.Play("twang");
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
            transform.localScale = baseScale;
            SetFace(null);
            if (hasHand)
            {
                Hand.localScale = Vector3.one;
                Hand.rotation = Quaternion.identity;
            }
            SetVisible(true);
            SnapHand();
        }

        public Vector3 StringMid(StringGroup g)
        {
            int i = g == StringGroup.Arms ? 1 : g == StringGroup.Head ? 2 : 4;
            if (!hasHand) return tips[i].position + Vector3.up * k;
            return Vector3.Lerp(barPts[i].position, tips[i].position, 0.55f);
        }

        // ---------------------------------------------------------------- Animasyon

        void Update()
        {
            float dt = Time.deltaTime;
            float t = Time.time + seed;
            bool armsFree = cut[0], headFree = cut[1], legsFree = cut[2];
            bool held = hasHand;

            if (Walking) walkPhase += dt * 8.5f * WalkAnimSpeed;
            float swing = Walking ? Mathf.Sin(walkPhase) : 0f;
            sitT = Mathf.MoveTowards(sitT, Sitting ? 1f : 0f, dt * 3f);
            jerk = Mathf.MoveTowards(jerk, 0f, dt * 2.5f);

            // Bacaklar (sprite: oturunca kısalır; kutu: öne katlanır)
            float legSwing = swing * 24f * (1f - sitT);
            float dangle = (!legsFree && held && !Walking) ? Mathf.Sin(t * 2.3f) * 5f : 0f;
            float fold = IsSprite ? 0f : 85f * sitT;
            legL.localRotation = Quaternion.Euler(fold, 0, legSwing + dangle);
            legR.localRotation = Quaternion.Euler(fold, 0, -legSwing - dangle * 0.6f);
            if (IsSprite)
            {
                var ls = new Vector3(1f, Mathf.Lerp(1f, 0.5f, sitT), 1f);
                legL.localScale = ls;
                legR.localScale = ls;
            }

            // Gövde: oturma, yürüme sekmesi, ipte asılı süzülme
            float u = IsSprite ? k : 1f; // kutu kukla zaten transform ile ölçekli
            float bob = Walking ? Mathf.Abs(Mathf.Sin(walkPhase)) * 0.07f * u : 0f;
            float floatY = (!legsFree && held && sitT < 0.01f) ? (Mathf.Sin(t * 1.6f) * 0.03f + 0.03f) * u : 0f;
            Body.localPosition = new Vector3(0, -sitDrop * sitT + bob + floatY + jerk * 0.12f * u, 0);

            // Kollar: ipe bağlıyken havada, kesilince sarkaç gibi düşer
            if (!armsFree)
            {
                spread = 20f + (held ? Mathf.Sin(t * 2.1f) * 7f : 0f) + jerk * 30f + (Walking ? swing * 10f : 0f);
                if (!held) spread = 6f + swing * 6f;
                spreadVel = 0f;
            }
            else
            {
                spreadVel += (-spread * 45f - spreadVel * 3.2f) * dt;
                spread += spreadVel * dt;
            }
            float armSwing = armsFree && Walking ? swing * 14f : 0f;
            float armFold = IsSprite ? 0f : 60f * sitT;
            armL.localRotation = Quaternion.Euler(armFold, 0, -spread + armSwing);
            armR.localRotation = Quaternion.Euler(armFold, 0, spread + armSwing);

            // Kafa
            if (!headFree)
            {
                headTilt = Mathf.Sin(t * 1.3f) * (held ? 4f : 1.5f) + jerk * 10f;
                headVel = 0f;
            }
            else
            {
                headVel += ((10f - headTilt) * 30f - headVel * 3f) * dt;
                headTilt += headVel * dt;
            }
            // Sprite kafa x ekseninde dönerse yassılaşır; yukarı bakmayı hafif geri yatırma olarak göster
            neck.localRotation = IsSprite
                ? Quaternion.Euler(0, 0, headTilt + HeadLook * 0.3f)
                : Quaternion.Euler(HeadLook, 0, headTilt);
            if (IsSprite) neck.localScale = new Vector3(1f, 1f - Mathf.Clamp01(HeadLook / 30f) * 0.08f, 1f);

            // El
            if (hasHand)
            {
                handKick = Vector3.Lerp(handKick, Vector3.zero, 1f - Mathf.Exp(-5f * dt));
                if (HandFollows)
                {
                    float lead = Walking ? 0.3f * k * Mathf.Sign(WalkDir) : 0f;
                    Vector3 target = transform.position + HandOffset
                                     + new Vector3(Mathf.Sin(t * 0.7f) * 0.15f * k + lead, Mathf.Sin(t * 1.1f) * 0.1f * k - sitDrop * sitT, 0);
                    handPos = Vector3.Lerp(handPos, target, 1f - Mathf.Exp(-6f * dt));
                }
                Hand.position = handPos + handKick + (HandShake > 0f ? Random.insideUnitSphere * HandShake : Vector3.zero);
                for (int i = 0; i < 5; i++)
                    if (cut[GroupOf(i)]) snap[i] = Mathf.MoveTowards(snap[i], 1f, dt * 2.2f);
            }
        }

        public float WalkDir { get; private set; } = 1f;

        void LateUpdate()
        {
            if (!hasHand) return;
            for (int i = 0; i < 5; i++)
            {
                bool vis = StringsVisible && snap[i] < 1f && Body.gameObject.activeSelf && Hand.gameObject.activeSelf;
                ropes[i].SetVisible(vis);
                if (!vis) continue;
                Vector3 top = barPts[i].position;
                Vector3 bottom = tips[i].position;
                if (cut[GroupOf(i)]) bottom = Vector3.Lerp(bottom, top, snap[i]);
                ropes[i].SetEnds(top, bottom);
            }
        }

        // ---------------------------------------------------------------- Hareketler (coroutine)

        public IEnumerator WalkTo(float x, float speed = 2.4f)
        {
            yield return WalkTo(new Vector3(x, transform.position.y, transform.position.z), speed);
        }

        public IEnumerator WalkTo(Vector3 target, float speed = 2.4f)
        {
            Walking = true;
            WalkAnimSpeed = speed / 2.4f;
            float s = speed * MoveScale;
            while ((transform.position - target).sqrMagnitude > 0.0004f)
            {
                float dx = target.x - transform.position.x;
                if (Mathf.Abs(dx) > 0.01f) WalkDir = Mathf.Sign(dx);
                transform.position = Vector3.MoveTowards(transform.position, target, s * Time.deltaTime);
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

        IEnumerator RotateMove(Quaternion toRot, Vector3 toPos, float dur, bool easeIn, float toScale = -1f)
        {
            Quaternion fromRot = transform.rotation;
            Vector3 fromPos = transform.position;
            Vector3 fromScale = transform.localScale;
            Vector3 endScale = toScale > 0f ? baseScale * toScale : fromScale;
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

        /// <summary>Yatarken kukla biraz küçülür ki yatağa sığsın.</summary>
        const float LyingScale = 0.85f;

        /// <summary>Yatağa uzanır. bedPos = ayakların konumu; gövde -x yönüne yatar.</summary>
        public IEnumerator LieDown(Vector3 bedPos, float dur = 0.6f)
        {
            yield return RotateMove(Quaternion.Euler(0, 0, 90f), bedPos + Vector3.up * halfWidth * LyingScale, dur, false, LyingScale);
        }

        public void LieInstant(Vector3 bedPos)
        {
            transform.rotation = Quaternion.Euler(0, 0, 90f);
            transform.localScale = baseScale * LyingScale;
            transform.position = bedPos + Vector3.up * halfWidth * LyingScale;
            SnapHand();
        }

        /// <summary>El, ipleri çekerek kuklayı yataktan kaldırır.</summary>
        public IEnumerator WakeUp(Vector3 standPos)
        {
            Jerk();
            yield return RotateMove(Quaternion.identity, standPos, 0.9f, false, 1f);
            Jerk();
        }

        public IEnumerator Faint()
        {
            yield return RotateMove(Quaternion.Euler(0, 0, -90f), transform.position + new Vector3(0, halfWidth, 0), 0.7f, true);
            Sfx.Play("thud");
        }

        // ---------------------------------------------------------------- İp görünümü

        /// <summary>Bir ip: ip görseli varsa döşenmiş sprite, yoksa ince çizgi.</summary>
        class Rope
        {
            readonly Transform t;
            readonly SpriteRenderer sr;
            readonly LineRenderer lr;
            readonly float scale;

            public Rope(Transform parent, Sprite rope, float width)
            {
                var go = new GameObject("Ip");
                go.transform.SetParent(parent, false);
                t = go.transform;
                if (rope != null)
                {
                    sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = rope;
                    sr.drawMode = SpriteDrawMode.Tiled;
                    sr.tileMode = SpriteTileMode.Continuous;
                    sr.sortingOrder = 14;
                    sr.color = new Color(0.95f, 0.88f, 0.75f);
                    float natural = rope.rect.width / rope.pixelsPerUnit;
                    scale = width / natural;
                    t.localScale = Vector3.one * scale;
                    sr.size = new Vector2(natural, 1f);
                }
                else
                {
                    lr = go.AddComponent<LineRenderer>();
                    lr.useWorldSpace = true;
                    lr.positionCount = 2;
                    lr.startWidth = lr.endWidth = 0.022f;
                    lr.sharedMaterial = Prims.LineMat;
                    lr.startColor = lr.endColor = new Color(0.95f, 0.93f, 0.85f);
                    lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    lr.sortingOrder = 14;
                }
            }

            public void SetVisible(bool v)
            {
                if (sr != null) sr.enabled = v;
                if (lr != null) lr.enabled = v;
            }

            public void SetEnds(Vector3 a, Vector3 b)
            {
                if (lr != null)
                {
                    lr.SetPosition(0, a);
                    lr.SetPosition(1, b);
                    return;
                }
                Vector3 d = b - a;
                float len = d.magnitude;
                t.position = (a + b) * 0.5f;
                t.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f);
                sr.size = new Vector2(sr.size.x, Mathf.Max(0.01f, len / scale));
            }
        }
    }
}
