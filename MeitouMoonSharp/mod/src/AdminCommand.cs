// MeitouMoonscript: the "moonscript" console command (multiplayer how-to section 9). Author: PZA. Licence: GPLv3 or later.
//   moonscript help | status | packs     anyone
//   moonscript on | off                  admin: switch packs and their world actions (until the game is restarted)
//   moonscript reset [--yes]             admin: clear this world's pack state; without --yes it only says what would be cleared
//   moonscript reload                    admin: find the packs again and restart the running ones
//   moonscript disable <pack>            admin: stop one pack
// Phase 1: packs run only where the world is this machine's own (single player), so the admin words work there. In a joined game there is
// nothing on the server to switch and they say so; nothing is sent. Registered by reflection: Meitou before 0.25.0 has no console commands.
using System.Linq.Expressions;
using Meitou.Modding;

namespace PZA.Moonscript;

public static class AdminCommand
{
    public const string Name = "moonscript";
    public const string Usage = "moonscript help | status | packs | on | off | reset [--yes] | reload | disable <pack>";
    static readonly string[] Admin = ["on", "off", "reset", "reload", "disable"];

    /// <summary>What the command acts on (the mod; the offline check gives its own).</summary>
    public interface ITarget
    {
        bool Enabled { get; }
        bool HasInterface { get; }
        IReadOnlyList<string> PackLines();
        int RunningPacks { get; }
        int SavedEntries { get; }
        string SetEnabled(bool on);
        string Reset();
        string Reload();
        string Disable(string pack);
    }

    public static string Run(IReadOnlyList<string> arguments, ITarget t, string version, Action<string> log)
    {
        var args = arguments.Select(a => a.Trim()).Where(a => a.Length > 0).Take(3).ToArray();
        string sub = args.Length == 0 ? "help" : args[0].ToLowerInvariant();
        switch (sub)
        {
            case "help": return Help(version);
            case "status":
                return $"moonscript {version}: {(Multiplayer.Joined ? "joined game, world actions off" : !t.HasInterface ? "no interface here, packs do not run" : t.Enabled ? "on" : "off (until restart)")}; "
                     + $"{t.RunningPacks} pack(s) running, {t.SavedEntries} saved entr{(t.SavedEntries == 1 ? "y" : "ies")}";
            case "packs": return string.Join("\n", t.PackLines());
        }
        if (!Admin.Contains(sub)) return $"moonscript: unknown subcommand '{sub}'\n{Usage}";
        if (Multiplayer.Joined) return "moonscript: packs run only in single player, so there is nothing on this server to administer.";
        if (!t.HasInterface) return "moonscript: packs do not run without a game window; nothing to administer here.";
        string result = sub switch
        {
            "on" => t.SetEnabled(true),
            "off" => t.SetEnabled(false),
            "reset" => args.Length > 1 && args[1] == "--yes" ? t.Reset() : $"would clear {t.SavedEntries} saved pack entr{(t.SavedEntries == 1 ? "y" : "ies")} of this world; run \"moonscript reset --yes\"",
            "reload" => t.Reload(),
            _ => args.Length > 1 ? t.Disable(args[1]) : "moonscript disable <pack> (see: moonscript packs)",
        };
        string typed = string.Join(" ", args).Replace('\n', ' ');
        log($"admin: single player ran \"{Name} {typed}\" -> {result}");
        return result;
    }

    public static string Help(string version) => string.Join("\n",
        $"moonscript (MeitouMoonscript {version})",
        "  moonscript help | status | packs: anyone",
        "  moonscript on | off: switch packs and their world actions until restart (single player)",
        "  moonscript reset [--yes]: clear this world's saved pack state (single player)",
        "  moonscript reload: find packs again and restart the running ones (single player)",
        "  moonscript disable <pack>: stop one pack (single player)",
        "In a joined game Lua world actions are off; see the mod's README, \"Multiplayer\".");

    /// <summary>ModContext.AddConsoleCommand where this Meitou has it; false before 0.25.0.</summary>
    public static bool Register(ModContext context, Func<IReadOnlyList<string>, string> run)
    {
        var add = context.GetType().GetMethod("AddConsoleCommand");
        if (add is null) return false;
        var p = add.GetParameters();
        if (p.Length != 4 || !p[3].ParameterType.IsGenericType) return false;
        var contextType = p[3].ParameterType.GetGenericArguments()[0];
        var c = Expression.Parameter(contextType, "c");
        var call = Expression.Invoke(Expression.Constant(run), Expression.Convert(Expression.Property(c, "Arguments"), typeof(IReadOnlyList<string>)));
        var handler = Expression.Lambda(p[3].ParameterType, call, c).Compile();
        add.Invoke(context, [Name, Usage, "MeitouMoonscript: packs and Lua world actions. \"moonscript help\" for more.", handler]);
        return true;
    }
}
