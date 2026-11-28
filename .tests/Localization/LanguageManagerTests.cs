using System.Globalization;
using System.IO;
using WinAuth;
using WinAuth.Tests.Helpers;
using Xunit;

namespace WinAuth.Tests.Localization
{
    [Collection(SequentialStatefulTestCollection.Name)]
    public class LanguageManagerTests
    {
        [Fact]
        public void LanguageJson_ContainsAllRequiredKeysAndUpdatedCopyright()
        {
            var en = LanguageManager.GetDictionary(LanguageManager.English);
            var ja = LanguageManager.GetDictionary(LanguageManager.Japanese);

            Assert.NotNull(en);
            Assert.NotNull(ja);
            Assert.True(en.Count >= 130, $"Expected >= 130 keys in English.json, actual {en.Count}");
            Assert.Equal(en.Count, ja.Count);

            foreach (string key in en.Keys)
            {
                Assert.True(ja.ContainsKey(key), $"Japanese.json is missing key '{key}'");
                Assert.False(string.IsNullOrWhiteSpace(en[key]), $"English.json key '{key}' is empty");
                Assert.False(string.IsNullOrWhiteSpace(ja[key]), $"Japanese.json key '{key}' is empty");
            }

            Assert.Contains("MenuLanguage", en.Keys);
            Assert.Contains("LanguageJapanese", en.Keys);
            Assert.Contains("LanguageEnglish", en.Keys);
            Assert.Contains("Copyright © 2013-2026 Colin Mackie / Modified 2026 CTD Networks Co., Ltd.", en["_AboutForm_aboutLabel_"]);
            Assert.Contains("Copyright © 2013-2026 Colin Mackie / Modified 2026 CTD Networks Co., Ltd.", ja["_AboutForm_aboutLabel_"]);
        }

        [Theory]
        [InlineData("ja-JP", "Japanese")]
        [InlineData("ja", "Japanese")]
        [InlineData("en-US", "English")]
        [InlineData("en-GB", "English")]
        [InlineData("fr-FR", "English")]
        [InlineData("de-DE", "English")]
        [InlineData("zh-CN", "English")]
        [InlineData("ko-KR", "English")]
        public void LanguageManager_DetectSystemLanguage_FollowsCultureAndFallbacksToEnglish(string cultureName, string expected)
        {
            var culture = CultureInfo.GetCultureInfo(cultureName);
            string actual = LanguageManager.DetectSystemLanguage(culture);
            Assert.Equal(expected, actual);
        }

        [Fact]
        public void LanguageManager_ResolveInitialLanguage_PrioritizesSavedSettingAndFallbacksInvalid()
        {
            var jaCulture = CultureInfo.GetCultureInfo("ja-JP");
            var enCulture = CultureInfo.GetCultureInfo("en-US");
            var frCulture = CultureInfo.GetCultureInfo("fr-FR");

            Assert.Equal("Japanese", LanguageManager.ResolveInitialLanguage("Japanese", enCulture));
            Assert.Equal("English", LanguageManager.ResolveInitialLanguage("English", jaCulture));
            Assert.Equal("English", LanguageManager.ResolveInitialLanguage("French", jaCulture));
            Assert.Equal("English", LanguageManager.ResolveInitialLanguage("..\\..\\bad", jaCulture));

            Assert.Equal("Japanese", LanguageManager.ResolveInitialLanguage(null, jaCulture));
            Assert.Equal("English", LanguageManager.ResolveInitialLanguage("", frCulture));
        }

        [Fact]
        public void LanguageManager_CustomResourceManager_FallbacksToEnglishOnMissingKey()
        {
            using var temp = new TempDirectoryScope("WinAuthLangTest_");
            string langDir = Path.Combine(temp.DirectoryPath, "Language");
            Directory.CreateDirectory(langDir);

            string originalLanguage = LanguageManager.CurrentLanguage;
            try
            {
                File.WriteAllText(Path.Combine(langDir, "Japanese.json"), "{\"MenuAbout\":\"バージョン情報テスト\"}");
                var partialDict = LanguageManager.GetDictionary(LanguageManager.Japanese, temp.DirectoryPath);
                Assert.Single(partialDict);
                Assert.Equal("バージョン情報テスト", partialDict["MenuAbout"]);

                // Built-in fallback check
                LanguageManager.SetLanguage(LanguageManager.Japanese, false);
                Assert.Equal("バージョン情報", WinAuthMain.StringResources.GetString("MenuAbout"));
                Assert.Equal("About", LanguageManager.GetString("MenuAbout", "UnknownLanguage"));
            }
            finally
            {
                LanguageManager.SetLanguage(originalLanguage, false);
            }
        }
    }
}
