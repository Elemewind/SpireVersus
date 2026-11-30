using System;

namespace SpireVersus.Combat
{
    public static class PvpHealth
    {
        public static bool Valid(int multiplier) => multiplier >= 1 && multiplier <= 4;
        public static int Scale(int hp,int multiplier)
        {
            if (hp < 0 || !Valid(multiplier)) throw new ArgumentOutOfRangeException();
            return checked(hp * multiplier);
        }
    }
}
