using System;
using System.Text;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PuppetGame
{
    /// <summary>
    /// Typing core: shows one word and checks the player's letters against it.
    /// Typed letters turn red; a wrong key shakes. The game loop (<see cref="ShowGame"/>) decides which word.
    /// </summary>
    public class WordChallenge : MonoBehaviour
    {
        [SerializeField] VirtualKeyboard keyboard;
        [SerializeField] TMP_Text wordText;

        [Tooltip("If true, a wrong letter sends you back to the start of the word.")]
        [SerializeField] bool resetOnMistake;

        [Header("Look")]
        [SerializeField] Color typedColor = new Color(0.88f, 0.27f, 0.17f);
        [SerializeField] Color remainingColor = new Color(0.97f, 0.9f, 0.78f);
        [Tooltip("Extra space between letters (TextMeshPro em units).")]
        [SerializeField] float letterSpacing = 20f;

        /// <summary>Fired when the whole word is typed. Arg: the word.</summary>
        public event Action<string> WordCompleted;
        /// <summary>Fired for each correct letter. Args: key, index in word.</summary>
        public event Action<Key, int> LetterCorrect;
        /// <summary>Fired on a wrong letter. Args: pressed key, expected key.</summary>
        public event Action<Key, Key> LetterWrong;

        public string CurrentWord { get; private set; } = "";
        public int Progress { get; private set; }
        public bool Accepting { get; set; }

        RectTransform wordRect;
        Vector2 wordHome;

        void Awake()
        {
            if (wordText == null) return;
            wordRect = wordText.rectTransform;
            wordHome = wordRect.anchoredPosition;
            wordText.characterSpacing = letterSpacing;
        }

        void OnEnable() { if (keyboard != null) keyboard.KeyPressed += OnKeyPressed; }
        void OnDisable() { if (keyboard != null) keyboard.KeyPressed -= OnKeyPressed; }
        void OnDestroy() => wordRect?.DOKill();

        public void SetWord(string word)
        {
            CurrentWord = (word ?? "").ToUpperInvariant();
            Progress = 0;
            Accepting = true;
            Refresh();
            ResetWordTween();
            // New command drops in.
            wordRect.localScale = Vector3.one * 0.6f;
            wordRect.DOScale(1f, 0.35f).SetEase(Ease.OutBack);
            wordText.alpha = 0f;
            wordText.DOFade(1f, 0.2f);
        }

        public void SetMessage(string message)
        {
            CurrentWord = "";
            Progress = 0;
            Accepting = false;
            if (wordText == null) return;
            wordText.text = message;
            ResetWordTween();
            wordRect.localScale = Vector3.one * 1.4f;
            wordRect.DOScale(1f, 0.5f).SetEase(Ease.OutBounce);
        }

        void OnKeyPressed(Key key)
        {
            if (!Accepting || !KeyboardLayout.IsLetter(key) || Progress >= CurrentWord.Length) return;

            Key expected = KeyboardLayout.FromChar(CurrentWord[Progress]);
            if (key == expected)
            {
                LetterCorrect?.Invoke(key, Progress);
                Progress++;
                Refresh();
                ResetWordTween();
                wordRect.DOPunchScale(Vector3.one * 0.08f, 0.15f, 4, 0.5f);
                if (Progress >= CurrentWord.Length)
                {
                    Accepting = false;
                    wordRect.DOPunchScale(Vector3.one * 0.25f, 0.4f, 6, 0.6f);
                    WordCompleted?.Invoke(CurrentWord);
                }
            }
            else
            {
                keyboard.GetView(key)?.Shake();
                ResetWordTween();
                wordRect.DOShakeAnchorPos(0.3f, new Vector2(18f, 0f), 30, 0f, false, true);
                if (resetOnMistake) Progress = 0;
                Refresh();
                LetterWrong?.Invoke(key, expected);
            }
        }

        void ResetWordTween()
        {
            if (wordRect == null) return;
            wordRect.DOKill();
            wordRect.anchoredPosition = wordHome;
            wordRect.localScale = Vector3.one;
        }

        void Refresh()
        {
            if (wordText == null) return;
            var sb = new StringBuilder();
            string typed = ColorUtility.ToHtmlStringRGB(typedColor);
            string rest = ColorUtility.ToHtmlStringRGB(remainingColor);
            for (int i = 0; i < CurrentWord.Length; i++)
                sb.Append("<color=#").Append(i < Progress ? typed : rest).Append('>').Append(CurrentWord[i]).Append("</color>");
            wordText.text = sb.ToString();
        }
    }
}
