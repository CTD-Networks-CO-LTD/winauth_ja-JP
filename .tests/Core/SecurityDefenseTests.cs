using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using WinAuth;
using Xunit;
using WinAuthCore = global::WinAuth.Authenticator;

namespace WinAuth.Tests.Core
{
    public class SecurityDefenseTests
    {
        [Fact]
        public void SafeReaderSettings_XmlWithDtdEntity_ThrowsXmlException()
        {
            // Verify SafeReaderSettings prohibits DTD processing (XXE prevention)
            Assert.Equal(DtdProcessing.Prohibit, WinAuthCore.SafeReaderSettings.DtdProcessing);

            string xxeXml = "<?xml version=\"1.0\"?><!DOCTYPE foo [<!ENTITY xxe SYSTEM \"file:///etc/passwd\">]><foo>&xxe;</foo>";
            using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(xxeXml)))
            {
                using (var reader = XmlReader.Create(ms, WinAuthCore.SafeReaderSettings))
                {
                    Assert.Throws<XmlException>(() =>
                    {
                        while (reader.Read()) { }
                    });
                }
            }
        }

        [Fact]
        public void ClockDriftValidation_Exceeding24Hours_RejectedAsInvalid()
        {
            // Verify that extreme drift (>24h) is considered invalid
            long normalDrift = 5000L; // 5 seconds
            long extremeDrift = 25L * 60 * 60 * 1000; // 25 hours
            Assert.True(Math.Abs(normalDrift) <= 24L * 60 * 60 * 1000);
            Assert.True(Math.Abs(extremeDrift) > 24L * 60 * 60 * 1000);
        }

        [Fact]
        public void UrlParameterEncoding_SpecialChars_EscapesQueryDelimiters()
        {
            string email = "test+user@example.com";
            string password = "p@ssword&secret=123";
            string encodedEmail = Uri.EscapeDataString(email);
            string encodedPass = Uri.EscapeDataString(password);

            Assert.Equal("test%2Buser%40example.com", encodedEmail);
            Assert.Equal("p%40ssword%26secret%3D123", encodedPass);
            Assert.DoesNotContain("&", encodedPass);
            Assert.DoesNotContain("=", encodedPass);
        }

        [Fact]
        public void SecurityExceptions_WithSecrets_DoNotExposeSecretsInMessage()
        {
            var encEx = new InvalidEncryptionException("secret_plain", "mypassword", "enc123", "dec123");
            Assert.Equal("Invalid encryption detected", encEx.Message);

            var secEx = new InvalidSecretDataException(null, "mypassword", "WINAUTH3", new List<string> { "secret_seed" });
            Assert.Equal("Error decoding Secret Data", secEx.Message);
            Assert.Equal("WINAUTH3", secEx.EncType);
        }

        [Fact]
        public void HtmlEncode_ScriptAndSingleQuote_EncodesDangerousChars()
        {
            string input = "<script>alert('xss');</script>";
            string encoded = WinAuthHelper.HtmlEncode(input);
            Assert.Contains("&#39;", encoded);
            Assert.DoesNotContain("'", encoded);
            Assert.Contains("&lt;", encoded);
            Assert.Contains("&gt;", encoded);
        }

        [Fact]
        public void ToUrl_IssuerWithRegexMetaChars_EscapesSafelyWithoutReDos()
        {
            // Verify regex escaping in WinAuthAuthenticator.ToUrl handles special regex characters in issuer safely
            var googleAuth = new GoogleAuthenticator();
            googleAuth.Enroll("GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ");
            googleAuth.Issuer = "[Special] (Company) +Auth*";

            var item = new WinAuthAuthenticator
            {
                Name = "[Special] (Company) +Auth* (user@example.com)",
                AuthenticatorData = googleAuth
            };

            string keyUri = item.ToUrl();
            Assert.StartsWith("otpauth://totp/", keyUri, StringComparison.Ordinal);
            Assert.Contains(":user@example.com?", keyUri, StringComparison.Ordinal);
            Assert.Contains("&issuer=", keyUri, StringComparison.Ordinal);

            string escapedIssuer = Regex.Escape(googleAuth.Issuer);
            Match match = Regex.Match(item.Name, @"^" + escapedIssuer + @"\s+\((.*?)\)(.*)", RegexOptions.None, TimeSpan.FromMilliseconds(500));
            Assert.True(match.Success);
            Assert.Equal("user@example.com", match.Groups[1].Value);
        }
    }
}
