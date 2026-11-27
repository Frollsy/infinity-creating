using System;
using UnityEngine;

namespace InfinityCreating.View
{
    /// <summary>Short fade-through-black navigation with a directional content slide.</summary>
    public sealed class MenuTransition
    {
        const float ExitDuration = 0.09f;
        const float EnterDuration = 0.16f;
        Action navigate;
        float startedAt;
        float direction;

        public bool Active { get; private set; }
        public float Offset { get; private set; }
        public float Blackout { get; private set; }

        public void Request(Action action, float now, bool returning = false)
        {
            if (Active) return;
            navigate = action;
            startedAt = now;
            direction = returning ? -1f : 1f;
            Active = true;
            Offset = Blackout = 0f;
            GUIUtility.hotControl = 0;
            GUI.FocusControl(null);
        }

        public void Advance(float now)
        {
            if (!Active) return;
            float elapsed = Mathf.Max(0f, now - startedAt);
            if (elapsed < ExitDuration)
            {
                float t = Mathf.SmoothStep(0f, 1f, elapsed / ExitDuration);
                Offset = -direction * 12f * t;
                Blackout = t;
                return;
            }

            // Commit exactly once at the dark midpoint, outside OnGUI's event passes.
            var action = navigate;
            navigate = null;
            action?.Invoke();

            float progress = Mathf.Clamp01((elapsed - ExitDuration) / EnterDuration);
            float remaining = Mathf.Pow(1f - progress, 3f);
            Offset = direction * 28f * remaining;
            Blackout = remaining;
            if (progress >= 1f) Active = false;
        }

        public void BeginGui()
        {
            ModernUi.PageOffsetX = Offset * Mathf.Min(
                Screen.width / ModernUi.DesignWidth, Screen.height / ModernUi.DesignHeight);
            if (!Active) return;
            var ev = Event.current;
            if (ev.isMouse || ev.isKey || ev.type == EventType.ScrollWheel ||
                ev.type == EventType.ValidateCommand || ev.type == EventType.ExecuteCommand)
                ev.Use();
        }

        public void EndGui()
        {
            ModernUi.PageOffsetX = 0f;
            if (Event.current.type != EventType.Repaint || Blackout <= 0f) return;
            Color color = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, Blackout);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = color;
        }
    }
}
