using UnityEngine;

namespace Puppet.Prototype
{
    /// <summary>Tiny orthographic zoom pulse on every beat and on good hits.</summary>
    [RequireComponent(typeof(Camera))]
    public class CameraPunch : MonoBehaviour
    {
        public PrototypeGame game;
        public BeatClock clock;
        public float beatPunch = 0.04f;
        public float hitPunch = 0.12f;

        Camera cam;
        float baseSize;
        float hit;

        void Awake()
        {
            cam = GetComponent<Camera>();
            baseSize = cam.orthographicSize;
        }

        void OnEnable() { if (game != null) game.Judged += OnJudged; }
        void OnDisable() { if (game != null) game.Judged -= OnJudged; }

        void OnJudged(RuntimeNote n, Judgement j)
        {
            if (j == Judgement.Perfect) hit = 1f;
            else if (j == Judgement.Good) hit = 0.5f;
        }

        void LateUpdate()
        {
            hit = Mathf.MoveTowards(hit, 0f, Time.deltaTime * 6f);
            float beat = 0f;
            if (clock != null && clock.IsRunning && clock.SongTime > 0)
                beat = Mathf.Pow(1f - Mathf.Repeat((float)clock.Beat, 1f), 4f);
            cam.orthographicSize = baseSize * (1f - beat * beatPunch - hit * hitPunch);
        }
    }
}
