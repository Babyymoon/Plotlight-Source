using System.IO.Compression;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

if (args.Length != 3 || !Regex.IsMatch(args[1], @"\A[A-Za-z0-9][A-Za-z0-9-]*/[A-Za-z0-9_.-]+\z")
    || string.IsNullOrWhiteSpace(args[2]))
{
    Console.Error.WriteLine("Usage: Plotlight.Release <build directory> <owner/repository> <tag>");
    return 2;
}

var buildDirectory = Path.GetFullPath(args[0]);
var repository = args[1];
var tag = Uri.EscapeDataString(args[2]);
var files = new[] { "HousingBoard.dll", "HousingBoard.json", "images/icon.png" };
var packagePath = Path.Combine(buildDirectory, "latest.zip");
var temporaryPackage = packagePath + "." + Guid.NewGuid().ToString("N") + ".tmp";

try
{
    foreach (var file in files)
    {
        if (!File.Exists(Path.Combine(buildDirectory, file)))
            throw new FileNotFoundException($"Build output is missing {file}. Build HousingBoard.csproj first.");
    }

    var entry = JsonNode.Parse(File.ReadAllText(Path.Combine(buildDirectory, "HousingBoard.json")))?.AsObject()
        ?? throw new JsonException("Invalid plugin manifest.");
    var assemblyVersion = AssemblyName.GetAssemblyName(Path.Combine(buildDirectory, "HousingBoard.dll")).Version;
    if (assemblyVersion?.ToString() != entry["AssemblyVersion"]?.GetValue<string>())
        throw new InvalidDataException("The assembly and manifest versions differ.");

    var repositoryUrl = $"https://github.com/{repository}";
    var releaseUrl = $"{repositoryUrl}/releases/download/{tag}/latest.zip";
    entry["RepoUrl"] = repositoryUrl;
    entry["DownloadLinkInstall"] = releaseUrl;
    entry["DownloadLinkUpdate"] = releaseUrl;
    entry["IconUrl"] = $"https://raw.githubusercontent.com/{repository}/{tag}/images/icon.png";
    var index = new JsonArray(entry).ToJsonString(new JsonSerializerOptions { WriteIndented = true });

    using (var zip = ZipFile.Open(temporaryPackage, ZipArchiveMode.Create))
    {
        foreach (var file in files)
            zip.CreateEntryFromFile(Path.Combine(buildDirectory, file), file, CompressionLevel.Optimal);
    }

    File.Move(temporaryPackage, packagePath, overwrite: true);
    File.WriteAllText(Path.Combine(buildDirectory, "repo.json"), index + Environment.NewLine);
    Console.WriteLine($"Created latest.zip and repo.json in {buildDirectory}");
    return 0;
}
catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or BadImageFormatException)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}
finally
{
    if (File.Exists(temporaryPackage))
        File.Delete(temporaryPackage);
}
