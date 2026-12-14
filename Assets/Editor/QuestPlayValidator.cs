#if UNITY_EDITOR
using System.Linq;
using NightShiftLastCheckout;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Automated Play-mode check of the letter quest:
/// checkout -> rules note (paused) -> letter 1 in aisles -> riddle 1 -> letter 2 in FreezerRoom -> riddle 2
/// -> Exit Key in StorageRoom -> exit door -> win, plus persistence, duplicate and restart checks.
/// Menu: Night Shift/Validate Letter Quest (Play Mode). Batch: -executeMethod QuestPlayValidator.RunBatch
/// </summary>
public static class QuestPlayValidator
{
    static int step;
    static bool batch;
    static double deadline, waitUntil;
    static int waitFrames;
    static float timerSnapshot;
    static Vector2 letter1Position;
    static GameManager manager;
    static QuestManager quest;
    static PlayerController player;
    static PlayerInteractor interactor;
    static InputController input;

    [MenuItem("Night Shift/Validate Letter Quest (Play Mode)")]
    public static void RunFromMenu() => Begin(false);
    public static void RunBatch() => Begin(true);

    static void Begin(bool exitWhenDone)
    {
        batch = exitWhenDone;
        if (!batch && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");
        step = 0; waitFrames = 0; waitUntil = 0; deadline = EditorApplication.timeSinceStartup + 120;
        EditorApplication.update += Tick;
        EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
    }

    static string Scene => SceneManager.GetActiveScene().name;
    static int Count(string name) => Object.FindObjectsByType<QuestPickup>().Count(p => p.name == name);
    static QuestPickup Find(string name) => Object.FindObjectsByType<QuestPickup>().FirstOrDefault(p => p.name == name);
    static void Wait(int frames, double seconds = 0) { waitFrames = frames; waitUntil = EditorApplication.timeSinceStartup + seconds; }
    static void Next() { step++; Wait(3); }

    static void MovePlayerTo(Vector2 position)
    {
        var body = player.GetComponent<Rigidbody2D>();
        player.transform.position = position; if (body) { body.position = position; body.linearVelocity = Vector2.zero; }
        Physics2D.SyncTransforms();
    }

    static void Tick()
    {
        try
        {
            Require(EditorApplication.timeSinceStartup < deadline, "Timed out at step " + step + " (scene " + Scene + ").");
            if (!EditorApplication.isPlaying) return;
            if (waitFrames > 0) { waitFrames--; return; }
            if (EditorApplication.timeSinceStartup < waitUntil) return;

            switch (step)
            {
                case 0: // menu -> new run
                    if (Scene != "MainMenu" || !GameManager.Instance) return;
                    manager = GameManager.Instance; quest = QuestManager.Instance;
                    Require(quest, "QuestManager was not created on the persistent systems object.");
                    manager.BeginRun(); Next(); return;

                case 1: // shopping: no quest objects yet
                    if (Scene != "MainSupermarket") return;
                    player = Object.FindAnyObjectByType<PlayerController>(); interactor = player.GetComponent<PlayerInteractor>(); input = player.GetComponent<InputController>();
                    Require(quest.Stage == QuestStage.Inactive && Object.FindObjectsByType<QuestPickup>().Length == 0, "Quest objects existed before checkout.");
                    foreach (var product in Object.FindObjectsByType<ProductPickup>()) product.Interact();
                    Require(manager.PlayerShoppingList.IsComplete, "Could not complete the shopping list.");
                    Object.FindAnyObjectByType<CheckoutCounter>().Interact();
                    Next(); return;

                case 2: // rules note opens and pauses gameplay
                    Require(manager.State == GameState.Night, "Checkout did not start the night.");
                    Require(quest.Stage == QuestStage.ReadRules && QuestManager.IsReading, "Rules note (note 1) did not open after checkout.");
                    Require(Time.timeScale == 0f, "Gameplay was not paused while the note was open.");
                    manager.PauseGame();
                    Require(manager.State == GameState.Night, "Pause menu opened on top of the note.");
                    Require(Object.FindObjectsByType<QuestPickup>().Length == 0, "Letter 1 spawned before the rules note was closed.");
                    timerSnapshot = manager.Timer.Remaining; Next(); Wait(10, .4); return;

                case 3: // timers frozen; close with the interact key through the HUD
                    Require(Mathf.Approximately(manager.Timer.Remaining, timerSnapshot), "Encounter timer kept running while the note was open.");
                    input.QueueInteract(); Next(); return;

                case 4: // letter 1 spawned once at a random grocery spot
                    Require(!QuestManager.IsReading && Time.timeScale == 1f, "Note did not close with E, or time scale was not restored.");
                    Require(quest.Stage == QuestStage.FindLetter1, "Closing the note did not advance to 'find letter 1'.");
                    Require(Count("Letter 1 (sealed)") == 1, "Expected exactly one letter 1, found " + Count("Letter 1 (sealed)") + ".");
                    letter1Position = Find("Letter 1 (sealed)").transform.position;
                    Require(StoreLayoutBuilder.ProductSpawnPoints.Any(p => Vector2.Distance(p, letter1Position) < .2f), "Letter 1 is not on a grocery-aisle spawn point.");
                    Require(!Physics2D.OverlapCircle(letter1Position, .3f, 1 << 2), "Letter 1 overlaps a solid obstacle.");
                    quest.SpawnForScene("MainSupermarket");
                    Require(Count("Letter 1 (sealed)") == 1, "Re-running the scene spawn duplicated letter 1.");
                    MovePlayerTo(letter1Position + Vector2.down * .8f); Next(); return;

                case 5: // walk up and press E via the real interactor
                    Require(interactor.Current is QuestPickup, "Interactor did not pick up letter 1 as the current interactable.");
                    Require(interactor.Prompt.Contains("Read the letter"), "Letter 1 prompt missing: '" + interactor.Prompt + "'.");
                    input.QueueInteract(); Next(); return;

                case 6:
                    Require(QuestManager.IsReading && Time.timeScale == 0f, "Riddle 1 did not open (or did not pause).");
                    quest.CloseDocument(); Next(); return;

                case 7: // advance, then re-read any number of times
                    Require(quest.Stage == QuestStage.FindLetter2, "Reading riddle 1 did not advance to the Freezer Room letter.");
                    Require(!QuestManager.IsReading, "Riddle 1 reopened by the closing key press.");
                    Find("Letter 1 (sealed)").Interact(); Require(QuestManager.IsReading, "Letter 1 could not be re-opened."); quest.CloseDocument();
                    Find("Letter 1 (sealed)").Interact(); Require(QuestManager.IsReading, "Letter 1 could not be re-opened twice."); quest.CloseDocument();
                    Require(quest.Stage == QuestStage.FindLetter2 && Count("Letter 1 (sealed)") == 1, "Re-reading changed progress or duplicated the letter.");
                    SceneBootstrap.TransitionTo("StorageRoom", new Vector2(0f, -2.7f)); Next(); return;

                case 8: // key must stay hidden before riddle 2
                    if (Scene != "StorageRoom") return;
                    Require(Count("Exit Key") == 0, "Exit Key appeared before riddle 2 was solved.");
                    SceneBootstrap.TransitionTo("FreezerRoom", new Vector2(0f, -2.7f)); Next(); return;

                case 9: // letter 2 in the freezer room
                    if (Scene != "FreezerRoom") return;
                    Require(Count("Letter 2 (sealed)") == 1, "Expected exactly one letter 2 in the Freezer Room.");
                    Require(!Physics2D.OverlapCircle(QuestManager.Letter2Position, .3f, 1 << 2), "Letter 2 overlaps a solid obstacle.");
                    MovePlayerTo(QuestManager.Letter2Position + Vector2.down * .8f); Next(); return;

                case 10:
                    Require(interactor.Current is QuestPickup, "Interactor did not find letter 2.");
                    input.QueueInteract(); Next(); return;

                case 11:
                    Require(QuestManager.IsReading, "Riddle 2 did not open."); quest.CloseDocument(); Next(); return;

                case 12:
                    Require(quest.Stage == QuestStage.FindKey, "Reading riddle 2 did not reveal the Exit Key.");
                    Find("Letter 2 (sealed)").Interact(); Require(QuestManager.IsReading, "Letter 2 could not be re-opened."); quest.CloseDocument();
                    SceneBootstrap.TransitionTo("MainSupermarket", new Vector2(14f, 7.2f)); Next(); return;

                case 13: // progress survives the supermarket return
                    if (Scene != "MainSupermarket") return;
                    Require(Count("Letter 1 (sealed)") == 1 && Vector2.Distance(Find("Letter 1 (sealed)").transform.position, letter1Position) < .01f,
                        "Letter 1 was lost, moved or duplicated after a room transition.");
                    Require(quest.Stage == QuestStage.FindKey, "Quest progress was lost after a room transition.");
                    SceneBootstrap.TransitionTo("StorageRoom", new Vector2(0f, -2.7f)); Next(); return;

                case 14: // key now visible in storage
                    if (Scene != "StorageRoom") return;
                    Require(Count("Exit Key") == 1, "Expected exactly one Exit Key in the Storage Room.");
                    Require(!Physics2D.OverlapCircle(QuestManager.KeyPosition, .3f, 1 << 2), "Exit Key overlaps a solid obstacle.");
                    MovePlayerTo(QuestManager.KeyPosition + Vector2.down * .8f); Next(); return;

                case 15:
                    Require(interactor.Current is QuestPickup && interactor.Prompt.Contains("Exit Key"), "Interactor did not find the Exit Key.");
                    input.QueueInteract(); Next(); return;

                case 16:
                    Require(manager.PlayerInventory.Contains(QuestManager.ExitKeyItem) && quest.Stage == QuestStage.ReachExit, "Exit Key was not collected.");
                    Require(Count("Exit Key") == 0, "Exit Key still in the world after collection.");
                    SceneBootstrap.TransitionTo("MainSupermarket", new Vector2(0f, -2.7f)); Next(); return;

                case 17: // no duplicate key on re-entry, then the exit
                    if (Scene != "MainSupermarket") return;
                    var door = Object.FindAnyObjectByType<ExitDoor>();
                    Require(door && door.IsUnlocked && door.PromptText.Contains("escape"), "Exit door is not unlocked by the Exit Key.");
                    // Stand in the aisle just above the centre checkout (the normal approach to the exit).
                    MovePlayerTo(StoreLayoutBuilder.ExitPosition + Vector2.up * 2.1f); Next(); return;

                case 18:
                    Require(interactor.Current is ExitDoor, "Interactor did not target the exit door (current: " + interactor.Current + ").");
                    input.QueueInteract(); Next(); return;

                case 19:
                    Require(manager.State == GameState.Escaped, "Using the unlocked exit did not win the game.");
                    manager.RestartLevel(); Next(); return;

                case 20: // restart clears quest
                    if (Scene != "MainSupermarket") return;
                    Require(quest.Stage == QuestStage.Inactive && !manager.PlayerInventory.Contains(QuestManager.ExitKeyItem), "Restart did not reset the quest.");
                    Require(Object.FindObjectsByType<QuestPickup>().Length == 0, "Quest objects remained after restart.");
                    Pass(); return;
            }
        }
        catch (System.Exception exception) { Fail(exception.Message); }
    }

    static void Require(bool condition, string message) { if (!condition) throw new System.Exception(message); }

    static void Pass() => Finish("QUEST VALIDATION PASSED: checkout note, aisle letter, freezer letter, storage key, exit win, persistence and restart.", 0);
    static void Fail(string message) => Finish("QUEST VALIDATION FAILED at step " + step + ": " + message, 1);

    static void Finish(string message, int code)
    {
        EditorApplication.update -= Tick;
        if (code == 0) Debug.Log(message); else Debug.LogError(message);
        EditorApplication.isPlaying = false;
        if (batch) EditorApplication.Exit(code);
    }
}
#endif
