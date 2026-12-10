using System.Collections.Generic;
using UnityEngine;

namespace Heist
{
    /// Team colors (protocol palette) and display names. HeistClient overwrites names from the server roster.
    public static class TeamInfo
    {
        static readonly string[] Hex = { "#e63946", "#2a9d8f", "#e9c46a", "#9b5de5", "#00b4d8", "#f15bb5" };
        static readonly string[] DefaultNames = { "RED", "TEAL", "GOLD", "PURPLE", "BLUE", "PINK" };
        static readonly Dictionary<string, string> Names = new();

        public static int Index(string teamId) => int.TryParse(teamId?.TrimStart('t'), out var i) && i > 0 ? (i - 1) % Hex.Length : 0;

        public static Color Color(string teamId)
        {
            UnityEngine.ColorUtility.TryParseHtmlString(Hex[Index(teamId)], out var c);
            return c;
        }

        public static string Name(string teamId) => teamId != null && Names.TryGetValue(teamId, out var n) ? n : DefaultNames[Index(teamId)];
        public static void SetName(string teamId, string name) { Names[teamId] = string.IsNullOrEmpty(name) ? DefaultNames[Index(teamId)] : name.ToUpperInvariant(); }
    }
}
