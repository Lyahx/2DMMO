using System;

namespace Game.Rules
{
    /// <summary>
    /// Combo bookkeeping for the basic attack. The caller plays the swing; this decides which step it is.
    /// Step is the swing in progress while Busy, otherwise the step the next TryAttack starts.
    /// </summary>
    public sealed class ComboTracker
    {
        float _queue; // seconds left on an attack press made mid-swing
        float _idle;  // seconds since the last swing ended

        public int Step { get; private set; }
        public bool Busy { get; private set; }

        /// <summary>True: a swing of <paramref name="step"/> starts now. False (step -1): mid-swing, the press is queued.</summary>
        public bool TryAttack(out int step)
        {
            if (Busy)
            {
                _queue = Tuning.InputBuffer;
                step = -1;
                return false;
            }
            Busy = true;
            step = Step;
            return true;
        }

        /// <summary>Advances the step. A live queued press starts the next swing at once: check Busy and Step afterwards.</summary>
        public void OnSwingEnd()
        {
            if (!Busy) return;
            Step = (Step + 1) % Tuning.ComboMultipliers.Length;
            _idle = 0f;
            Busy = _queue > 0f;
            _queue = 0f;
        }

        public void Tick(float dt)
        {
            _queue = MathF.Max(0f, _queue - dt);
            if (Busy) return; // a long swing is not idle time
            _idle += dt;
            if (_idle >= Tuning.ComboReset) Step = 0;
        }

        /// <summary>A skill or roll interrupts the combo: swing, queued press and step are all dropped.</summary>
        public void Cancel()
        {
            Busy = false;
            Step = 0;
            _queue = 0f;
            _idle = 0f;
        }
    }
}
