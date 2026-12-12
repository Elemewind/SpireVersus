using System;
using System.Reflection;
using SpireVersus.Integration;

internal static class DirectIpChecks
{
    public static void Verify()
    {
        var type = typeof(RaceController).Assembly.GetType("SpireVersus.Integration.VersusDesktopJoin", true);
        var parse = type.GetMethod("TryAddress", BindingFlags.Static | BindingFlags.NonPublic);
        foreach (var (input, expected) in new (string, string)[]
        {
            (" 192.168.1.7 ", "192.168.1.7"), ("10.0.0.8:33771", "10.0.0.8"),
            ("192.168.001.010", "192.168.1.10"), ("127.0.0.1", "127.0.0.1"),
            (null, null), ("", null), ("host.local", null), ("127.1", null),
            ("2130706433", null), ("0x7f.0.0.1", null), ("::1", null),
            ("1.2.3.256", null), ("10.0.0.8:33772", null), ("10.0.0.8::33771", null)
        })
        {
            var args = new object[] { input, null };
            bool valid = (bool)parse.Invoke(null, args);
            if (valid != (expected != null) || (string)args[1] != expected)
                throw new InvalidOperationException($"Unexpected Direct IP validation for '{input}'.");
        }
        Console.WriteLine("Passed Direct IP entry and copied endpoint validation, including invalid ports, IPv6, shortcuts and malformed addresses.");
    }
}
