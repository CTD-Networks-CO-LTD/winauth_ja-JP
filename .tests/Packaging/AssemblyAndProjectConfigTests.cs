using System.IO;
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

        [Fact]
        public void WinAuthCsproj_ConfiguresAppHostDotNetSearchToAppLocalAndGlobal()
        {
            string? dir = AppContext.BaseDirectory;
            string? csprojPath = null;
            for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++)
            {
                string candidate = Path.Combine(dir, "WinAuth", "WinAuth.csproj");
                if (File.Exists(candidate))
                {
                    csprojPath = candidate;
                    break;
                }
                dir = Directory.GetParent(dir)?.FullName;
            }

            Assert.NotNull(csprojPath);

            var doc = new XmlDocument { XmlResolver = null };
            doc.Load(csprojPath!);
            var node = doc.SelectSingleNode("/Project/PropertyGroup/AppHostDotNetSearch");
            Assert.NotNull(node);
            Assert.Equal("AppLocal;Global", node!.InnerText.Trim());
        }
    }
}
