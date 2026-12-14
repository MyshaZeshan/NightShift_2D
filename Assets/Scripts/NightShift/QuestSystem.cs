using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace NightShiftLastCheckout
{
    public enum QuestStage { Inactive, ReadRules, FindLetter1, FindLetter2, FindKey, ReachExit }

    /// <summary>
    /// Persistent letter quest: checkout -> rules note -> letter 1 (aisles) -> letter 2 (Freezer Room) -> Exit Key (Storage Room) -> exit.
    /// Lives on the persistent manager object, so progress survives room scene transitions.
    /// </summary>
    public sealed class QuestManager : MonoBehaviour
    {
        public const string ExitKeyItem = "Exit Key";
        public const string Letter2Scene = "FreezerRoom";
        public const string KeyScene = "StorageRoom";
        public static readonly Vector2 Letter2Position = new Vector2(2.4f, 1.4f);   // between the centre and east chest freezers
        public static readonly Vector2 KeyPosition = new Vector2(0f, 1.4f);         // open floor between the stock shelves and boxes

        public static QuestManager Instance { get; private set; }
        public static bool IsReading => Instance && Instance.openDocument != null;
        /// <summary>True while a document is open or was closed this/last frame, so the closing click never re-triggers a world interaction.</summary>
        public static bool BlocksInteraction => Instance && (Instance.openDocument != null || Time.frameCount <= Instance.closedFrame + 1);

        public QuestStage Stage { get; private set; } = QuestStage.Inactive;
        public Inventory inventory;

        Vector2 letter1Position;
        bool letter1Placed;
        string openDocument;
        float openedAt;
        int closedFrame = -10;
        float timeScaleBeforeReading = 1f;
        GameObject letter1Object, letter2Object, keyObject;
        static readonly Dictionary<string, Texture2D> documents = new Dictionary<string, Texture2D>();
        GUIStyle closeStyle, hintStyle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; documents.Clear(); }

        void Awake() { Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            if (GameManager.Instance) GameManager.Instance.StateChanged += OnGameStateChanged;
        }

        void OnGameStateChanged(GameState state)
        {
            // Day is set by BeginRun / ReturnToMenu: a fresh run clears all quest progress.
            if (state == GameState.Day) ResetQuest();
            // Night starts exactly once per run, when the groceries are handed to the cashier.
            else if (state == GameState.Night && Stage == QuestStage.Inactive)
            {
                Stage = QuestStage.ReadRules;
                OpenDocument("quest_note1");
            }
        }

        public void ResetQuest()
        {
            if (openDocument != null) { openDocument = null; Time.timeScale = 1f; }
            Stage = QuestStage.Inactive; letter1Placed = false;
            DestroySpawned(ref letter1Object); DestroySpawned(ref letter2Object); DestroySpawned(ref keyObject);
        }

        static void DestroySpawned(ref GameObject obj) { if (obj) Destroy(obj); obj = null; }

        // ---------- Documents (pause gameplay while open) ----------

        public void OpenDocument(string key)
        {
            if (openDocument != null) return;
            openDocument = key; openedAt = Time.unscaledTime;
            timeScaleBeforeReading = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
        }

        public void CloseDocument()
        {
            if (openDocument == null) return;
            string closed = openDocument;
            openDocument = null; closedFrame = Time.frameCount;
            Time.timeScale = timeScaleBeforeReading;
            if (closed == "quest_note1" && Stage == QuestStage.ReadRules) { Stage = QuestStage.FindLetter1; PlaceLetter1(); }
            else if (closed == "quest_riddle1" && Stage == QuestStage.FindLetter1) Stage = QuestStage.FindLetter2;
            else if (closed == "quest_riddle2" && Stage == QuestStage.FindLetter2) Stage = QuestStage.FindKey;
        }

        /// <summary>Called by the HUD before it handles pause, so Escape/E closes the open letter instead.</summary>
        public bool HandleReadingInput(InputController input)
        {
            if (openDocument == null || !input) return false;
            bool close = input.ConsumePause() | input.ConsumeInteract();
            input.ConsumeInventory();
            if (close && Time.unscaledTime - openedAt > .2f) CloseDocument();
            return true;
        }

        public void ReadLetter(int index)
        {
            if (index == 1 && Stage >= QuestStage.FindLetter1) OpenDocument("quest_riddle1");
            else if (index == 2 && Stage >= QuestStage.FindLetter2) OpenDocument("quest_riddle2");
        }

        public void CollectKey()
        {
            if (Stage != QuestStage.FindKey || (inventory && inventory.Contains(ExitKeyItem))) return;
            if (inventory) inventory.Add(ExitKeyItem);
            Stage = QuestStage.ReachExit;
            DestroySpawned(ref keyObject);
        }

        public bool HasExitKey => inventory && inventory.Contains(ExitKeyItem);

        // ---------- World objects ----------

        void PlaceLetter1()
        {
            if (letter1Placed) return;
            var points = StoreLayoutBuilder.ProductSpawnPoints;
            letter1Position = points.Count > 0 ? points[Random.Range(0, points.Count)] : new Vector2(-2f, 0f);
            letter1Placed = true;
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "MainSupermarket") SpawnForScene("MainSupermarket");
        }

        /// <summary>Called by SceneBootstrap after a scene's layout is built; respawns quest objects for the current progress.</summary>
        public void SpawnForScene(string sceneName)
        {
            if (sceneName == "MainSupermarket" && letter1Placed && Stage >= QuestStage.FindLetter1 && !letter1Object)
                letter1Object = SpawnPickup("Letter 1 (sealed)", letter1Position, "quest_letter", .8f, .95f, p => p.letterIndex = 1);
            if (sceneName == Letter2Scene && Stage >= QuestStage.FindLetter2 && !letter2Object)
                letter2Object = SpawnPickup("Letter 2 (sealed)", Letter2Position, "quest_letter", .8f, .95f, p => p.letterIndex = 2);
            if (sceneName == KeyScene && Stage == QuestStage.FindKey && !HasExitKey && !keyObject)
                keyObject = SpawnPickup("Exit Key", KeyPosition, "quest_key", .75f, .95f, p => p.isKey = true);
        }

        static GameObject SpawnPickup(string name, Vector2 position, string art, float width, float height, System.Action<QuestPickup> setup)
        {
            var obj = new GameObject(name); obj.transform.position = position;
            // TransparentFX layer: still found by the interactor (~0 mask) but outside the obstacle (2) and
            // player (0) masks, so it never blocks sight lines, pathfinding or fire projectiles.
            obj.layer = 1;
            var renderer = obj.AddComponent<SpriteRenderer>();
            renderer.sprite = ArtSprites.Get(art, 64, true) ?? PixelArtFactory.Prop(name);
            renderer.spriteSortPoint = SpriteSortPoint.Pivot; renderer.sortingOrder = 20;
            float scale = Mathf.Min(width / Mathf.Max(.01f, renderer.sprite.bounds.size.x), height / Mathf.Max(.01f, renderer.sprite.bounds.size.y));
            obj.transform.localScale = new Vector3(scale, scale, 1f);
            obj.AddComponent<YSort>().baseOrder = 20;
            var collider = obj.AddComponent<CircleCollider2D>(); collider.isTrigger = true; collider.radius = .45f / scale;
            var pickup = obj.AddComponent<QuestPickup>(); setup(pickup);
            obj.AddComponent<PickupBob>();
            // A faint glow so the item can be found in the dark store.
            var glow = new GameObject("Quest item glow"); glow.transform.SetParent(obj.transform, false);
            var light = glow.AddComponent<Light2D>(); light.lightType = Light2D.LightType.Point;
            light.color = new Color(1f, .86f, .55f); light.intensity = .7f; light.pointLightOuterRadius = 1.3f; light.pointLightInnerRadius = .1f;
            return obj;
        }

        // ---------- HUD ----------

        public string ObjectiveText
        {
            get
            {
                switch (Stage)
                {
                    case QuestStage.ReadRules: return "Read the note left at the checkout.";
                    case QuestStage.FindLetter1: return "Search the grocery aisles for a sealed letter.";
                    case QuestStage.FindLetter2: return "Solve the riddle: find what holds the cold and search there.";
                    case QuestStage.FindKey: return "Solve the riddle: find where boxes and supplies are kept.";
                    case QuestStage.ReachExit: return "You have the Exit Key. Unlock the main exit.";
                    default: return null;
                }
            }
        }

        /// <summary>Drawn last by HUDController so the document sits above every other HUD element.</summary>
        public void DrawDocument()
        {
            if (openDocument == null) return;
            if (!documents.TryGetValue(openDocument, out var art) || !art)
            {
                art = Resources.Load<Texture2D>("NightShiftArt/" + openDocument);
                if (art) art.filterMode = FilterMode.Bilinear; // the text is downscaled; smooth sampling keeps it readable
                documents[openDocument] = art;
            }
            GUI.color = new Color(0, 0, 0, .86f); GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture); GUI.color = Color.white;
            float maxHeight = Screen.height - 110f, maxWidth = Screen.width - 40f;
            Rect page;
            if (art)
            {
                float scale = Mathf.Min(maxWidth / art.width, maxHeight / art.height);
                float w = art.width * scale, h = art.height * scale;
                page = new Rect((Screen.width - w) * .5f, 20f, w, h);
                GUI.DrawTexture(page, art, ScaleMode.StretchToFill, true);
            }
            else
            {
                page = new Rect(Screen.width * .5f - 200, 40, 400, 200);
                GUI.Box(page, "Missing document art: " + openDocument);
            }
            if (closeStyle == null)
            {
                closeStyle = new GUIStyle(GUI.skin.button) { fontSize = 18, fontStyle = FontStyle.Bold };
                hintStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(.85f, .82f, .75f) } };
            }
            var closeRect = new Rect(Screen.width * .5f - 80, page.yMax + 14, 160, 40);
            if (GUI.Button(closeRect, "Close", closeStyle) && Time.unscaledTime - openedAt > .2f) CloseDocument();
            GUI.Label(new Rect(Screen.width * .5f - 200, closeRect.yMax + 2, 400, 22), "E / Esc to close", hintStyle);
        }
    }

    /// <summary>A quest letter or the Exit Key lying in a room.</summary>
    public sealed class QuestPickup : MonoBehaviour, IInteractable
    {
        public int letterIndex;
        public bool isKey;
        bool read;

        bool AlreadyRead => read || (QuestManager.Instance &&
            QuestManager.Instance.Stage >= (letterIndex == 1 ? QuestStage.FindLetter2 : QuestStage.FindKey));
        public string PromptText => isKey ? "Take the Exit Key [E]" : (AlreadyRead ? "Read the letter again [E]" : "Read the letter [E]");
        public bool IsAvailable => QuestManager.Instance && GameManager.Instance &&
            (GameManager.Instance.State == GameState.Night || GameManager.Instance.State == GameState.Day) &&
            (!isKey || QuestManager.Instance.Stage == QuestStage.FindKey);

        public void Interact()
        {
            var quest = QuestManager.Instance; if (!quest) return;
            if (isKey) { quest.CollectKey(); return; }
            read = true; quest.ReadLetter(letterIndex);
        }
    }
}
