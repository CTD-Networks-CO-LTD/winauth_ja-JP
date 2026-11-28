using System;
using WinAuth;
using Xunit;
using WinAuthCore = global::WinAuth.Authenticator;

namespace WinAuth.Tests.Core
{
    public class YubiKeyInteropTests
    {
        [Fact]
        public void YubiKeyCreateInstance_NativeDllState_LoadsOrThrowsSafely()
        {
            string libraryName = (IntPtr.Size == 4 ? "WinAuth.YubiKey.x86.dll" : "WinAuth.YubiKey.x64.dll");
            using (var resourceStream = typeof(WinAuthCore).Assembly.GetManifestResourceStream("WinAuth.Resources." + libraryName))
            {
                if (resourceStream == null)
                {
                    // When native DLL is not embedded, CreateInstance/Init must throw proper exception rather than crash
                    Assert.Throws<LibraryNotFoundException>(() =>
                    {
                        YubiKey.CreateInstance();
                    });
                }
                else
                {
                    // When native DLL is embedded (e.g. CI release build), loading and querying status must succeed without crashing
                    using (var yubiKey = YubiKey.CreateInstance())
                    {
                        Assert.NotNull(yubiKey);
                    }
                }
            }
        }

        [Fact]
        public void AuthenticatorAssembly_Resources_UsesWinAuthRootNamespace()
        {
            var names = typeof(WinAuthCore).Assembly.GetManifestResourceNames();
            Assert.Contains("WinAuth.Properties.Resources.resources", names);
        }
    }
}
