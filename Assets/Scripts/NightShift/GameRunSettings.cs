using UnityEngine;

namespace NightShiftLastCheckout
{
    [CreateAssetMenu(menuName = "Night Shift/Game Run Settings")]
    public sealed class GameRunSettings : ScriptableObject
    {
        public string gameTitle = "AFTER CLOSING";
        [Min(1f)] public float durationSeconds = 1200f;
    }
}
