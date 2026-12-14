using UnityEngine;
using UnityEngine.InputSystem;

namespace NightShiftLastCheckout
{
    public class InputController : MonoBehaviour
    {
        public Vector2 Move { get; private set; }
        public Vector2 Aim { get; private set; }
        public bool Sprint { get; private set; }
        public bool InteractPressed { get; private set; }
        public bool PausePressed { get; private set; }
        public bool InventoryPressed { get; private set; }
        bool touchSprint;
        Vector2 touchMove;
        public void SetTouchMove(Vector2 value) => touchMove = Vector2.ClampMagnitude(value, 1);
        public void SetTouchSprint(bool value) => touchSprint = value;
        protected virtual void Update()
        {
            var keyboard = Keyboard.current;
            Move = Vector2.zero;
            if (keyboard != null)
            {
                Move = new Vector2((keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1 : 0),
                                   (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1 : 0));
                Sprint = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed || touchSprint;
                if (keyboard.eKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame) InteractPressed = true;
                if (keyboard.escapeKey.wasPressedThisFrame) PausePressed = true;
                if (keyboard.tabKey.wasPressedThisFrame) InventoryPressed = true;
            }
            else Sprint = touchSprint;
            if (Mouse.current != null && Camera.main)
            {
                var mousePosition = Mouse.current.position.ReadValue();
                var p = Camera.main.ScreenToWorldPoint(new Vector3(mousePosition.x, mousePosition.y, -Camera.main.transform.position.z));
                Aim = ((Vector2)p - (Vector2)transform.position).normalized;
                if (Mouse.current.leftButton.wasPressedThisFrame) InteractPressed = true;
            }
            Move = Vector2.ClampMagnitude(Move + touchMove, 1);
            if (Move.sqrMagnitude > .05f && Aim.sqrMagnitude < .01f) Aim = Move.normalized;
        }
        public bool ConsumeInteract() { var result = InteractPressed; InteractPressed = false; return result; }
        public bool ConsumePause() { var result = PausePressed; PausePressed = false; return result; }
        public bool ConsumeInventory() { var result = InventoryPressed; InventoryPressed = false; return result; }
        public void QueueInteract() => InteractPressed = true;
    }

    /// <summary>Touch-capable variant; inherits the same actions while the HUD supplies drag and button input.</summary>
    public class MobileInputController : InputController { }

    public class PlayerController : MonoBehaviour
    {
        public float walkSpeed = 3f, sprintSpeed = 5f, stamina = 100f;
        public Vector2 Facing { get; private set; } = Vector2.down;
        public float Stamina01 => stamina / 100f;
        Rigidbody2D body;
        InputController input;
        void Awake() { body = GetComponent<Rigidbody2D>(); input = GetComponent<InputController>(); }
        void Update() { if (input.Aim.sqrMagnitude > .02f) Facing = input.Aim; else if (input.Move.sqrMagnitude > .02f) Facing = input.Move.normalized; }
        void FixedUpdate()
        {
            if (GameManager.Instance && (GameManager.Instance.State == GameState.GameOver || GameManager.Instance.State == GameState.Escaped))
            { body.linearVelocity = Vector2.zero; return; }
            var move = Vector2.ClampMagnitude(input.Move, 1);
            bool sprinting = input.Sprint && move.sqrMagnitude > .05f && stamina > 0;
            float speed = sprinting ? sprintSpeed : walkSpeed;
            body.linearVelocity = move * speed;
            stamina = Mathf.Clamp(stamina + (sprinting ? -28 : 18) * Time.fixedDeltaTime, 0, 100);
        }
    }

    public class PlayerInteractor : MonoBehaviour
    {
        public float range = 1.6f;
        public LayerMask targetMask = ~0;
        public IInteractable Current { get; private set; }
        public string Prompt => Current != null && Current.IsAvailable ? Current.PromptText : "";
        InputController input;
        PlayerController player;
        void Awake() { input = GetComponent<InputController>(); player = GetComponent<PlayerController>(); }
        void Update()
        {
            Current = null;
            // While a quest letter is open (or was just closed) the HUD owns the interact key.
            if (QuestManager.BlocksInteraction) { if (!QuestManager.IsReading) input.ConsumeInteract(); return; }
            var hits = Physics2D.OverlapCircleAll(transform.position, range, targetMask);
            float closest = float.MaxValue;
            foreach (var hit in hits) { IInteractable interactable = null; foreach (var component in hit.GetComponentsInParent<MonoBehaviour>()) { interactable = component as IInteractable; if (interactable != null) break; } if (interactable == null || !interactable.IsAvailable) continue; float d = ((Vector2)hit.transform.position - (Vector2)transform.position).sqrMagnitude; if (d < closest) { closest = d; Current = interactable; } }
            if (input.ConsumeInteract() && Current != null && Current.IsAvailable) Current.Interact();
        }
    }
}
