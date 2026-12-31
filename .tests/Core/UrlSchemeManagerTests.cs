using System;
using System.IO;
using WinAuth;
using WinAuth.Tests.Helpers;
using Xunit;

namespace WinAuth.Tests.Core
{
    [Collection(SequentialStatefulTestCollection.Name)]
    public class UrlSchemeManagerTests
    {
        private sealed class InMemoryRegistryProvider : IUrlSchemeRegistryProvider
        {
            public string? CommandValue { get; set; }
            public bool Exists { get; set; }
            public bool KeyExists() => Exists;
            public string? ReadCommandValue() => CommandValue;
            public void WriteProtocolRegistration(string exePath)
            {
                Exists = true;
                CommandValue = $"\"{exePath}\" \"%1\"";
            }
            public void DeleteProtocolRegistration()
            {
                Exists = false;
                CommandValue = null;
            }
        }

        [Fact]
        public void TryResolveConfigPath_DefaultOpen_ReturnsDefaultFlag()
        {
            bool ok = UrlSchemeManager.TryResolveConfigPath(
                "winauth-ja-jp://open", new UrlSchemeConfig(), out string resolved, out bool isDefault, out UrlResolveError err);

            Assert.True(ok);
            Assert.True(isDefault);
            Assert.Equal(UrlResolveError.None, err);
            Assert.Null(resolved);
        }

        [Fact]
        public void TryResolveConfigPath_RelativeIdAndJapaneseEncodedPath_ResolvesWithinAllowedRoot()
        {
            using var temp = new TempDirectoryScope("UrlSchemeTest_");
            string projDir = Path.Combine(temp.DirectoryPath, "プロジェクトA 共有");
            Directory.CreateDirectory(projDir);
            string xmlPath = Path.Combine(projDir, "winauth.xml");
            File.WriteAllText(xmlPath, "<WinAuth version=\"4.0\" />");

            var cfg = new UrlSchemeConfig { AllowedRoots = { temp.DirectoryPath } };
            string encodedSeg = Uri.EscapeDataString("プロジェクトA 共有");
            bool ok = UrlSchemeManager.TryResolveConfigPath(
                $"winauth-ja-jp://open/{encodedSeg}", cfg, out string resolved, out bool isDefault, out UrlResolveError err);

            Assert.True(ok);
            Assert.False(isDefault);
            Assert.Equal(UrlResolveError.None, err);
            Assert.Equal(Path.GetFullPath(xmlPath), resolved);

            string targetEncoded = Uri.EscapeDataString("プロジェクトA 共有/winauth.xml");
            bool okTarget = UrlSchemeManager.TryResolveConfigPath(
                $"winauth-ja-jp://open?target={targetEncoded}", cfg, out string resolvedTarget, out _, out UrlResolveError errTarget);
            Assert.True(okTarget);
            Assert.Equal(UrlResolveError.None, errTarget);
            Assert.Equal(Path.GetFullPath(xmlPath), resolvedTarget);

            string configEncoded = Uri.EscapeDataString(xmlPath);
            bool okConfig = UrlSchemeManager.TryResolveConfigPath(
                $"winauth-ja-jp://open?config={configEncoded}", cfg, out string resolvedConfig, out _, out UrlResolveError errConfig);
            Assert.True(okConfig);
            Assert.Equal(UrlResolveError.None, errConfig);
            Assert.Equal(Path.GetFullPath(xmlPath), resolvedConfig);
        }

        [Theory]
        [InlineData("winauth_ja-jp://open/project-a", UrlResolveError.UnsupportedScheme)]
        [InlineData("http://open/project-a", UrlResolveError.UnsupportedScheme)]
        [InlineData("winauth-ja-jp://otherhost/project-a", UrlResolveError.UnsupportedHost)]
        [InlineData("winauth-ja-jp://open/..%2Foutside%2Fwinauth.xml", UrlResolveError.PathOutsideAllowedRoots)]
        [InlineData("winauth-ja-jp://open?config=%5C%5Cuntrusted.example%5Cshare%5Cwinauth.xml", UrlResolveError.PathOutsideAllowedRoots)]
        [InlineData("winauth-ja-jp://open?target=project-a&password=secret", UrlResolveError.DisallowedParameter)]
        [InlineData("winauth-ja-jp://open?config=foo.txt", UrlResolveError.InvalidFileExtension)]
        [InlineData("winauth-ja-jp://open?config=%5C%5C%3F%5CC%3A%5Cwinauth.xml", UrlResolveError.InvalidPathCharacters)]
        [InlineData("winauth-ja-jp://open?config=C%3A%5Ctemp%5Cwinauth.xml%3Astream", UrlResolveError.InvalidPathCharacters)]
        [InlineData("winauth-ja-jp://open?target=CON.xml", UrlResolveError.InvalidPathCharacters)]
        public void TryResolveConfigPath_MaliciousInputs_RejectedBeforeFileAccess(string rawUri, UrlResolveError expectedError)
        {
            using var temp = new TempDirectoryScope("UrlSchemeSec_");
            string allowedSub = Path.Combine(temp.DirectoryPath, "allowed");
            string siblingSub = Path.Combine(temp.DirectoryPath, "allowed-secret");
            Directory.CreateDirectory(allowedSub);
            Directory.CreateDirectory(siblingSub);
            File.WriteAllText(Path.Combine(siblingSub, "winauth.xml"), "<WinAuth version=\"4.0\" />");

            var cfg = new UrlSchemeConfig { AllowedRoots = { allowedSub } };
            bool ok = UrlSchemeManager.TryResolveConfigPath(rawUri, cfg, out _, out _, out UrlResolveError err);
            Assert.False(ok);
            Assert.Equal(expectedError, err);

            string siblingEncoded = Uri.EscapeDataString(Path.Combine(siblingSub, "winauth.xml"));
            bool siblingOk = UrlSchemeManager.TryResolveConfigPath(
                $"winauth-ja-jp://open?config={siblingEncoded}", cfg, out _, out _, out UrlResolveError siblingErr);
            Assert.False(siblingOk);
            Assert.Equal(UrlResolveError.PathOutsideAllowedRoots, siblingErr);
        }

        [Fact]
        public void TryResolveConfigPath_NoAllowedRoots_ReturnsNotConfigured()
        {
            bool ok = UrlSchemeManager.TryResolveConfigPath(
                "winauth-ja-jp://open/project-a", new UrlSchemeConfig(), out _, out _, out UrlResolveError err);
            Assert.False(ok);
            Assert.Equal(UrlResolveError.AllowedRootsNotConfigured, err);
        }

        [Fact]
        public void LoadUrlConfig_ExpandsEnvVarAndJsonConfig()
        {
            using var temp = new TempDirectoryScope("UrlSchemeCfg_");
            string envRoot = Path.Combine(temp.DirectoryPath, "env-root");
            string jsonRoot = Path.Combine(temp.DirectoryPath, "json-root");
            Directory.CreateDirectory(envRoot);
            Directory.CreateDirectory(jsonRoot);

            string? prevAllowed = Environment.GetEnvironmentVariable(UrlSchemeManager.AllowedRootsEnvVar);
            string? prevCustom = Environment.GetEnvironmentVariable("WINAUTH_TEST_CUSTOM_ROOT");
            try
            {
                Environment.SetEnvironmentVariable("WINAUTH_TEST_CUSTOM_ROOT", jsonRoot);
                Environment.SetEnvironmentVariable(UrlSchemeManager.AllowedRootsEnvVar, envRoot);
                File.WriteAllText(
                    Path.Combine(temp.DirectoryPath, UrlSchemeManager.ConfigFileName),
                    "{\"AllowedRoots\":[\"%WINAUTH_TEST_CUSTOM_ROOT%\"],\"DefaultRoot\":\"%WINAUTH_TEST_CUSTOM_ROOT%\"}");

                UrlSchemeConfig cfg = UrlSchemeManager.LoadUrlConfig(temp.DirectoryPath);
                Assert.Contains(envRoot, cfg.AllowedRoots);
                Assert.Contains(jsonRoot, cfg.AllowedRoots);
                Assert.Equal(jsonRoot, cfg.DefaultRoot);
            }
            finally
            {
                Environment.SetEnvironmentVariable(UrlSchemeManager.AllowedRootsEnvVar, prevAllowed);
                Environment.SetEnvironmentVariable("WINAUTH_TEST_CUSTOM_ROOT", prevCustom);
            }
        }

        [Fact]
        public void RegistryOperations_RespectPortableModeAndRepairStaleRegistration()
        {
            using var temp = new TempDirectoryScope("UrlSchemeReg_");
            string currentExe = Path.Combine(temp.DirectoryPath, "WinAuth.exe");
            File.WriteAllText(currentExe, "dummy");
            string missingExe = Path.Combine(temp.DirectoryPath, "moved", "WinAuth.exe");

            var mockReg = new InMemoryRegistryProvider();
            var originalProvider = UrlSchemeManager.RegistryProvider;
            UrlSchemeManager.RegistryProvider = mockReg;
            try
            {
                Assert.False(UrlSchemeManager.RepairRegistrationIfStale(currentExe));
                Assert.False(mockReg.Exists);

                UrlSchemeManager.Register(currentExe);
                Assert.True(mockReg.Exists);
                Assert.True(UrlSchemeManager.IsRegistered(currentExe));
                Assert.Equal($"\"{Path.GetFullPath(currentExe)}\" \"%1\"", mockReg.CommandValue);

                mockReg.CommandValue = $"\"{missingExe}\" \"%1\"";
                Assert.False(UrlSchemeManager.IsRegistered(currentExe));
                Assert.True(UrlSchemeManager.RepairRegistrationIfStale(currentExe));
                Assert.True(UrlSchemeManager.IsRegistered(currentExe));

                UrlSchemeManager.Unregister();
                Assert.False(mockReg.Exists);
            }
            finally
            {
                UrlSchemeManager.RegistryProvider = originalProvider;
            }
        }

        [Fact]
        public void SingleGlobalInstance_ComputeConfigScopeHash_SeparatesDistinctConfigs()
        {
            using var temp = new TempDirectoryScope("UrlSchemeHash_");
            string cfgA = Path.Combine(temp.DirectoryPath, "proj-a", "winauth.xml");
            string cfgB = Path.Combine(temp.DirectoryPath, "proj-b", "winauth.xml");

            string hashA1 = SingleGlobalInstance.ComputeConfigScopeHash(cfgA);
            string hashA2 = SingleGlobalInstance.ComputeConfigScopeHash(cfgA.ToUpperInvariant());
            string hashB = SingleGlobalInstance.ComputeConfigScopeHash(cfgB);

            Assert.Equal(16, hashA1.Length);
            Assert.Equal(hashA1, hashA2);
            Assert.NotEqual(hashA1, hashB);
            Assert.Equal("DEFAULT", SingleGlobalInstance.ComputeConfigScopeHash(string.Empty));
            Assert.Equal($"WinAuth.Activate.{hashA1}", SingleGlobalInstance.BuildActivateMessageName(hashA1));
        }

        [Fact]
        public void FormatTrayTooltip_TruncatesTo63Characters()
        {
            string longTitle = "WinAuth - [" + new string('あ', 80) + "]";
            string tooltip = UrlSchemeManager.FormatTrayTooltip(longTitle);

            Assert.True(tooltip.Length <= 63);
            Assert.EndsWith("...", tooltip);
            Assert.Equal(WinAuthMain.APPLICATION_TITLE, UrlSchemeManager.FormatTrayTooltip(string.Empty));
        }

        private sealed class ThrowingWriteRegistryProvider : IUrlSchemeRegistryProvider
        {
            public bool KeyExists() => false;
            public string? ReadCommandValue() => null;
            public void WriteProtocolRegistration(string exePath) => throw new UnauthorizedAccessException("Simulated registry write failure.");
            public void DeleteProtocolRegistration() { }
        }

        private sealed class ThrowingDeleteRegistryProvider : IUrlSchemeRegistryProvider
        {
            public bool KeyExists() => true;
            public string? ReadCommandValue() => null;
            public void WriteProtocolRegistration(string exePath) { }
            public void DeleteProtocolRegistration() => throw new UnauthorizedAccessException("Simulated registry delete failure.");
        }

        [Fact]
        public void RegisterAndUnregister_CreatesPreservesAndDeletesUrlConfigJsonAlongsideRegistry()
        {
            using var temp = new TempDirectoryScope("UrlSchemeJsonLifecycle_");
            string currentExe = Path.Combine(temp.DirectoryPath, "WinAuth.exe");
            File.WriteAllText(currentExe, "dummy");
            string expectedJsonPath = Path.Combine(temp.DirectoryPath, UrlSchemeManager.ConfigFileName);

            var mockReg = new InMemoryRegistryProvider();
            var originalProvider = UrlSchemeManager.RegistryProvider;
            UrlSchemeManager.RegistryProvider = mockReg;
            try
            {
                // 1. Register creates registry entry and UTF-8 (no BOM) winauth-url.json using %APPDATA%
                UrlSchemeManager.Register(currentExe);
                Assert.True(mockReg.Exists);
                Assert.True(UrlSchemeManager.IsRegistered(currentExe));
                Assert.True(File.Exists(expectedJsonPath));

                byte[] rawBytes = File.ReadAllBytes(expectedJsonPath);
                Assert.False(rawBytes.Length >= 3 && rawBytes[0] == 0xEF && rawBytes[1] == 0xBB && rawBytes[2] == 0xBF);

                string generatedJson = File.ReadAllText(expectedJsonPath);
                Assert.Contains("%APPDATA%\\\\WinAuth", generatedJson);
                Assert.DoesNotContain(Environment.UserName, generatedJson, StringComparison.OrdinalIgnoreCase);

                UrlSchemeConfig loaded = UrlSchemeManager.LoadUrlConfig(temp.DirectoryPath);
                string expectedExpanded = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), WinAuthMain.APPLICATION_NAME);
                Assert.Contains(expectedExpanded, loaded.AllowedRoots);
                Assert.Equal(expectedExpanded, loaded.DefaultRoot);

                // 2. Re-registering preserves user-customized winauth-url.json
                string customJson = "{\"AllowedRoots\":[\"%WINAUTH_CUSTOM_SHARE%\"],\"DefaultRoot\":\"%WINAUTH_CUSTOM_SHARE%\"}";
                File.WriteAllText(expectedJsonPath, customJson);
                UrlSchemeManager.Register(currentExe);
                Assert.Equal(customJson, File.ReadAllText(expectedJsonPath));

                // 3. Unregister deletes both registry entry and winauth-url.json
                UrlSchemeManager.Unregister(currentExe);
                Assert.False(mockReg.Exists);
                Assert.False(UrlSchemeManager.IsRegistered(currentExe));
                Assert.False(File.Exists(expectedJsonPath));

                // 4. Unregister is idempotent when winauth-url.json is already absent
                UrlSchemeManager.Unregister(currentExe);
                Assert.False(mockReg.Exists);
                Assert.False(File.Exists(expectedJsonPath));

                // 5. RepairRegistrationIfStale updates stale exe path without auto-creating winauth-url.json
                string missingExe = Path.Combine(temp.DirectoryPath, "moved", "WinAuth.exe");
                mockReg.Exists = true;
                mockReg.CommandValue = $"\"{missingExe}\" \"%1\"";
                Assert.True(UrlSchemeManager.RepairRegistrationIfStale(currentExe));
                Assert.True(UrlSchemeManager.IsRegistered(currentExe));
                Assert.False(File.Exists(expectedJsonPath));
            }
            finally
            {
                UrlSchemeManager.RegistryProvider = originalProvider;
            }
        }

        [Fact]
        public void Register_WhenRegistryWriteFails_RollsBackNewlyCreatedJsonButPreservesExistingJson()
        {
            using var temp = new TempDirectoryScope("UrlSchemeRollback_");
            string currentExe = Path.Combine(temp.DirectoryPath, "WinAuth.exe");
            File.WriteAllText(currentExe, "dummy");
            string expectedJsonPath = Path.Combine(temp.DirectoryPath, UrlSchemeManager.ConfigFileName);

            var originalProvider = UrlSchemeManager.RegistryProvider;
            UrlSchemeManager.RegistryProvider = new ThrowingWriteRegistryProvider();
            try
            {
                Assert.Throws<UnauthorizedAccessException>(() => UrlSchemeManager.Register(currentExe));
                Assert.False(File.Exists(expectedJsonPath));

                string userJson = "{\"AllowedRoots\":[\"%APPDATA%\\\\WinAuth\"]}";
                File.WriteAllText(expectedJsonPath, userJson);
                Assert.Throws<UnauthorizedAccessException>(() => UrlSchemeManager.Register(currentExe));
                Assert.True(File.Exists(expectedJsonPath));
                Assert.Equal(userJson, File.ReadAllText(expectedJsonPath));
            }
            finally
            {
                UrlSchemeManager.RegistryProvider = originalProvider;
            }
        }

        [Fact]
        public void Unregister_WhenRegistryDeleteFails_StillDeletesUrlConfigJsonAndRethrows()
        {
            using var temp = new TempDirectoryScope("UrlSchemeUnregFail_");
            string currentExe = Path.Combine(temp.DirectoryPath, "WinAuth.exe");
            File.WriteAllText(currentExe, "dummy");
            string expectedJsonPath = Path.Combine(temp.DirectoryPath, UrlSchemeManager.ConfigFileName);
            File.WriteAllText(expectedJsonPath, "{\"AllowedRoots\":[\"%APPDATA%\\\\WinAuth\"]}");

            var originalProvider = UrlSchemeManager.RegistryProvider;
            UrlSchemeManager.RegistryProvider = new ThrowingDeleteRegistryProvider();
            try
            {
                Assert.Throws<UnauthorizedAccessException>(() => UrlSchemeManager.Unregister(currentExe));
                Assert.False(File.Exists(expectedJsonPath));
            }
            finally
            {
                UrlSchemeManager.RegistryProvider = originalProvider;
            }
        }

        [Fact]
        public void WinAuthForm_ExternalProfileConfig_PreservesProfileTitleAcrossLanguageSwitch()
        {
            using var temp = new TempDirectoryScope("UrlSchemeTitle_");
            string projDir = Path.Combine(temp.DirectoryPath, "project-alpha");
            Directory.CreateDirectory(projDir);
            string xmlPath = Path.Combine(projDir, "winauth.xml");
            File.WriteAllText(xmlPath, "<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n<WinAuth version=\"4.0\">\r\n</WinAuth>");

            StaTestHelper.RunInSta(() =>
            {
                LanguageManager.SetLanguage(LanguageManager.English, false);
                var config = WinAuthHelper.LoadConfig(null, xmlPath);
                using var form = new WinAuthForm(config);
                form.Show();

                Assert.Equal("WinAuth - [project-alpha]", form.Text);

                form.SetUiLanguage(LanguageManager.Japanese, persistToRegistry: false);
                Assert.Equal("WinAuth - [project-alpha]", form.Text);

                form.SetUiLanguage(LanguageManager.English, persistToRegistry: false);
                Assert.Equal("WinAuth - [project-alpha]", form.Text);

                form.Close();
            });
        }
    }
}
