using UnityEngine;

namespace NightShiftLastCheckout
{
    /// <summary>Interactive title screen using the supplied home-page and Play-button art.</summary>
    public sealed class MainMenuController : MonoBehaviour
    {
        Texture2D backgroundTexture;
        Texture2D playButtonTexture;
        Texture2D transparentTexture;
        GUIStyle titleStyle;
        GUIStyle invisibleButtonStyle;
        bool starting;

        void Awake()
        {
            // Edited copy of the home page: Continue/Settings/Credits painted out, Quit moved under Play.
            backgroundTexture = LoadMenuSprite("menu_background_play_only") ?? LoadMenuSprite("menu_background");
            playButtonTexture = LoadMenuSprite("play_button");
            transparentTexture = MakePanelTexture(new Color(0, 0, 0, 0));
        }

        void OnGUI()
        {
            if (titleStyle == null) BuildStyles();

            Rect imageRect = FitBackgroundRect();
            if (backgroundTexture) GUI.DrawTexture(imageRect, backgroundTexture, ScaleMode.StretchToFill);
            else
            {
                GUI.color = new Color(.012f, .018f, .03f);
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }

            // Re-title the supplied Night Shift screen for this chapter while retaining the store artwork.
            // Use the title and tagline already present in the supplied homepage artwork.

            // Hide the reference art's inactive Continue / Settings / Credits / Quit controls.
            Rect startRect = RelativeRect(imageRect, .26f, .43f, .215f, .17f);
            bool hovered = startRect.Contains(Event.current.mousePosition);
            bool pressed = hovered && Event.current.type == EventType.MouseDown && Event.current.button == 0;
            float scale = pressed ? .975f : hovered ? 1.025f : 1f;
            GUI.color = pressed ? new Color(.64f, .62f, .65f) : hovered ? new Color(1.12f, .94f, .85f) : Color.white;
            Rect artRect = ScaleAboutCenter(startRect, scale);
            if (playButtonTexture) GUI.DrawTexture(artRect, playButtonTexture, ScaleMode.StretchToFill);
            else GUI.Box(artRect, "PLAY", titleStyle);
            GUI.color = Color.white;

            if (!starting && GUI.Button(startRect, GUIContent.none, invisibleButtonStyle))
            {
                starting = true;
                if (GameManager.Instance) GameManager.Instance.BeginRun();
                else starting = false;
            }

            // Quit art baked into the background (moved into the old Continue slot).
            Rect quitRect = RelativeRect(imageRect, .296f, .611f, .1324f, .0714f);
            if (quitRect.Contains(Event.current.mousePosition))
            {
                GUI.color = new Color(1f, .85f, .6f, .16f); GUI.DrawTexture(quitRect, Texture2D.whiteTexture); GUI.color = Color.white;
            }
            if (!starting && GUI.Button(quitRect, GUIContent.none, invisibleButtonStyle)) QuitGame();
        }

        static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void BuildStyles()
        {
            titleStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.Clamp(Screen.height / 11, 42, 80),
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(.88f, .76f, .58f) }
            };
            invisibleButtonStyle = new GUIStyle(GUIStyle.none)
            {
                normal = { background = transparentTexture },
                hover = { background = transparentTexture },
                active = { background = transparentTexture },
                focused = { background = transparentTexture }
            };
        }

        static Texture2D LoadMenuSprite(string spriteName)
        {
            var sprite = Resources.Load<Sprite>("MainMenu/" + spriteName);
            if (sprite) return sprite.texture;
            var texture = Resources.Load<Texture2D>("MainMenu/" + spriteName);
            return texture ? texture : null;
        }

        static Rect FitBackgroundRect()
        {
            float scale = Mathf.Min(Screen.width / 16f, Screen.height / 9f);
            float width = 16f * scale, height = 9f * scale;
            return new Rect((Screen.width - width) * .5f, (Screen.height - height) * .5f, width, height);
        }

        static Rect RelativeRect(Rect parent, float x, float y, float width, float height) =>
            new Rect(parent.x + parent.width * x, parent.y + parent.height * y, parent.width * width, parent.height * height);

        static Rect ScaleAboutCenter(Rect rect, float scale)
        {
            float width = rect.width * scale, height = rect.height * scale;
            return new Rect(rect.center.x - width * .5f, rect.center.y - height * .5f, width, height);
        }

        static Texture2D MakePanelTexture(Color color)
        {
            var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Point
            };
            texture.SetPixel(0, 0, color);
            texture.Apply();
            return texture;
        }
    }
}
