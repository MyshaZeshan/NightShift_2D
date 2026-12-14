using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace NightShiftLastCheckout
{
    /// <summary>Persistent player health. Only valid monster projectiles can apply damage.</summary>
    public sealed class PlayerHealth : MonoBehaviour
    {
        [Min(1)] public int maxHealth = 100;
        [Min(0f)] public float damageInvulnerability = 1f;
        public int CurrentHealth { get; private set; }
        public event System.Action<int, int> Changed;
        float nextDamageTime;
        SpriteRenderer[] renderers;
        Coroutine flashRoutine;

        void Awake()
        {
            CurrentHealth = maxHealth;
            renderers = GetComponentsInChildren<SpriteRenderer>(true);
        }

        public bool ApplyDamage(int amount)
        {
            if (amount <= 0 || CurrentHealth <= 0 || Time.time < nextDamageTime ||
                !GameManager.Instance || GameManager.Instance.State != GameState.Night ||
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "MainSupermarket") return false;
            nextDamageTime = Time.time + damageInvulnerability;
            CurrentHealth = Mathf.Max(0, CurrentHealth - amount);
            Changed?.Invoke(CurrentHealth, maxHealth);
            if (flashRoutine != null) StopCoroutine(flashRoutine);
            flashRoutine = StartCoroutine(DamageFlash());
            if (CurrentHealth == 0) GameManager.Instance.PlayerCaught();
            return true;
        }

        public void ResetHealth()
        {
            CurrentHealth = Mathf.Max(1, maxHealth);
            nextDamageTime = 0;
            if (flashRoutine != null) StopCoroutine(flashRoutine);
            RestoreTint();
            Changed?.Invoke(CurrentHealth, maxHealth);
        }

        System.Collections.IEnumerator DamageFlash()
        {
            for (int i = 0; i < 4; i++)
            {
                SetTint(i % 2 == 0 ? new Color(1f, .32f, .22f) : Color.white);
                yield return new WaitForSeconds(.09f);
            }
            RestoreTint();
            flashRoutine = null;
        }

        void SetTint(Color tint) { if (renderers == null) return; foreach (var r in renderers) if (r) r.color = tint; }
        void RestoreTint() { SetTint(Color.white); }
    }

    /// <summary>Fast, swept 2D projectile. A particle flame trail is used because no detached fireball art was supplied.</summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
    public sealed class FireProjectile : MonoBehaviour
    {
        static readonly HashSet<FireProjectile> Active = new HashSet<FireProjectile>();
        [Min(1)] public int damage = 20;
        [Min(.1f)] public float speed = 5f;
        [Min(.1f)] public float lifetime = 3f;
        public LayerMask obstacleMask = 1 << 2;
        public LayerMask playerMask = ~0;
        Rigidbody2D body;
        CircleCollider2D hitCollider;
        Vector2 direction;
        GameObject owner;
        float age;
        bool consumed;
        public static int ActiveCount => Active.Count;

        void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            hitCollider = GetComponent<CircleCollider2D>();
            body.gravityScale = 0;
            body.bodyType = RigidbodyType2D.Kinematic;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            hitCollider.isTrigger = true;
            Active.Add(this);
        }

        public void Launch(Vector2 origin, Vector2 target, GameObject source, int hitDamage, float travelSpeed,
            float maxLifetime, LayerMask walls, LayerMask players)
        {
            owner = source;
            damage = hitDamage;
            speed = travelSpeed;
            lifetime = maxLifetime;
            obstacleMask = walls;
            playerMask = players;
            direction = (target - origin).normalized;
            if (direction.sqrMagnitude < .01f) direction = Vector2.down;
            transform.position = origin; body.position = origin;
            transform.up = direction;
            if (owner)
                foreach (var ownCollider in owner.GetComponentsInChildren<Collider2D>())
                    Physics2D.IgnoreCollision(hitCollider, ownCollider, true);
        }

        void FixedUpdate()
        {
            if (consumed) return;
            age += Time.fixedDeltaTime;
            if (age >= lifetime) { Consume(); return; }
            Vector2 start = body.position;
            float distance = speed * Time.fixedDeltaTime;
            var hit = Physics2D.CircleCast(start, hitCollider.radius * Mathf.Max(transform.lossyScale.x, transform.lossyScale.y),
                direction, distance, obstacleMask | playerMask);
            if (hit.collider)
            {
                var health = hit.collider.GetComponentInParent<PlayerHealth>();
                if (health) health.ApplyDamage(damage);
                if (health || IsObstacle(hit.collider.gameObject.layer)) { Consume(); return; }
            }
            body.MovePosition(start + direction * distance);
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (consumed || (owner && other.transform.IsChildOf(owner.transform))) return;
            var health = other.GetComponentInParent<PlayerHealth>();
            if (health) { health.ApplyDamage(damage); Consume(); }
            else if (IsObstacle(other.gameObject.layer)) Consume();
        }

        bool IsObstacle(int layer) => (obstacleMask.value & (1 << layer)) != 0;
        void Consume() { if (consumed) return; consumed = true; Destroy(gameObject); }
        void OnDestroy() { Active.Remove(this); }

        public static FireProjectile Spawn(Vector2 origin, Vector2 target, GameObject owner, int damage, float speed,
            float lifetime, LayerMask obstacles, LayerMask players)
        {
            if (!UnityEngine.SceneManagement.SceneManager.GetActiveScene().name.Equals("MainSupermarket")) return null;
            GameObject prefab = Resources.Load<GameObject>("NightShiftArt/FireProjectile");
            var instance = prefab ? Instantiate(prefab) : CreateParticleFallback();
            var projectile = instance.GetComponent<FireProjectile>();
            projectile.Launch(origin, target, owner, damage, speed, lifetime, obstacles, players);
            return projectile;
        }

        public static void ClearAll()
        {
            if (Active.Count == 0) return;
            var projectiles = new List<FireProjectile>(Active);
            foreach (var projectile in projectiles) if (projectile) projectile.Consume();
        }

        static GameObject CreateParticleFallback()
        {
            var projectile = new GameObject("Fire projectile (particle VFX)");
            projectile.AddComponent<Rigidbody2D>();
            var circle = projectile.AddComponent<CircleCollider2D>(); circle.radius = .22f;
            projectile.AddComponent<FireProjectile>();
            var particles = projectile.AddComponent<ParticleSystem>();
            var main = particles.main; main.loop = true; main.startLifetime = .3f; main.startSpeed = .3f;
            main.startSize = .42f; main.startColor = new Color(1f, .28f, .04f, .9f); main.simulationSpace = ParticleSystemSimulationSpace.Local;
            var emission = particles.emission; emission.rateOverTime = 36f;
            var shape = particles.shape; shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = .13f;
            var renderer = projectile.GetComponent<ParticleSystemRenderer>(); renderer.sortingOrder = 25;
            var flameLight = projectile.AddComponent<Light2D>(); flameLight.lightType = Light2D.LightType.Point;
            flameLight.color = new Color(1f, .24f, .04f); flameLight.intensity = .8f; flameLight.pointLightOuterRadius = 1.35f;
            return projectile;
        }
    }
}
