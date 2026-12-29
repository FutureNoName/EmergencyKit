using System.CommandLine;
using EmergencyKit.Cli;
using EmergencyKit.DeltaChat;

namespace EmergencyKit.Tests.DeltaChat;

public sealed class DeltaChatServerPathTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("ek server ").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string CreateServer(params string[] subfolders)
    {
        var folder = Directory.CreateDirectory(Path.Combine([_folder, .. subfolders])).FullName;
        var file = Path.Combine(folder, DeltaChatServerPath.FileName);
        File.WriteAllText(file, "");
        return file;
    }

    [Fact]
    public void WithoutOptionsTheDefaultIsUsed() =>
        Assert.Equal(DeltaChatServerPath.Default, DeltaChatServerPath.Resolve(null, null));

    [Fact]
    public void FileIsUsedUnchanged() =>
        Assert.Equal("some/server", DeltaChatServerPath.Resolve("some/server", null));

    [Fact]
    public void FolderWithTheServerItselfIsAccepted()
    {
        var server = CreateServer();
        Assert.Equal(server, DeltaChatServerPath.Resolve(null, _folder));
    }

    [Fact]
    public void FolderWithNodeModulesIsAccepted()
    {
        var server = CreateServer(DeltaChatServerPath.PackageFolder);
        Assert.Equal(server, DeltaChatServerPath.Resolve(null, _folder));
    }

    [Fact]
    public void FolderWithoutServerNamesTheFolder()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => DeltaChatServerPath.Resolve(null, _folder));
        Assert.Contains(_folder, error.Message);
    }

    [Fact]
    public void FileAndFolderTogetherAreRejected() =>
        Assert.Throws<InvalidOperationException>(() => DeltaChatServerPath.Resolve("some/server", _folder));

    [Theory]
    [InlineData("lab-setup")]
    [InlineData("lab-test", "--sender", "1", "--to", "x")]
    public async Task CommandReportsAFolderWithoutServer(string name, params string[] args)
    {
        Command command = name == LabSetupCommand.Name ? LabSetupCommand.Create() : LabTestCommand.Create();
        ParseResult parse = command.Parse([.. args, "--server-folder", _folder]);
        Assert.Empty(parse.Errors);
        Assert.Equal(3, await parse.InvokeAsync());
    }
}
