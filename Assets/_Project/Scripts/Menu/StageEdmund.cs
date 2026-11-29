using Puppet.Prototype;
using UnityEngine;
using UnityEngine.UI;

namespace Puppet.Menu
{
    /// <summary>
    /// Edmund as UI, for the theatre the credits roll in: the same sprite parts, joints and
    /// proportions as <see cref="PuppetRig"/>'s sprite marionette, but with no strings: he walks
    /// on his own now. 1 rig unit = <c>pxPerUnit</c> canvas px; the root sits at his feet.
    /// </summary>
    public class StageEdmund
    {
        public readonly RectTransform root;
        readonly RectTransform body, head, armL, armR, legL, legR;
        readonly Image headImg;
        readonly PuppetRig.Art art;
        readonly float k;

        const float HipY = 1.5f; // as in PuppetRig

        public StageEdmund(RectTransform parent, PuppetRig.Art art, float pxPerUnit)
        {
            this.art = art;
            k = pxPerUnit;
            root = NewRect("Edmund", parent);
            body = NewRect("Body", root);

            float ppu = art.bodyPixelsPerUnit;
            float torsoH = art.torso.rect.height / ppu;
            float torsoTop = HipY + torsoH;
            // Back to front, like the rig's sorting: legs, torso, head (over the chest), arms.
            legL = Joint("Leg Left", new Vector2(-0.19f, HipY + 0.12f));
            Part(legL, art.legLeft, art.legLeftJoint, k / ppu);
            legR = Joint("Leg Right", new Vector2(0.19f, HipY + 0.12f));
            Part(legR, art.legRight, art.legRightJoint, k / ppu);
            var torso = Joint("Torso", new Vector2(0f, HipY + torsoH * 0.5f));
            Part(torso, art.torso, new Vector2(0.5f, 0.5f), k / ppu);
            head = Joint("Head", new Vector2(0f, torsoTop - 0.12f));
            headImg = Part(head, art.face, art.faceNeck, HeadScale(art.face));
            armL = Joint("Arm Left", new Vector2(-0.3f, torsoTop - 0.17f));
            Part(armL, art.armLeft, art.armLeftJoint, k / ppu);
            armR = Joint("Arm Right", new Vector2(0.3f, torsoTop - 0.17f));
            Part(armR, art.armRight, art.armRightJoint, k / ppu);
        }

        /// <summary>Canvas px from his feet to the crown of his head.</summary>
        public float Height => (HipY + art.torso.rect.height / art.bodyPixelsPerUnit - 0.12f) * k
                               + art.headWidth * k * art.face.rect.height / art.face.rect.width * art.faceNeck.y;

        /// <summary>Swap expression by name ("Happy" or "Face_Happy"), like PuppetRig.SetFace.</summary>
        public void SetFace(string name)
        {
            if (art.expressions == null || string.IsNullOrEmpty(name)) return;
            foreach (var f in art.expressions)
                if (f != null && (f.name == name || f.name == "Face_" + name))
                {
                    headImg.sprite = f;
                    Fit(headImg.rectTransform, f, art.faceNeck, HeadScale(f));
                    return;
                }
        }

        /// <summary>
        /// <paramref name="walk"/> 0..1 blends in the marionette walk (legs kicking alternately, a hop
        /// each step, arms swinging against the legs) at <paramref name="phase"/> (radians, PI = one step).
        /// <paramref name="lean"/> tips the whole body forward from the feet (degrees, + = towards the right).
        /// </summary>
        public void Pose(float phase, float walk, float lean, float now)
        {
            float s = Mathf.Sin(phase);
            body.anchoredPosition = new Vector2(0f, Mathf.Abs(s) * 0.12f * k * walk);
            float idle = (1f - walk) * Mathf.Sin(now * 1.3f) * 1.2f; // weight shifting, standing still
            body.localRotation = Quaternion.Euler(0f, 0f, -lean + idle);
            legL.localRotation = Quaternion.Euler(0f, 0f, s * 26f * walk);
            legR.localRotation = Quaternion.Euler(0f, 0f, -s * 26f * walk);
            armL.localRotation = Quaternion.Euler(0f, 0f, -s * 16f * walk + (1f - walk) * Mathf.Sin(now * 1.3f + 0.8f) * 2.5f);
            armR.localRotation = Quaternion.Euler(0f, 0f, s * 16f * walk - (1f - walk) * Mathf.Sin(now * 1.3f + 0.4f) * 2.5f);
            head.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(phase * 2f) * 3f * walk - idle * 0.6f);
        }

        float HeadScale(Sprite face) => art.headWidth * k / face.rect.width;

        RectTransform Joint(string name, Vector2 unitPos)
        {
            var rt = NewRect(name, body);
            rt.anchoredPosition = unitPos * k;
            return rt;
        }

        static Image Part(RectTransform joint, Sprite sprite, Vector2 jointNormalized, float scale)
        {
            var go = new GameObject(sprite.name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(joint, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = false;
            Fit(rt, sprite, jointNormalized, scale);
            return img;
        }

        // The joint pixel (x from left, y from top, normalized) sits on the parent joint's origin.
        static void Fit(RectTransform rt, Sprite sprite, Vector2 jointNormalized, float scale)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(jointNormalized.x, 1f - jointNormalized.y);
            rt.sizeDelta = sprite.rect.size * scale;
            rt.anchoredPosition = Vector2.zero;
        }

        static RectTransform NewRect(string name, RectTransform parent)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = Vector2.zero;
            return rt;
        }
    }
}
