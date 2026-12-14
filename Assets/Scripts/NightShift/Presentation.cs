using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace NightShiftLastCheckout
{
    public class HUDController : MonoBehaviour
    {
        static Texture2D healthBarEmptyArt, healthBarGreenArt;
        static Texture2D gameOverArt, winArt;
        static GUIStyle invisibleButton;
        public ShoppingList list;
        public PlayerInteractor interactor;
        public PlayerController player;
        public PlayerHealth health;
        public CountdownTimer timer;
        public GameRunTimer runTimer;
        public Inventory inventory;
        public InputController input;
        public CashierAI monster;
        public QuestManager quest;
        public bool touchControlsEnabled = true;
        bool showInventory;
        GUIStyle title, body, button;
        void Update() { if (quest && quest.HandleReadingInput(input)) return; if (input && input.ConsumePause()) GameManager.Instance.PauseGame(); if (input && input.ConsumeInventory()) showInventory = !showInventory; }
        void OnGUI()
        {
            if (title == null) { title = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } }; body = new GUIStyle(GUI.skin.label) { fontSize = 17, normal = { textColor = Color.white } }; button = new GUIStyle(GUI.skin.button) { fontSize = 17 }; }
            var state = GameManager.Instance ? GameManager.Instance.State : GameState.Day;
            if (state == GameState.GameOver)
            {
                DrawGameOverScreen();
                return;
            }
            if (state == GameState.Escaped)
            {
                DrawWinScreen();
                return;
            }
            if (runTimer && (runTimer.Running || runTimer.HasExpired))
            {
                GUI.color = new Color(0, 0, 0, .8f);
                GUI.Box(new Rect(Screen.width - 164, 16, 148, 52), GUIContent.none);
                GUI.color = Color.white;
                var timerStyle = new GUIStyle(title) { fontSize = 25, alignment = TextAnchor.MiddleCenter };
                GUI.Label(new Rect(Screen.width - 158, 21, 136, 40), runTimer.FormatRemaining(), timerStyle);
            }
            GUI.color = new Color(0, 0, 0, .78f); GUI.Box(new Rect(12, 12, 370, state == GameState.Night ? 224 : 232), GUIContent.none); GUI.color = Color.white;
            GUI.Label(new Rect(28, 20, 342, 32), "NIGHT SHIFT: LAST CHECKOUT", title);
            if (state == GameState.Day)
            {
                GUI.Label(new Rect(28, 54, 342, 23), "MIRA'S CLOSING SHIFT", body);
                GUI.Label(new Rect(28, 78, 342, 43), "Pick up the groceries on your note, then catch the last bus home.", body);
                if (list) { int y = 124; foreach (var item in list.Required) { bool done = System.Linq.Enumerable.Contains(list.Completed, item); GUI.Label(new Rect(30, y, 320, 21), (done ? "✓ " : "□ ") + item, body); y += 22; } }
                GUI.Label(new Rect(28, 216, 342, 22), "WASD move   Shift sprint   E interact", body);
            }
            if (state == GameState.Night && timer)
            {
                GUI.Label(new Rect(28, 54, 342, 24), "MIDNIGHT. THE SHUTTERS SLAM.", body);
                if (timer.Running)
                {
                    GUI.Label(new Rect(28, 80, 342, 62), "Mr Vale is in the store. Reach the staff room before he reaches you.", body);
                    GUI.Label(new Rect(28, 150, 342, 28), "REACH THE STAFF ROOM  " + Mathf.CeilToInt(timer.Remaining) + "s", title);
                    GUI.Label(new Rect(28, 184, 342, 24), "Face the cashier to slow him. Find the exit after.", body);
                }
                else if (timer.HasExpired)
                {
                    GUI.Label(new Rect(28, 80, 342, 62), "The first escape window has passed. The cashier is still hunting.", body);
                    GUI.Label(new Rect(28, 150, 342, 28), "KEEP MOVING", title);
                    GUI.Label(new Rect(28, 184, 342, 24), "Follow the letters to the Exit Key.", body);
                }
                else if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "MainSupermarket")
                {
                    GUI.Label(new Rect(28, 80, 342, 62), "You reached the safe room. The cashier cannot reach you there.", body);
                    GUI.Label(new Rect(28, 150, 342, 28), "ENCOUNTER RESOLVED", title);
                    GUI.Label(new Rect(28, 184, 342, 24), "Follow the letters to the Exit Key.", body);
                }
                else
                {
                    GUI.Label(new Rect(28, 80, 342, 62), "You are outside the store. The cashier cannot reach you here.", body);
                    GUI.Label(new Rect(28, 150, 342, 28), "ENCOUNTER PAUSED", title);
                    GUI.Label(new Rect(28, 184, 342, 24), "Return to the supermarket when ready.", body);
                }
            }
            if (player) { GUI.Label(new Rect(20, Screen.height - 54, 100, 25), "STAMINA", body); GUI.Box(new Rect(110, Screen.height - 49, 180, 16), GUIContent.none); GUI.color = new Color(.3f, .9f, .55f); GUI.DrawTexture(new Rect(112, Screen.height - 47, 176 * player.Stamina01, 12), Texture2D.whiteTexture); GUI.color = Color.white; }
            if (health)
            {
                float health01 = health.maxHealth > 0 ? health.CurrentHealth / (float)health.maxHealth : 0;
                if (!healthBarEmptyArt) healthBarEmptyArt = Resources.Load<Texture2D>("NightShiftArt/health_bar_empty");
                if (!healthBarGreenArt) healthBarGreenArt = Resources.Load<Texture2D>("NightShiftArt/health_bar_green");
                if (healthBarEmptyArt && healthBarGreenArt)
                {
                    const float x = 18f, width = 210f, height = 72f;
                    float y = Screen.height - 128f;
                    GUI.DrawTexture(new Rect(x, y, width, height), healthBarEmptyArt, ScaleMode.StretchToFill, true);
                    GUI.BeginGroup(new Rect(x + 17f, y + 22f, (width - 34f) * health01, 28f));
                    GUI.DrawTexture(new Rect(-17f, -22f, width, height), healthBarGreenArt, ScaleMode.StretchToFill, true);
                    GUI.EndGroup();
                    GUI.Label(new Rect(x + width - 48f, y + 28f, 44f, 24f), health.CurrentHealth.ToString(), body);
                }
                else
                {
                    GUI.color = new Color(0, 0, 0, .82f); GUI.Box(new Rect(18, Screen.height - 88, 278, 28), GUIContent.none); GUI.color = Color.white;
                    GUI.Label(new Rect(27, Screen.height - 85, 58, 22), "HP", body);
                    GUI.Box(new Rect(64, Screen.height - 81, 174, 15), GUIContent.none);
                    GUI.color = Color.Lerp(new Color(.85f, .12f, .1f), new Color(.43f, .83f, .55f), health01);
                    GUI.DrawTexture(new Rect(66, Screen.height - 79, 170 * health01, 11), Texture2D.whiteTexture); GUI.color = Color.white;
                    GUI.Label(new Rect(242, Screen.height - 85, 48, 22), health.CurrentHealth.ToString(), body);
                }
            }
            if (interactor && !string.IsNullOrEmpty(interactor.Prompt))
            {
                var component = interactor.Current as Component; Vector2 at = new Vector2(Screen.width * .5f, Screen.height - 112);
                if (component && Camera.main) { var world = Camera.main.WorldToScreenPoint(component.transform.position + Vector3.up * .9f); at = new Vector2(world.x, Screen.height - world.y); }
                float w = Mathf.Min(Screen.width - 32, Mathf.Max(210, interactor.Prompt.Length * 10)); GUI.Box(new Rect(Mathf.Clamp(at.x - w * .5f, 8, Screen.width - w - 8), Mathf.Clamp(at.y - 24, 8, Screen.height - 58), w, 38), interactor.Prompt);
            }
            if (state == GameState.Night && quest && !string.IsNullOrEmpty(quest.ObjectiveText))
            {
                GUI.color = new Color(0, 0, 0, .78f); GUI.Box(new Rect(12, 242, 370, 66), GUIContent.none); GUI.color = new Color(1f, .86f, .55f);
                GUI.Label(new Rect(28, 246, 342, 22), "OBJECTIVE", body); GUI.color = Color.white;
                GUI.Label(new Rect(28, 268, 342, 40), quest.ObjectiveText, new GUIStyle(body) { fontSize = 15, wordWrap = true });
            }
            if (showInventory) GUI.Box(new Rect(Screen.width - 230, 16, 214, 100), "INVENTORY\n" + string.Join("\n", inventory.Items));
            if (state == GameState.Paused) Overlay("PAUSED", "Resume", () => GameManager.Instance.PauseGame());
            else if (state == GameState.Escaped) { Overlay("YOU WIN", "Play again", () => GameManager.Instance.RestartLevel()); GUI.Label(new Rect(Screen.width / 2 - 210, Screen.height / 2 - 23, 420, 25), "Mira makes the last bus. Her mum is still waiting.", body); }
            if (state == GameState.Night && timer && timer.Running && monster && (monster.State == MonsterState.EyeContact || timer.Remaining < 5))
            {
                float pulse = .5f + .5f * Mathf.Sin(Time.unscaledTime * 9); GUI.color = Color.Lerp(new Color(1, .74f, .57f), new Color(1, .16f, .13f), pulse);
                GUI.Label(new Rect(Screen.width * .5f - 95, 30, 190, 54), Mathf.CeilToInt(timer.Remaining).ToString("00") + " SECONDS", title); GUI.color = Color.white;
            }
            DrawVignette(state);
            if (Application.isMobilePlatform && (state == GameState.Day || state == GameState.Night))
            {
                if (QuestManager.IsReading) { input.SetTouchMove(Vector2.zero); input.SetTouchSprint(false); quest.DrawDocument(); return; }
                touchControlsEnabled = GUI.Toggle(new Rect(Screen.width - 148, 15, 138, 28), touchControlsEnabled, "Touch controls");
                float y = Screen.height - 150;
                if (touchControlsEnabled)
                {
                    if (GUI.RepeatButton(new Rect(20, y, 110, 100), "MOVE")) { float dx = Event.current.mousePosition.x - 75; float dy = Event.current.mousePosition.y - (y + 50); input.SetTouchMove(Vector2.ClampMagnitude(new Vector2(dx, -dy) / 50, 1)); } else input.SetTouchMove(Vector2.zero);
                    if (GUI.RepeatButton(new Rect(Screen.width - 130, y, 110, 100), "SPRINT")) input.SetTouchSprint(true); else input.SetTouchSprint(false);
                    if (GUI.Button(new Rect(Screen.width - 255, y, 110, 65), "INTERACT")) input.QueueInteract(); if (GUI.Button(new Rect(Screen.width - 255, y + 68, 110, 32), "PAUSE")) GameManager.Instance.PauseGame();
                }
                else { input.SetTouchMove(Vector2.zero); input.SetTouchSprint(false); }
            }
            if (quest) quest.DrawDocument();
        }
        void DrawGameOverScreen()
        {
            if (!gameOverArt) gameOverArt = Resources.Load<Texture2D>("NightShiftArt/lose_page");
            if (invisibleButton == null) invisibleButton = GUIStyle.none;
            if (gameOverArt)
            {
                float scale = Mathf.Min(Screen.width / (float)gameOverArt.width, Screen.height / (float)gameOverArt.height);
                float width = gameOverArt.width * scale, height = gameOverArt.height * scale;
                var background = new Rect((Screen.width - width) * .5f, (Screen.height - height) * .5f, width, height);
                GUI.DrawTexture(background, gameOverArt, ScaleMode.StretchToFill, true);
                if (GUI.Button(RelativeRect(background, .33f, .61f, .34f, .19f), GUIContent.none, invisibleButton))
                    GameManager.Instance.RestartLevel();
                if (GUI.Button(RelativeRect(background, .37f, .80f, .27f, .14f), GUIContent.none, invisibleButton))
                    GameManager.Instance.ReturnToMenu();
                return;
            }
            Overlay(GameManager.Instance && GameManager.Instance.RunTimerExpired ? "TIME'S UP" : "CAUGHT", "Try Again", () => GameManager.Instance.RestartLevel());
            if (GUI.Button(new Rect(Screen.width / 2 - 130, Screen.height / 2 + 62, 260, 48), "Return to Menu", button))
                GameManager.Instance.ReturnToMenu();
        }
        void DrawWinScreen()
        {
            if (!winArt) winArt = Resources.Load<Texture2D>("NightShiftArt/win_page");
            if (invisibleButton == null) invisibleButton = GUIStyle.none;
            GUI.color = Color.black; GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture); GUI.color = Color.white;
            if (winArt)
            {
                float scale = Mathf.Min(Screen.width / (float)winArt.width, Screen.height / (float)winArt.height);
                float width = winArt.width * scale, height = winArt.height * scale;
                var background = new Rect((Screen.width - width) * .5f, (Screen.height - height) * .5f, width, height);
                GUI.DrawTexture(background, winArt, ScaleMode.StretchToFill, true);
                // Transparent hit regions over the art's baked-in PLAY AGAIN and MAIN MENU buttons.
                if (GUI.Button(RelativeRect(background, .415f, .768f, .168f, .074f), GUIContent.none, invisibleButton))
                    GameManager.Instance.RestartLevel();
                if (GUI.Button(RelativeRect(background, .415f, .857f, .168f, .062f), GUIContent.none, invisibleButton))
                    GameManager.Instance.ReturnToMenu();
                return;
            }
            Overlay("YOU WIN", "Play again", () => GameManager.Instance.RestartLevel());
            if (GUI.Button(new Rect(Screen.width / 2 - 130, Screen.height / 2 + 62, 260, 48), "Main Menu", button))
                GameManager.Instance.ReturnToMenu();
        }
        static Rect RelativeRect(Rect parent, float x, float y, float width, float height) =>
            new Rect(parent.x + parent.width * x, parent.y + parent.height * y, parent.width * width, parent.height * height);
        static Texture2D vignette;
        void DrawVignette(GameState state)
        {
            if (state != GameState.Night || !timer || !timer.Running) return;
            if (!vignette) { int width = 64, height = 64; vignette = new Texture2D(width, height, TextureFormat.RGBA32, false); vignette.filterMode = FilterMode.Bilinear; var pixels = new Color32[width * height]; for (int y = 0; y < height; y++) for (int x = 0; x < width; x++) { float d = Vector2.Distance(new Vector2(x, y), new Vector2(31.5f, 31.5f)) / 45f; float a = Mathf.Clamp01((d - .48f) * 1.75f); pixels[y * width + x] = new Color(1, 1, 1, a); } vignette.SetPixels32(pixels); vignette.Apply(); }
            float urgency = Mathf.Clamp01((6 - timer.Remaining) / 6f); if (monster && monster.State == MonsterState.Hyper) urgency = Mathf.Max(urgency, .42f);
            if (urgency <= 0) return; GUI.color = new Color(.5f + .5f * Mathf.Sin(Time.unscaledTime * 6), .06f, .08f, urgency * .72f); GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), vignette); GUI.color = Color.white;
        }
        void Overlay(string heading, string action, System.Action callback) { GUI.color = new Color(0, 0, 0, .85f); GUI.Box(new Rect(0, 0, Screen.width, Screen.height), ""); GUI.color = Color.white; GUI.Label(new Rect(Screen.width / 2 - 160, Screen.height / 2 - 80, 320, 50), heading, title); if (GUI.Button(new Rect(Screen.width / 2 - 85, Screen.height / 2, 170, 48), action, button)) callback(); }
    }

    public class AudioSourcePool : MonoBehaviour
    {
        AudioSource[] sources;
        AudioSource ambientSource;
        void Awake() { sources = new AudioSource[6]; for (int i = 0; i < sources.Length; i++) { sources[i] = gameObject.AddComponent<AudioSource>(); sources[i].playOnAwake = false; } }
        AudioSource Get() { foreach (var source in sources) if (source != ambientSource && !source.isPlaying) return source; foreach (var source in sources) if (source != ambientSource) { source.Stop(); return source; } return sources[0]; }
        public void Play(AudioClip clip, float volume = 1) { if (!clip) return; var source = Get(); source.loop = false; source.clip = clip; source.volume = volume; source.Play(); }
        public void PlayAmbience(AudioClip clip, float volume) { StopAmbience(); if (!clip) return; ambientSource = Get(); ambientSource.clip = clip; ambientSource.volume = volume; ambientSource.loop = true; ambientSource.Play(); }
        public void StopAmbience() { if (ambientSource) ambientSource.Stop(); ambientSource = null; }
        public void StopEffects()
        {
            if (sources == null) return;
            foreach (var source in sources) if (source && source != ambientSource) source.Stop();
        }
        public void Stop(AudioClip clip)
        {
            if (!clip || sources == null) return;
            foreach (var source in sources) if (source && source != ambientSource && source.clip == clip) source.Stop();
        }
    }
    public class AudioManager : MonoBehaviour
    {
        public AudioClip dayAmbience, nightAmbience, transitionCue, footsteps, monsterCue, heartbeat, hyperAlert, uiCue;
        public AudioSourcePool pool;
        public CashierAI monster;
        public InputController playerInput;
        float nextStep, nextPulse;
        bool wasHyper, wasInStore;
        void Awake()
        {
            if (!dayAmbience) dayAmbience = MakeAmbience("Warm shop hum", 110f, .035f, 3.5f, false);
            if (!nightAmbience) nightAmbience = MakeAmbience("Cold night drone", 47f, .055f, 4f, true);
            if (!transitionCue) transitionCue = MakeCue("Shutters slam", 155f, 39f, .32f);
            if (!footsteps) footsteps = MakeCue("Footsteps", 95f, 58f, .11f);
            if (!monsterCue) monsterCue = MakeCue("Monster breath", 72f, 32f, .4f);
            if (!heartbeat) heartbeat = MakeCue("Heartbeat", 78f, 48f, .16f);
            if (!hyperAlert) hyperAlert = MakeCue("Hyper alert", 390f, 115f, .22f);
            if (!uiCue) uiCue = MakeCue("UI chime", 680f, 940f, .10f);
        }
        public void PlayDay() => pool.PlayAmbience(dayAmbience, .5f);
        public void PlayNight() { pool.PlayAmbience(nightAmbience, .7f); }
        public void PlayCue(AudioClip clip) => pool.Play(clip);
        void Update()
        {
            bool inStore = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "MainSupermarket";
            var state = GameManager.Instance ? GameManager.Instance.State : GameState.Day;
            if (!inStore)
            {
                if (wasInStore || wasHyper) pool.StopEffects();
                pool.StopAmbience();
                wasHyper = false;
                wasInStore = false;
                return;
            }
            if (!wasInStore)
            {
                if (state == GameState.Night) PlayNight();
                else if (state == GameState.Day) PlayDay();
            }
            wasInStore = true;
            if (state == GameState.GameOver || state == GameState.Escaped)
            {
                pool.StopEffects(); pool.StopAmbience(); wasHyper = false; return;
            }
            if (state == GameState.Day || state == GameState.Paused)
            {
                if (state == GameState.Day && wasHyper) { pool.Stop(hyperAlert); pool.Stop(heartbeat); }
                if (state == GameState.Day) wasHyper = false;
                return;
            }
            if (playerInput && playerInput.Move.sqrMagnitude > .05f && Time.time >= nextStep)
            { pool.Play(footsteps, playerInput.Sprint ? .42f : .24f); nextStep = Time.time + (playerInput.Sprint ? .28f : .48f); }
            bool hyper = monster && monster.IsTransformed && monster.State == MonsterState.Hyper && monster.HasVisualOnPlayer;
            if (hyper && !wasHyper) pool.Play(hyperAlert, .8f);
            if (hyper && Time.time >= nextPulse) { pool.Play(heartbeat, .45f); nextPulse = Time.time + .9f; }
            if (!hyper && wasHyper) { pool.Stop(hyperAlert); pool.Stop(heartbeat); }
            wasHyper = hyper;
        }
        static AudioClip MakeAmbience(string clipName, float frequency, float volume, float seconds, bool uneasy)
        {
            const int rate = 22050; int count = Mathf.RoundToInt(rate * seconds); var data = new float[count];
            for (int i = 0; i < count; i++) { float t = i / (float)rate; float wave = Mathf.Sin(2 * Mathf.PI * frequency * t) * .55f + Mathf.Sin(2 * Mathf.PI * (frequency * (uneasy ? 1.414f : 1.5f)) * t) * .24f + Mathf.Sin(2 * Mathf.PI * 2.02f * t) * .12f; float breath = uneasy ? .68f + .32f * Mathf.Sin(2 * Mathf.PI * .18f * t) : 1f; data[i] = wave * breath * volume; }
            var clip = AudioClip.Create(clipName, count, 1, rate, false); clip.SetData(data, 0); return clip;
        }
        static AudioClip MakeCue(string clipName, float startHz, float endHz, float volume)
        {
            const int rate = 22050, count = 11025; var data = new float[count];
            for (int i = 0; i < count; i++) { float t = i / (float)rate; float p = t / (count / (float)rate); float hz = Mathf.Lerp(startHz, endHz, p); float envelope = Mathf.Sin(Mathf.PI * p) * (clipName == "Heartbeat" ? Mathf.Abs(Mathf.Sin(t * 10f)) : 1f); data[i] = Mathf.Sin(2 * Mathf.PI * hz * t) * envelope * volume; }
            var clip = AudioClip.Create(clipName, count, 1, rate, false); clip.SetData(data, 0); return clip;
        }
    }

    public class FlashlightAim : MonoBehaviour
    {
        Light2D beam; PlayerController player;
        void Awake() { beam = GetComponent<Light2D>(); player = GetComponentInParent<PlayerController>(); }
        void LateUpdate() { if (!beam || !player) return; beam.enabled = GameManager.Instance && GameManager.Instance.State == GameState.Night; if (player.Facing.sqrMagnitude > .01f) transform.rotation = Quaternion.Euler(0, 0, Vector2.SignedAngle(Vector2.up, player.Facing)); }
    }

    public class FluorescentFlicker : MonoBehaviour
    {
        Light2D lamp; float timer; bool off;
        public float dayIntensity = 1.2f;
        void Awake() { lamp = GetComponent<Light2D>(); }
        void Update()
        {
            if (!lamp) return; bool night = GameManager.Instance && GameManager.Instance.State == GameState.Night;
            if (!night) { lamp.enabled = true; lamp.intensity = dayIntensity; return; }
            timer -= Time.deltaTime;
            if (timer <= 0) { off = Random.value < .58f; lamp.enabled = !off; lamp.intensity = off ? 0 : Random.Range(.1f, .38f); timer = Random.Range(.035f, .35f); }
        }
    }

    public class DayNightSign : MonoBehaviour
    {
        SpriteRenderer sprite;
        void Awake() { sprite = GetComponent<SpriteRenderer>(); }
        void Update() { if (sprite) sprite.sprite = PixelArtFactory.Prop(GameManager.Instance && GameManager.Instance.State == GameState.Night ? "CLOSED sign" : "OPEN sign"); }
    }

    public class ExitVisual : MonoBehaviour
    {
        public ExitDoor door;
        SpriteRenderer sprite;
        void Awake() { sprite = GetComponent<SpriteRenderer>(); }
        void Update()
        {
            if (!sprite || !door || !door.inventory) return;
            bool unlocked = door.IsUnlocked;
            sprite.sprite = ArtSprites.Get(unlocked ? "exit_door" : "exit_locked", 96) ?? PixelArtFactory.Prop("Exit door");
            sprite.color = Color.white;
        }
    }

    public class PickupBob : MonoBehaviour
    {
        Vector3 rest; SpriteRenderer sprite;
        void Awake() { rest = transform.position; sprite = GetComponent<SpriteRenderer>(); }
        void Update() { transform.position = rest + Vector3.up * (Mathf.Sin(Time.time * 2.8f + rest.x) * .055f); if (sprite) sprite.color = Color.Lerp(Color.white, new Color(1f, .9f, .62f), .16f + .12f * Mathf.Sin(Time.time * 3.2f)); }
    }
}
