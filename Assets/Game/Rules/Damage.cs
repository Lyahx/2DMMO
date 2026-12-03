using System;

namespace Game.Rules
{
    public static class Damage
    {
        public static int Of(int attack, float multiplier) => Math.Max(1, (int)MathF.Round(attack * multiplier));
    }
}
