using System.Text.Json;
using Meitou.Modding;
using StealthRebalanced;

namespace StealthRebalanced.Tests;

/// <summary>Checks that the assembly entry and its manifest agree.</summary>
public sealed class ManifestTests
{
    [Fact]
    public void Manifest_names_a_valid_entry_and_matching_mod_id()
    {
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "meitou.json")));
        var root = manifest.RootElement;
        var entryName = root.GetProperty("entry").GetString();
        var entry = typeof(ModEntry).Assembly.GetType(entryName!);

        Assert.NotNull(entry);
        Assert.True(typeof(IMod).IsAssignableFrom(entry));
        Assert.Equal(ModEntry.Id, root.GetProperty("id").GetString());
        Assert.Equal(2, root.GetProperty("apiVersion").GetInt32());
        Assert.Equal("StealthRebalanced.dll", root.GetProperty("assemblies")[0].GetString());
        Assert.Equal("StealthRebalanced.ModEntry", entryName);
        Assert.Equal(">=0.56.0", root.GetProperty("gameVersion").GetString());
    }

    [Fact]
    public void Changes_file_matches_manifest_version_and_template_schema()
    {
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "meitou.json")));
        using var changes = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "changes.json")));

        string version = manifest.RootElement.GetProperty("version").GetString()!;
        var firstEntry = changes.RootElement[0];

        Assert.Equal(version, firstEntry.GetProperty("version").GetString());
        Assert.Equal(JsonValueKind.Array, firstEntry.GetProperty("lines").ValueKind);
        Assert.True(firstEntry.GetProperty("lines").GetArrayLength() > 0);
    }
}
