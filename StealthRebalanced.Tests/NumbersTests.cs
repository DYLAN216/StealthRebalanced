using System.Text.RegularExpressions;

namespace StealthRebalanced.Tests;

/// <summary>Checks the README's shared task-type and dialogue-code number block. This mod currently claims no such numbers.</summary>
public sealed partial class NumbersTests
{
    [Fact]
    public void Every_listed_number_is_inside_the_declared_block()
    {
        var listed = Listed();
        if (Block() is not var (first, last))
        {
            Assert.True(listed.Count == 0, "The README lists numbers but names no block.");
            return;
        }

        var outside = listed.Where(n => n < first || n > last).Order().ToList();
        Assert.True(outside.Count == 0, $"Outside block {first}-{last}: {string.Join(", ", outside)}.");
    }

    [GeneratedRegex(@"^Block (\d+)-(\d+)", RegexOptions.Multiline)]
    private static partial Regex BlockLine();

    [GeneratedRegex(@"^\| (\d+)(?:-(\d+))? \|", RegexOptions.Multiline)]
    private static partial Regex Row();

    public static (int First, int Last)? Block() =>
        BlockLine().Match(Section()) is { Success: true } m ? (int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value)) : null;

    public static HashSet<int> Listed()
    {
        var numbers = new HashSet<int>();
        foreach (Match row in Row().Matches(Section()))
        {
            int first = int.Parse(row.Groups[1].Value);
            int last = row.Groups[2].Success ? int.Parse(row.Groups[2].Value) : first;
            for (int n = first; n <= last; n++) numbers.Add(n);
        }
        return numbers;
    }

    private static string Section()
    {
        string text = File.ReadAllText(ReadmePath());
        int start = text.IndexOf("\n## Numbers", StringComparison.Ordinal);
        Assert.True(start >= 0, "The README has no '## Numbers' section.");
        int end = text.IndexOf("\n## ", start + 1, StringComparison.Ordinal);
        return end < 0 ? text[start..] : text[start..end];
    }

    private static string ReadmePath()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string path = Path.Combine(dir.FullName, "README.md");
            if (File.Exists(path)) return path;
        }
        throw new FileNotFoundException("No README.md above " + AppContext.BaseDirectory);
    }
}
