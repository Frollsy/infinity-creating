using System;
using System.Collections.Generic;

namespace InfinityCreating.Play.Cmpf
{
    /// <summary>One on-screen message raised by short_msg.</summary>
    public readonly struct CmpfMessage
    {
        public CmpfMessage(string text, double expiresAtMs)
        {
            Text = text ?? string.Empty;
            ExpiresAtMs = expiresAtMs;
        }

        public readonly string Text;
        public readonly double ExpiresAtMs;
    }

    /// <summary>
    /// The short_msg overlay queue. The reference shows at most four messages at a time and drops
    /// the oldest, so this keeps a fixed window and expires entries after a few seconds.
    /// </summary>
    public sealed class CmpfMessageQueue
    {
        public const int MaxMessages = 4;
        public const double DefaultLifetimeMs = 3000.0;

        readonly List<CmpfMessage> messages = new List<CmpfMessage>(MaxMessages);

        public int Count => messages.Count;

        public CmpfMessage this[int index] => messages[index];

        public void Add(string text, double nowMs, double lifetimeMs = DefaultLifetimeMs)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (messages.Count >= MaxMessages) messages.RemoveAt(0);
            double expires = double.IsFinite(nowMs) ? nowMs + lifetimeMs : lifetimeMs;
            messages.Add(new CmpfMessage(text, expires));
        }

        public void Prune(double nowMs)
        {
            if (!double.IsFinite(nowMs)) return;
            for (int i = messages.Count - 1; i >= 0; i--)
                if (nowMs >= messages[i].ExpiresAtMs) messages.RemoveAt(i);
        }

        public void Clear() => messages.Clear();
    }
}
