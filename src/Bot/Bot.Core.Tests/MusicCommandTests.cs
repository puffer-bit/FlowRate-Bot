using Bot.Core.Music;

namespace Bot.Core.Tests;

public class MusicCommandTests
{
    [Theory]
    [InlineData("/play", MusicAction.Play, null)]
    [InlineData("  /play  ", MusicAction.Play, null)]
    [InlineData("/play song.mp3", MusicAction.Play, "song.mp3")]
    [InlineData("/play   my song.ogg \n", MusicAction.Play, "my song.ogg")]
    [InlineData("/play https://example.org/radio.ogg", MusicAction.Play, "https://example.org/radio.ogg")]
    [InlineData("/stop", MusicAction.Stop, null)]
    public void Parse_ReadsTheCommand(string text, MusicAction action, string? source) =>
        Assert.Equal(new MusicCommand(action, source), MusicCommand.Parse(text));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("/player")]
    [InlineData("/stop now")]
    [InlineData("play song.mp3")]
    [InlineData("/ping")]
    public void Parse_IgnoresOtherMessages(string? text) => Assert.Null(MusicCommand.Parse(text));

    [Theory]
    [InlineData("https://example.org/a.mp3", true)]
    [InlineData("http://example.org/a.mp3", true)]
    [InlineData("file:///etc/passwd", false)]
    [InlineData("song.mp3", false)]
    public void IsLink_TakesHttpOnly(string source, bool expected) => Assert.Equal(expected, MusicSource.IsLink(source));

    [Fact]
    public void PathIn_KeepsTheFileInTheFolder()
    {
        var folder = Path.Combine(Path.GetTempPath(), "music");
        Assert.Equal(Path.Combine(folder, "a.mp3"), MusicSource.PathIn(folder, "a.mp3"));
        Assert.Equal(Path.Combine(folder, "album", "b.ogg"), MusicSource.PathIn(folder, "album/b.ogg"));
    }

    [Theory]
    [InlineData("../secret.txt")]
    [InlineData("album/../../secret.txt")]
    [InlineData("/etc/passwd")]
    [InlineData("..")]
    [InlineData(" ")]
    public void PathIn_RefusesWhatLeadsOut(string name) =>
        Assert.Null(MusicSource.PathIn(Path.Combine(Path.GetTempPath(), "music"), name));
}
