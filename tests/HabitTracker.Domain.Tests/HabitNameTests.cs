namespace HabitTracker.Domain.Tests;

public class HabitNameTests
{
    [Theory]
    [InlineData("Read 10 pages", "Read 10 pages")]
    [InlineData("  Read  ", "Read")]
    [InlineData("\tRead\n", "Read")]
    [InlineData("Read  10", "Read  10")]
    [InlineData("rEaD", "rEaD")]
    public void Valid_names_are_trimmed_at_both_ends_only(string input, string expected)
    {
        var result = HabitName.Validate(input);

        Assert.Equal(HabitNameStatus.Valid, result.Status);
        Assert.Equal(expected, result.TrimmedName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\u200B")]
    [InlineData(" \u200B\u200C\u200D\uFEFF ")]
    public void Names_with_no_visible_characters_are_empty(string input)
    {
        Assert.Equal(HabitNameStatus.Empty, HabitName.Validate(input).Status);
    }

    [Theory]
    [InlineData("\u200BRead", "Read")]
    [InlineData("Read\u200B ", "Read")]
    [InlineData(" \uFEFF\u200D Read 10 \u200C", "Read 10")]
    public void Invisible_zero_width_characters_are_trimmed_from_both_ends(string input, string expected)
    {
        var result = HabitName.Validate(input);

        Assert.Equal(HabitNameStatus.Valid, result.Status);
        Assert.Equal(expected, result.TrimmedName);
    }

    [Fact]
    public void Zero_width_characters_inside_a_name_are_kept()
    {
        Assert.Equal("Re\u200Bad", HabitName.Validate("Re\u200Bad").TrimmedName);
    }

    [Fact]
    public void Length_is_measured_after_trimming_zero_width_characters()
    {
        var name = "\u200B" + new string('a', HabitName.MaxLength) + "\u200B";

        Assert.Equal(HabitNameStatus.Valid, HabitName.Validate(name).Status);
    }

    [Fact]
    public void Fifty_characters_is_valid()
    {
        Assert.Equal(HabitNameStatus.Valid, HabitName.Validate(new string('a', 50)).Status);
    }

    [Fact]
    public void Fifty_one_characters_is_too_long()
    {
        Assert.Equal(HabitNameStatus.TooLong, HabitName.Validate(new string('a', 51)).Status);
    }

    [Fact]
    public void Length_is_measured_after_trimming()
    {
        Assert.Equal(HabitNameStatus.Valid, HabitName.Validate("  " + new string('a', 50) + "  ").Status);
    }

    [Fact]
    public void Emoji_count_as_utf16_code_units_like_the_browser()
    {
        var name = string.Concat(Enumerable.Repeat("😀", 25)); // 25 emoji = 50 code units

        Assert.Equal(HabitNameStatus.Valid, HabitName.Validate(name).Status);
        Assert.Equal(HabitNameStatus.TooLong, HabitName.Validate(name + "a").Status);
    }

    [Theory]
    [InlineData("Read", "read", true)]
    [InlineData("Read", " Read ", true)]
    [InlineData("Read", "Read 10", false)]
    [InlineData("Read", "\u200BRead", true)]
    [InlineData("Read", "Re\u200Bad", false)]
    [InlineData("ı", "I", false)] // Turkish dotless i is not the same letter under ordinal comparison
    public void Duplicates_are_compared_trimmed_and_ordinal_ignore_case(string existing, string candidate, bool expected)
    {
        Assert.Equal(expected, HabitName.IsSameName(existing, candidate));
    }
}
