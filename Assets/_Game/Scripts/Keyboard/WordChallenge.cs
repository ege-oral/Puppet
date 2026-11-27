using System;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PuppetGame
{
    /// <summary>
    /// Shows a word (e.g. "EGE") and the player types it on the keyboard.
    /// Typed letters turn red in the UI; a wrong key shakes.
    /// </summary>
    public class WordChallenge : MonoBehaviour
    {
        [SerializeField] VirtualKeyboard keyboard;
        [SerializeField] Text wordText;
        [SerializeField] Text feedbackText;

        [Header("Words")]
        [SerializeField] string[] words = { "EGE", "PUPPET", "STRING", "CONTROL", "DANCE" };
        [SerializeField] bool shuffle;
        [SerializeField] float nextWordDelay = 0.9f;
        [Tooltip("If true, a wrong letter sends you back to the start of the word.")]
        [SerializeField] bool resetOnMistake;

        [Header("Look")]
        [SerializeField] Color typedColor = new Color(0.88f, 0.27f, 0.17f);
        [SerializeField] Color remainingColor = new Color(0.97f, 0.9f, 0.78f);
        [SerializeField] string letterSpacing = " ";

        /// <summary>Fired when a whole word is typed. Arg: the word.</summary>
        public event Action<string> WordCompleted;
        /// <summary>Fired for each correct letter. Args: key, index in word.</summary>
        public event Action<Key, int> LetterCorrect;
        /// <summary>Fired on a wrong letter. Args: pressed key, expected key.</summary>
        public event Action<Key, Key> LetterWrong;

        public string CurrentWord => words.Length > 0 ? words[wordIndex] : "";
        public int Progress => letterIndex;
        public int Mistakes { get; private set; }

        int wordIndex = -1, letterIndex;
        float nextWordAt = -1f, shakeUntil;
        Vector2 wordTextHome;

        void OnEnable() { if (keyboard != null) keyboard.KeyPressed += OnKeyPressed; }
        void OnDisable() { if (keyboard != null) keyboard.KeyPressed -= OnKeyPressed; }

        void Start()
        {
            if (wordText != null) wordTextHome = wordText.rectTransform.anchoredPosition;
            NextWord();
        }

        void Update()
        {
            if (nextWordAt > 0f && Time.unscaledTime >= nextWordAt)
            {
                nextWordAt = -1f;
                NextWord();
            }

            if (wordText != null)
            {
                float offset = Time.unscaledTime < shakeUntil ? Mathf.Sin(Time.unscaledTime * 60f) * 10f : 0f;
                wordText.rectTransform.anchoredPosition = wordTextHome + new Vector2(offset, 0f);
            }
        }

        public void NextWord()
        {
            if (words.Length == 0) return;
            wordIndex = shuffle ? UnityEngine.Random.Range(0, words.Length) : (wordIndex + 1) % words.Length;
            letterIndex = 0;
            SetFeedback("");
            Refresh();
        }

        void OnKeyPressed(Key key)
        {
            if (nextWordAt > 0f || !KeyboardLayout.IsLetter(key)) return;
            string word = CurrentWord.ToUpperInvariant();
            if (letterIndex >= word.Length) return;

            Key expected = KeyboardLayout.FromChar(word[letterIndex]);
            if (key == expected)
            {
                LetterCorrect?.Invoke(key, letterIndex);
                letterIndex++;
                Refresh();
                if (letterIndex >= word.Length)
                {
                    SetFeedback("Bravo!");
                    WordCompleted?.Invoke(CurrentWord);
                    nextWordAt = Time.unscaledTime + nextWordDelay;
                }
            }
            else
            {
                Mistakes++;
                keyboard.GetView(key)?.Shake();
                shakeUntil = Time.unscaledTime + 0.25f;
                if (resetOnMistake) letterIndex = 0;
                SetFeedback("Wrong string!");
                LetterWrong?.Invoke(key, expected);
                Refresh();
            }
        }

        void Refresh()
        {
            if (wordText == null) return;
            string word = CurrentWord.ToUpperInvariant();
            var sb = new StringBuilder();
            string typed = ColorUtility.ToHtmlStringRGB(typedColor);
            string rest = ColorUtility.ToHtmlStringRGB(remainingColor);
            for (int i = 0; i < word.Length; i++)
            {
                if (i > 0) sb.Append(letterSpacing);
                sb.Append("<color=#").Append(i < letterIndex ? typed : rest).Append('>').Append(word[i]).Append("</color>");
            }
            wordText.text = sb.ToString();
        }

        void SetFeedback(string message)
        {
            if (feedbackText != null) feedbackText.text = message;
        }
    }
}
