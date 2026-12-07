// Author: PZA. Licence: GPLv3 or later.
// Finds a GameHost member by SHAPE, on the old layout and the new one. Meitou 0.26.3-nightly.20261205.2 split GameHost: DrawnPosition, Tracked,
// FillDrawList, FillWorldDrawList, GatherPortraitKeys and PortraitKey went to the CharacterFeed in host.Characters, MouseLook to the HostInput
// in host.Input, ApplyCamera to the CameraSync in host.CameraSync. A member is looked up on GameHost first (0.20.1 to .20261205), then on the
// type of each instance field or property of GameHost declared in the game's own assembly (one level, the split's shape). A name plus the exact
// parameter types (and, when given, the return type) pick it; two different homes with the same shape count as not found (never a guess).
using System.Reflection;

namespace PZA.MeitouUi;

public static class PzaHostShape
{
    const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly;

    /// <summary>The members of <paramref name="host"/> (field or property) whose type belongs to the game's assembly: the split's sub-objects.</summary>
    public static IEnumerable<(MemberInfo Member, Type Type)> SubObjects(Type host)
    {
        for (var t = host; t is not null && t != typeof(object); t = t.BaseType)
        {
            foreach (var f in t.GetFields(All))
                if (!f.IsStatic && !f.Name.StartsWith('<') && f.FieldType.Assembly == host.Assembly && f.FieldType.IsClass && f.FieldType != host) yield return (f, f.FieldType);
            foreach (var p in t.GetProperties(All))
                if (p.GetIndexParameters().Length == 0 && p.GetMethod is not null && p.PropertyType.Assembly == host.Assembly && p.PropertyType.IsClass && p.PropertyType != host) yield return (p, p.PropertyType);
        }
    }

    static MethodInfo? On(Type t, string name, Type[] args, Type? returns) =>
        t.GetMethods(All | BindingFlags.Static).FirstOrDefault(m => m.Name == name && (returns is null || m.ReturnType == returns)
            && m.GetParameters().Select(p => p.ParameterType).SequenceEqual(args));

    /// <summary>The method <paramref name="name"/>(<paramref name="args"/>) on GameHost, else on one sub-object; <paramref name="via"/> is the field or
    /// property that reaches its owner (null = GameHost itself). Null when there is none or when two sub-objects both have it.</summary>
    public static MethodInfo? Find(Type host, string name, Type[] args, out MemberInfo? via, Type? returns = null)
    {
        via = null;
        if (On(host, name, args, returns) is { } own) return own;
        MethodInfo? found = null;
        foreach (var (member, type) in SubObjects(host))
        {
            if (On(type, name, args, returns) is not { } m) continue;
            if (found is not null && found.DeclaringType != m.DeclaringType) { via = null; return null; }
            found = m; via ??= member;
        }
        return found;
    }

    /// <summary>The property <paramref name="name"/> of type <paramref name="type"/> on GameHost, else on one sub-object (same rules as <see cref="Find"/>).</summary>
    public static PropertyInfo? FindProperty(Type host, string name, Type type, out MemberInfo? via)
    {
        via = null;
        bool Fits(PropertyInfo? p) => p is not null && p.PropertyType == type && p.GetIndexParameters().Length == 0 && p.GetMethod is not null;
        if (host.GetProperties(All).FirstOrDefault(p => p.Name == name && Fits(p)) is { } own) return own;
        PropertyInfo? found = null;
        foreach (var (member, owner) in SubObjects(host))
        {
            if (owner.GetProperties(All).FirstOrDefault(p => p.Name == name && Fits(p)) is not { } p) continue;
            if (found is not null && found.DeclaringType != p.DeclaringType) { via = null; return null; }
            found = p; via ??= member;
        }
        return found;
    }

    /// <summary>The object a <see cref="Find"/> method runs on, from the game host.</summary>
    public static object? Owner(object host, MemberInfo? via) => via switch
    {
        FieldInfo f => f.GetValue(host),
        PropertyInfo p => p.GetValue(host),
        _ => host,
    };

    /// <summary>The GameHost behind a patched method's instance: the host itself (old layout) or a sub-object that holds it (the split's
    /// CameraSync / CharacterFeed / HostInput keep it as their constructor's captured parameter).</summary>
    public static object? HostOf(object? instance, Type host)
    {
        if (instance is null || host.IsInstanceOfType(instance)) return instance;
        for (var t = instance.GetType(); t is not null && t != typeof(object); t = t.BaseType)
            foreach (var f in t.GetFields(All))
                if (host.IsAssignableFrom(f.FieldType) && f.GetValue(instance) is { } h) return h;
        return null;
    }
}
