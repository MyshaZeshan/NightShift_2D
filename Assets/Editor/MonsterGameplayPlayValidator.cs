#if UNITY_EDITOR
using System;
using NightShiftLastCheckout;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>Automated Play-mode integration check for the monster, projectile, health and room-transition loop.</summary>
public static class MonsterGameplayPlayValidator
{
    static int stage;
    static double deadline, stageStarted, timerBeforeRoom;
    static bool terminating;
    static GameManager manager;
    static GameRunTimer runTimer;
    static PlayerController player;
    static PlayerHealth health;
    static CashierAI cashier;
    static Vector2 beforeReturnMovement;

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");
        stage = 0; terminating = false; deadline = EditorApplication.timeSinceStartup + 45;
        Application.logMessageReceived += OnLog;
        EditorApplication.update += Tick;
        EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
    }

    static void Tick()
    {
        try
        {
            Require(EditorApplication.timeSinceStartup < deadline, "Timed out during monster gameplay validation.");
            if (!EditorApplication.isPlaying) return;
            string scene = SceneManager.GetActiveScene().name;
            double elapsed = EditorApplication.timeSinceStartup - stageStarted;

            if (stage == 0)
            {
                if (scene != "MainMenu" || !GameManager.Instance) return;
                manager = GameManager.Instance; runTimer = manager.RunTimer;
                Require(runTimer && !runTimer.Running && Mathf.Approximately(runTimer.Remaining, 1200f), "Run timer started on the menu or has the wrong duration.");
                health = Object.FindAnyObjectByType<PlayerHealth>(FindObjectsInactive.Include);
                Require(health && health.CurrentHealth == 100, "Persistent player health was not initialized to 100.");
                Require(!health.ApplyDamage(20) && health.CurrentHealth == 100, "Player health accepted damage outside an active night attack.");
                manager.BeginRun(); stage = 1; return;
            }

            if (stage == 1 && scene == "MainSupermarket")
            {
                player = Object.FindAnyObjectByType<PlayerController>(); cashier = Object.FindAnyObjectByType<CashierAI>();
                Require(player && cashier && cashier.patrolPoints != null && cashier.patrolPoints.Length >= 8, "Player, cashier, or procedural patrol route is missing.");
                Require(Mathf.Approximately(cashier.detectionRadius, 5f) && Mathf.Approximately(cashier.detectionLossRadius, 6.5f) &&
                    Mathf.Approximately(cashier.attackRange, 4.5f) && Mathf.Approximately(cashier.minimumAttackDistance, 1.5f) &&
                    Mathf.Approximately(cashier.visionAngle, 120f) && Mathf.Approximately(cashier.detectionReactionDelay, .7f) &&
                    Mathf.Approximately(cashier.patrolSpeed, 1.5f) && Mathf.Approximately(cashier.chaseSpeed, 3f) &&
                    Mathf.Approximately(cashier.searchDuration, 10f) &&
                    Mathf.Approximately(cashier.projectileDamage, 20f) && Mathf.Approximately(cashier.projectileSpeed, 5f) &&
                    Mathf.Approximately(cashier.projectileLifetime, 3f) && Mathf.Approximately(cashier.attackCooldown, 2f) &&
                    health.maxHealth == 100 && Mathf.Approximately(health.damageInvulnerability, 1f),
                    "Monster/player Inspector defaults differ from the requested starting values.");
                manager.StartNight(); PlacePlayer(player, (Vector2)cashier.transform.position + Vector2.down * 4.9f);
                cashier.attackRange = 2f; stage = 2; stageStarted = EditorApplication.timeSinceStartup; return;
            }

            if (stage == 2 && elapsed > 1.05)
            {
                Require(cashier.IsTransformed && cashier.State == MonsterState.Detect, "The cashier did not transform and enter the detection reaction state.");
                stage = 3; stageStarted = EditorApplication.timeSinceStartup; return;
            }

            if (stage == 3 && elapsed > .8)
            {
                Require(cashier.State == MonsterState.Chase || cashier.State == MonsterState.EyeContact || cashier.State == MonsterState.Hyper,
                    "Detection did not advance into a pursuit state after its reaction delay.");
                cashier.attackRange = 4.5f;
                PlacePlayer(player, (Vector2)cashier.transform.position + Vector2.down * 2.5f);
                stage = 4; stageStarted = EditorApplication.timeSinceStartup; return;
            }

            if (stage == 4 && health.CurrentHealth < 100)
            {
                Require(health.CurrentHealth == 80, "A single valid fire hit did not apply exactly 20 HP damage.");
                Require(!health.ApplyDamage(20) && health.CurrentHealth == 80, "Damage invulnerability did not prevent a repeated hit.");
                FireProjectile.ClearAll();
                var probe = FireProjectile.Spawn(cashier.transform.position + Vector3.up * 1.5f, player.transform.position,
                    cashier.gameObject, 20, 5f, 3f, cashier.obstacleMask, cashier.playerMask);
                Require(probe && FireProjectile.ActiveCount > 0, "Fire projectile did not spawn from the projectile prefab.");
                timerBeforeRoom = runTimer.Remaining;
                SceneBootstrap.TransitionTo("StaffRoom", new Vector2(0f, -2.7f)); stage = 5; return;
            }

            if (stage == 4 && elapsed > 3.5) throw new InvalidOperationException("The attack animation did not release a projectile that hit the player.");

            if (stage == 5 && scene == "StaffRoom" && elapsed > .15)
            {
                Require(!cashier.gameObject.activeInHierarchy, "The monster remained active in a room outside the supermarket.");
                Require(FireProjectile.ActiveCount == 0, "An active fire projectile survived the room transition.");
                Require(health.CurrentHealth == 80, "Player health reset while entering a room.");
                Require(runTimer.Running && runTimer.Remaining <= timerBeforeRoom, "The 20-minute timer reset during the room transition.");
                SceneBootstrap.TransitionTo("MainSupermarket", StoreLayoutBuilder.PlayerStart); stage = 6; return;
            }

            if (stage == 6 && scene == "MainSupermarket")
            {
                Require(cashier.gameObject.activeInHierarchy && cashier.State == MonsterState.ReturnToPatrol,
                    "The monster did not resume its route on returning to the supermarket.");
                Require(health.CurrentHealth == 80 && manager.RunTimer == runTimer && runTimer.Running,
                    "Health or the run timer failed to persist on returning to the supermarket.");
                Require(Object.FindObjectsByType<CashierAI>().Length == 1 && Object.FindObjectsByType<PlayerController>().Length == 1,
                    "Room transitions created duplicate player or monster objects.");
                cashier.searchDuration = .35f; cashier.attackRange = 2f;
                PlacePlayer(player, (Vector2)cashier.transform.position + cashier.Facing * 4.5f);
                stage = 7; stageStarted = EditorApplication.timeSinceStartup; return;
            }

            if (stage == 7 && elapsed > .25)
            {
                Require(cashier.State == MonsterState.Detect, "The returning monster failed to detect a visible player.");
                stage = 8; stageStarted = EditorApplication.timeSinceStartup; return;
            }

            if (stage == 8 && elapsed > .8)
            {
                Require(cashier.State == MonsterState.Chase || cashier.State == MonsterState.EyeContact || cashier.State == MonsterState.Hyper,
                    "A new sighting did not cancel the return route and resume pursuit.");
                PlacePlayer(player, (Vector2)cashier.transform.position + Vector2.left * 16f);
                stage = 9; stageStarted = EditorApplication.timeSinceStartup; return;
            }

            if (stage == 9 && cashier.State == MonsterState.Search)
            {
                stage = 10; stageStarted = EditorApplication.timeSinceStartup; return;
            }

            if (stage == 10 && cashier.State == MonsterState.ReturnToPatrol)
            {
                beforeReturnMovement = cashier.transform.position; stage = 11; stageStarted = EditorApplication.timeSinceStartup; return;
            }

            if (stage == 11 && elapsed > .55)
            {
                Require(Vector2.Distance(beforeReturnMovement, cashier.transform.position) > .08f,
                    "The monster teleported or failed to move naturally back toward its patrol route.");
                health.damageInvulnerability = 0f;
                for (int i = 0; i < 4; i++) health.ApplyDamage(20);
                Require(health.CurrentHealth == 0 && manager.State == GameState.GameOver, "Zero player health did not trigger the existing Game Over flow.");
                manager.RestartLevel(); stage = 12; return;
            }

            if (stage == 12 && scene == "MainSupermarket" && runTimer.Running)
            {
                Require(health.CurrentHealth == 100 && Mathf.Approximately(runTimer.Remaining, 1200f),
                    "Restart did not restore health and the configured run timer.");
                Finish("MONSTER GAMEPLAY VALIDATION PASSED: frame assets/controller, menu/timer, detection/chase, synchronized fire hit, health/invulnerability, room transitions, search, route return, Game Over and restart.");
            }
        }
        catch (Exception exception) { Fail(exception.ToString()); }
    }

    static void PlacePlayer(PlayerController controller, Vector2 position)
    {
        controller.transform.position = position;
        var body = controller.GetComponent<Rigidbody2D>();
        if (body) { body.position = position; body.linearVelocity = Vector2.zero; }
    }

    static void OnLog(string message, string stack, LogType type)
    {
        if (!terminating && (type == LogType.Exception || type == LogType.Error || type == LogType.Assert))
            Fail("Unity runtime error: " + message + "\n" + stack);
    }

    static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }

    static void Finish(string message)
    {
        if (terminating) return;
        terminating = true;
        Debug.Log(message); EditorApplication.update -= Tick; Application.logMessageReceived -= OnLog;
        EditorApplication.isPlaying = false; EditorApplication.Exit(0);
    }

    static void Fail(string message)
    {
        if (terminating) return;
        terminating = true;
        EditorApplication.update -= Tick; Application.logMessageReceived -= OnLog;
        Debug.LogError("MONSTER GAMEPLAY VALIDATION FAILED: " + message);
        EditorApplication.isPlaying = false; EditorApplication.Exit(1);
    }
}
#endif
