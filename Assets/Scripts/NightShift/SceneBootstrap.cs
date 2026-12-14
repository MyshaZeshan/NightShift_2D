using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace NightShiftLastCheckout
{
    public class CameraFollow : MonoBehaviour
    {
        public Transform target;
        public CashierAI monster;
        Vector3 velocity;
        MonsterState previousMonsterState;
        GameState previousGameState = GameState.Day;
        float shake;
        Vector2 boundsMin = new Vector2(-19f, -11f), boundsMax = new Vector2(18f, 18f);
        public void Pulse(float strength) { shake = Mathf.Max(shake, strength); }
        public void SetBounds(Vector2 min, Vector2 max) { boundsMin = min; boundsMax = max; velocity = Vector3.zero; }
        void LateUpdate()
        {
            if (!target) return;
            Vector3 desired = new Vector3(target.position.x, target.position.y, -10);
            if (Camera.main)
            {
                float halfHeight = Camera.main.orthographicSize;
                float halfWidth = halfHeight * Camera.main.aspect;
                float minX = boundsMin.x + halfWidth, maxX = boundsMax.x - halfWidth;
                float minY = boundsMin.y + halfHeight, maxY = boundsMax.y - halfHeight;
                desired.x = minX > maxX ? (boundsMin.x + boundsMax.x) * .5f : Mathf.Clamp(desired.x, minX, maxX);
                desired.y = minY > maxY ? (boundsMin.y + boundsMax.y) * .5f : Mathf.Clamp(desired.y, minY, maxY);
            }
            transform.position = Vector3.SmoothDamp(transform.position, desired, ref velocity, .16f);
            if (GameManager.Instance && GameManager.Instance.State == GameState.Night && previousGameState != GameState.Night) Pulse(.48f);
            if (GameManager.Instance) previousGameState = GameManager.Instance.State;
            if (GameManager.Instance && GameManager.Instance.State == GameState.Night && monster)
            {
                if (monster.State == MonsterState.Hyper && previousMonsterState != MonsterState.Hyper) Pulse(.28f);
                if (monster.State == MonsterState.Attack) Pulse(.55f);
                previousMonsterState = monster.State;
            }
            if (shake > .01f) { transform.position += (Vector3)Random.insideUnitCircle * shake; shake = Mathf.MoveTowards(shake, 0, Time.deltaTime * 1.8f); }
        }
    }

    public static class SceneBootstrap
    {
        static bool listening, hasPendingSpawn, returningToSupermarket;
        static int builtSceneHandle = -1;
        static string builtSceneName;
        static Vector2 pendingSpawn;
        static GameObject managerObject, playerObject;
        static Camera gameCamera;
        static Light2D globalLight;
        static CashierAI cashier;
        static CameraFollow cameraFollow;
        static HUDController hudController;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetRuntimeState()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            listening = false;
            hasPendingSpawn = false;
            returningToSupermarket = false;
            builtSceneHandle = -1;
            builtSceneName = null;
            pendingSpawn = Vector2.zero;
            managerObject = null;
            playerObject = null;
            gameCamera = null;
            globalLight = null;
            cashier = null;
            cameraFollow = null;
            hudController = null;
            Time.timeScale = 1f;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Initialize()
        {
            if (!listening)
            {
                UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
                listening = true;
            }
            var activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (activeScene.IsValid() && activeScene.name != "MainMenu")
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu", UnityEngine.SceneManagement.LoadSceneMode.Single);
                return;
            }
            BuildLoadedScene(activeScene);
        }

        static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode) => BuildLoadedScene(scene);

        static bool IsMainScene(string sceneName) => sceneName == "MainSupermarket" || sceneName == "SampleScene";

        static void BuildLoadedScene(UnityEngine.SceneManagement.Scene scene)
        {
            int sceneId = scene.GetHashCode();
            if (!scene.IsValid() || (sceneId == builtSceneHandle && scene.name == builtSceneName)) return;
            builtSceneHandle = sceneId; builtSceneName = scene.name;
            EnsurePersistentCore();
            DisableDuplicateScenePresentation();
            if (scene.name == "MainMenu")
            {
                if (playerObject) playerObject.SetActive(false);
                if (cashier) cashier.gameObject.SetActive(false);
                if (hudController) hudController.enabled = false;
                if (cameraFollow) cameraFollow.enabled = false;
                var menu = new GameObject("After Closing Main Menu");
                menu.AddComponent<MainMenuController>();
                return;
            }
            if (playerObject) playerObject.SetActive(true);
            if (hudController) hudController.enabled = true;
            if (cameraFollow) cameraFollow.enabled = true;
            if (hasPendingSpawn)
            {
                PlacePlayer(pendingSpawn);
                hasPendingSpawn = false;
            }
            else if (scene.name == "MainSupermarket" || scene.name == "SampleScene") PlacePlayer(StoreLayoutBuilder.PlayerStart);
            else PlacePlayer(new Vector2(0f, -2.7f));

            bool mainStore = IsMainScene(scene.name);
            if (!mainStore && GameManager.Instance.State == GameState.Night)
                GameManager.Instance.Timer?.PauseTimer();
            if (cashier)
            {
                cashier.gameObject.SetActive(mainStore);
                if (mainStore && returningToSupermarket)
                {
                    cashier.ResumePatrol();
                    GameManager.Instance.Timer?.ResumeTimer();
                    returningToSupermarket = false;
                }
            }
            if (cameraFollow)
            {
                cameraFollow.target = playerObject.transform;
                cameraFollow.monster = cashier;
                cameraFollow.SetBounds(mainStore ? new Vector2(-19f, -11f) : new Vector2(-8f, -6f),
                    mainStore ? new Vector2(18f, 9f) : new Vector2(8f, 6f));
            }
            if (mainStore)
                StoreLayoutBuilder.Build(GameManager.Instance.PlayerShoppingList, GameManager.Instance.PlayerInventory, GameManager.Instance.Timer, cashier);
            else
                RoomLayoutBuilder.Build(scene.name);
            if (QuestManager.Instance) QuestManager.Instance.SpawnForScene(scene.name);
        }

        static void EnsurePersistentCore()
        {
            if (GameManager.Instance && playerObject) return;
            managerObject = new GameObject("Persistent Game Systems");
            var manager = managerObject.AddComponent<GameManager>();
            var list = managerObject.AddComponent<ShoppingList>(); list.Configure("Apples", "Milk", "Bread", "Cereal", "Coffee");
            var inventory = managerObject.AddComponent<Inventory>();
            var timer = managerObject.AddComponent<CountdownTimer>(); timer.duration = 20f; timer.Expired += manager.OnEncounterTimerExpired;
            var runTimer = managerObject.AddComponent<GameRunTimer>();
            var quest = managerObject.AddComponent<QuestManager>(); quest.inventory = inventory;
            var pool = managerObject.AddComponent<AudioSourcePool>(); var audio = managerObject.AddComponent<AudioManager>(); audio.pool = pool;

            gameCamera = Camera.main;
            if (!gameCamera)
            {
                var cameraObject = new GameObject("Main Camera"); cameraObject.tag = "MainCamera";
                gameCamera = cameraObject.AddComponent<Camera>();
            }
            gameCamera.orthographic = true; gameCamera.orthographicSize = 7f;
            gameCamera.backgroundColor = new Color(.045f, .055f, .075f);
            gameCamera.transparencySortMode = TransparencySortMode.CustomAxis;
            gameCamera.transparencySortAxis = new Vector3(0, 1, 0);
            if (!gameCamera.GetComponent<AudioListener>()) gameCamera.gameObject.AddComponent<AudioListener>();
            gameCamera.transform.SetParent(managerObject.transform, true);

            globalLight = null;
            foreach (var candidate in Object.FindObjectsByType<Light2D>())
                if (candidate.lightType == Light2D.LightType.Global) { globalLight = candidate; break; }
            if (!globalLight)
            {
                var lightObject = new GameObject("Global 2D Light"); globalLight = lightObject.AddComponent<Light2D>();
                globalLight.lightType = Light2D.LightType.Global; globalLight.intensity = 1f;
            }
            globalLight.transform.SetParent(managerObject.transform, true);

            cashier = CreateCashier(); cashier.transform.SetParent(managerObject.transform, true);
            cashier.patrolPoints = CreatePatrolPoints(managerObject.transform);
            var dayNight = managerObject.AddComponent<DayNightController>(); dayNight.globalLight = globalLight; dayNight.cashier = cashier;
            manager.Initialize(dayNight, timer, runTimer);
            manager.StateChanged += state => { if (state == GameState.Night) audio.PlayNight(); else if (state == GameState.Day) audio.PlayDay(); };
            audio.PlayDay(); audio.monster = cashier;

            playerObject = Make("Player", StoreLayoutBuilder.PlayerStart, Vector2.one, Color.white, false, 10);
            CharacterArt.BuildPlayer(playerObject);
            var body = playerObject.AddComponent<Rigidbody2D>(); body.gravityScale = 0; body.constraints = RigidbodyConstraints2D.FreezeRotation;
            var playerCollider = playerObject.AddComponent<CapsuleCollider2D>(); playerCollider.size = new Vector2(.72f, .72f); playerCollider.offset = new Vector2(0f, .38f);
            var input = playerObject.AddComponent<MobileInputController>(); playerObject.AddComponent<PlayerController>();
            var interactor = playerObject.AddComponent<PlayerInteractor>(); interactor.range = 2.2f;
            var health = playerObject.AddComponent<PlayerHealth>(); manager.RegisterPlayerHealth(health);
            CreateFlashlight(playerObject);
            playerObject.transform.SetParent(managerObject.transform, true);

            cameraFollow = gameCamera.GetComponent<CameraFollow>() ?? gameCamera.gameObject.AddComponent<CameraFollow>();
            cameraFollow.target = playerObject.transform; cameraFollow.monster = cashier;
            audio.playerInput = input;
            hudController = managerObject.AddComponent<HUDController>(); hudController.list = list; hudController.interactor = interactor;
            hudController.player = playerObject.GetComponent<PlayerController>(); hudController.timer = timer; hudController.runTimer = runTimer;
            hudController.inventory = inventory; hudController.input = input; hudController.monster = cashier; hudController.health = health; hudController.quest = quest;
            SetupObstacles(cashier, playerObject);
            cashier.gameObject.SetActive(false);
            Object.DontDestroyOnLoad(managerObject);
        }

        static void DisableDuplicateScenePresentation()
        {
            // MainSupermarket has an editor-authored camera/light template. Once the first
            // camera and global light have been adopted by the persistent core, later scene
            // loads must not leave another listener or global light active beside them.
            foreach (var camera in Object.FindObjectsByType<Camera>())
            {
                if (camera == gameCamera) continue;
                camera.enabled = false;
                var listener = camera.GetComponent<AudioListener>();
                if (listener) listener.enabled = false;
            }
            foreach (var listener in Object.FindObjectsByType<AudioListener>())
                if (listener && (!gameCamera || listener.gameObject != gameCamera.gameObject)) listener.enabled = false;
            foreach (var light in Object.FindObjectsByType<Light2D>())
                if (light && light.lightType == Light2D.LightType.Global && light != globalLight) light.enabled = false;
        }

        static void PlacePlayer(Vector2 position)
        {
            if (!playerObject) return;
            playerObject.transform.position = position;
            var body = playerObject.GetComponent<Rigidbody2D>(); if (body) { body.position = position; body.linearVelocity = Vector2.zero; }
        }

        public static void TransitionTo(string sceneName, Vector2 spawn)
        {
            pendingSpawn = spawn; hasPendingSpawn = true;
            string currentScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (!IsMainScene(sceneName))
            {
                if (IsMainScene(currentScene))
                {
                    if (GameManager.Instance && GameManager.Instance.State == GameState.Night)
                        GameManager.Instance.Timer?.PauseTimer();
                    if (cashier) cashier.LeaveSupermarket();
                    returningToSupermarket = true;
                }
                FireProjectile.ClearAll();
                if (cashier) cashier.gameObject.SetActive(false);
            }
            else if (!IsMainScene(currentScene)) returningToSupermarket = true;
            UnityEngine.SceneManagement.SceneManager.LoadScene(sceneName);
        }

        public static void ResetForRestart()
        {
            builtSceneHandle = -1; builtSceneName = null; hasPendingSpawn = false; returningToSupermarket = false;
            managerObject = null; playerObject = null; gameCamera = null; globalLight = null; cashier = null; cameraFollow = null;
        }

        static CashierAI CreateCashier()
        {
            var obj = Make("Cashier", StoreLayoutBuilder.CashierStart, Vector2.one, Color.white, false, 10); obj.transform.localScale = Vector3.one;
            var body = obj.AddComponent<Rigidbody2D>(); body.gravityScale = 0; body.constraints = RigidbodyConstraints2D.FreezeRotation; body.collisionDetectionMode = CollisionDetectionMode2D.Continuous; var bodyCollider = obj.AddComponent<CapsuleCollider2D>(); bodyCollider.size = new Vector2(.85f, 1.1f); bodyCollider.offset = new Vector2(0, .55f);
            var eyes = CharacterArt.BuildCashier(obj);
            var ai = obj.AddComponent<CashierAI>(); ai.detector = obj.AddComponent<EyeContactDetector>(); ai.detector.eye = eyes; return ai;
        }

        static Transform[] CreatePatrolPoints(Transform parent)
        {
            Vector2[] route =
            {
                new Vector2(-14.5f, 3.5f), new Vector2(-7f, 3.5f), new Vector2(0f, 3.5f), new Vector2(7f, 3.5f), new Vector2(14.5f, 3.5f),
                new Vector2(14.5f, 0f), new Vector2(14.5f, -3.5f), new Vector2(14.5f, -6.5f), new Vector2(7f, -6.5f), new Vector2(0f, -6.5f),
                new Vector2(-7f, -6.5f), new Vector2(-14.5f, -6.5f), new Vector2(-14.5f, -3.5f), new Vector2(-14.5f, 0f)
            };
            var root = new GameObject("Cashier Patrol Route"); root.transform.SetParent(parent, false);
            var points = new Transform[route.Length];
            for (int i = 0; i < route.Length; i++)
            {
                var point = new GameObject("Patrol Point " + (i + 1));
                point.transform.SetParent(root.transform, false); point.transform.position = route[i]; points[i] = point.transform;
            }
            return points;
        }

        static void SetupObstacles(CashierAI cashier, GameObject player)
        {
            cashier.player = player.transform; cashier.detector.target = player.transform; cashier.detector.obstacleMask = 1 << 2; cashier.detector.range = 10; cashier.detector.halfAngle = 25;
        }

        static GameObject Make(string name, Vector2 position, Vector2 size, Color color, bool collider, int order, int layer = 0)
        {
            var obj = new GameObject(name); obj.transform.position = position; obj.transform.localScale = size; obj.layer = layer;
            var renderer = obj.AddComponent<SpriteRenderer>(); renderer.sprite = ArtSprites.Prop(name) ?? PixelArtFactory.Prop(name); renderer.color = color; renderer.sortingOrder = order; renderer.spriteSortPoint = SpriteSortPoint.Pivot;
            if (collider) { var box = obj.AddComponent<BoxCollider2D>(); box.size = Vector2.one; }
            if (order >= 0 && name != "Store floor") obj.AddComponent<YSort>().baseOrder = order;
            return obj;
        }
        public static Sprite GetPrimitiveSprite() => PixelArtFactory.Prop("Aisle shelf");
        static void CreateFlashlight(GameObject player)
        {
            var cone = new GameObject("Mira's flashlight cone"); cone.transform.SetParent(player.transform, false); cone.transform.localPosition = new Vector3(0, .3f, 0);
            var light = cone.AddComponent<Light2D>(); light.lightType = Light2D.LightType.Freeform; light.color = new Color(.72f, .86f, 1f); light.intensity = 1.8f; light.falloffIntensity = .75f; light.shadowsEnabled = true; light.shadowIntensity = .82f;
            light.SetShapePath(new[] { Vector3.zero, new Vector3(-1.05f, 1.15f), new Vector3(-.75f, 3.1f), Vector3.up * 5.6f, new Vector3(.75f, 3.1f), new Vector3(1.05f, 1.15f) });
            cone.AddComponent<FlashlightAim>();
        }
    }
}
