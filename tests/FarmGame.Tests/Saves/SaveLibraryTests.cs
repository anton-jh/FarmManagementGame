using FarmGame.Core.Files;
using FarmGame.Core.Maps;
using FarmGame.Core.Saves;
using FarmGame.Core.Simulation;
using static FarmGame.Tests.Saves.SaveTestFarms;
using static FarmGame.Tests.Simulation.FarmSimulationTests;

namespace FarmGame.Tests.Saves;

public sealed class SaveLibraryTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("farmgame-tests-");

    public void Dispose() => _root.Delete(recursive: true);

    private SaveLibrary Library => new(Path.Combine(_root.FullName, "Saves"));

    private void Save(string name, int minutesLater = 0)
    {
        var map = Map();
        Library.Save(new SaveName(name), Open(map, new FarmSimulation(map, Config)).Capture(), SavedAt.AddMinutes(minutesLater));
    }

    [Fact]
    public void Saves_are_listed_with_the_latest_first_and_broken_ones_last()
    {
        Assert.Empty(Library.List());
        Save("Åkers gård", 5);
        Save("First");
        Save("Last", 10);
        File.WriteAllText(Path.Combine(Library.RootPath, "Broken.farm"), "?");
        File.WriteAllText(Path.Combine(Library.RootPath, "Last.farm.tmp"), "?");
        File.WriteAllText(Path.Combine(Library.RootPath, "notes.txt"), "?");

        var saves = Library.List();

        Assert.Equal(["Last", "Åkers gård", "First", "Broken"], saves.Select(s => s.Title));
        Assert.Equal([null, null, null, "The save is damaged."], saves.Select(s => s.LoadError));
        Assert.Equal("Test", saves[0].Info!.MapName);
    }

    [Fact]
    public void A_renamed_or_copied_file_is_a_save_of_that_name()
    {
        Save("Farm");
        File.Copy(Library.PathOf(new SaveName("Farm")), Path.Combine(Library.RootPath, "From a friend.FARM"));
        Assert.Equal(["Farm", "From a friend"], Library.List().Select(s => s.Title).Order());
        Assert.True(Library.Has(new SaveName("From a friend")));
    }

    [Fact]
    public void Names_that_differ_in_case_are_the_same_save()
    {
        Save("Farm");
        Assert.True(Library.Has(new SaveName("FARM")));
        Save("FARM", 1);
        Assert.Equal(SavedAt.AddMinutes(1), Assert.Single(Library.List()).Info!.SavedAt);
    }

    [Fact]
    public void Delete_removes_only_that_save()
    {
        Save("Keep");
        Save("Gone");
        Library.Delete(Library.List().Single(s => s.Title == "Gone"));
        Assert.Equal(["Keep"], Library.List().Select(s => s.Title));
    }

    [Fact]
    public void Only_files_in_the_folder_are_its_saves()
    {
        Assert.Equal(new SaveName("a"), Library.NameOfSaveAt(Path.Combine(Library.RootPath, "a.farm")));
        Assert.Null(Library.NameOfSaveAt(Path.Combine(_root.FullName, "a.farm")));
        Assert.Null(Library.NameOfSaveAt(Path.Combine(Library.RootPath, "a.txt")));
    }

    [Theory]
    [InlineData("Farm")]
    [InlineData("Åkers gård, 2 (copy) – 100 %")]
    [InlineData("農場")]
    [InlineData("🚜")]
    [InlineData("Console")]
    [InlineData("v1.2")]
    public void Good_names(string name) => Assert.Null(PortableFileName.ProblemWith(name));

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData(".hidden")]
    [InlineData("ends.")]
    [InlineData("ends ")]
    [InlineData(" starts")]
    [InlineData("a/b")]
    [InlineData("a\\b")]
    [InlineData("a:b")]
    [InlineData("a?b")]
    [InlineData("a\"b")]
    [InlineData("a\nb")]
    [InlineData("a\0b")]
    [InlineData("con")]
    [InlineData("NUL.backup")]
    [InlineData("LPT1")]
    [InlineData("1234567890123456789012345678901234567890123456789012345678901")]
    public void Names_that_dont_work_everywhere(string name)
    {
        Assert.NotNull(PortableFileName.ProblemWith(name));
        Assert.Throws<ArgumentException>(() => new SaveName(name));
        Assert.Throws<ArgumentException>(() => new MapId(name));
    }

    [Fact]
    public void Half_a_character_is_no_name() => Assert.NotNull(PortableFileName.ProblemWith("a\ud83d"));
}
