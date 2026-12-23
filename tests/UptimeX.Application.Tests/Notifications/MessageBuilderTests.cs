using UptimeX.Application.Notifications;

namespace UptimeX.Application.Tests.Notifications;

public sealed class MessageBuilderTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 22, 15, 5, 0, TimeSpan.Zero);

    [Fact]
    public void Opening_HasNameStartInBrasiliaTimeAndReason()
    {
        var text = MessageBuilder.BuildOpening("API de pagamentos", Start, "tempo esgotado");

        Assert.Contains("API de pagamentos", text);
        Assert.Contains("22/12/2026 12:05", text);
        Assert.Contains("tempo esgotado", text);
    }

    [Fact]
    public void Opening_WithoutReason_OmitsTheReasonLine()
    {
        Assert.DoesNotContain("Motivo", MessageBuilder.BuildOpening("API", Start, null));
    }

    [Fact]
    public void Opening_TruncatesLongNameAndTotal_AndFlattensLineBreaks()
    {
        var name = new string('n', 300) + "\nlinha";
        var reason = "a\r\nb\tc " + new string('x', 500);

        var text = MessageBuilder.BuildOpening(name, Start, reason);

        Assert.True(text.Length <= MessageBuilder.MaxMessageLength);
        Assert.DoesNotContain(new string('n', MessageBuilder.MaxNameLength + 1), text);
        Assert.DoesNotContain("\r", text);
        Assert.Contains("a b c", text);
        Assert.Equal(3, text.Split('\n').Length);
    }

    [Fact]
    public void Resolution_Automatic_HasNameAndDuration()
    {
        var text = MessageBuilder.BuildResolution("API", Start, Start.AddMinutes(135), null, false);

        Assert.Contains("API", text);
        Assert.Contains("2 h 15 min", text);
        Assert.DoesNotContain("manualmente", text);
    }

    [Fact]
    public void Resolution_Manual_NamesResolverAndMentionsDescriptionWithoutItsText()
    {
        var text = MessageBuilder.BuildResolution("API", Start, Start.AddMinutes(10), "Maria Silva", true);

        Assert.Contains("Maria Silva", text);
        Assert.Contains("descrição", text);
    }

    [Fact]
    public void Resolution_ManualWithoutDescription_DoesNotMentionDescription()
    {
        Assert.DoesNotContain("descrição", MessageBuilder.BuildResolution("API", Start, Start.AddMinutes(10), "Maria", false));
    }

    [Theory]
    [InlineData(0, "0 s")]
    [InlineData(45, "45 s")]
    [InlineData(60, "1 min")]
    [InlineData(3599, "59 min")]
    [InlineData(3600, "1 h")]
    [InlineData(7500, "2 h 5 min")]
    [InlineData(-5, "0 s")]
    public void FormatDuration_UsesTheLargestUnits(int seconds, string expected)
    {
        Assert.Equal(expected, MessageBuilder.FormatDuration(TimeSpan.FromSeconds(seconds)));
    }
}
