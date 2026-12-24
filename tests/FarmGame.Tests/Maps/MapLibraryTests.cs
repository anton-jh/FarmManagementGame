using FarmGame.Core.Maps;

namespace FarmGame.Tests.Maps;

public sealed class MapLibraryTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("farmgame-library-");

    public void Dispose() => _root.Delete(recursive: true);

    private MapLibrary Library => new(_root.FullName, TestMaps.Rules);

    [Fact]
    public void A_missing_root_folder_lists_no_maps()
    {
        Assert.Empty(new MapLibrary(Path.Combine(_root.FullName, "nothing-here"), TestMaps.Rules).List());
    }

    [Fact]
    public void Lists_maps_sorted_by_name_with_their_size()
    {
        TestImages.WriteMap(Path.Combine(_root.FullName, "b"), "Zebra Farm", 4, 3);
        TestImages.WriteMap(Path.Combine(_root.FullName, "a"), "apple orchard", 2, 2);
        TestImages.WriteMap(Path.Combine(_root.FullName, "c"), "Mill", 1, 5);

        var maps = Library.List();

        Assert.Equal(["apple orchard", "Mill", "Zebra Farm"], maps.Select(m => m.Name));
        Assert.All(maps, m => Assert.Null(m.LoadError));
        Assert.Equal((4, 3), (maps[2].Map!.Header.WidthPx, maps[2].Map!.Header.HeightPx));
        Assert.Equal(new MapId("b"), maps[2].Id);
        Assert.Equal(Path.Combine(_root.FullName, "b", "map.json"), maps[2].DefinitionPath);
    }

    [Fact]
    public void Folders_without_a_map_file_are_skipped()
    {
        Directory.CreateDirectory(Path.Combine(_root.FullName, "empty"));
        File.WriteAllText(Path.Combine(_root.FullName, "stray.txt"), "not a map");
        TestImages.WriteMap(Path.Combine(_root.FullName, "real"), "Real", 2, 2);

        Assert.Equal(["Real"], Library.List().Select(m => m.Name));
    }

    [Fact]
    public void A_broken_map_is_listed_under_its_folder_name_with_the_reason()
    {
        var folder = Path.Combine(_root.FullName, "broken");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "map.json"), """{ "formatVersion": 1, "name": "Broken", "image": "gone.png" }""");

        var map = Assert.Single(Library.List());

        Assert.Equal("broken", map.Name);
        Assert.Null(map.Map);
        Assert.Equal("The image 'gone.png' doesn't exist.", map.LoadError);
    }

    [Fact]
    public void Delete_removes_the_map_folder()
    {
        TestImages.WriteMap(Path.Combine(_root.FullName, "keep"), "Keep", 2, 2);
        TestImages.WriteMap(Path.Combine(_root.FullName, "gone"), "Gone", 2, 2);

        Library.Delete(new MapId("gone"));

        Assert.False(Directory.Exists(Path.Combine(_root.FullName, "gone")));
        Assert.Equal(["Keep"], Library.List().Select(m => m.Name));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData("a/b")]
    [InlineData("a\\b")]
    public void Map_ids_must_be_plain_folder_names(string folderName)
    {
        Assert.Throws<ArgumentException>(() => new MapId(folderName));
    }
}
