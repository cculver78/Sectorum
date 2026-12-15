using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Hosting;
using System.Configuration;
using Newtonsoft.Json;

namespace Sectorum.Services
{
    public sealed class ChatGptInstallationMetadata
    {
        [JsonProperty("ext_agent_host_id")]
        public string ExtAgentHostId { get; set; }

        [JsonProperty("issued_client_id")]
        public string IssuedClientId { get; set; }

        [JsonProperty("subject")]
        public string Subject { get; set; }

        [JsonProperty("account_email")]
        public string AccountEmail { get; set; }

        [JsonProperty("granted_scopes")]
        public List<string> GrantedScopes { get; set; } = new List<string>();

        [JsonProperty("access_token_expires_at")]
        public DateTime? AccessTokenExpiresAtUtc { get; set; }

        [JsonProperty("earliest_refresh_at")]
        public DateTime? EarliestRefreshAtUtc { get; set; }

        [JsonProperty("connection_state")]
        public string ConnectionState { get; set; } = "disconnected";

        [JsonProperty("updated_at")]
        public DateTime? UpdatedAtUtc { get; set; }
    }

    public sealed class ChatGptSecretEnvelope
    {
        [JsonProperty("version")]
        public int Version { get; set; } = 1;

        [JsonProperty("accessToken")]
        public string AccessToken { get; set; }

        [JsonProperty("refreshToken")]
        public string RefreshToken { get; set; }

        [JsonProperty("idToken")]
        public string IdToken { get; set; }

        [JsonProperty("storedAtUtc")]
        public DateTime? StoredAtUtc { get; set; }
    }

    public interface IChatGptCredentialEncryptor
    {
        byte[] Encrypt(byte[] plaintext);
        byte[] Decrypt(byte[] ciphertext);
    }

    public sealed class DpapiCredentialEncryptor : IChatGptCredentialEncryptor
    {
        private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("Sectorum.ChatGPT.CredentialStore.Entropy.v1");

        public byte[] Encrypt(byte[] plaintext)
        {
            if (plaintext == null || plaintext.Length == 0)
            {
                return new byte[0];
            }
            return ProtectedData.Protect(plaintext, Entropy, DataProtectionScope.LocalMachine);
        }

        public byte[] Decrypt(byte[] ciphertext)
        {
            if (ciphertext == null || ciphertext.Length == 0)
            {
                return new byte[0];
            }
            return ProtectedData.Unprotect(ciphertext, Entropy, DataProtectionScope.LocalMachine);
        }
    }

    public sealed class AesCredentialEncryptor : IChatGptCredentialEncryptor
    {
        private readonly byte[] _key;

        public AesCredentialEncryptor(byte[] key)
        {
            if (key == null || (key.Length != 16 && key.Length != 24 && key.Length != 32))
            {
                throw new ArgumentException("AES key must be 16, 24, or 32 bytes.", nameof(key));
            }
            _key = (byte[])key.Clone();
        }

        public byte[] Encrypt(byte[] plaintext)
        {
            if (plaintext == null || plaintext.Length == 0)
            {
                return new byte[0];
            }

            using (var aes = Aes.Create())
            {
                aes.Key = _key;
                aes.GenerateIV();

                using (var ms = new MemoryStream())
                {
                    ms.Write(aes.IV, 0, aes.IV.Length);
                    using (var cs = new CryptoStream(ms, aes.CreateEncryptor(), CryptoStreamMode.Write))
                    {
                        cs.Write(plaintext, 0, plaintext.Length);
                        cs.FlushFinalBlock();
                    }
                    return ms.ToArray();
                }
            }
        }

        public byte[] Decrypt(byte[] ciphertext)
        {
            if (ciphertext == null || ciphertext.Length == 0)
            {
                return new byte[0];
            }

            using (var aes = Aes.Create())
            {
                aes.Key = _key;
                byte[] iv = new byte[aes.BlockSize / 8];
                if (ciphertext.Length < iv.Length)
                {
                    throw new InvalidOperationException("Invalid ciphertext length.");
                }

                Buffer.BlockCopy(ciphertext, 0, iv, 0, iv.Length);
                aes.IV = iv;

                using (var ms = new MemoryStream())
                {
                    using (var cs = new CryptoStream(
                        new MemoryStream(ciphertext, iv.Length, ciphertext.Length - iv.Length),
                        aes.CreateDecryptor(),
                        CryptoStreamMode.Read))
                    {
                        cs.CopyTo(ms);
                    }
                    return ms.ToArray();
                }
            }
        }
    }

    public sealed class ChatGptCredentialStore
    {
        public const string InstallationFileName = "installation.json";
        public const string CredentialsFileName = "credentials.dat";
        public const int CurrentEnvelopeVersion = 1;

        private readonly string _storageDirectory;
        private readonly IChatGptCredentialEncryptor _encryptor;
        private readonly string _crossProcessLockPath;
        private readonly SemaphoreSlim _inProcessLock = new SemaphoreSlim(1, 1);

        public ChatGptCredentialStore(
            string storageDirectory = null,
            IChatGptCredentialEncryptor encryptor = null,
            string lockName = null)
        {
            _storageDirectory = !string.IsNullOrWhiteSpace(storageDirectory)
                ? storageDirectory
                : ResolveDefaultStorageDirectory();

            _encryptor = encryptor ?? new DpapiCredentialEncryptor();
            string lockKey = string.IsNullOrWhiteSpace(lockName) ? "credentials" : lockName;
            byte[] lockKeyHash;
            using (var sha256 = SHA256.Create())
            {
                lockKeyHash = sha256.ComputeHash(Encoding.UTF8.GetBytes(lockKey));
            }
            string lockFileName = ".chatgpt-lock-" + BitConverter.ToString(lockKeyHash).Replace("-", string.Empty) + ".lck";
            _crossProcessLockPath = Path.Combine(_storageDirectory, lockFileName);
        }

        public string StorageDirectory => _storageDirectory;
        public string InstallationFilePath => Path.Combine(_storageDirectory, InstallationFileName);
        public string CredentialsFilePath => Path.Combine(_storageDirectory, CredentialsFileName);

        public static string ResolveDefaultStorageDirectory()
        {
            try
            {
                string explicitDir = ConfigurationManager.AppSettings["ChatGptDataDirectory"];
                if (!string.IsNullOrWhiteSpace(explicitDir))
                {
                    return explicitDir;
                }

                string dataDir = ConfigurationManager.AppSettings["DataDirectory"];
                if (!string.IsNullOrWhiteSpace(dataDir))
                {
                    return Path.Combine(dataDir.TrimEnd('\\', '/'), "chatgpt");
                }

                if (Directory.Exists(@"C:\SectorumData"))
                {
                    return @"C:\SectorumData\chatgpt";
                }

                if (HostingEnvironment.IsHosted)
                {
                    string mapped = HostingEnvironment.MapPath("~/App_Data/chatgpt");
                    if (!string.IsNullOrWhiteSpace(mapped))
                    {
                        return mapped;
                    }
                }
            }
            catch
            {
                // Fall back to base directory outside IIS context
            }

            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "App_Data", "chatgpt");
        }

        public IDisposable AcquireLock(TimeSpan timeout)
        {
            var stopwatch = Stopwatch.StartNew();
            bool acquiredInProcess = _inProcessLock.Wait(timeout);
            if (!acquiredInProcess)
            {
                throw new TimeoutException("Timed out waiting for ChatGpt in-process semaphore.");
            }

            FileStream crossProcessLock = null;
            try
            {
                crossProcessLock = AcquireCrossProcessFileLock(GetRemainingTimeout(timeout, stopwatch));
                return new LockScope(_inProcessLock, crossProcessLock);
            }
            catch
            {
                crossProcessLock?.Dispose();
                _inProcessLock.Release();
                throw;
            }
        }

        public async Task<IDisposable> AcquireLockAsync(TimeSpan timeout)
        {
            var stopwatch = Stopwatch.StartNew();
            bool acquiredInProcess = await _inProcessLock.WaitAsync(timeout).ConfigureAwait(false);
            if (!acquiredInProcess)
            {
                throw new TimeoutException("Timed out waiting for ChatGpt in-process semaphore.");
            }

            FileStream crossProcessLock = null;
            try
            {
                TimeSpan remaining = GetRemainingTimeout(timeout, stopwatch);
                crossProcessLock = await Task.Run(() => AcquireCrossProcessFileLock(remaining)).ConfigureAwait(false);
                return new LockScope(_inProcessLock, crossProcessLock);
            }
            catch
            {
                crossProcessLock?.Dispose();
                _inProcessLock.Release();
                throw;
            }
        }

        private FileStream AcquireCrossProcessFileLock(TimeSpan timeout)
        {
            Directory.CreateDirectory(_storageDirectory);
            var stopwatch = Stopwatch.StartNew();
            while (true)
            {
                try
                {
                    return new FileStream(_crossProcessLockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                }
                catch (IOException ex) when (IsFileLockContention(ex))
                {
                    TimeSpan remaining = GetRemainingTimeout(timeout, stopwatch);
                    if (remaining <= TimeSpan.Zero)
                    {
                        throw new TimeoutException("Timed out waiting for the ChatGPT credential file lock.", ex);
                    }

                    int sleepMilliseconds = (int)Math.Min(25, Math.Max(1, remaining.TotalMilliseconds));
                    Thread.Sleep(sleepMilliseconds);
                }
            }
        }

        private static bool IsFileLockContention(IOException exception)
        {
            int nativeErrorCode = exception.HResult & 0xFFFF;
            return nativeErrorCode == 32 || nativeErrorCode == 33;
        }

        private static TimeSpan GetRemainingTimeout(TimeSpan timeout, Stopwatch stopwatch)
        {
            if (timeout == Timeout.InfiniteTimeSpan)
            {
                return Timeout.InfiniteTimeSpan;
            }

            TimeSpan remaining = timeout - stopwatch.Elapsed;
            return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
        }

        public ChatGptInstallationMetadata GetInstallationMetadata()
        {
            if (!File.Exists(InstallationFilePath))
            {
                return null;
            }

            string json = File.ReadAllText(InstallationFilePath, Encoding.UTF8);
            if (string.IsNullOrWhiteSpace(json))
            {
                return null;
            }

            return JsonConvert.DeserializeObject<ChatGptInstallationMetadata>(json);
        }

        public ChatGptInstallationMetadata GetOrCreateInstallationMetadata()
        {
            var existing = GetInstallationMetadata();
            if (existing != null && !string.IsNullOrWhiteSpace(existing.ExtAgentHostId))
            {
                return existing;
            }

            var created = existing ?? new ChatGptInstallationMetadata();
            if (string.IsNullOrWhiteSpace(created.ExtAgentHostId))
            {
                created.ExtAgentHostId = "urn:uuid:" + Guid.NewGuid().ToString("D");
            }
            created.ConnectionState = string.IsNullOrWhiteSpace(created.ConnectionState) ? "disconnected" : created.ConnectionState;
            created.UpdatedAtUtc = DateTime.UtcNow;

            SaveInstallationMetadata(created);
            return created;
        }

        public void SaveInstallationMetadata(ChatGptInstallationMetadata metadata)
        {
            if (metadata == null)
            {
                throw new ArgumentNullException(nameof(metadata));
            }

            metadata.UpdatedAtUtc = DateTime.UtcNow;
            string json = JsonConvert.SerializeObject(metadata, Formatting.Indented);
            WriteStringAtomically(InstallationFilePath, json);
        }

        public ChatGptSecretEnvelope LoadSecrets()
        {
            if (!File.Exists(CredentialsFilePath))
            {
                return null;
            }

            byte[] encrypted = File.ReadAllBytes(CredentialsFilePath);
            if (encrypted.Length == 0)
            {
                return null;
            }

            byte[] decrypted = _encryptor.Decrypt(encrypted);
            string json = Encoding.UTF8.GetString(decrypted);
            var envelope = JsonConvert.DeserializeObject<ChatGptSecretEnvelope>(json);

            if (envelope == null)
            {
                throw new InvalidOperationException("Failed to deserialize ChatGPT secret envelope.");
            }

            if (envelope.Version != CurrentEnvelopeVersion)
            {
                throw new InvalidOperationException(
                    "Unsupported ChatGPT secret envelope version: " + envelope.Version +
                    ". Expected version " + CurrentEnvelopeVersion + ".");
            }

            return envelope;
        }

        public void SaveCredentials(
            ChatGptInstallationMetadata metadata,
            string accessToken,
            string refreshToken,
            string idToken,
            DateTime? expiresAtUtc,
            DateTime? earliestRefreshAtUtc)
        {
            if (metadata == null)
            {
                throw new ArgumentNullException(nameof(metadata));
            }
            if (string.IsNullOrWhiteSpace(accessToken))
            {
                throw new ArgumentException("Access token cannot be empty.", nameof(accessToken));
            }

            var envelope = new ChatGptSecretEnvelope
            {
                Version = CurrentEnvelopeVersion,
                AccessToken = accessToken,
                RefreshToken = refreshToken,
                IdToken = idToken,
                StoredAtUtc = DateTime.UtcNow
            };

            string envelopeJson = JsonConvert.SerializeObject(envelope, Formatting.None);
            byte[] plaintext = Encoding.UTF8.GetBytes(envelopeJson);
            byte[] encrypted = _encryptor.Encrypt(plaintext);

            // 1. Write secrets first atomically
            WriteBytesAtomically(CredentialsFilePath, encrypted);

            // 2. Update and write metadata atomically
            metadata.AccessTokenExpiresAtUtc = expiresAtUtc;
            metadata.EarliestRefreshAtUtc = earliestRefreshAtUtc;
            metadata.ConnectionState = "connected";
            metadata.UpdatedAtUtc = DateTime.UtcNow;
            SaveInstallationMetadata(metadata);
        }

        public void Disconnect(bool preserveRegistration = true)
        {
            if (File.Exists(CredentialsFilePath))
            {
                try
                {
                    File.Delete(CredentialsFilePath);
                }
                catch (IOException)
                {
                    // Fall back to overwriting with empty file if locked briefly
                    WriteBytesAtomically(CredentialsFilePath, new byte[0]);
                }
            }

            var metadata = GetInstallationMetadata();
            if (metadata != null)
            {
                metadata.ConnectionState = "disconnected";
                metadata.AccessTokenExpiresAtUtc = null;
                metadata.EarliestRefreshAtUtc = null;

                if (!preserveRegistration)
                {
                    metadata.IssuedClientId = null;
                }

                metadata.UpdatedAtUtc = DateTime.UtcNow;
                SaveInstallationMetadata(metadata);
            }
        }

        public static void WriteBytesAtomically(string targetPath, byte[] data)
        {
            if (string.IsNullOrWhiteSpace(targetPath))
            {
                throw new ArgumentNullException(nameof(targetPath));
            }
            data = data ?? new byte[0];

            string directory = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrWhiteSpace(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string tmpPath = targetPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var fs = new FileStream(tmpPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
                {
                    fs.Write(data, 0, data.Length);
                    fs.Flush(true);
                }

                if (File.Exists(targetPath))
                {
                    try
                    {
                        File.Replace(tmpPath, targetPath, null);
                    }
                    catch (Exception)
                    {
                        // Fallback on platforms/filesystems where File.Replace fails
                        File.Delete(targetPath);
                        File.Move(tmpPath, targetPath);
                    }
                }
                else
                {
                    File.Move(tmpPath, targetPath);
                }
            }
            finally
            {
                if (File.Exists(tmpPath))
                {
                    try { File.Delete(tmpPath); } catch { }
                }
            }
        }

        public static void WriteStringAtomically(string targetPath, string text)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text ?? string.Empty);
            WriteBytesAtomically(targetPath, bytes);
        }

        private sealed class LockScope : IDisposable
        {
            private readonly SemaphoreSlim _semaphore;
            private readonly FileStream _crossProcessLock;
            private bool _disposed;

            public LockScope(SemaphoreSlim semaphore, FileStream crossProcessLock)
            {
                _semaphore = semaphore;
                _crossProcessLock = crossProcessLock;
            }

            public void Dispose()
            {
                if (_disposed) return;
                _disposed = true;

                try
                {
                    _crossProcessLock?.Dispose();
                }
                finally
                {
                    _semaphore?.Release();
                }
            }
        }
    }
}
