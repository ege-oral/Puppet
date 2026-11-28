using UnityEngine;

namespace Kukla
{
    /// <summary>
    /// Oyunun kullandığı tüm görseller. Asset: Assets/_Kukla/Resources/KuklaArt.asset.
    /// Editörde eksik bir alan varsa Paths tablosundaki yoldan otomatik doldurulur ve kaydedilir.
    /// Yeni görsel eklemek için: alanı ekle, Paths'e yolunu yaz, "Kukla > Görselleri bağla".
    /// </summary>
    [CreateAssetMenu(menuName = "Kukla/Art", fileName = "KuklaArt")]
    public class KuklaArt : ScriptableObject
    {
        [Header("Arka planlar")]
        public Sprite bgHome;
        public Sprite bgOffice, bgStorage, bgStreet, bgAlley, bgManager, bgCorridor, bgOutside;

        [Header("Karakterler")]
        public Sprite coworker;
        public Sprite giantHand, rope;

        [Header("Edmund (oyuncu)")]
        public Sprite edTorso;
        public Sprite edArmLeft, edArmRight, edLegLeft, edLegRight;
        public Sprite faceSad, faceHappy, faceSurprised, faceWorried, faceDizzy, faceAmazed;

        [Header("Objeler")]
        public Sprite scissors;
        public Sprite doorClosed, doorOpen, safe, cardboard, drawerOpen, notebook;

        [Header("Minigame ekranları")]
        public Sprite mgRhythm;
        public Sprite mgDesktop;

        [Header("Arayüz")]
        public Sprite uiDialog;
        public Sprite uiButton, uiButtonPressed, uiButtonLocked, uiDevamiGelecek;

        public const string AssetPath = "Assets/_Kukla/Resources/KuklaArt.asset";

        const string Art = "Assets/_Game/Art/";

        /// <summary>Alan adı → proje yolu.</summary>
        public static readonly string[,] Paths =
        {
            { "bgHome", Art + "Backgrounds/BG_Home.png" },
            { "bgOffice", Art + "Backgrounds/BG_Office.png" },
            { "bgStorage", Art + "Backgrounds/BG_StorageRoom.png" },
            { "bgStreet", Art + "Backgrounds/BG_Street.png" },
            { "bgAlley", Art + "Backgrounds/BG_Alley.png" },
            { "bgManager", Art + "Backgrounds/BG_ManagerRoom.png" },
            { "bgCorridor", Art + "Backgrounds/BG_EscapeCorridor.png" },
            { "bgOutside", Art + "Backgrounds/BG_Outside.png" },
            { "coworker", Art + "Characters/Coworker.png" },
            { "giantHand", Art + "Characters/GiantHand.png" },
            { "rope", Art + "Edmund/Rope.png" },
            { "edTorso", Art + "Edmund/Edmund_Torso.png" },
            { "edArmLeft", Art + "Edmund/Edmund_ArmLeft.png" },
            { "edArmRight", Art + "Edmund/Edmund_ArmRight.png" },
            { "edLegLeft", Art + "Edmund/Edmund_LegLeft.png" },
            { "edLegRight", Art + "Edmund/Edmund_LegRight.png" },
            { "faceSad", Art + "Edmund/Faces/Face_Sad.png" },
            { "faceHappy", Art + "Edmund/Faces/Face_Happy.png" },
            { "faceSurprised", Art + "Edmund/Faces/Face_Surprised.png" },
            { "faceWorried", Art + "Edmund/Faces/Face_Worried.png" },
            { "faceDizzy", Art + "Edmund/Faces/Face_Dizzy.png" },
            { "faceAmazed", Art + "Edmund/Faces/Face_Amazed.png" },
            { "scissors", Art + "Props/Prop_Scissors.png" },
            { "doorClosed", Art + "Props/Prop_DoorClosed.png" },
            { "doorOpen", Art + "Props/Prop_DoorOpen.png" },
            { "safe", Art + "Props/Prop_Safe.png" },
            { "cardboard", Art + "Props/Prop_Cardboard.png" },
            { "drawerOpen", Art + "Props/Prop_DrawerOpen.png" },
            { "notebook", Art + "Props/Prop_Notebook.png" },
            { "mgRhythm", Art + "Minigames/MG_RhythmStreet.png" },
            { "mgDesktop", Art + "Minigames/MG_Desktop.png" },
            { "uiDialog", Art + "UI/UI_DialogWindow.png" },
            { "uiButton", Art + "UI/UI_Button.png" },
            { "uiButtonPressed", Art + "UI/UI_ButtonPressed.png" },
            { "uiButtonLocked", Art + "UI/UI_ButtonLocked.png" },
            { "uiDevamiGelecek", Art + "UI/UI_DevamiGelecek.png" },
        };

        static KuklaArt instance;

        public static KuklaArt I
        {
            get
            {
                if (instance == null) instance = Load();
                return instance;
            }
        }

        public bool HasEdmund => edTorso != null && edArmLeft != null && edArmRight != null && edLegLeft != null && edLegRight != null && faceSad != null;

        static KuklaArt Load()
        {
            var a = Resources.Load<KuklaArt>("KuklaArt");
#if UNITY_EDITOR
            if (a == null) a = CreateInstance<KuklaArt>();
            if (a.FillMissingFromProject() && UnityEditor.AssetDatabase.Contains(a))
            {
                UnityEditor.EditorUtility.SetDirty(a);
                UnityEditor.AssetDatabase.SaveAssetIfDirty(a);
            }
#endif
            if (a == null)
            {
                Debug.LogWarning("[Kukla] KuklaArt bulunamadı, görseller olmadan devam ediliyor.");
                a = CreateInstance<KuklaArt>();
            }
            return a;
        }

#if UNITY_EDITOR
        /// <summary>Boş alanları proje yolundan doldurur. Bir şey değiştiyse true.</summary>
        public bool FillMissingFromProject()
        {
            bool changed = false;
            for (int i = 0; i < Paths.GetLength(0); i++)
            {
                var field = typeof(KuklaArt).GetField(Paths[i, 0]);
                if (field == null || field.GetValue(this) as Sprite != null) continue;
                var sprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(Paths[i, 1]);
                if (sprite == null) continue;
                field.SetValue(this, sprite);
                changed = true;
            }
            return changed;
        }
#endif
    }
}
