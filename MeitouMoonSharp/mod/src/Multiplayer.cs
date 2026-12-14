// MeitouMoonscript in multiplayer. Author: PZA. Licence: GPLv3 or later.
// Phase 1: in a joined game (every player's, the host's own too) there is no world on this machine, so Lua world actions are refused here
// with a note instead of being queued and never sent, nothing of an earlier single-player world is shown as this one's, and the player is
// told about .lua files they added under this mod's folder (multiplayer parity hashes every .lua). No networked API is used.
using System.Reflection;
using Meitou.Game.Host;

namespace PZA.Moonscript;

public static class Multiplayer
{
    public const string Note = "Lua world actions are not available in a joined game (packs need the game's own world); they stay off until you play single player.";

    /// <summary>The .lua files this mod ships (the offline check compares the staged folder with this list).</summary>
    public static readonly IReadOnlyList<string> ShippedLua =
    [
        "packs/combat-ticker/main.lua", "packs/compass/main.lua", "packs/war-ticker/main.lua", "packs/wasteland-dice/main.lua",
        "scripts/battle.lua", "scripts/crawlers.lua", "scripts/fight.lua", "scripts/hello.lua",
    ];

    public static bool Joined { get; private set; }

    static Type? s_playerType;
    static FieldInfo? s_field;
    static PropertyInfo? s_prop;

    /// <summary>A session that is there and is not the game's own world's.</summary>
    public static bool IsReplica(object? session) => session is not null && session is not WorldSession;

    static object? RawSession(object player)
    {
        try
        {
            var t = player.GetType();
            if (t != s_playerType)
            {
                const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
                s_playerType = t;
                s_field = t.GetField("Session", all);
                s_prop = s_field is null ? t.GetProperty("Session", all) : null;
            }
            return s_field?.GetValue(player) ?? s_prop?.GetValue(player);
        }
        catch (Exception) { return null; }   // a failed read = not joined
    }

    /// <summary>Once a frame with the game's player interface; true on the frame a joined game starts.</summary>
    public static bool Update(object? player) => Set(player is not null && IsReplica(RawSession(player)));

    /// <summary>The state itself (the offline check calls it); true when it turns joined.</summary>
    public static bool Set(bool joined)
    {
        bool began = joined && !Joined;
        Joined = joined;
        return began;
    }

    /// <summary>The .lua files under scripts/ and packs/ that this mod did not ship (relative, forward slashes, at most 16).</summary>
    public static IReadOnlyList<string> UserLua(string modFolder)
    {
        var found = new List<string>();
        foreach (var top in new[] { "scripts", "packs" })
        {
            try
            {
                string dir = Path.Combine(modFolder, top);
                if (!Directory.Exists(dir)) continue;
                var opts = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
                foreach (var f in Directory.EnumerateFiles(dir, "*.lua", opts))
                {
                    string rel = Path.GetRelativePath(modFolder, f).Replace('\\', '/');
                    if (!ShippedLua.Contains(rel, StringComparer.OrdinalIgnoreCase)) found.Add(rel);
                    if (found.Count >= 16) return found;
                }
            }
            catch (Exception) { }
        }
        return found;
    }

    public static string? ParityWarning(string modFolder)
    {
        var f = UserLua(modFolder);
        return f.Count == 0 ? null : $"multiplayer: {f.Count} .lua file(s) you added under this mod's folder ({string.Join(", ", f.Take(4))}{(f.Count > 4 ? ", ..." : "")}) make it differ from the server's copy; move them out to join a game.";
    }
}
