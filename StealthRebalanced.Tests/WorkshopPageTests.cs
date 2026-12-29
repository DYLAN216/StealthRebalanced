namespace StealthRebalanced.Tests;

/// <summary>Checks the Steam Workshop description bundled for future releases.</summary>
public sealed class WorkshopPageTests
{
    private const int MaxDescriptionLength = 7900;

    [Fact]
    public void The_description_fits_in_a_VDF_value()
    {
        string text = Description();
        Assert.False(string.IsNullOrWhiteSpace(text), "The Workshop description is empty.");
        Assert.DoesNotContain('"', text);
        Assert.DoesNotContain('\\', text);
        Assert.True(text.Length <= MaxDescriptionLength, $"The Workshop description has {text.Length} characters.");
    }

    [Fact]
    public void The_description_leaves_the_MeitouClient_version_to_the_watcher()
    {
        Assert.DoesNotMatch(@"Requires Meitou(Client)? \d", Description());
    }

    [Fact]
    public void Every_heading_in_the_description_is_closed()
    {
        string text = Description();
        Assert.Equal(CountOf(text, "[h1]"), CountOf(text, "[/h1]"));
        Assert.Equal(CountOf(text, "[h2]"), CountOf(text, "[/h2]"));
        Assert.Equal(CountOf(text, "[h3]"), CountOf(text, "[/h3]"));
    }

    private static int CountOf(string text, string tag) => text.Split(tag).Length - 1;

    private static string Description()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string path = Path.Combine(dir.FullName, "docs", "workshop", "description.txt");
            if (File.Exists(path)) return File.ReadAllText(path);
        }
        throw new FileNotFoundException("No docs/workshop/description.txt above " + AppContext.BaseDirectory);
    }
}
