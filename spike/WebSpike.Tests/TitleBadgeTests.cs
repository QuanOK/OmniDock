using System.Text;
using WebSpike.Core;

namespace WebSpike.Tests;

public class TitleBadgeTests
{
    [Fact]
    public void Analyze_VietnameseMessengerTitle_MatchesSpecExample()
    {
        var r = TitleBadge.Analyze("(12) Nguyễn Văn A | Messenger");
        Assert.Equal(12, r.Count);
        Assert.Equal("(9) a | a", r.Shape);
        Assert.Equal("Messenger", r.Brand);
    }

    [Theory]
    [InlineData("Zalo", null, "a", "Zalo")]
    [InlineData("[3] x", 3, "[9] a", null)]
    [InlineData("(99+) WhatsApp", 99, "(9+) a", "WhatsApp")]
    [InlineData("(5) Chat | Microsoft Teams", 5, "(9) a | a", "Teams")]
    [InlineData("Microsoft Teams (7)", 7, "a (9)", "Teams")]
    [InlineData("(1) Telegram Web", 1, "(9) a", "Telegram")]
    [InlineData("(4) Facebook", 4, "(9) a", "Facebook")]
    [InlineData("", null, "", null)]
    [InlineData(null, null, "", null)]
    public void Analyze_PlatformExamples_ReturnsExpectedCountShapeBrand(
        string? raw, int? expectedCount, string expectedShape, string? expectedBrand)
    {
        var r = TitleBadge.Analyze(raw);
        Assert.Equal(expectedCount, r.Count);
        Assert.Equal(expectedShape, r.Shape);
        Assert.Equal(expectedBrand, r.Brand);
    }

    [Fact]
    public void BuildShape_VietnameseNfdDecomposed_CollapsesLettersAndDiacriticsToSingleA()
    {
        // Chữ tiếng Việt dạng NFD (tổ hợp dấu)
        var nfd = "(2) Nguyễn Thị Ánh Tuyết - Messenger".Normalize(NormalizationForm.FormD);
        var shape = TitleBadge.BuildShape(nfd);
        Assert.Equal("(9) a - a", shape);
    }

    [Theory]
    [InlineData("(12) Nguyễn Văn A | Messenger")]
    [InlineData("(3) Test SECRET-7f3a | Zalo")]
    [InlineData("日本語 テスト (4) — Telegram")]
    [InlineData("한국어 메시지 [9+] WhatsApp")]
    [InlineData("Привет мир — Teams (1)")]
    [InlineData("ABCxyz Đđ Ăă Ââ Êê Ôô Ơơ Ưư 12345")]
    public void BuildShape_NeverContainsAnyLetterOtherThanLowercaseA(string raw)
    {
        var shape = TitleBadge.BuildShape(raw);
        Assert.True(shape.Length <= TitleBadge.MaxShapeLength);
        foreach (var rune in shape.EnumerateRunes())
        {
            if (Rune.IsLetter(rune))
                Assert.Equal(new Rune('a'), rune);
        }
    }

    [Fact]
    public void BuildShape_TruncatesAt40Characters()
    {
        var raw = string.Join(" | ", Enumerable.Repeat("123", 30));
        var shape = TitleBadge.BuildShape(raw);
        Assert.Equal(40, shape.Length);
    }

    [Fact]
    public void DiffersFrom_OnlyWhenCountOrShapeChanges()
    {
        var first = TitleBadge.Analyze("(3) Nguyễn A | Messenger");
        var same = TitleBadge.Analyze("(3) Trần B | Messenger");
        var diffCount = TitleBadge.Analyze("(4) Trần B | Messenger");
        var diffShape = TitleBadge.Analyze("(3) Trần B - Messenger");

        Assert.True(first.DiffersFrom(null));
        Assert.False(same.DiffersFrom(first));
        Assert.True(diffCount.DiffersFrom(first));
        Assert.True(diffShape.DiffersFrom(first));
    }
}
