using System;
using System.Linq;
using System.Text;
using MegaCrit.Sts2.Core.Helpers;

namespace SpireVersus.Integration
{
    internal static class VersusSeed
    {
        // Keep shared inputs small enough to display and copy on a narrow viewport.
        internal const int MaxLength = 64;
        private static readonly UTF8Encoding StrictUtf8 = new(false, true);

        internal static bool TryNormalize(string input, out string seed)
        {
            seed = null;
            if (string.IsNullOrWhiteSpace(input)) return true;
            string canonical = SeedHelper.CanonicalizeSeed(input);
            if (canonical.Length > MaxLength || canonical.Any(char.IsControl)) return false;
            try { StrictUtf8.GetByteCount(canonical); }
            catch (EncoderFallbackException) { return false; }
            seed = canonical;
            return true;
        }

        internal static VersusHostOptions ForRematch(VersusHostOptions options, string actualSeed)
        {
            if (options == null) return null;
            if (options.RestoreSlot.HasValue) options = options with { RestoreSlot = null };
            if (options.Mode.Progressive) return options;
            return options with { CustomSeed = options.ReuseSeedOnRematch ? actualSeed : null };
        }
    }
}
