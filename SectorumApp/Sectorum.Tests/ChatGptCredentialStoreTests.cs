using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using NUnit.Framework;
using Sectorum.Services;

namespace Sectorum.Tests
{
    [TestFixture]
    public class ChatGptCredentialStoreTests
    {
        private string _testDir;
        private byte[] _testAesKey;
        private IChatGptCredentialEncryptor _encryptor;

        [SetUp]
        public void SetUp()
        {
            _testDir = Path.Combine(Path.GetTempPath(), "Sectorum_Test_ChatGpt_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_testDir);

            using (var rng = new RNGCryptoServiceProvider())
            {
                _testAesKey = new byte[32];
                rng.GetBytes(_testAesKey);
            }
            _encryptor = new AesCredentialEncryptor(_testAesKey);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_testDir))
            {
                try
                {
                    Directory.Delete(_testDir, true);
                }
                catch
                {
                    // Best-effort cleanup in temp folder
                }
            }
        }

        [Test]
        public void GetOrCreateInstallationMetadataGeneratesAndPersistsHostId()
        {
            string mutexName = "Local\\Test_Mutex_" + Guid.NewGuid().ToString("N");
            var store = new ChatGptCredentialStore(_testDir, _encryptor, mutexName);

            var metadata = store.GetOrCreateInstallationMetadata();
            Assert.IsNotNull(metadata);
            Assert.IsTrue(metadata.ExtAgentHostId.StartsWith("urn:uuid:"), "Host ID should start with urn:uuid:");
            Assert.AreEqual("disconnected", metadata.ConnectionState);
            Assert.IsTrue(File.Exists(store.InstallationFilePath), "installation.json should exist on disk");

            // Calling again must return the exact same host ID
            var second = store.GetOrCreateInstallationMetadata();
            Assert.AreEqual(metadata.ExtAgentHostId, second.ExtAgentHostId);
        }

        [Test]
        public void SaveCredentialsAndLoadSecretsRoundTripWithVersionEnvelope()
        {
            string mutexName = "Local\\Test_Mutex_" + Guid.NewGuid().ToString("N");
            var store = new ChatGptCredentialStore(_testDir, _encryptor, mutexName);
            var metadata = store.GetOrCreateInstallationMetadata();
            metadata.IssuedClientId = "oaiapp_test_123";
            metadata.AccountEmail = "captain@sectorum.net";
            metadata.Subject = "sub_user_456";

            DateTime expiresAt = DateTime.UtcNow.AddHours(1);
            DateTime earliestRefresh = DateTime.UtcNow.AddMinutes(50);

            store.SaveCredentials(
                metadata,
                accessToken: "access_token_sample_123",
                refreshToken: "refresh_token_sample_456",
                idToken: "id_token_sample_789",
                expiresAtUtc: expiresAt,
                earliestRefreshAtUtc: earliestRefresh);

            Assert.IsTrue(File.Exists(store.CredentialsFilePath), "credentials.dat must exist");
            Assert.IsTrue(File.Exists(store.InstallationFilePath), "installation.json must exist");

            // Verify secrets loaded from store
            var secrets = store.LoadSecrets();
            Assert.IsNotNull(secrets);
            Assert.AreEqual(1, secrets.Version, "Envelope version must be 1");
            Assert.AreEqual("access_token_sample_123", secrets.AccessToken);
            Assert.AreEqual("refresh_token_sample_456", secrets.RefreshToken);
            Assert.AreEqual("id_token_sample_789", secrets.IdToken);
            Assert.IsNotNull(secrets.StoredAtUtc);

            // Verify updated metadata
            var reloadedMetadata = store.GetInstallationMetadata();
            Assert.IsNotNull(reloadedMetadata);
            Assert.AreEqual("connected", reloadedMetadata.ConnectionState);
            Assert.AreEqual("oaiapp_test_123", reloadedMetadata.IssuedClientId);
            Assert.IsNotNull(reloadedMetadata.AccessTokenExpiresAtUtc);
            Assert.IsNotNull(reloadedMetadata.EarliestRefreshAtUtc);
        }

        [Test]
        public void LoadSecretsUnsupportedVersionThrowsInvalidOperationException()
        {
            string mutexName = "Local\\Test_Mutex_" + Guid.NewGuid().ToString("N");
            var store = new ChatGptCredentialStore(_testDir, _encryptor, mutexName);

            // Write an unsupported version envelope
            string badVersionJson = "{\"version\":99,\"accessToken\":\"token\",\"refreshToken\":\"ref\",\"idToken\":\"id\"}";
            byte[] encrypted = _encryptor.Encrypt(Encoding.UTF8.GetBytes(badVersionJson));
            File.WriteAllBytes(store.CredentialsFilePath, encrypted);

            var ex = Assert.Throws<InvalidOperationException>(() => store.LoadSecrets());
            Assert.IsTrue(ex.Message.Contains("Unsupported ChatGPT secret envelope version: 99"),
                "Exception message should mention unsupported version: " + ex.Message);
        }

        [Test]
        public void WriteBytesAtomicallyReplacesFileWithoutLeavingTempFiles()
        {
            string targetPath = Path.Combine(_testDir, "test_file.bin");

            // Write first version
            ChatGptCredentialStore.WriteBytesAtomically(targetPath, Encoding.UTF8.GetBytes("initial content"));
            Assert.AreEqual("initial content", File.ReadAllText(targetPath));

            // Overwrite atomically
            ChatGptCredentialStore.WriteBytesAtomically(targetPath, Encoding.UTF8.GetBytes("updated content"));
            Assert.AreEqual("updated content", File.ReadAllText(targetPath));

            // Verify no .tmp files exist
            string[] tmpFiles = Directory.GetFiles(_testDir, "*.tmp");
            Assert.AreEqual(0, tmpFiles.Length, "No .tmp files should be left behind");
        }

        [Test]
        public void DisconnectClearsSecretsAndSetsDisconnectedPreservingHostIdAndRegistration()
        {
            string mutexName = "Local\\Test_Mutex_" + Guid.NewGuid().ToString("N");
            var store = new ChatGptCredentialStore(_testDir, _encryptor, mutexName);
            var metadata = store.GetOrCreateInstallationMetadata();
            metadata.IssuedClientId = "oaiapp_keep_me";
            metadata.AccountEmail = "captain@sectorum.net";

            store.SaveCredentials(
                metadata,
                accessToken: "access_token_1",
                refreshToken: "refresh_token_1",
                idToken: "id_token_1",
                expiresAtUtc: DateTime.UtcNow.AddHours(1),
                earliestRefreshAtUtc: DateTime.UtcNow.AddMinutes(50));

            Assert.IsNotNull(store.LoadSecrets());

            // Disconnect with preserveRegistration = true
            store.Disconnect(preserveRegistration: true);

            Assert.IsNull(store.LoadSecrets(), "Secrets must be cleared after disconnect");
            Assert.IsFalse(File.Exists(store.CredentialsFilePath), "credentials.dat must be deleted");

            var reloadedMetadata = store.GetInstallationMetadata();
            Assert.IsNotNull(reloadedMetadata);
            Assert.AreEqual("disconnected", reloadedMetadata.ConnectionState);
            Assert.IsNull(reloadedMetadata.AccessTokenExpiresAtUtc);
            Assert.IsNull(reloadedMetadata.EarliestRefreshAtUtc);
            Assert.AreEqual(metadata.ExtAgentHostId, reloadedMetadata.ExtAgentHostId, "ext_agent_host_id must be preserved");
            Assert.AreEqual("oaiapp_keep_me", reloadedMetadata.IssuedClientId, "issued_client_id must be preserved");
        }

        [Test]
        public void AcquireLockPreventsConcurrentLockAcquisition()
        {
            string mutexName = "Local\\Test_Mutex_" + Guid.NewGuid().ToString("N");
            var store = new ChatGptCredentialStore(_testDir, _encryptor, mutexName);

            using (store.AcquireLock(TimeSpan.FromSeconds(5)))
            {
                // Attempting to acquire the lock concurrently on a background thread must time out
                bool backgroundAcquired = false;
                var task = Task.Run(() =>
                {
                    try
                    {
                        using (store.AcquireLock(TimeSpan.FromMilliseconds(200)))
                        {
                            backgroundAcquired = true;
                        }
                    }
                    catch (TimeoutException)
                    {
                        backgroundAcquired = false;
                    }
                });

                task.Wait(1000);
                Assert.IsFalse(backgroundAcquired, "Background task should not acquire lock while held");
            }

            // After outer lock is disposed, lock can be acquired again
            using (var lock2 = store.AcquireLock(TimeSpan.FromSeconds(1)))
            {
                Assert.IsNotNull(lock2);
            }
        }

        [Test]
        public void DpapiEncryptorEncryptAndDecryptRoundTripOnWindows()
        {
            if (Environment.OSVersion.Platform != PlatformID.Win32NT)
            {
                // DPAPI is Windows-specific; skip test on non-Windows test runners
                Assert.Ignore("DPAPI is only supported on Windows NT.");
                return;
            }

            var dpapi = new DpapiCredentialEncryptor();
            byte[] plaintext = Encoding.UTF8.GetBytes("Secret token content for DPAPI test");
            byte[] ciphertext = dpapi.Encrypt(plaintext);

            Assert.IsNotNull(ciphertext);
            Assert.AreNotEqual(plaintext, ciphertext);

            byte[] decrypted = dpapi.Decrypt(ciphertext);
            Assert.AreEqual("Secret token content for DPAPI test", Encoding.UTF8.GetString(decrypted));
        }
    }
}
