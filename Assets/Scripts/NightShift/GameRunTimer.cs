using System;
using UnityEngine;

namespace NightShiftLastCheckout
{
    /// <summary>Persistent 20-minute run timer. Separate from the existing encounter countdown.</summary>
    public sealed class GameRunTimer : MonoBehaviour
    {
        public GameRunSettings settings;
        public float durationSeconds = 1200f;
        public float Remaining { get; private set; }
        public bool Running { get; private set; }
        public bool HasExpired { get; private set; }
        public event Action Expired;

        void Awake()
        {
            if (!settings) settings = Resources.Load<GameRunSettings>("GameRunSettings");
            if (settings) durationSeconds = Mathf.Max(1f, settings.durationSeconds);
            Remaining = durationSeconds;
        }

        public void StartTimer()
        {
            if (settings) durationSeconds = Mathf.Max(1f, settings.durationSeconds);
            Remaining = Mathf.Max(1f, durationSeconds);
            HasExpired = false;
            Running = true;
        }

        public void StopTimer() => Running = false;

        public void ResetTimer()
        {
            Running = false;
            HasExpired = false;
            Remaining = Mathf.Max(1f, settings ? settings.durationSeconds : durationSeconds);
        }

        void Update()
        {
            if (!Running) return;
            Remaining = Mathf.Max(0f, Remaining - Time.deltaTime);
            if (Remaining > 0f) return;
            Running = false;
            HasExpired = true;
            Expired?.Invoke();
        }

        public string FormatRemaining()
        {
            int seconds = Mathf.CeilToInt(Remaining);
            return string.Format("{0:00}:{1:00}", seconds / 60, seconds % 60);
        }
    }
}
