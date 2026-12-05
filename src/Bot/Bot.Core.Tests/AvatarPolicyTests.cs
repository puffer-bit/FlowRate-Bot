using Bot.Core.Profile;

namespace Bot.Core.Tests;

public class AvatarPolicyTests
{
    [Theory]
    // Nothing configured: the profile is left as it is
    [InlineData(false, false, false, false)]
    [InlineData(false, true, true, false)]
    // Configured: set when the server has none
    [InlineData(true, false, false, true)]
    [InlineData(true, true, false, false)]
    // Forced: set even over an avatar on the server
    [InlineData(true, false, true, true)]
    [InlineData(true, true, true, true)]
    public void ShouldSet(bool configured, bool hasAvatar, bool force, bool expected) =>
        Assert.Equal(expected, AvatarPolicy.ShouldSet(configured, hasAvatar, force));
}
