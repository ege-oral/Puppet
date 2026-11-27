using System.Collections;
using UnityEngine;

namespace Kukla
{
    /// <summary>
    /// Kutu parçalardan kukla. İsteğe bağlı olarak tepesinde dev bir el ve 5 ip (LineRenderer) olur:
    /// 2 kol, 1 kafa, 2 bacak. İp kesilince ilgili uzuv sarkar ve ip yukarı çekilir.
    /// Kök nesne ayakların altındadır.
    /// </summary>
    public class Puppet : MonoBehaviour
    {
        public const float LegLen = 0.85f, ArmLen = 0.72f, HipY = 0.9f, ShoulderY = 1.6f, NeckY = 1.7f, HeadSize = 0.46f;

        public Transform Body { get; private set; }
        public Transform Hand { get; private set; }
        public bool HasHand => hasHand;

        public bool StringsVisible = true;
        public bool HandFollows = true;
        public bool Walking;
        public bool Sitting;
        public float WalkAnimSpeed = 1f;
        public float HeadLook;      // + yukarı bakar
        public float HandShake;     // final sarsıntısı
        public Vector3 HandOffset = new Vector3(0, 4.4f, 0);

        Transform neck, armL, armR, legL, legR;
        readonly Transform[] barPts = new Transform[5];
        readonly LineRenderer[] lines = new LineRenderer[5];
        readonly bool[] cut = new bool[3];
        readonly float[] snap = new float[5];
        bool hasHand;
        float walkPhase, sitT, jerk, spread = 20f, spreadVel, headTilt, headVel, seed;
        Vector3 handPos, handKick;

        static int GroupOf(int line) => line < 2 ? 0 : line == 2 ? 1 : 2;

        public bool IsCut(StringGroup g) => cut[(int)g];

        public static Puppet Create(string name, Transform parent, Color shirt, Color pants, Color skin, bool withHand,
            Color? accent = null, Color? hair = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var p = go.AddComponent<Puppet>();
            p.Build(shirt, pants, skin, withHand, accent ?? Prims.Shade(shirt, 0.6f), hair ?? new Color(0.18f, 0.12f, 0.08f));
            return p;
        }

        void Build(Color shirt, Color pants, Color skin, bool withHand, Color accent, Color hair)
        {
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
            Prims.Box(neck, "NeckPart", new Vector3(0, 0.02f, 0), new Vector3(0.12f, 0.1f, 0.12f), skin);
            float h = HeadSize;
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

            hasHand = withHand;
            if (withHand) BuildHand();
        }

        void BuildHand()
        {
            Hand = new GameObject(name + "_El").transform;
            Hand.SetParent(transform.parent, false);
            var skin = new Color(0.88f, 0.8f, 0.74f);
            var wood = new Color(0.45f, 0.3f, 0.17f);
            var sleeve = new Color(0.12f, 0.12f, 0.16f);

            Prims.Box(Hand, "Bar", Vector3.zero, new Vector3(1.7f, 0.09f, 0.09f), wood);
            Prims.Box(Hand, "Joint", new Vector3(0, -0.1f, 0), new Vector3(0.07f, 0.2f, 0.07f), wood);
            Prims.Box(Hand, "LegBar", new Vector3(0, -0.2f, 0), new Vector3(0.95f, 0.07f, 0.07f), wood);
            Prims.Box(Hand, "Palm", new Vector3(0, 0.42f, 0.1f), new Vector3(1.0f, 0.45f, 0.75f), skin);
            for (int i = 0; i < 4; i++)
                Prims.Box(Hand, "Finger" + i, new Vector3(-0.36f + i * 0.24f, 0.14f, -0.22f), new Vector3(0.19f, 0.48f, 0.19f), skin);
            Prims.Box(Hand, "Thumb", new Vector3(0.6f, 0.32f, -0.08f), new Vector3(0.4f, 0.17f, 0.19f), skin);
            Prims.Box(Hand, "Cuff", new Vector3(0, 0.78f, 0.1f), new Vector3(0.95f, 0.25f, 0.8f), new Color(0.92f, 0.92f, 0.9f));
            Prims.Box(Hand, "Sleeve", new Vector3(0, 3.0f, 0.1f), new Vector3(0.9f, 4.2f, 0.78f), sleeve);

            Vector3[] pts =
            {
                new Vector3(-0.8f, 0, 0), new Vector3(0.8f, 0, 0), new Vector3(0, -0.05f, 0),
                new Vector3(-0.44f, -0.2f, 0), new Vector3(0.44f, -0.2f, 0),
            };
            for (int i = 0; i < 5; i++)
            {
                barPts[i] = Prims.Empty(Hand, "Pt" + i, pts[i]);
                var lr = new GameObject("String" + i).AddComponent<LineRenderer>();
                lr.transform.SetParent(Hand, false);
                lr.useWorldSpace = true;
                lr.positionCount = 2;
                lr.startWidth = lr.endWidth = 0.022f;
                lr.sharedMaterial = Prims.LineMat;
                lr.startColor = lr.endColor = new Color(0.95f, 0.93f, 0.85f);
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lines[i] = lr;
            }
            SnapHand();
        }

        void OnDestroy()
        {
            if (Hand != null) Destroy(Hand.gameObject);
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
            if (hasHand) Hand.gameObject.SetActive(v);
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

        /// <summary>El kuklayı sarsar (kilitli seçenek, zorlama).</summary>
        public void Jerk()
        {
            jerk = 1f;
            handKick = new Vector3(Random.Range(-0.5f, 0.5f), 0.6f, 0);
        }

        public void Cut(StringGroup g)
        {
            int gi = (int)g;
            if (cut[gi]) return;
            cut[gi] = true;
            jerk = 1f;
            handKick = new Vector3(0, 1.2f, 0);
            if (g == StringGroup.Head) headVel = 160f;
            if (g == StringGroup.Arms) spreadVel = -60f;
            Sfx.Play("twang");
        }

        public void SetCuts(bool arms, bool head, bool legs)
        {
            cut[0] = arms; cut[1] = head; cut[2] = legs;
            for (int i = 0; i < 5; i++) snap[i] = cut[GroupOf(i)] ? 1f : 0f;
            if (arms) { spread = 0f; spreadVel = 0f; }
            if (head) { headTilt = 12f; headVel = 0f; }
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
            if (!hasHand) return LimbPoint(i) + Vector3.up;
            return Vector3.Lerp(barPts[i].position, LimbPoint(i), 0.55f);
        }

        Vector3 LimbPoint(int i)
        {
            switch (i)
            {
                case 0: return armL.TransformPoint(0, -ArmLen - 0.05f, 0);
                case 1: return armR.TransformPoint(0, -ArmLen - 0.05f, 0);
                case 2: return neck.TransformPoint(0, HeadSize + 0.08f, 0);
                case 3: return legL.TransformPoint(0, -LegLen * 0.5f, 0);
                default: return legR.TransformPoint(0, -LegLen * 0.5f, 0);
            }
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

            // Bacaklar
            float legSwing = swing * 28f * (1f - sitT);
            float dangle = (!legsFree && held && !Walking) ? Mathf.Sin(t * 2.3f) * 5f : 0f;
            legL.localRotation = Quaternion.Euler(85f * sitT, 0, legSwing + dangle);
            legR.localRotation = Quaternion.Euler(85f * sitT, 0, -legSwing - dangle * 0.6f);

            // Gövde: oturma, yürüme sekmesi, ipte asılı süzülme
            float bob = Walking ? Mathf.Abs(Mathf.Sin(walkPhase)) * 0.07f : 0f;
            float floatY = (!legsFree && held && sitT < 0.01f) ? (Mathf.Sin(t * 1.6f) * 0.03f + 0.03f) : 0f;
            Body.localPosition = new Vector3(0, -0.4f * sitT + bob + floatY + jerk * 0.12f, 0);

            // Kollar: ipe bağlıyken iple havada, kesilince sarkaç gibi düşer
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
            armL.localRotation = Quaternion.Euler(60f * sitT, 0, -spread + armSwing);
            armR.localRotation = Quaternion.Euler(60f * sitT, 0, spread + armSwing);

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
            neck.localRotation = Quaternion.Euler(HeadLook, 0, headTilt);

            // El
            if (hasHand)
            {
                handKick = Vector3.Lerp(handKick, Vector3.zero, 1f - Mathf.Exp(-5f * dt));
                if (HandFollows)
                {
                    float lead = Walking ? 0.3f * Mathf.Sign(WalkDir) : 0f;
                    Vector3 target = transform.position + HandOffset
                                     + new Vector3(Mathf.Sin(t * 0.7f) * 0.15f + lead, Mathf.Sin(t * 1.1f) * 0.1f - 0.4f * sitT, 0);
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
                var lr = lines[i];
                bool vis = StringsVisible && snap[i] < 1f && Body.gameObject.activeSelf;
                lr.enabled = vis;
                if (!vis) continue;
                Vector3 top = barPts[i].position;
                Vector3 bottom = LimbPoint(i);
                if (cut[GroupOf(i)]) bottom = Vector3.Lerp(bottom, top, snap[i]);
                lr.SetPosition(0, top);
                lr.SetPosition(1, bottom);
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

        IEnumerator RotateMove(Quaternion toRot, Vector3 toPos, float dur, bool easeIn)
        {
            Quaternion fromRot = transform.rotation;
            Vector3 fromPos = transform.position;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float k = t / dur;
                k = easeIn ? k * k : 1f - (1f - k) * (1f - k);
                transform.rotation = Quaternion.Slerp(fromRot, toRot, k);
                transform.position = Vector3.Lerp(fromPos, toPos, k);
                yield return null;
            }
            transform.rotation = toRot;
            transform.position = toPos;
        }

        /// <summary>Yatağa uzanır (kök = ayaklar, gövde -x yönüne yatar).</summary>
        public IEnumerator LieDown(Vector3 bedPos, float dur = 0.6f)
        {
            yield return RotateMove(Quaternion.Euler(0, 0, 90f), bedPos, dur, false);
        }

        public void LieInstant(Vector3 bedPos)
        {
            transform.rotation = Quaternion.Euler(0, 0, 90f);
            transform.position = bedPos;
            SnapHand();
        }

        /// <summary>El, ipleri çekerek kuklayı yataktan kaldırır.</summary>
        public IEnumerator WakeUp(Vector3 standPos)
        {
            Jerk();
            yield return RotateMove(Quaternion.identity, standPos, 0.9f, false);
            Jerk();
        }

        public IEnumerator Faint()
        {
            yield return RotateMove(Quaternion.Euler(0, 0, -90f), transform.position + new Vector3(0, 0.31f, 0), 0.7f, true);
            Sfx.Play("thud");
        }
    }
}
