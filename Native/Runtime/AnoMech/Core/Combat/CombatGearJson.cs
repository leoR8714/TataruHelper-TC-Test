using System;
using System.IO;

namespace AnoMech.Core.Combat;

internal static class CombatGearJson
{
    internal const string TcBuild = "2026.11.05.0000.0000";

    internal static Stream Open(string resource, string fileName)
    {
        if (typeof(CombatGearJson).Assembly.GetManifestResourceStream(resource) is { } embedded)
            return embedded;
        foreach (var root in Candidates())
        {
            var path = Path.Combine(root, "Sources", "Combat", fileName);
            if (File.Exists(path)) return File.OpenRead(path);
        }
        throw new InvalidDataException("Missing " + fileName + ". Embed it as " + resource + ".");
    }

    private static string[] Candidates()
    {
        var start = AppContext.BaseDirectory;
        var roots = new string[8];
        var count = 0;
        for (var dir = start; !string.IsNullOrEmpty(dir) && count < roots.Length; )
        {
            roots[count++] = dir;
            var parent = Directory.GetParent(dir);
            dir = parent?.FullName;
        }
        return roots[..count];
    }
}
