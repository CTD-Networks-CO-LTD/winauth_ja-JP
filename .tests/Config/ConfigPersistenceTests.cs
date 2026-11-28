using System;
using System.Globalization;
using System.IO;
using System.Text;
using WinAuth;
using WinAuth.Tests.Helpers;
using Xunit;
using WinAuthCore = global::WinAuth.Authenticator;

namespace WinAuth.Tests.Config
{
    [Collection(SequentialStatefulTestCollection.Name)]
    public class ConfigPersistenceTests
    {
        [Fact]
        public void LoadConfig_ReadOnlyV35Config_DoesNotSetUpgradeFlagOrOverwriteCreated()
        {
            using var temp = new TempDirectoryScope();
            string xmlPath = temp.GetFilePath("winauth.xml");
            DateTime expectedCreated = new DateTime(2020, 5, 10, 12, 0, 0, DateTimeKind.Utc);
            long createdMs = Convert.ToInt64((expectedCreated - new DateTime(1970, 1, 1)).TotalMilliseconds);
            string xmlContent = $@"<?xml version=""1.0"" encoding=""utf-8""?>
<WinAuth version=""3.5"">
  <WinAuthAuthenticator>
    <name>TestAuth</name>
    <created>{createdMs}</created>
    <type>Google</type>
    <secretdata>JBSWY3DPEHPK3PXP</secretdata>
  </WinAuthAuthenticator>
</WinAuth>";
            File.WriteAllText(xmlPath, xmlContent);
            File.SetAttributes(xmlPath, FileAttributes.ReadOnly);

            var config = WinAuthHelper.LoadConfig(null, xmlPath);

            Assert.True(config.IsReadOnly, "Config should be recognized as read-only.");
            Assert.False(config.Upgraded, "Upgraded flag should remain false for read-only config.");
            Assert.Single(config);
            Assert.Equal(expectedCreated, config[0].Created.ToUniversalTime());
        }

        [Fact]
        public void LoadConfig_Version40AndNewer_LoadsSuccessfullyWithoutException()
        {
            using var temp = new TempDirectoryScope();

            // version 4.0
            string xml40 = temp.GetFilePath("v40.xml");
            File.WriteAllText(xml40, @"<?xml version=""1.0"" encoding=""utf-8""?>
<WinAuth version=""4.0"">
  <WinAuthAuthenticator>
    <name>Test40</name>
    <type>Google</type>
    <secretdata>JBSWY3DPEHPK3PXP</secretdata>
  </WinAuthAuthenticator>
</WinAuth>");
            var config40 = WinAuthHelper.LoadConfig(null, xml40);
            Assert.NotNull(config40);
            Assert.Equal(4.0m, config40.Version);
            Assert.Single(config40);

            // version 4.5 (上位互換バージョン): 例外にならず読み込めて、安全のため IsReadOnly になる
            string xmlNewer = temp.GetFilePath("v45.xml");
            File.WriteAllText(xmlNewer, @"<?xml version=""1.0"" encoding=""utf-8""?>
<WinAuth version=""4.5"">
  <WinAuthAuthenticator>
    <name>Test45</name>
    <type>Google</type>
    <secretdata>JBSWY3DPEHPK3PXP</secretdata>
  </WinAuthAuthenticator>
</WinAuth>");
            var configNewer = WinAuthHelper.LoadConfig(null, xmlNewer);
            Assert.NotNull(configNewer);
            Assert.Equal(4.5m, configNewer.Version);
            Assert.True(configNewer.IsReadOnly, "Higher version config should be treated as read-only to prevent corruption.");
            Assert.Single(configNewer);
        }

        [Fact]
        public void LoadConfig_RelativePath_NormalizesToFullPath()
        {
            using var temp = new TempDirectoryScope();
            string originalCurrentDir = Environment.CurrentDirectory;
            try
            {
                Environment.CurrentDirectory = temp.DirectoryPath;
                string xmlName = "relative_winauth.xml";
                File.WriteAllText(temp.GetFilePath(xmlName), @"<?xml version=""1.0"" encoding=""utf-8""?>
<WinAuth version=""4.0"">
</WinAuth>");

                var config = WinAuthHelper.LoadConfig(null, xmlName);
                Assert.NotNull(config);
                Assert.True(Path.IsPathRooted(config.Filename), $"config.Filename '{config.Filename}' should be an absolute path.");
                Assert.Equal(Path.GetFullPath(temp.GetFilePath(xmlName)), config.Filename);
            }
            finally
            {
                Environment.CurrentDirectory = originalCurrentDir;
            }
        }

        [Fact]
        public void LoadConfig_MinimalPortableConfig_LoadsSuccessfullyWithoutError()
        {
            using var temp = new TempDirectoryScope("WinAuthPortableTest_");
            string xmlPath = temp.GetFilePath(WinAuthHelper.DEFAULT_AUTHENTICATOR_FILE_NAME);
            string curVerStr = WinAuthConfig.CURRENTVERSION.ToString("0.0", CultureInfo.InvariantCulture);
            string minimalXml = string.Format(CultureInfo.InvariantCulture,
                "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<WinAuth version=\"{0}\">\n</WinAuth>\n", curVerStr);
            File.WriteAllText(xmlPath, minimalXml, new UTF8Encoding(false));

            var config = WinAuthHelper.LoadConfig(null, xmlPath);
            Assert.NotNull(config);
            Assert.Equal(WinAuthConfig.CURRENTVERSION, config.Version);
            Assert.Empty(config);
            Assert.False(config.IsReadOnly, "Minimal portable config matching CURRENTVERSION should not be read-only.");
            Assert.True(config.AutoSize);
        }

        [Fact]
        public void WinAuthConfig_EncryptedConfig_ReadsLanguageBeforeDecryption()
        {
            using var temp = new TempDirectoryScope("WinAuthEncLang_");
            string xmlPath = temp.GetFilePath("winauth.xml");

            var config = new WinAuthConfig();
            config.Filename = xmlPath;
            config.Language = LanguageManager.Japanese;
            config.PasswordType = WinAuthCore.PasswordTypes.Explicit;
            config.Password = "TestPass123!";
            var auth = new WinAuthAuthenticator
            {
                Name = "TestAccount",
                AuthenticatorData = new GoogleAuthenticator()
            };
            ((GoogleAuthenticator)auth.AuthenticatorData).Enroll("JBSWY3DPEHPK3PXP");
            config.Add(auth);
            WinAuthHelper.SaveConfig(config);

            string preRead = WinAuthHelper.ReadLanguageFromConfigFile(xmlPath);
            Assert.Equal("Japanese", preRead);
        }
    }
}
