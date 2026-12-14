using System.Collections.Generic;
using UnityEngine;

namespace NightShiftLastCheckout
{
    public class ProductPickup : MonoBehaviour, IInteractable
    {
        public string productName = "Apples";
        public ShoppingList shoppingList;
        public Inventory inventory;
        bool taken;
        public string PromptText => "Pick up " + productName + " [E]";
        public bool IsAvailable => !taken;
        public void Interact() { if (taken) return; if (!shoppingList.CompleteItem(productName)) return; inventory.Add(productName); taken = true; gameObject.SetActive(false); }
    }

    public class CheckoutCounter : MonoBehaviour, IInteractable
    {
        public ShoppingList shoppingList;
        bool submitted;
        public string PromptText => shoppingList.IsComplete ? "Clock out [E]" : $"Shopping {shoppingList.Count}/{shoppingList.Total} — collect all items";
        public bool IsAvailable => !submitted;
        public void Interact() { if (submitted || !shoppingList.IsComplete) return; submitted = true; GameManager.Instance.StartNight(); }
    }

    public class SafeZone : MonoBehaviour
    {
        public CountdownTimer timer;
        public CashierAI cashier;
        public KeyCardPickup keyCard;
        bool resolved;
        void Awake() { if (keyCard) keyCard.gameObject.SetActive(false); }
        void OnTriggerEnter2D(Collider2D other) { if (resolved || !other.GetComponent<PlayerController>()) return; resolved = true; timer.Resolve(); cashier.ResolveEncounter(); if (keyCard) keyCard.gameObject.SetActive(true); }
    }

    public class KeyCardPickup : MonoBehaviour, IInteractable
    {
        public Inventory inventory;
        public string PromptText => "Take key card [E]";
        public bool IsAvailable => gameObject.activeInHierarchy;
        public void Interact() { inventory.Add("Key Card"); gameObject.SetActive(false); }
    }

    public class ExitDoor : MonoBehaviour, IInteractable
    {
        public Inventory inventory;
        // The quest's Exit Key (Storage Room) is what unlocks the main exit.
        public bool IsUnlocked => inventory && inventory.Contains(QuestManager.ExitKeyItem);
        public string PromptText => IsUnlocked ? "Unlock the exit and escape [E]" : "Exit locked — find the Exit Key";
        public bool IsAvailable => GameManager.Instance && GameManager.Instance.State == GameState.Night;
        public void Interact() { if (IsUnlocked) GameManager.Instance.CompleteLevel(); }
    }

    public class EyeContactDetector : MonoBehaviour
    {
        public Transform target;
        public Transform eye;
        [Min(.1f)] public float range = 8f;
        [Range(1f, 89f)] public float halfAngle = 25f;
        [Min(.01f)] public float confirmTime = .3f;
        public LayerMask obstacleMask;
        public bool Confirmed { get; private set; }
        public float LookAwayTime { get; private set; }
        float lookingTime;

        /// <summary>Legacy CRC mechanic: checks whether the player is holding their gaze on the monster.</summary>
        public bool IsLookingAtPlayer()
        {
            if (!target) return false;
            Vector2 origin = eye ? eye.position : transform.position;
            Vector2 toPlayer = (Vector2)target.position - origin;
            if (toPlayer.magnitude > range) return false;
            var playerFacing = target.GetComponent<PlayerController>();
            Vector2 forward = playerFacing ? playerFacing.Facing : Vector2.up;
            if (Vector2.Angle(forward, -toPlayer) > halfAngle) return false;
            var hit = Physics2D.Raycast(origin, toPlayer.normalized, toPlayer.magnitude, obstacleMask);
            return hit.collider == null;
        }

        void Update()
        {
            if (GameManager.Instance == null || GameManager.Instance.State != GameState.Night ||
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "MainSupermarket")
            { Confirmed = false; lookingTime = 0; LookAwayTime = 0; return; }
            if (IsLookingAtPlayer()) { lookingTime += Time.deltaTime; LookAwayTime = 0; if (lookingTime >= confirmTime) Confirmed = true; }
            else { lookingTime = 0; Confirmed = false; LookAwayTime += Time.deltaTime; }
        }
    }

    public class CashierAI : MonoBehaviour
    {
        public Transform player;
        public Transform[] patrolPoints;
        [Header("Detection")]
        [Min(.5f)] public float detectionRadius = 5f;
        [Min(.5f)] public float detectionLossRadius = 6.5f;
        [Min(.5f)] public float proximityDetectionRadius = 2.5f;
        [Range(30f, 180f)] public float visionAngle = 120f;
        [Min(0f)] public float detectionReactionDelay = .7f;
        [Header("Movement")]
        [Min(.1f)] public float patrolSpeed = 1.5f;
        [Min(.1f)] public float chaseSpeed = 3f;
        [Min(.1f)] public float eyeContactSpeed = 1f;
        [Min(.1f)] public float hyperSpeed = 4.5f;
        [Min(.1f)] public float searchDuration = 10f;
        [Min(.1f)] public float waypointTolerance = .28f;
        [Min(.1f)] public float pathRefreshInterval = .45f;
        public float navigationClearance = .42f;
        [Header("Fire Attack")]
        [Min(.1f)] public float attackRange = 4.5f;
        [Min(.1f)] public float minimumAttackDistance = 1.5f;
        [Min(.1f)] public float catchRange = 1.25f;
        [Min(0f)] public float attackCooldown = 2f;
        [Min(1)] public int projectileDamage = 20;
        [Min(.1f)] public float projectileSpeed = 5f;
        [Min(.1f)] public float projectileLifetime = 3f;
        [Min(.1f)] public float attackAnimationFallbackDuration = 1.8f;
        public Vector2 mouthOffset = new Vector2(0f, .86f);
        public LayerMask obstacleMask = 1 << 2;
        public LayerMask playerMask = 1;
        public Vector2 nightSpawnPosition = new Vector2(2f, 4.8f);
        public MonsterState State { get; private set; } = MonsterState.Patrol;
        public Vector2 Facing => facing;
        public bool IsTransformed => transformed;
        public bool HasVisualOnPlayer => transformed && inSupermarket && player && CanSeePlayer(detectionLossRadius);
        public bool CanCatchPlayerNow
        {
            get
            {
                if (!transformed || !inSupermarket || safe || !player ||
                    UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "MainSupermarket" ||
                    Vector2.Distance(transform.position, PlayerTargetPoint()) > catchRange) return false;
                Vector2 origin = detector && detector.eye ? detector.eye.position : (Vector2)transform.position + Vector2.up;
                Vector2 toPlayer = PlayerTargetPoint() - origin;
                return toPlayer.sqrMagnitude <= .0001f || HasClearLineOfSight(origin, toPlayer, toPlayer.magnitude);
            }
        }
        public EyeContactDetector detector;
        public Vector2 dayPostPosition = new Vector2(0f, -7.9f);
        Animator animator;
        bool transformed, safe, transforming, attackAnimationActive, projectileReleased, inSupermarket = true;
        int patrolIndex;
        Rigidbody2D body;
        Vector2 facing = Vector2.down, lastKnownPlayerPosition, navigationGoal;
        List<Vector2> currentPath = new List<Vector2>();
        int pathIndex, searchPoint;
        float nextPathRefresh, stateTimer, lostSightTimer, nextAttackTime, searchElapsed, fallbackAttackTime;
        static readonly Vector2[] SearchOffsets = { Vector2.zero, Vector2.right * 1.25f, Vector2.up * 1.25f, Vector2.left * 1.25f, Vector2.down * 1.25f };

        void Awake() { body = GetComponent<Rigidbody2D>(); animator = GetComponent<Animator>(); }

        public void Transform()
        {
            if (transformed) return;
            transformed = true; safe = false; transforming = true; inSupermarket = true;
            if (body) { body.position = nightSpawnPosition; body.linearVelocity = Vector2.zero; } else transform.position = nightSpawnPosition;
            CharacterArt.SetMonsterParts(gameObject, true);
            if (animator)
            {
                if (!animator.runtimeAnimatorController) animator.runtimeAnimatorController = Resources.Load<RuntimeAnimatorController>("NightShiftArt/MonsterAnimator");
                animator.enabled = animator.runtimeAnimatorController;
                if (animator.enabled && HasAnimatorParameter("Transform", AnimatorControllerParameterType.Trigger))
                {
                    if (HasAnimatorParameter("Motion", AnimatorControllerParameterType.Int)) animator.SetInteger("Motion", 6);
                    animator.SetTrigger("Transform");
                }
                else transforming = false;
            }
            else transforming = false;
            SetState(MonsterState.Patrol);
            nextAttackTime = Time.time + .5f;
        }

        public void ResetForDay()
        {
            transformed = false; safe = false; transforming = false; attackAnimationActive = false; projectileReleased = false;
            inSupermarket = true; State = MonsterState.Patrol; currentPath.Clear();
            if (body) { body.position = dayPostPosition; body.linearVelocity = Vector2.zero; } else transform.position = dayPostPosition;
            if (animator) animator.enabled = false;
            CharacterArt.SetMonsterParts(gameObject, false);
        }

        public void ResolveEncounter() { safe = true; attackAnimationActive = false; SetState(MonsterState.Patrol); StopMotion(); }

        /// <summary>Called before leaving MainSupermarket; preserves location and route index, but ends this encounter.</summary>
        public void LeaveSupermarket()
        {
            inSupermarket = false; attackAnimationActive = false; projectileReleased = false;
            currentPath.Clear(); lostSightTimer = 0; searchElapsed = 0; StopMotion();
            if (transformed) SetState(MonsterState.Patrol);
        }

        /// <summary>Resumes route movement at the monster's saved location when returning to the store.</summary>
        public void ResumePatrol()
        {
            inSupermarket = true;
            if (!transformed || !GameManager.Instance || GameManager.Instance.State != GameState.Night) return;
            safe = false; attackAnimationActive = false; currentPath.Clear(); FindNearestPatrolPoint();
            SetState(MonsterState.ReturnToPatrol); nextPathRefresh = 0;
        }

        void FixedUpdate()
        {
            if (!CanRunAI() || !body) { StopMotion(); return; }
            if (attackAnimationActive || transforming) { StopMotion(); return; }
            if (State == MonsterState.Patrol) MoveAlongPatrol(patrolSpeed);
            else if (State == MonsterState.ReturnToPatrol) MoveBackToRoute(patrolSpeed);
            else if (State == MonsterState.Detect) StopMotion();
            else if (IsPursuing()) MoveToPursuitTarget(CurrentPursuitSpeed());
            else if (State == MonsterState.Search) MoveSearch(patrolSpeed);
        }

        void Update()
        {
            if (!CanRunAI() || !player) return;
            if (transforming && (!animator || !animator.enabled || !HasAnimatorParameter("Transform", AnimatorControllerParameterType.Trigger))) transforming = false;
            if (transforming) return;
            if (State == MonsterState.Attack)
            {
                if (attackAnimationActive && (!animator || !animator.enabled || !HasAnimatorParameter("FireAttack", AnimatorControllerParameterType.Trigger)))
                {
                    fallbackAttackTime += Time.deltaTime;
                    if (!projectileReleased && fallbackAttackTime >= attackAnimationFallbackDuration * .36f) AnimationFireRelease();
                    if (fallbackAttackTime >= attackAnimationFallbackDuration) AnimationAttackComplete();
                }
                return;
            }

            float distance = Vector2.Distance(transform.position, PlayerTargetPoint());
            bool visible = CanDetectPlayer(detectionRadius);
            bool stillVisible = CanDetectPlayer(detectionLossRadius);
            if (State == MonsterState.Patrol || State == MonsterState.ReturnToPatrol)
            {
                if (visible) { lastKnownPlayerPosition = PlayerTargetPoint(); lostSightTimer = 0; stateTimer = 0; SetState(MonsterState.Detect); }
                return;
            }
            if (State == MonsterState.Detect)
            {
                if (!visible || distance > detectionRadius) { SetState(MonsterState.Patrol); return; }
                lastKnownPlayerPosition = PlayerTargetPoint();
                TurnToward(lastKnownPlayerPosition);
                stateTimer += Time.deltaTime;
                if (stateTimer >= detectionReactionDelay) { lostSightTimer = 0; SetState(MonsterState.Chase); }
                return;
            }
            if (IsPursuing())
            {
                if (stillVisible && distance <= detectionLossRadius)
                {
                    lastKnownPlayerPosition = PlayerTargetPoint(); lostSightTimer = 0;
                    if (distance >= minimumAttackDistance && distance <= attackRange && Time.time >= nextAttackTime) BeginFireAttack();
                    else if (detector && detector.Confirmed) SetState(MonsterState.EyeContact);
                    else if (detector && detector.LookAwayTime > .5f) SetState(MonsterState.Hyper);
                    else SetState(MonsterState.Chase);
                }
                else
                {
                    lostSightTimer += Time.deltaTime;
                    if (distance > detectionLossRadius || lostSightTimer >= .45f) BeginSearch();
                }
                return;
            }
            if (State == MonsterState.Search)
            {
                if (visible && distance <= detectionRadius) { lastKnownPlayerPosition = PlayerTargetPoint(); searchElapsed = 0; SetState(MonsterState.Chase); return; }
                searchElapsed += Time.deltaTime;
                if (searchElapsed >= searchDuration) { FindNearestPatrolPoint(); SetState(MonsterState.ReturnToPatrol); }
            }
        }

        public void AnimationFireRelease()
        {
            if (!transformed || !attackAnimationActive || projectileReleased || !player || !CanSeePlayer(attackRange)) return;
            float distance = Vector2.Distance(transform.position, PlayerTargetPoint());
            if (distance < minimumAttackDistance || distance > attackRange) return;
            projectileReleased = true;
            Vector2 mouth = (Vector2)transform.position + Vector2.up * mouthOffset.y + facing * mouthOffset.x;
            FireProjectile.Spawn(mouth, PlayerTargetPoint(), gameObject, projectileDamage, projectileSpeed,
                projectileLifetime, obstacleMask, playerMask);
        }

        public void AnimationAttackComplete()
        {
            if (!attackAnimationActive) return;
            attackAnimationActive = false; projectileReleased = false;
            fallbackAttackTime = 0;
            if (CanSeePlayer(detectionLossRadius)) { lastKnownPlayerPosition = PlayerTargetPoint(); SetState(MonsterState.Chase); }
            else BeginSearch();
        }

        public void AnimationTransformationComplete()
        {
            transforming = false; SetState(MonsterState.Patrol);
            if (animator && animator.enabled && HasAnimatorParameter("Motion", AnimatorControllerParameterType.Int)) animator.SetInteger("Motion", 0);
        }

        bool CanRunAI() => transformed && inSupermarket && !safe && GameManager.Instance &&
            GameManager.Instance.State == GameState.Night &&
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "MainSupermarket";

        bool IsPursuing() => State == MonsterState.Chase || State == MonsterState.EyeContact || State == MonsterState.Hyper;
        float CurrentPursuitSpeed() => State == MonsterState.EyeContact ? eyeContactSpeed : State == MonsterState.Hyper ? hyperSpeed : chaseSpeed;
        Vector2 PlayerTargetPoint() => player ? (Vector2)player.position + Vector2.up * .48f : (Vector2)transform.position;

        bool CanSeePlayer(float maximumDistance)
        {
            if (!player) return false;
            Vector2 origin = detector && detector.eye ? detector.eye.position : (Vector2)transform.position + Vector2.up;
            Vector2 to = PlayerTargetPoint() - origin; float distance = to.magnitude;
            if (distance > maximumDistance || distance < .01f || Vector2.Angle(facing, to) > visionAngle * .5f) return false;
            return HasClearLineOfSight(origin, to, distance);
        }

        bool CanDetectPlayer(float maximumDistance)
        {
            if (CanSeePlayer(maximumDistance)) return true;
            if (!player) return false;
            Vector2 origin = detector && detector.eye ? detector.eye.position : (Vector2)transform.position + Vector2.up;
            Vector2 to = PlayerTargetPoint() - origin;
            float distance = to.magnitude;
            return distance <= Mathf.Min(maximumDistance, proximityDetectionRadius) && distance > .01f &&
                HasClearLineOfSight(origin, to, distance);
        }

        bool HasClearLineOfSight(Vector2 origin, Vector2 to, float distance)
        {
            var hit = Physics2D.Raycast(origin, to / distance, distance, obstacleMask);
            return !hit.collider;
        }

        void BeginFireAttack()
        {
            if (attackAnimationActive) return;
            nextAttackTime = Time.time + attackCooldown; attackAnimationActive = true; projectileReleased = false;
            fallbackAttackTime = 0; TurnToward(PlayerTargetPoint()); SetState(MonsterState.Attack);
            if (animator && animator.enabled && HasAnimatorParameter("FireAttack", AnimatorControllerParameterType.Trigger)) animator.SetTrigger("FireAttack");
        }

        void BeginSearch()
        {
            searchElapsed = 0; searchPoint = 0; lostSightTimer = 0; currentPath.Clear(); SetState(MonsterState.Search);
        }

        void MoveAlongPatrol(float speed)
        {
            if (patrolPoints == null || patrolPoints.Length == 0) { StopMotion(); return; }
            if (patrolIndex < 0 || patrolIndex >= patrolPoints.Length) patrolIndex = 0;
            Transform point = patrolPoints[patrolIndex]; if (!point) { patrolIndex = (patrolIndex + 1) % patrolPoints.Length; return; }
            Navigate(point.position, speed);
            if (Vector2.Distance(transform.position, point.position) <= waypointTolerance) { patrolIndex = (patrolIndex + 1) % patrolPoints.Length; currentPath.Clear(); }
        }

        void MoveBackToRoute(float speed)
        {
            if (patrolPoints == null || patrolPoints.Length == 0) { SetState(MonsterState.Patrol); return; }
            Transform point = patrolPoints[Mathf.Clamp(patrolIndex, 0, patrolPoints.Length - 1)];
            if (!point) { SetState(MonsterState.Patrol); return; }
            Navigate(point.position, speed);
            if (Vector2.Distance(transform.position, point.position) <= waypointTolerance) { currentPath.Clear(); SetState(MonsterState.Patrol); }
        }

        void FindNearestPatrolPoint()
        {
            if (patrolPoints == null || patrolPoints.Length == 0) return;
            float best = float.MaxValue;
            for (int i = 0; i < patrolPoints.Length; i++)
            {
                if (!patrolPoints[i]) continue;
                float d = Vector2.Distance(transform.position, patrolPoints[i].position);
                if (d < best) { best = d; patrolIndex = i; }
            }
        }

        void MoveToPursuitTarget(float speed)
        {
            Vector2 target = PlayerTargetPoint();
            float distance = Vector2.Distance(transform.position, target);
            if (distance < minimumAttackDistance + .25f) target = (Vector2)transform.position + (Vector2)(transform.position - player.position).normalized * (minimumAttackDistance + .45f);
            Navigate(target, speed);
        }

        void MoveSearch(float speed)
        {
            if (searchPoint >= SearchOffsets.Length) { StopMotion(); return; }
            Vector2 target = lastKnownPlayerPosition + SearchOffsets[searchPoint];
            Navigate(target, speed * .8f);
            if (Vector2.Distance(transform.position, target) <= waypointTolerance)
            { searchPoint++; currentPath.Clear(); }
        }

        void Navigate(Vector2 goal, float speed)
        {
            if (Time.time >= nextPathRefresh || currentPath.Count == 0 || Vector2.Distance(goal, navigationGoal) > .75f)
            {
                navigationGoal = goal;
                currentPath = GridPathfinder2D.FindPath(body.position, goal, obstacleMask, navigationClearance);
                pathIndex = 0; nextPathRefresh = Time.time + pathRefreshInterval;
            }
            while (pathIndex < currentPath.Count && Vector2.Distance(body.position, currentPath[pathIndex]) <= waypointTolerance) pathIndex++;
            if (pathIndex >= currentPath.Count && GridPathfinder2D.IsBlocked(goal, navigationClearance, obstacleMask)) { StopMotion(); return; }
            Vector2 target = pathIndex < currentPath.Count ? currentPath[pathIndex] : goal;
            Vector2 delta = target - body.position;
            if (delta.sqrMagnitude < .01f) { StopMotion(); return; }
            facing = delta.normalized;
            body.linearVelocity = facing * speed;
        }

        void TurnToward(Vector2 target)
        {
            Vector2 to = target - (Vector2)transform.position;
            if (to.sqrMagnitude > .01f) facing = to.normalized;
        }

        void StopMotion() { if (body) body.linearVelocity = Vector2.zero; }

        void SetState(MonsterState value)
        {
            if (State == value) return;
            State = value; stateTimer = 0; currentPath.Clear(); nextPathRefresh = 0;
            if (!animator || !animator.enabled) return;
            int motion = value == MonsterState.Detect || value == MonsterState.Suspicious ? 1 :
                value == MonsterState.Attack ? 4 : value == MonsterState.Search ? 3 :
                value == MonsterState.Chase || value == MonsterState.EyeContact || value == MonsterState.Hyper ? 2 : 0;
            if (HasAnimatorParameter("Motion", AnimatorControllerParameterType.Int)) animator.SetInteger("Motion", motion);
            if (HasAnimatorParameter("Facing", AnimatorControllerParameterType.Int)) animator.SetInteger("Facing", FacingIndex());
        }

        int FacingIndex() => Mathf.Abs(facing.y) > Mathf.Abs(facing.x) ? (facing.y >= 0 ? 1 : 0) : 2;
        public int VisualFacingIndex => FacingIndex();
        bool HasAnimatorParameter(string parameterName, AnimatorControllerParameterType type)
        {
            if (!animator || !animator.runtimeAnimatorController) return false;
            foreach (var p in animator.parameters) if (p.name == parameterName && p.type == type) return true;
            return false;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, .55f, .1f, .9f); Gizmos.DrawWireSphere(transform.position, detectionRadius);
            Gizmos.color = new Color(1f, .15f, .1f, .9f); Gizmos.DrawWireSphere(transform.position, detectionLossRadius);
            Gizmos.color = new Color(1f, .2f, .05f, .9f); Gizmos.DrawWireSphere(transform.position, attackRange);
            Gizmos.color = Color.yellow; Gizmos.DrawWireSphere(transform.position, minimumAttackDistance);
            if (patrolPoints != null)
            {
                Gizmos.color = Color.cyan;
                for (int i = 0; i < patrolPoints.Length; i++)
                {
                    if (!patrolPoints[i]) continue;
                    Gizmos.DrawSphere(patrolPoints[i].position, .12f);
                    if (patrolPoints.Length > 1 && patrolPoints[(i + 1) % patrolPoints.Length]) Gizmos.DrawLine(patrolPoints[i].position, patrolPoints[(i + 1) % patrolPoints.Length].position);
                }
            }
        }
    }
}
