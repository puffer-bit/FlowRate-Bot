using Bot.Core.Music;

namespace Bot.Core.Tests;

public class YtDlpTests
{
    static readonly string[] Hosts = ["youtube.com", "youtu.be", "vk.com"];

    [Theory]
    [InlineData("https://www.youtube.com/watch?v=abc", true)]
    [InlineData("https://youtube.com/watch?v=abc", true)]
    [InlineData("https://music.youtube.com/watch?v=abc", true)]
    [InlineData("https://YOUTU.BE/abc", true)]
    [InlineData("https://vk.com/video-1_2", true)]
    [InlineData("http://m.vk.com/video-1_2", true)]
    [InlineData("https://notyoutube.com/watch?v=abc", false)]
    [InlineData("https://youtube.com.evil.org/watch", false)]
    [InlineData("https://example.org/radio.ogg", false)]
    [InlineData("youtube.com/watch?v=abc", false)]
    [InlineData("file:///youtube.com", false)]
    public void NeedsResolve_MatchesTheHostAndItsSubdomains(string link, bool expected) =>
        Assert.Equal(expected, MusicSource.NeedsResolve(link, Hosts));

    [Fact]
    public void NeedsResolve_IgnoresEmptyHosts() =>
        Assert.False(MusicSource.NeedsResolve("https://example.org/a", ["", " ", "."]));

    [Fact]
    public void Parse_ReadsTheLine() =>
        Assert.Equal(new YtDlpInfo("Song\twith a tab", TimeSpan.FromSeconds(213.5), false),
            YtDlpInfo.Parse("False\t213.5\tSong\twith a tab\n"));

    [Fact]
    public void Parse_ReadsALiveStreamWithoutDuration() =>
        Assert.Equal(new YtDlpInfo("Radio", null, true), YtDlpInfo.Parse("True\tNA\tRadio\r\n"));

    [Fact]
    public void Parse_TakesTheFirstLineOnly() =>
        Assert.Equal(new YtDlpInfo("First", TimeSpan.FromSeconds(10), false),
            YtDlpInfo.Parse("NA\t10\tFirst\nFalse\t20\tSecond\n"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ERROR: Video unavailable")]
    [InlineData("False\t213")]
    [InlineData("maybe\t213\tSong")]
    [InlineData("False\tlong\tSong")]
    [InlineData("False\t-1\tSong")]
    [InlineData("False\t213\t ")]
    [InlineData("False\t213\tNA")]
    public void Parse_RefusesOtherOutput(string? output) => Assert.Null(YtDlpInfo.Parse(output));
}
