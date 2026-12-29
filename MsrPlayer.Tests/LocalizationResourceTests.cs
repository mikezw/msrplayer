using System.Collections;
using System.Globalization;
using System.Linq;
using System.Resources;
using MsrPlayer.Services;

namespace MsrPlayer.Tests;

public class LocalizationResourceTests
{
    [Fact]
    public void EnglishAndChinese_HaveIdenticalResourceKeys()
    {
        var manager = new ResourceManager("MsrPlayer.Resources.Strings", typeof(LocalizationService).Assembly);
        var english = manager.GetResourceSet(CultureInfo.InvariantCulture, true, false);
        var chinese = manager.GetResourceSet(CultureInfo.GetCultureInfo("zh-CN"), true, false);

        Assert.NotNull(english);
        Assert.NotNull(chinese);

        var englishKeys = english!.Cast<DictionaryEntry>().Select(entry => (string)entry.Key).OrderBy(key => key).ToArray();
        var chineseKeys = chinese!.Cast<DictionaryEntry>().Select(entry => (string)entry.Key).OrderBy(key => key).ToArray();

        Assert.Equal(englishKeys, chineseKeys);
    }

    [Theory]
    [InlineData("zh-CN", "zh-CN")]
    [InlineData("en-US", "en-US")]
    public void LanguageTagsFor_MapsCurrentCulture(string culture, string expected)
    {
        Assert.Equal(expected, App.LanguageTagsFor(culture).Value);
    }
}
