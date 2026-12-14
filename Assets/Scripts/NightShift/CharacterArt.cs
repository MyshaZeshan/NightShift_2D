using UnityEngine;

namespace NightShiftLastCheckout
{
    public static class CharacterArt
    {
        public static void BuildPlayer(GameObject root)
        {
            root.GetComponent<SpriteRenderer>().enabled = false;
            var visual = new GameObject("Player Visual"); visual.transform.SetParent(root.transform, false);
            var renderer = visual.AddComponent<SpriteRenderer>();
            renderer.sprite = ArtSprites.Get("player");
            renderer.spriteSortPoint = SpriteSortPoint.Pivot;
            renderer.sortingOrder = 10;
            visual.AddComponent<YSort>().baseOrder = 10;
            var animator = root.AddComponent<PlayerSpriteAnimator>(); animator.sprite = renderer; animator.visual = visual.transform;
        }

        public static Transform BuildCashier(GameObject root)
        {
            root.GetComponent<SpriteRenderer>().enabled = false;
            var visual = new GameObject("Cashier Visual"); visual.transform.SetParent(root.transform, false);
            var renderer = visual.AddComponent<SpriteRenderer>();
            renderer.sprite = ArtSprites.Get("cashier");
            renderer.spriteSortPoint = SpriteSortPoint.Pivot;
            renderer.sortingOrder = 10;
            visual.AddComponent<YSort>().baseOrder = 10;
            var animator = root.AddComponent<Animator>();
            animator.runtimeAnimatorController = Resources.Load<RuntimeAnimatorController>("NightShiftArt/MonsterAnimator");
            animator.enabled = false;
            var aim = new GameObject("Monster eyes / sight origin");
            aim.transform.SetParent(root.transform, false);
            aim.transform.localPosition = new Vector3(0, 1.45f, 0);
            var pose = root.AddComponent<CashierSpriteAnimator>(); pose.sprite = renderer; pose.visual = visual.transform; pose.animator = animator;
            return aim.transform;
        }

        public static void SetMonsterParts(GameObject root, bool monster)
        {
            var visual = root.transform.Find("Cashier Visual");
            var renderer = visual ? visual.GetComponent<SpriteRenderer>() : null;
            if (renderer) renderer.sprite = monster ? ArtSprites.Get("monster") : ArtSprites.Get("cashier");
        }
    }

    public class YSort : MonoBehaviour
    {
        public int baseOrder;
        SpriteRenderer sprite;
        void Awake() { sprite = GetComponent<SpriteRenderer>(); if (sprite) sprite.spriteSortPoint = SpriteSortPoint.Pivot; }
        void LateUpdate() { if (sprite) sprite.sortingOrder = baseOrder + Mathf.RoundToInt(-transform.position.y * 10); }
    }

    public class PlayerSpriteAnimator : MonoBehaviour
    {
        public SpriteRenderer sprite;
        public Transform visual;
        InputController input;
        PlayerController player;
        float phase;
        void Awake() { input = GetComponent<InputController>(); player = GetComponent<PlayerController>(); }
        void LateUpdate()
        {
            if (!sprite) return;
            if (!input) input = GetComponent<InputController>();
            if (!player) player = GetComponent<PlayerController>();
            var movement = input ? input.Move : Vector2.zero;
            phase += Time.deltaTime * (movement.sqrMagnitude > .03f ? (input.Sprint ? 13f : 8f) : 1.8f);
            if (visual) { float bob = movement.sqrMagnitude > .03f ? Mathf.Abs(Mathf.Sin(phase)) * .055f : Mathf.Sin(phase) * .018f; visual.localPosition = new Vector3(0, bob, 0); visual.localScale = new Vector3(1, 1 + Mathf.Sin(phase) * .018f, 1); }
            // The body art stays upright; Facing still drives the flashlight and sight checks.
            if (visual) visual.localRotation = Quaternion.identity;
        }
    }

    public class CashierSpriteAnimator : MonoBehaviour
    {
        public SpriteRenderer sprite;
        public Transform visual;
        public Animator animator;
        CashierAI ai;
        float phase;
        void Awake() { ai = GetComponent<CashierAI>(); if (!animator) animator = GetComponent<Animator>(); }
        void LateUpdate()
        {
            if (!sprite) return;
            if (!ai) ai = GetComponent<CashierAI>();
            if (!ai) return;
            phase += Time.deltaTime * (ai.State == MonsterState.Hyper ? 19f : 2f);
            if (!ai.IsTransformed)
            {
                if (sprite.sprite != ArtSprites.Get("cashier")) sprite.sprite = ArtSprites.Get("cashier");
                if (visual) visual.localScale = Vector3.one * (1 + Mathf.Sin(phase) * .012f);
                return;
            }
            if (visual) visual.localRotation = Quaternion.identity;
            if (Mathf.Abs(ai.Facing.x) > .2f) sprite.flipX = ai.Facing.x < 0;
            if (animator && animator.enabled && animator.runtimeAnimatorController)
            {
                foreach (var parameter in animator.parameters)
                    if (parameter.name == "Facing" && parameter.type == AnimatorControllerParameterType.Int)
                    { animator.SetInteger("Facing", ai.VisualFacingIndex); break; }
            }
        }
    }
}
