using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Xml;
using WinAuth;
using Xunit;

namespace WinAuth.Tests.Packaging
{
    public class AssemblyAndProjectConfigTests
    {
        [Fact]
        public void AssemblyMetadata_VersionIs40()
        {
            Assert.Equal(4.0m, WinAuthConfig.CURRENTVERSION);

            var winAuthAsm = typeof(WinAuthForm).Assembly;
            var ver = winAuthAsm.GetName().Version;
            Assert.NotNull(ver);
            Assert.Equal(4, ver.Major);
            Assert.Equal(0, ver.Minor);

            var authAsm = typeof(global::WinAuth.Authenticator).Assembly;
            var authVer = authAsm.GetName().Version;
            Assert.NotNull(authVer);
            Assert.Equal(4, authVer.Major);
            Assert.Equal(0, authVer.Minor);
        }

        private static string? FindRepositoryRoot()
        {
            string? dir = AppContext.BaseDirectory;
            for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++)
            {
                if (File.Exists(Path.Combine(dir, "WinAuth.sln")))
                {
                    return dir;
                }
                dir = Directory.GetParent(dir)?.FullName;
            }
            return null;
        }

        [Fact]
        public void WinAuthCsproj_ConfiguresAppHostDotNetSearchToAppLocalAndGlobal()
        {
            string? rootDir = FindRepositoryRoot();
            Assert.NotNull(rootDir);

            string csprojPath = Path.Combine(rootDir!, "WinAuth", "WinAuth.csproj");
            Assert.True(File.Exists(csprojPath));

            var doc = new XmlDocument { XmlResolver = null };
            doc.Load(csprojPath);
            var node = doc.SelectSingleNode("/Project/PropertyGroup/AppHostDotNetSearch");
            Assert.NotNull(node);
            Assert.Equal("AppLocal;Global", node!.InnerText.Trim());
        }

        [Fact]
        public void GitHubActionsWorkflows_UseActionsLockfileWithoutRawShaPinning()
        {
            string? rootDir = FindRepositoryRoot();
            Assert.NotNull(rootDir);

            string workflowText = File.ReadAllText(Path.Combine(rootDir!, ".github", "workflows", "release.yml"));
            string actionsLockPath = Path.Combine(rootDir!, ".github", "workflows", "actions.lock");
            Assert.True(File.Exists(actionsLockPath), "Missing GitHub Actions workflow lockfile: .github/workflows/actions.lock");
            string actionsLockText = File.ReadAllText(actionsLockPath);
            Assert.Contains("'.github/workflows/release.yml':", actionsLockText);

            MatchCollection usesMatches = Regex.Matches(workflowText, @"^\s*(?:-\s*)?uses:\s*([^\s#]+)", RegexOptions.Multiline);
            Assert.NotEmpty(usesMatches);
            var uniqueUses = new HashSet<string>();
            foreach (Match match in usesMatches)
            {
                string actionRef = match.Groups[1].Value.Trim().Trim('\'', '"');
                uniqueUses.Add(actionRef);
                // Ensure workflow uses readable version tags rather than raw 40-char commit SHA pinning
                Assert.DoesNotMatch(@"@[0-9a-fA-F]{40}$", actionRef);
                // Ensure every action reference is locked in actions.lock with commit, owner_id, and repo_id
                Assert.Contains($"- '{actionRef}'", actionsLockText);
                Assert.Contains($"'{actionRef}':", actionsLockText);
            }
            Assert.Matches(@"commit:\s*'sha1-[0-9a-f]{40}'", actionsLockText);
            Assert.Contains("owner_id:", actionsLockText);
            Assert.Contains("repo_id:", actionsLockText);
        }
    }
}
