using System;

namespace Game.Rules
{
    public sealed class Cooldown
    {
        float _left, _total;

        public bool Ready => _left <= 0f;
        /// <summary>1 right after Start, down to 0 when ready (HUD fill).</summary>
        public float Fraction01 => _total > 0f ? _left / _total : 0f;

        public void Start(float seconds) => _left = _total = seconds;
        public void Tick(float dt) => _left = MathF.Max(0f, _left - dt);
    }
}
