using System;

namespace StepPlaza.Core
{
    public enum LaunchMode
    {
        Menu,
        Server,
        Host,
        Client
    }

    // command line args: -server, -host, -client, -name Sam, -ip 127.0.0.1, -port 7777
    // -room "Sam's Plaza" makes -server / -host open an online room, or -client join one (instead of the IP)
    // -password walk123 sets the room password (server / host) or the one to join with (client)
    // -devtools turns on the demo time skip (F9) on a server or host
    public sealed class LaunchOptions
    {
        public LaunchMode Mode { get; private set; } = LaunchMode.Menu;
        public string PlayerName { get; private set; }
        public string Address { get; private set; }
        public ushort? Port { get; private set; }
        public bool DevTools { get; private set; }
        public string Room { get; private set; }
        public string Password { get; private set; }

        public static LaunchOptions Parse(string[] args)
        {
            var options = new LaunchOptions();
            if (args == null)
            {
                return options;
            }

            for (var i = 0; i < args.Length; i++)
            {
                var arg = args[i].ToLowerInvariant();
                var next = i + 1 < args.Length ? args[i + 1] : null;

                switch (arg)
                {
                    case "-server":
                        options.Mode = LaunchMode.Server;
                        break;
                    case "-host":
                        options.Mode = LaunchMode.Host;
                        break;
                    case "-client":
                        options.Mode = LaunchMode.Client;
                        break;
                    case "-devtools":
                        options.DevTools = true;
                        break;
                    case "-room" when next != null:
                        options.Room = next;
                        i++;
                        break;
                    case "-password" when next != null:
                        options.Password = next;
                        i++;
                        break;
                    case "-name" when next != null:
                        options.PlayerName = next;
                        i++;
                        break;
                    case "-ip" when next != null:
                        options.Address = next;
                        i++;
                        break;
                    case "-port" when next != null:
                        if (ushort.TryParse(next, out var port))
                        {
                            options.Port = port;
                        }

                        i++;
                        break;
                }
            }

            return options;
        }

        public static LaunchOptions FromEnvironment() => Parse(Environment.GetCommandLineArgs());
    }
}
