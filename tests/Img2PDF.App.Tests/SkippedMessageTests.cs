using System.Xml.Linq;
using Img2PDF.App.ViewModels;

namespace Img2PDF.App.Tests;

// Runs against the app's real English strings, read from Resources.resw as text, so a wording
// change there that breaks the family's skipped wording fails here.
public class SkippedMessageTests
{
    private static readonly Dictionary<string, string> Strings = XDocument
        .Load(Path.Combine(RepoRoot.Find(), "src", "Img2PDF.App", "Strings", "en-us", "Resources.resw"))
        .Root!
        .Elements("data")
        .ToDictionary(d => (string)d.Attribute("name")!, d => (string)d.Element("value")!);

    private static string? Compose(string[] skipped, string[] alreadyAdded) =>
        SkippedMessage.Compose(skipped, alreadyAdded, key => Strings[key]);

    [Fact]
    public void NothingSkipped_GivesNoMessage()
    {
        Assert.Null(Compose([], []));
    }

    [Fact]
    public void OneUnsupportedFile()
    {
        Assert.Equal("Skipped notes.txt", Compose(["notes.txt"], []));
    }

    [Fact]
    public void OneDuplicate()
    {
        Assert.Equal("Skipped photo.jpg: already added", Compose([], ["photo.jpg"]));
    }

    [Fact]
    public void SeveralFiles_CountsAndListsThem_DuplicatesMarked()
    {
        Assert.Equal(
            "3 files skipped: notes.txt, already added: a.jpg, already added: b.png",
            Compose(["notes.txt"], ["a.jpg", "b.png"]));
    }
}
