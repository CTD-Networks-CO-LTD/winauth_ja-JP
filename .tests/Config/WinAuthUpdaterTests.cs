using System;
using System.Xml;
using WinAuth;
using Xunit;

namespace WinAuth.Tests.Config
{
    public class WinAuthUpdaterTests
    {
        [Fact]
        public void WinAuthUpdater_ParsesGitHubReleasesJson_AndIgnoresDraftAndSupportsLegacyXml()
        {
            Assert.False(string.IsNullOrWhiteSpace(WinAuthMain.WINAUTH_UPDATE_URL));
            Assert.Contains("CTD-Networks-CO-LTD/winauth/releases", WinAuthMain.WINAUTH_UPDATE_URL);

            var updater = new WinAuthUpdater(null);

            string githubJson = @"[
              {
                ""tag_name"": ""4.2.0"",
                ""draft"": true,
                ""prerelease"": false,
                ""html_url"": ""https://github.com/CTD-Networks-CO-LTD/winauth/releases/tag/4.2.0"",
                ""published_at"": ""2026-11-15T00:00:00Z""
              },
              {
                ""tag_name"": ""4.1.1"",
                ""draft"": false,
                ""prerelease"": true,
                ""html_url"": ""https://github.com/CTD-Networks-CO-LTD/winauth/releases/tag/4.1.1"",
                ""published_at"": ""2026-11-14T00:13:11Z"",
                ""body"": ""Release 4.1.1""
              },
              {
                ""tag_name"": ""4.1.0"",
                ""draft"": false,
                ""prerelease"": false,
                ""html_url"": ""https://github.com/CTD-Networks-CO-LTD/winauth/releases/tag/4.1.0"",
                ""published_at"": ""2026-11-13T04:06:17Z""
              }
            ]";

            var info = updater.ParseGetLatestVersion(githubJson);
            Assert.NotNull(info);
            Assert.Equal(new Version(4, 1, 1), info.Version);
            Assert.Equal("https://github.com/CTD-Networks-CO-LTD/winauth/releases/tag/4.1.1", info.Url);
            Assert.Equal("Release 4.1.1", info.Changes);

            // Legacy XML compatibility
            string legacyXml = @"<?xml version=""1.0"" encoding=""utf-8""?>
<winauth>
  <version>4.1.2</version>
  <url>https://github.com/CTD-Networks-CO-LTD/winauth/releases/tag/4.1.2</url>
</winauth>";
            var xmlInfo = updater.ParseGetLatestVersion(legacyXml);
            Assert.NotNull(xmlInfo);
            Assert.Equal(new Version(4, 1, 2), xmlInfo.Version);
        }

        [Fact]
        public void ParseGetLatestVersion_LegacyXmlWithExternalEntity_DoesNotResolveExternalResource()
        {
            var updater = new WinAuthUpdater(null);
            string xxeFeed = @"<?xml version=""1.0"" encoding=""utf-8""?>
<!DOCTYPE winauth [<!ENTITY xxe SYSTEM ""file:///nonexistent_secret.txt"">]>
<winauth>
  <version>4.2.0</version>
  <url>https://github.com/CTD-Networks-CO-LTD/winauth/releases/tag/4.2.0</url>
  <changes>&xxe;</changes>
</winauth>";

            var ex = Record.Exception(() => updater.ParseGetLatestVersion(xxeFeed));
            Assert.True(ex == null || ex is XmlException || ex is InvalidOperationException);
        }
    }
}
