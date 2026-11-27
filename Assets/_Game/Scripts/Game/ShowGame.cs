using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PuppetGame
{
    /// <summary>
    /// Game loop: give a command word, run the timer, the player types it, the puppet performs it.
    /// Too slow = lose a life. No lives = the curtain falls (press Enter to retry).
    /// </summary>
    public class ShowGame : MonoBehaviour
    {
        enum State { Typing, Performing, GameOver }

        [Header("References")]
        [SerializeField] WordChallenge typer;
        [SerializeField] PuppetController puppet;
        [SerializeField] TMP_Text feedbackText;
        [SerializeField] TMP_Text scoreText;
        [SerializeField] TMP_Text livesText;
        [SerializeField] RectTransform timerBar;
        [SerializeField] RectTransform timerFill;
        [SerializeField] Image timerFillImage;

        [Header("Rules")]
        [SerializeField] int startLives = 3;
        [SerializeField] float baseTime = 3.5f;
        [SerializeField] float timePerLetter = 0.6f;
        [Tooltip("Each command you complete removes this much time from the next ones.")]
        [SerializeField] float speedUpPerCommand = 0.12f;
        [SerializeField] float minTime = 2.2f;

        [Header("Look")]
        [SerializeField] Color timerColor = new Color(0.97f, 0.9f, 0.78f);
        [SerializeField] Color timerUrgentColor = new Color(0.88f, 0.27f, 0.17f);

        State state;
        int lives, score, completed;
        float timeLimit, timeLeft, waitUntil;
        string lastCommand;

        void OnEnable()
        {
            typer.WordCompleted += OnWordCompleted;
            typer.LetterWrong += OnLetterWrong;
        }

        void OnDisable()
        {
            typer.WordCompleted -= OnWordCompleted;
            typer.LetterWrong -= OnLetterWrong;
        }

        void Start() => Restart();

        void Restart()
        {
            lives = startLives;
            score = 0;
            completed = 0;
            UpdateHud();
            NextCommand();
        }

        void NextCommand()
        {
            string command;
            do command = PuppetController.Commands[Random.Range(0, PuppetController.Commands.Length)];
            while (command == lastCommand && PuppetController.Commands.Length > 1);
            lastCommand = command;

            typer.SetWord(command);
            float speedUp = completed * speedUpPerCommand;
            timeLimit = Mathf.Max(minTime, baseTime + command.Length * timePerLetter - speedUp);
            timeLeft = timeLimit;
            SetFeedback("");
            state = State.Typing;
            if (timerFill != null)
            {
                timerFill.DOKill();
                timerFill.localScale = new Vector3(0f, 1f, 1f);
            }
        }

        void Update()
        {
            switch (state)
            {
                case State.Typing:
                    timeLeft -= Time.deltaTime;
                    if (timeLeft <= 0f) TimeUp();
                    break;
                case State.Performing:
                    if (Time.time >= waitUntil)
                    {
                        if (lives <= 0) GameOver();
                        else NextCommand();
                    }
                    break;
                case State.GameOver:
                    var kb = Keyboard.current;
                    if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) Restart();
                    break;
            }
            UpdateTimerBar();
        }

        void OnWordCompleted(string word)
        {
            if (state != State.Typing) return;
            completed++;
            score += 100 * word.Length + Mathf.RoundToInt(timeLeft * 50f);
            UpdateHud();
            SetFeedback(Random.value < 0.5f ? "Bravo!" : "The crowd loves it!");
            waitUntil = Time.time + puppet.Play(word) + 0.2f;
            state = State.Performing;
        }

        void OnLetterWrong(Key pressed, Key expected)
        {
            if (state != State.Typing) return;
            puppet.Jerk();
            SetFeedback("Wrong string!");
        }

        void TimeUp()
        {
            lives--;
            typer.Accepting = false;
            UpdateHud();
            SetFeedback("Too slow!");
            waitUntil = Time.time + puppet.Flop();
            state = State.Performing;
        }

        void GameOver()
        {
            state = State.GameOver;
            typer.SetMessage("<color=#E0452B>THE END</color>");
            SetFeedback($"The curtain falls.  Score {score}\nPress ENTER to try again");
        }

        void UpdateTimerBar()
        {
            if (timerFill == null) return;
            if (state == State.GameOver) { timerFill.localScale = new Vector3(0f, 1f, 1f); return; }
            if (state != State.Typing) return;
            float k = Mathf.Clamp01(timeLeft / timeLimit);
            // Grow back in for the first moments of a new command, then follow the clock.
            float shown = Mathf.MoveTowards(timerFill.localScale.x, k, Time.deltaTime * 4f);
            timerFill.localScale = new Vector3(shown, 1f, 1f);
            bool urgent = k < 0.3f;
            if (timerFillImage != null) timerFillImage.color = urgent ? timerUrgentColor : timerColor;
            if (urgent && timerBar != null && !DOTween.IsTweening(timerBar))
                timerBar.DOPunchScale(new Vector3(0.04f, 0.3f, 0f), 0.3f, 2, 0.5f);
        }

        void UpdateHud()
        {
            if (scoreText != null)
            {
                string text = $"SCORE  {score}";
                if (scoreText.text != text) Punch(scoreText.rectTransform, 0.25f);
                scoreText.text = text;
            }
            if (livesText != null)
            {
                string text = $"LIVES  {Mathf.Max(0, lives)}";
                if (livesText.text != text && livesText.text.Length > 0)
                {
                    livesText.rectTransform.DOKill(true);
                    livesText.rectTransform.DOShakeAnchorPos(0.4f, 14f, 30);
                    livesText.DOKill(true);
                    livesText.DOColor(timerUrgentColor, 0.1f).SetLoops(4, LoopType.Yoyo);
                }
                livesText.text = text;
            }
        }

        static void Punch(RectTransform rt, float amount)
        {
            rt.DOKill(true);
            rt.DOPunchScale(Vector3.one * amount, 0.3f, 5, 0.6f);
        }

        void SetFeedback(string message)
        {
            if (feedbackText == null) return;
            feedbackText.text = message;
            if (string.IsNullOrEmpty(message)) return;
            var rt = feedbackText.rectTransform;
            rt.DOKill(true);
            rt.localScale = Vector3.one * 0.5f;
            rt.DOScale(1f, 0.3f).SetEase(Ease.OutBack);
        }
    }
}
