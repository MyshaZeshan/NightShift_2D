using UnityEngine;

namespace NightShiftLastCheckout
{
    /// <summary>An interactable doorway that changes to an isolated room scene.</summary>
    public sealed class RoomSceneDoor : MonoBehaviour, IInteractable
    {
        public string destinationScene;
        public Vector2 destinationSpawn;
        public string destinationLabel = "room";
        public bool available = true;

        public string PromptText => "Enter " + destinationLabel + " [E]";
        public bool IsAvailable => available && GameManager.Instance &&
                                   (GameManager.Instance.State == GameState.Day || GameManager.Instance.State == GameState.Night);
        public void Interact()
        {
            if (!IsAvailable || string.IsNullOrEmpty(destinationScene)) return;
            SceneBootstrap.TransitionTo(destinationScene, destinationSpawn);
        }
    }
}
