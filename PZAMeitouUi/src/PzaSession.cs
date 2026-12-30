// PZA's Meitou UI: the session binder. Author: PZA. Licence: GPLv3 or later.
// Meitou 0.27.1-nightly.20261212.2 (multiplayer replicas) gave WorldSession a base class, ClientSession, and retyped its holders:
//   GameHost.Session          WorldSession field   -> ClientSession field
//   PlayerInterface.Session   WorldSession field   -> ClientSession property (replaced when a server is joined or left)
//   WorldSession.Tick()       declared on WorldSession -> declared on ClientSession (non-virtual; WorldSession inherits it)
// A local game (single player, or the host of a server) still runs a WorldSession; a joined server's replica is another ClientSession with no
// World. PzaSession binds every shape, so one build runs on 0.20.1 through the newest nightly:
//   Bind(owner)  a getter for owner.Session: the old WorldSession field as a field ref, else a field or property whose type WorldSession
//                derives from, compiled once; it answers null when the session is not a WorldSession (a replica).
//   Tick()       the control tick to patch: WorldSession.Tick() as its DECLARING type has it. Harmony refuses a method reflected through a
//                subclass ("You can only patch implemented methods/constructors. Patch the declared method ClientSession::Tick", the
//                ArgumentException CATS logged on 2026-12-12). Patch it with an `object __instance` postfix and cast (`as WorldSession`).
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using HarmonyLib;
using Meitou.Game.Host;

namespace PZA.MeitouUi;

/// <summary>Reads an owner's session as a <see cref="WorldSession"/>; null when there is none or it is a replica's.</summary>
public delegate WorldSession? PzaSessionGetter(object owner);

public static class PzaSession
{
    /// <summary>A getter for <paramref name="owner"/>'s <paramref name="name"/> (GameHost or PlayerInterface "Session"), or null when the
    /// member is missing or cannot hold a WorldSession.</summary>
    public static PzaSessionGetter? Bind(Type? owner, string name = "Session")
    {
        if (owner is null) return null;
        var ws = typeof(WorldSession);
        if (AccessTools.Field(owner, name) is { IsStatic: false } f)
        {
            if (f.FieldType == ws)
            {
                var r = AccessTools.FieldRefAccess<WorldSession>(owner, name);
                return o => r(o);
            }
            return f.FieldType.IsAssignableFrom(ws) ? Compile(owner, o => Expression.Field(o, f)) : null;
        }
        if (AccessTools.Property(owner, name) is { } p && p.GetMethod is { IsStatic: false } && p.GetIndexParameters().Length == 0
            && p.PropertyType.IsAssignableFrom(ws))
            return Compile(owner, o => Expression.Property(o, p));
        return null;
    }

    /// <summary>What <see cref="Bind"/> found, for the start-up log ("field WorldSession", "property ClientSession", "missing").</summary>
    public static string Shape(Type? owner, string name = "Session")
    {
        if (owner is null) return "missing";
        if (AccessTools.Field(owner, name) is { IsStatic: false } f) return "field " + f.FieldType.Name;
        if (AccessTools.Property(owner, name) is { } p) return "property " + p.PropertyType.Name;
        return "missing";
    }

    /// <summary>The control tick: WorldSession.Tick() as WorldSession declares or inherits it (ClientSession.Tick on 0.27.1 nightlies).</summary>
    public static MethodInfo? Tick() => Declared(AccessTools.Method(typeof(WorldSession), "Tick", Type.EmptyTypes));

    /// <summary>A method as its declaring type reflects it (what Harmony patches), or null.</summary>
    public static MethodInfo? Declared(MethodInfo? m) =>
        m?.DeclaringType is { } t && t != m.ReflectedType ? AccessTools.DeclaredMethod(t, m.Name, m.GetParameters().Select(p => p.ParameterType).ToArray()) ?? m : m;

    static PzaSessionGetter Compile(Type owner, Func<Expression, Expression> member)
    {
        var o = Expression.Parameter(typeof(object), "owner");
        var body = Expression.TypeAs(member(Expression.Convert(o, owner)), typeof(WorldSession));
        return Expression.Lambda<PzaSessionGetter>(body, o).Compile();
    }
}
