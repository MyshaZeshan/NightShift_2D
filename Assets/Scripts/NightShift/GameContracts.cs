using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace NightShiftLastCheckout
{
    public enum GameState { Day, Night, Escaped, GameOver, Paused }
    // The original CRC states remain available; the additional states describe the ranged AI loop.
    public enum MonsterState { Patrol, Suspicious, EyeContact, Hyper, Attack, Detect, Chase, Search, ReturnToPatrol }

    public interface IInteractable
    {
        string PromptText { get; }
        bool IsAvailable { get; }
        void Interact();
    }

    [CreateAssetMenu(menuName = "Night Shift/Item")]
    public class ItemData : ScriptableObject
    {
        public string itemName = "Product";
        public Color displayColor = Color.white;
    }

    public class Inventory : MonoBehaviour
    {
        readonly HashSet<string> items = new HashSet<string>();
        public event Action Changed;
        public bool HasKeyCard => items.Contains("Key Card");
        public bool Contains(string item) => items.Contains(item);
        public void Add(string item) { if (items.Add(item)) Changed?.Invoke(); }
        public void Clear() { if (items.Count == 0) return; items.Clear(); Changed?.Invoke(); }
        public IReadOnlyCollection<string> Items => items;
    }

    public class ShoppingList : MonoBehaviour
    {
        readonly HashSet<string> required = new HashSet<string>();
        readonly HashSet<string> completed = new HashSet<string>();
        readonly Dictionary<string, Vector2> productLocations = new Dictionary<string, Vector2>();
        public event Action Changed;
        public bool IsComplete => required.Count > 0 && completed.Count == required.Count;
        public int Count => completed.Count;
        public int Total => required.Count;
        public IEnumerable<string> Required => required;
        public IEnumerable<string> Completed => completed;
        public bool IsCompleted(string item) => completed.Contains(item);
        public void RandomizeProductLocations(IReadOnlyList<Vector2> possibleLocations)
        {
            productLocations.Clear();
            if (possibleLocations == null || possibleLocations.Count == 0) return;
            var items = new List<string>(required);
            var locations = new List<Vector2>(possibleLocations);
            for (int i = items.Count - 1; i > 0; i--)
            {
                int swap = UnityEngine.Random.Range(0, i + 1);
                (items[i], items[swap]) = (items[swap], items[i]);
            }
            for (int i = locations.Count - 1; i > 0; i--)
            {
                int swap = UnityEngine.Random.Range(0, i + 1);
                (locations[i], locations[swap]) = (locations[swap], locations[i]);
            }
            int count = Mathf.Min(items.Count, locations.Count);
            for (int i = 0; i < count; i++) productLocations[items[i]] = locations[i];
        }
        public Vector2 ProductLocation(string item, Vector2 fallback) =>
            productLocations.TryGetValue(item, out var position) ? position : fallback;
        public void Configure(params string[] items) { required.Clear(); completed.Clear(); foreach (var item in items) required.Add(item); Changed?.Invoke(); }
        public bool CompleteItem(string item) { if (!required.Contains(item) || !completed.Add(item)) return false; Changed?.Invoke(); return true; }
        public void ResetProgress() { if (completed.Count == 0) return; completed.Clear(); Changed?.Invoke(); }
    }

    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }
        public GameState State { get; private set; } = GameState.Day;
        public event Action<GameState> StateChanged;
        DayNightController dayNight;
        CountdownTimer timer;
        GameRunTimer runTimer;
        PlayerHealth playerHealth;
        CashierAI cashier;
        public bool RunTimerExpired => runTimer && runTimer.HasExpired;
        public GameRunTimer RunTimer => runTimer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSingleton() => Instance = null;

        public void Initialize(DayNightController presentation, CountdownTimer countdown, GameRunTimer runCountdown)
        {
            Instance = this; dayNight = presentation; timer = countdown; runTimer = runCountdown; cashier = presentation ? presentation.cashier : null;
            if (runTimer) runTimer.Expired += OnRunTimerExpired;
        }
        void Awake()
        {
            if (Instance && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        public void StartNight() { if (State != GameState.Day) return; SetState(GameState.Night); dayNight?.StartNight(); timer?.StartTimer(); }
        public void BeginRun()
        {
            Time.timeScale = 1f;
            PlayerInventory?.Clear(); PlayerShoppingList?.ResetProgress();
            PlayerShoppingList?.RandomizeProductLocations(StoreLayoutBuilder.ProductSpawnPoints);
            if (playerHealth) playerHealth.ResetHealth();
            timer?.Resolve(); dayNight?.ResetDay();
            runTimer?.StartTimer();
            SetState(GameState.Day);
            SceneBootstrap.TransitionTo("MainSupermarket", StoreLayoutBuilder.PlayerStart);
        }
        void OnRunTimerExpired() => PlayerCaught();
        public void OnEncounterTimerExpired()
        {
            if (State == GameState.Night && cashier && cashier.CanCatchPlayerNow)
                PlayerCaught();
        }
        public void RegisterPlayerHealth(PlayerHealth value) { playerHealth = value; }
        public void PlayerCaught() { if (State == GameState.GameOver || State == GameState.Escaped) return; SetState(GameState.GameOver); timer?.StopTimer(); runTimer?.StopTimer(); FireProjectile.ClearAll(); }
        public void CompleteLevel() { if (State == GameState.GameOver) return; SetState(GameState.Escaped); timer?.StopTimer(); runTimer?.StopTimer(); FireProjectile.ClearAll(); }
        public CountdownTimer Timer => timer;
        public Inventory PlayerInventory => GetComponent<Inventory>();
        public ShoppingList PlayerShoppingList => GetComponent<ShoppingList>();
        public void RestartLevel()
        {
            BeginRun();
        }
        public void ReturnToMenu()
        {
            Time.timeScale = 1f;
            timer?.StopTimer();
            runTimer?.StopTimer();
            FireProjectile.ClearAll();
            dayNight?.ResetDay();
            SetState(GameState.Day);
            SceneBootstrap.TransitionTo("MainMenu", Vector2.zero);
        }
        public void PauseGame() { if (QuestManager.IsReading) return; if (State == GameState.Paused) { Time.timeScale = 1; SetState(previous); } else if (State == GameState.Day || State == GameState.Night) { previous = State; Time.timeScale = 0; SetState(GameState.Paused); } }
        GameState previous;
        void SetState(GameState value) { State = value; StateChanged?.Invoke(value); }
        void OnDestroy() { if (Instance == this) Instance = null; }
    }

    public class DayNightController : MonoBehaviour
    {
        public Color dayColor = new Color(1f, .91f, .72f);
        public Color nightColor = new Color(.27f, .32f, .53f);
        public Light2D globalLight;
        public CashierAI cashier;
        bool transitioning;
        float dayIntensity = 1f;
        public float nightIntensity = .12f;
        void Start() { if (globalLight) { dayIntensity = globalLight.intensity; globalLight.color = dayColor; } }
        public void StartNight() { if (!transitioning) StartCoroutine(Transition()); }
        public void ResetDay()
        {
            StopAllCoroutines(); transitioning = false;
            if (cashier) { cashier.gameObject.SetActive(true); cashier.ResetForDay(); }
            if (globalLight) { globalLight.color = dayColor; globalLight.intensity = dayIntensity; }
        }
        System.Collections.IEnumerator Transition()
        {
            transitioning = true; if (cashier) cashier.Transform(); float duration = 2f;
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                float progress = t / duration;
                if (globalLight) { float flicker = progress > .72f && UnityEngine.Random.value < .12f ? .12f : 1f; globalLight.color = Color.Lerp(dayColor, nightColor, progress); globalLight.intensity = Mathf.Lerp(dayIntensity, nightIntensity, progress) * flicker; }
                yield return null;
            }
            if (globalLight) { globalLight.color = nightColor; globalLight.intensity = nightIntensity; }
            transitioning = false;
        }
    }

    public class CountdownTimer : MonoBehaviour
    {
        public float duration = 20f;
        public float Remaining { get; private set; }
        public bool Running { get; private set; }
        public bool HasExpired { get; private set; }
        public event Action Expired;
        public void StartTimer() { Remaining = duration; HasExpired = false; Running = true; }
        public void StopTimer() { Running = false; }
        public void PauseTimer() { Running = false; }
        public void ResumeTimer() { if (Remaining > 0f) Running = true; }
        public void Resolve() { Running = false; HasExpired = false; Remaining = duration; }
        void Update()
        {
            if (!Running) return;
            string scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (GameManager.Instance && GameManager.Instance.State == GameState.Paused) return;
            if (!GameManager.Instance || GameManager.Instance.State != GameState.Night ||
                (scene != "MainSupermarket" && scene != "SampleScene"))
            { Running = false; return; }
            Remaining = Mathf.Max(0, Remaining - Time.deltaTime);
            if (Remaining <= 0) { Running = false; HasExpired = true; Expired?.Invoke(); }
        }
    }
}
