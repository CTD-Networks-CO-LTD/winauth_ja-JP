using System.Security.Cryptography;
using System.Text;
using WinAuth;
using Xunit;
using WinAuthCrypto = global::WinAuth.Authenticator;

namespace WinAuth.Tests.Core
{
    public class WinAuthCryptoTests
    {
        [Fact]
        public void EncryptAndDecrypt_WinAuth4WithPassword_RoundTripsPlaintext()
        {
            string plaintext = "MySecretDataString1234567890!@#$%^&*()";
            string hexPlain = WinAuthCrypto.ByteArrayToString(Encoding.UTF8.GetBytes(plaintext));
            string password = "TestMasterPassword!2026";

            // Encrypt using WINAUTH4
            string encrypted = WinAuthCrypto.EncryptSequence(hexPlain, WinAuthCrypto.PasswordTypes.Explicit, password, null);
            Assert.StartsWith(WinAuthCrypto.ENCRYPTION_HEADER_V4, encrypted);

            // Decrypt using WINAUTH4
            string decryptedHex = WinAuthCrypto.DecryptSequence(encrypted, WinAuthCrypto.PasswordTypes.Explicit, password, null);
            string decryptedText = Encoding.UTF8.GetString(WinAuthCrypto.StringToByteArray(decryptedHex));

            Assert.Equal(plaintext, decryptedText);
        }

        [Fact]
        public void DecryptSequence_WinAuth4WrongPassword_ThrowsBadPassword()
        {
            string hexPlain = WinAuthCrypto.ByteArrayToString(Encoding.UTF8.GetBytes("SecretData"));
            string password = "CorrectPassword123";
            string wrongPassword = "WrongPassword456";

            string encrypted = WinAuthCrypto.EncryptSequence(hexPlain, WinAuthCrypto.PasswordTypes.Explicit, password, null);
            Assert.Throws<BadPasswordException>(() =>
            {
                WinAuthCrypto.DecryptSequence(encrypted, WinAuthCrypto.PasswordTypes.Explicit, wrongPassword, null);
            });
        }

        [Fact]
        public void DecryptSequence_WinAuth4TamperedData_ThrowsBadPassword()
        {
            string hexPlain = WinAuthCrypto.ByteArrayToString(Encoding.UTF8.GetBytes("DataToProtectAgainstTampering"));
            string password = "StrongPassword789";

            string encrypted = WinAuthCrypto.EncryptSequence(hexPlain, WinAuthCrypto.PasswordTypes.Explicit, password, null);
            char[] chars = encrypted.ToCharArray();

            // Tamper with one character in ciphertext/tag
            chars[chars.Length - 5] = (chars[chars.Length - 5] == 'A') ? 'B' : 'A';
            string tampered = new string(chars);

            Assert.Throws<BadPasswordException>(() =>
            {
                WinAuthCrypto.DecryptSequence(tampered, WinAuthCrypto.PasswordTypes.Explicit, password, null);
            });
        }

        [Fact]
        public void DecryptSequence_WinAuth4HeaderRemoved_ThrowsBadPassword()
        {
            string hexPlain = WinAuthCrypto.ByteArrayToString(Encoding.UTF8.GetBytes("HeaderRemovalTest"));
            string password = "Password123";

            string encrypted = WinAuthCrypto.EncryptSequence(hexPlain, WinAuthCrypto.PasswordTypes.Explicit, password, null);

            // Remove WINAUTH4 header
            string noHeader = encrypted.Substring(WinAuthCrypto.ENCRYPTION_HEADER_V4.Length);

            // Must throw BadPasswordException and NOT fallback to unauthenticated decryption
            Assert.Throws<BadPasswordException>(() =>
            {
                WinAuthCrypto.DecryptSequence(noHeader, WinAuthCrypto.PasswordTypes.Explicit, password, null);
            });
        }

        [Fact]
        public void DecryptSequence_LegacyWinAuth3Format_DecryptsTransparently()
        {
            string plaintext = "LegacyWinAuth3ProtectedData";
            string hexPlain = WinAuthCrypto.ByteArrayToString(Encoding.UTF8.GetBytes(plaintext));
            string password = "LegacyPassword2015";

            // Encrypt using legacy WINAUTH3 format
            string legacyEncrypted = WinAuthCrypto.EncryptSequenceV3(hexPlain, WinAuthCrypto.PasswordTypes.Explicit, password, null);
            Assert.StartsWith(WinAuthCrypto.ENCRYPTION_HEADER, legacyEncrypted);

            // Decrypt using DecryptSequence (which should transparently recognize WINAUTH3 and decrypt)
            string decryptedHex = WinAuthCrypto.DecryptSequence(legacyEncrypted, WinAuthCrypto.PasswordTypes.Explicit, password, null);
            string decryptedText = Encoding.UTF8.GetString(WinAuthCrypto.StringToByteArray(decryptedHex));

            Assert.Equal(plaintext, decryptedText);
        }

        [Fact]
        public void SafeHasher_UnknownAlgorithm_DefaultsToSha256()
        {
            using (var hasher = WinAuthCrypto.SafeHasher("UNKNOWN"))
            {
                Assert.IsAssignableFrom<SHA256>(hasher);
                Assert.Equal(256, hasher.HashSize);
            }
        }
    }
}
