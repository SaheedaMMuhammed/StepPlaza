using System.Text;

namespace StepPlaza.Core
{
    public static class PlayerNameRules
    {
        public const int MaxLength = 16;

        // trim, strip control chars, cap the length. false if nothing is left
        public static bool TryNormalize(string rawName, out string displayName)
        {
            displayName = string.Empty;
            if (string.IsNullOrWhiteSpace(rawName))
            {
                return false;
            }

            var builder = new StringBuilder(MaxLength);
            foreach (var c in rawName.Trim())
            {
                if (char.IsControl(c))
                {
                    continue;
                }

                builder.Append(c);
                if (builder.Length == MaxLength)
                {
                    break;
                }
            }

            displayName = builder.ToString().Trim();
            return displayName.Length > 0;
        }

        // lower case so "Sam" and "sam" are the same player
        public static string ToPlayerId(string displayName) => displayName.Trim().ToLowerInvariant();
    }
}
