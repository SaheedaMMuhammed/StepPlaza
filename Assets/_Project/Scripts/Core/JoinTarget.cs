namespace StepPlaza.Core
{
    public enum JoinTargetKind
    {
        Room,
        Address
    }

    // What the player typed in the Join tab's room box: a room name (found online, over the internet)
    // or an IPv4 address (same PC / same network, also works without internet).
    public readonly struct JoinTarget
    {
        private JoinTarget(JoinTargetKind kind, string value)
        {
            Kind = kind;
            Value = value;
        }

        public JoinTargetKind Kind { get; }

        // the room name (cleaned up) or the IP
        public string Value { get; }

        public static bool TryParse(string input, out JoinTarget target)
        {
            target = default;
            var text = input?.Trim() ?? string.Empty;
            if (text.Length == 0)
            {
                return false;
            }

            if (string.Equals(text, "localhost", System.StringComparison.OrdinalIgnoreCase))
            {
                target = new JoinTarget(JoinTargetKind.Address, "127.0.0.1");
                return true;
            }

            if (IsIPv4(text))
            {
                target = new JoinTarget(JoinTargetKind.Address, text);
                return true;
            }

            if (!RoomRules.TryNormalizeName(text, out var room))
            {
                return false;
            }

            target = new JoinTarget(JoinTargetKind.Room, room);
            return true;
        }

        // strict a.b.c.d, so "12.3" isn't quietly read as 12.0.0.3
        public static bool IsIPv4(string text)
        {
            var parts = text.Split('.');
            if (parts.Length != 4)
            {
                return false;
            }

            foreach (var part in parts)
            {
                if (part.Length == 0 || part.Length > 3 || !byte.TryParse(part, out _))
                {
                    return false;
                }

                foreach (var c in part)
                {
                    if (c < '0' || c > '9')
                    {
                        return false;
                    }
                }
            }

            return true;
        }
    }
}
