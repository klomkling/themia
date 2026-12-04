using System.Text.RegularExpressions;
using Themia.Conversations.Internal;
using Xunit;

namespace Themia.Conversations.Tests;

public sealed class RegexConversationMaskerTests
{
    private static ConversationMessage Message(string body) => new(Guid.Empty, 1, Guid.Empty, MessageKind.Text, body, DateTimeOffset.UnixEpoch, false);

    [Fact]
    public void EveryPattern_ShouldRunInLinearTime_WithNoWallClockTimeout()
    {
        Assert.All(RegexConversationMasker.Rules, rule =>
        {
            Assert.True(rule.Pattern.Options.HasFlag(RegexOptions.NonBacktracking), rule.Pattern.ToString());
            Assert.Equal(Regex.InfiniteMatchTimeout, rule.Pattern.MatchTimeout);
        });
    }

    [Fact]
    public void Mask_ShouldThrow_ForAGuestBodyOverTheCap_AndLeaveAMemberAlone()
    {
        var masker = new RegexConversationMasker();
        var atCap = new string('a', 8000);
        var overCap = Message(new string('a', 8001));

        Assert.Equal(atCap, masker.Mask(ConversationActorKind.Guest, Message(atCap)).Body);
        Assert.Throws<InvalidOperationException>(() => masker.Mask(ConversationActorKind.Guest, overCap));
        Assert.Same(overCap, masker.Mask(ConversationActorKind.Member, overCap));
    }

    [Theory]
    [InlineData("@somchai")]
    [InlineData("@a")]
    [InlineData("@aa @bb")]
    [InlineData("@aa,@bb")]
    [InlineData("@aa\n@bb")]
    [InlineData("@aa@bb")]
    [InlineData("x@@bb @@cc")]
    [InlineData("(@name) end@")]
    [InlineData("ติดต่อ @somchai ครับ")]
    [InlineData("ติดต่อ@somchai")]
    public void Mask_ShouldHideTheSameHandles_AsTheLookbehindPatternDid(string body)
    {
        var expected = Regex.Replace(body, @"(?<![\w@])@\w{2,}", "[handle hidden]", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        Assert.Equal(expected, new RegexConversationMasker().Mask(ConversationActorKind.Guest, Message(body)).Body);
    }
}
