using System;
using System.Text;

namespace StepPlaza.Core
{
    // A room is what the host creates on the Host tab: a name others search for, and an optional password.
    public static class RoomRules
    {
        public const int MinNameLength = 3;
        public const int MaxNameLength = 24;
        public const int MaxPasswordLength = 32;

        // letters, digits, spaces, - and _; trimmed, inner spaces collapsed
        public static bool TryNormalizeName(string raw, out string name)
        {
            name = string.Empty;
            if (string.IsNullOrWhiteSpace(raw))
            {
                return false;
            }

            var builder = new StringBuilder(raw.Length);
            var lastWasSpace = false;
            foreach (var c in raw.Trim())
            {
                if (c == ' ')
                {
                    if (!lastWasSpace)
                    {
                        builder.Append(c);
                    }

                    lastWasSpace = true;
                    continue;
                }

                if (!char.IsLetterOrDigit(c) && c != '-' && c != '_')
                {
                    return false;
                }

                builder.Append(c);
                lastWasSpace = false;
            }

            name = builder.ToString();
            return name.Length >= MinNameLength && name.Length <= MaxNameLength;
        }

        // what rooms are looked up by, so "Sam's Plaza" and "sam's plaza" find the same room
        public static string ToKey(string name) => name.Trim().ToLowerInvariant();

        // empty means an open room
        public static bool IsValidPassword(string password)
        {
            if (password == null)
            {
                return true;
            }

            if (password.Length > MaxPasswordLength)
            {
                return false;
            }

            foreach (var c in password)
            {
                if (char.IsControl(c))
                {
                    return false;
                }
            }

            return true;
        }

        public static string NameHint =>
            $"Room names are {MinNameLength}-{MaxNameLength} letters, digits, spaces, - or _.";
    }

    // The password of the room this server runs. The server checks it for every connection,
    // whether the player came in through the room list (Relay) or by IP.
    public sealed class RoomLock
    {
        private string _password = string.Empty;

        public bool HasPassword => _password.Length > 0;

        public void Set(string password) => _password = password ?? string.Empty;

        public void Clear() => _password = string.Empty;

        public bool Accepts(string password) => string.Equals(_password, password ?? string.Empty, StringComparison.Ordinal);
    }

    // What a client sends when it connects: player name and room password.
    // Names can't contain control characters (PlayerNameRules strips them), so one separates the two.
    public static class ConnectionPayload
    {
        private const char Separator = '\u001F';

        public static byte[] Encode(string playerName, string password) =>
            Encoding.UTF8.GetBytes((playerName ?? string.Empty) + Separator + (password ?? string.Empty));

        public static void Decode(byte[] payload, out string playerName, out string password)
        {
            playerName = string.Empty;
            password = string.Empty;
            if (payload == null || payload.Length == 0)
            {
                return;
            }

            var text = Encoding.UTF8.GetString(payload);
            var split = text.IndexOf(Separator);
            if (split < 0)
            {
                playerName = text;
                return;
            }

            playerName = text.Substring(0, split);
            password = text.Substring(split + 1);
        }
    }
}
