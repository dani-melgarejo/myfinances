using System.Runtime.CompilerServices;
using System.Text.Json;

namespace ZZApp.Tests.Support;

/// <summary>Golden-master comparison against JSON files kept next to the tests.</summary>
public static class Approved
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    /// <summary>Compares the value with Characterization/Approved/{name}.json; creates the file and fails when it is missing.</summary>
    public static void Verify(string name, object actual)
    {
        var supportDirectory = Path.GetDirectoryName(SourcePath())!;
        var path = Path.Combine(supportDirectory, "..", "Characterization", "Approved", name + ".json");
        var json = JsonSerializer.Serialize(actual, Options).ReplaceLineEndings("\n");

        if (!File.Exists(path))
        {
            File.WriteAllText(path, json);
            Assert.Fail($"approved file created, review and re-run: {Path.GetFullPath(path)}");
        }

        var expected = File.ReadAllText(path).ReplaceLineEndings("\n");
        Assert.Equal(expected, json);
    }

    /// <summary>Returns the content of Characterization/Approved/{name}.json.</summary>
    public static string Read(string name) =>
        File.ReadAllText(Path.Combine(Path.GetDirectoryName(SourcePath())!, "..", "Characterization", "Approved", name + ".json"));

    private static string SourcePath([CallerFilePath] string path = "") => path;
}
