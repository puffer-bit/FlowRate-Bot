using Bot.Core.Moderation;

namespace Bot.Core.Tests.Moderation;

public class ChatScopeTests
{
    [Theory]
    [InlineData(ChatScopeMode.All, 1, true)]
    [InlineData(ChatScopeMode.All, 12, true)]
    [InlineData(ChatScopeMode.Include, 12, true)]
    [InlineData(ChatScopeMode.Include, 1, false)]
    [InlineData(ChatScopeMode.Exclude, 12, false)]
    [InlineData(ChatScopeMode.Exclude, 1, true)]
    public void Covers(ChatScopeMode mode, int chatId, bool expected) =>
        Assert.Equal(expected, new ChatScope(mode, [12, 40]).Covers(chatId));
}
