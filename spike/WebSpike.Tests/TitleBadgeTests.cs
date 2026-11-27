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
    [InlineData("[12+] Telegram", 12, "[9+] a", "Telegram")]
    [InlineData("(99+) WhatsApp", 99, "(9+) a", "WhatsApp")]
    [InlineData("(5) Chat | Microsoft Teams", 5, "(9) a | a", "Teams")]
    [InlineData("Microsoft Teams (7)", 7, "a (9)", "Teams")]
    [InlineData("Microsoft Teams (7+)", 7, "a (9+)", "Teams")]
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

    [Theory]
    [InlineData("Teams [3]")]     // V4: [N] ở cuối không thuộc spec
    [InlineData("(3] Zalo")]      // V4: ngoặc lệch
    [InlineData("[3) Zalo")]      // V4: ngoặc lệch
    [InlineData("Zalo 3")]        // không có ngoặc
    public void ExtractCount_RejectsMismatchedOrTrailingSquareBrackets(string raw)
    {
        Assert.Null(TitleBadge.ExtractCount(raw));
    }

    [Fact]
    public void BuildShape_VietnameseNfdDecomposed_CollapsesLettersAndDiacriticsToSingleA()
    {
        var nfd = "(2) Nguyễn Thị Ánh Tuyết - Messenger".Normalize(NormalizationForm.FormD);
        var shape = TitleBadge.BuildShape(nfd);
        Assert.Equal("(9) a - a", shape);
    }

    [Theory]
    [InlineData("🔥 (2) Chat 😀", "* (9) a *")]
    [InlineData("x\u00B2 + \u2460 + \u216B", "a9 + 9 + 9")] // ², ①, Ⅻ (No/Nl -> 9)
    [InlineData("|\u2028|", "| |")]                           // U+2028 LineSeparator -> ASCII space
    [InlineData("|\u2029|", "| |")]                           // U+2029 ParagraphSeparator -> ASCII space
    [InlineData("|\u0085|", "| |")]                           // C1 NEL -> ASCII space
    [InlineData("a\u202Eb", "aa")]                            // U+202E RLO bị loại bỏ hoàn toàn
    [InlineData("Chat \"Secret\"", "Chat 'Secret'")]          // kiểm riêng bên dưới
    public void BuildShape_SanitizesEmojiSpecialNumbersBidiAndLineSeparators(string raw, string expected)
    {
        if (raw == "Chat \"Secret\"")
            expected = "a 'a'";

        var shape = TitleBadge.BuildShape(raw);
        Assert.Equal(expected, shape);
        Assert.True(TitleBadge.IsSafeShape(shape));
    }

    [Fact]
    public void BuildShape_SurrogatePairAtPosition40_DoesNotSplitSurrogate()
    {
        // 39 ký tự '|' + emoji cặp surrogate ở vị trí 40 -> cắt đúng 40 rune, không có nửa surrogate lỗi.
        var raw = new string('|', 39) + "😀🔥";
        var shape = TitleBadge.BuildShape(raw);

        Assert.Equal(40, shape.Length);
        Assert.Equal(new string('|', 39) + "*", shape);
        Assert.All(shape, ch => Assert.False(char.IsSurrogate(ch)));
        Assert.True(TitleBadge.IsSafeShape(shape));
    }

    [Theory]
    [InlineData("(12) Nguyễn Văn A | Messenger")]
    [InlineData("(3) Test SECRET-7f3a | Zalo")]
    [InlineData("日本語 テスト (4) — Telegram")]
    [InlineData("한국어 메시지 [9+] WhatsApp")]
    [InlineData("Привет мир — Teams (1)")]
    [InlineData("ABCxyz Đđ Ăă Ââ Êê Ôô Ơơ Ưư 12345")]
    [InlineData("🔥👨‍👩‍👧‍👦❤️ x² ① Ⅻ \u202E\u2028\u2029\u0085 \"quote\" \t\r\n")]
    public void BuildShape_OnlyContainsLowerA_Digit9_AndSafeAsciiNonAlphanumeric(string raw)
    {
        var shape = TitleBadge.BuildShape(raw);
        Assert.True(shape.Length <= TitleBadge.MaxShapeLength);
        Assert.True(TitleBadge.IsSafeShape(shape));

        foreach (var ch in shape)
        {
            Assert.True(ch >= 0x20 && ch <= 0x7E, $"Ký tự ngoài ASCII in được: U+{(int)ch:X4}");
            Assert.NotEqual('"', ch);
            if (char.IsLetter(ch))
                Assert.Equal('a', ch);
            if (char.IsDigit(ch))
                Assert.Equal('9', ch);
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
