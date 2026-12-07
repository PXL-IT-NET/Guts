using Guts.Domain.GamificationAggregate.Profiles;
using NUnit.Framework;

namespace Guts.Domain.Tests.GamificationAggregate.Profiles;

[TestFixture]
public class BadgeTests
{
    [Test]
    public void All_ShouldContainAll22Badges()
    {
        Assert.That(Badge.All.Count, Is.EqualTo(22));

        foreach (var badge in Badge.All)
        {
            Assert.That(badge.Value, Is.GreaterThan(0));
            Assert.That(badge.Name, Is.Not.Null.And.Not.Empty);
            Assert.That(badge.Description, Is.Not.Null.And.Not.Empty);
            Assert.That(badge.Icon, Is.Not.Null.And.Not.Empty);
            Assert.That(badge.XpReward, Is.InRange(20, 100));
        }
    }

    [TestCase(1, "First Spark", "🌱", 20)]
    [TestCase(2, "Speed Demon", "⚡", 60)]
    [TestCase(4, "Clean Sweep", "🧹", 60)]
    [TestCase(5, "Night Owl", "🦉", 20)]
    [TestCase(6, "Early Bird", "🌅", 20)]
    [TestCase(7, "Weekend Warrior", "⚔️", 20)]
    [TestCase(8, "Century Club", "💯", 60)]
    [TestCase(9, "On Fire", "🔥", 60)]
    [TestCase(10, "Iron Will", "🛡️", 100)]
    [TestCase(11, "Sprint Gold", "🥇", 100)]
    [TestCase(12, "Team Powerhouse", "🤝", 40)]
    [TestCase(13, "Sprint Silver", "🥈", 80)]
    [TestCase(14, "Sprint Bronze", "🥉", 60)]
    [TestCase(15, "Sprint Top 4", "🎖️", 40)]
    [TestCase(16, "Sprint Top 5", "⭐", 40)]
    [TestCase(17, "Warming Up", "🕯️", 40)]
    [TestCase(18, "Unstoppable", "☄️", 80)]
    [TestCase(19, "Quarter Century", "🎯", 40)]
    [TestCase(20, "Half Century", "🏅", 40)]
    [TestCase(21, "First Victory", "🏁", 20)]
    [TestCase(22, "High Five", "🖐️", 60)]
    [TestCase(23, "Rank Defender", "🏰", 80)]
    public void FromValue_KnownValue_ShouldReturnExpectedBadge(int value, string expectedName, string expectedIcon, int expectedXpReward)
    {
        var badge = Badge.FromValue(value);

        Assert.That(badge.Value, Is.EqualTo(value));
        Assert.That(badge.Name, Is.EqualTo(expectedName));
        Assert.That(badge.Icon, Is.EqualTo(expectedIcon));
        Assert.That(badge.XpReward, Is.EqualTo(expectedXpReward));
    }

    [Test]
    public void FromValue_UnknownValue_ShouldReturnFallbackBadge()
    {
        var badge = Badge.FromValue(9999);

        Assert.That(badge.Value, Is.EqualTo(9999));
        Assert.That(badge.Name, Is.EqualTo("9999"));
        Assert.That(badge.Description, Is.EqualTo(string.Empty));
        Assert.That(badge.Icon, Is.EqualTo("🏅"));
        Assert.That(badge.XpReward, Is.EqualTo(0));
    }

    [Test]
    public void Equals_SameValue_ShouldBeEqual()
    {
        var b1 = Badge.FromValue(1);
        var b2 = Badge.FirstSpark;

        Assert.That(b1, Is.EqualTo(b2));
        Assert.That(b1 == b2, Is.True);
        Assert.That(b1 != Badge.SpeedDemon, Is.True);
    }

    [Test]
    public void ImplicitConversionToInt_ShouldReturnBadgeValue()
    {
        int val = Badge.SprintGold;
        Assert.That(val, Is.EqualTo(11));

        Badge nullBadge = null;
        int nullVal = nullBadge;
        Assert.That(nullVal, Is.EqualTo(0));
    }

    [Test]
    public void Constructor_InvalidParameters_ShouldThrow()
    {
        Assert.Throws<Guts.Common.ContractException>(() => new Badge(0, "Name", "Desc", "🏅"));
        Assert.Throws<Guts.Common.ContractException>(() => new Badge(1, "", "Desc", "🏅"));
        Assert.Throws<Guts.Common.ContractException>(() => new Badge(1, "Name", "Desc", ""));
        Assert.Throws<Guts.Common.ContractException>(() => new Badge(1, "Name", "Desc", "🏅", -1));
    }
}

