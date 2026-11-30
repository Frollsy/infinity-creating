using System;
using System.Collections.Generic;

namespace InfinityCreating.Play.Cmpf
{
    /// <summary>One dialog occupying a fixed slot until its exit animation ends.</summary>
    public readonly struct CmpfMessage
    {
        public const double EnterMs = 300;
        public const double HoldMs = 3000;
        public const double ExitMs = 500;

        public CmpfMessage(string text, int slot, double startedAtMs)
        {
            Text = text;
            Slot = slot;
            StartedAtMs = startedAtMs;
        }

        public readonly string Text;
        public readonly int Slot;
        public readonly double StartedAtMs;
        public double ExpiresAtMs => StartedAtMs + EnterMs + HoldMs + ExitMs;

        public double OffscreenFraction(double nowMs)
        {
            double age = nowMs - StartedAtMs;
            if (age < EnterMs) return 1 - ModEasing.Eval("outCubic", age / EnterMs);
            return ModEasing.Eval("inCubic", (age - EnterMs - HoldMs) / ExitMs);
        }
    }

    /// <summary>
    /// Shared FIFO for short_msg and script errors. Messages wait for a free dialog slot.
    /// </summary>
    public sealed class CmpfMessageQueue
    {
        public const int MaxMessages = 4;
        readonly List<CmpfMessage> messages = new List<CmpfMessage>(MaxMessages);
        readonly Queue<string> pending = new Queue<string>();

        public int Count => messages.Count;

        public CmpfMessage this[int index] => messages[index];

        public void Add(string text, double nowMs)
        {
            if (string.IsNullOrEmpty(text)) return;
            pending.Enqueue(text);
            Advance(nowMs);
        }

        public void Advance(double nowMs)
        {
            if (!double.IsFinite(nowMs)) return;
            for (int i = messages.Count - 1; i >= 0; i--)
                if (nowMs >= messages[i].ExpiresAtMs) messages.RemoveAt(i);

            if (pending.Count == 0 || messages.Count == MaxMessages) return;
            int occupied = 0;
            foreach (CmpfMessage message in messages) occupied |= 1 << message.Slot;
            for (int slot = 0; slot < MaxMessages && pending.Count > 0; slot++)
                if ((occupied & (1 << slot)) == 0)
                    messages.Add(new CmpfMessage(pending.Dequeue(), slot, nowMs));
        }

        public void Clear()
        {
            messages.Clear();
            pending.Clear();
        }
    }
}
