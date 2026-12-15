using System;
using NUnit.Framework;
using Sectorum.Services;
using Sectorum.Util;
using System.Security.Cryptography;
using System.Text;

namespace Sectorum.Tests
{
    [TestFixture]
    public class HashMigrationTests
    {
        private static string ComputeLegacySha1(string password, string seed)
        {
            using (SHA1 sha = SHA1.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(password + seed));
                StringBuilder result = new StringBuilder(bytes.Length * 2);
                foreach (byte value in bytes) result.Append(value.ToString("x2"));
                return result.ToString();
            }
        }

        [Test]
        public void LegacyRawSha1CanBeVerifiedBeforeUpgrade()
        {
            string password = "MySuperSecretPassword";
            string legacySeedRaw = "some_random_seed";
            string legacyHash = ComputeLegacySha1(password, legacySeedRaw);

            Assert.That(PasswordHasher.VerifyLegacySha1(password, legacySeedRaw, legacyHash), Is.True);
            Assert.That(PasswordHasher.VerifyLegacySha1("wrong", legacySeedRaw, legacyHash), Is.False);
        }

        [Test]
        public void Sha256HashesAreSaltedAndVerifiable()
        {
            const string password = "correct horse battery staple";
            string first = PasswordHasher.Hash(password);
            string second = PasswordHasher.Hash(password);

            Assert.That(first, Does.StartWith("pbkdf2-sha256$"));
            Assert.That(second, Is.Not.EqualTo(first));
            Assert.That(PasswordHasher.Verify(password, first), Is.True);
            Assert.That(PasswordHasher.Verify("wrong", first), Is.False);
        }

        [Test]
        public void LongPunctuatedPasswordsVerifyInModernAndLegacyFormats()
        {
            const string password = "orbit-rail-29!Hecatomb!!-XyZ!";
            const string legacySeedRaw = "legacy_seed";

            Assert.That(password.Length, Is.EqualTo(29));

            string modernHash = PasswordHasher.Hash(password);
            Assert.That(PasswordHasher.Verify(password, modernHash), Is.True);

            string legacyHash = ComputeLegacySha1(password, legacySeedRaw);
            Assert.That(PasswordHasher.VerifyLegacySha1(password, legacySeedRaw, legacyHash), Is.True);
        }

        [Test]
        public void AccountPasswordValidationEnforcesOneHundredCharacterMaximum()
        {
            Assert.That(InputValidator.ValidatePassword(new string('a', 100), out string acceptedError), Is.True);
            Assert.That(acceptedError, Is.Null);

            Assert.That(InputValidator.ValidatePassword(new string('a', 101), out string rejectedError), Is.False);
            Assert.That(rejectedError, Does.Contain("100"));
        }
    }
}
