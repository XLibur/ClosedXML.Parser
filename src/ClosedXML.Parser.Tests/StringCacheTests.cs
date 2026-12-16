namespace XLibur.Parser.Tests;

public class StringCacheTests
{
    [Fact]
    public void A_name_read_again_is_the_string_made_the_first_time()
    {
        var first = StringCache.Get("Sheet1!A1".AsSpan(0, 6));
        var second = StringCache.Get("=Sheet1".AsSpan(1));

        Assert.Equal("Sheet1", first);
        Assert.Same(first, second);
    }

    [Fact]
    public void Texts_sharing_a_slot_each_read_back_as_themselves()
    {
        var texts = new[] { "AxB", "AyB", "AxB", "AzB", "AyB" };
        Assert.Equal(StringCache.SlotOf("AxB".AsSpan()), StringCache.SlotOf("AyB".AsSpan()));
        foreach (var text in texts)
            Assert.Equal(text, StringCache.Get(text.AsSpan()));
    }

    [Fact]
    public void Empty_and_long_texts_are_read_as_they_are()
    {
        var longText = new string('n', 200);

        Assert.Equal(string.Empty, StringCache.Get(ReadOnlySpan<char>.Empty));
        Assert.Equal(longText, StringCache.Get(longText.AsSpan()));
    }
}
