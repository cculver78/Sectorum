using System;
using System.Security.Cryptography;
using System.Text;

namespace Sectorum.Services
{
    /// <summary>Server-side PBKDF2 password storage with legacy SHA-1 migration.</summary>
    public static class PasswordHasher
    {
        private const int Iterations = 120000;
        private const int SaltBytes = 16;
        private const int HashBytes = 32;
        private const int MaximumIterations = 1000000;
        private const string PrefixSha1 = "pbkdf2-sha1$";
        private const string PrefixSha256 = "pbkdf2-sha256$";

        public static bool IsModernHash(string value)
        {
            return !String.IsNullOrWhiteSpace(value) && value.StartsWith(PrefixSha256, StringComparison.Ordinal);
        }

        public static string Hash(string password)
        {
            byte[] salt = new byte[SaltBytes];
            using (RandomNumberGenerator rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(salt);
            }

            using (Rfc2898DeriveBytes derive = new Rfc2898DeriveBytes(password ?? "", salt, Iterations, HashAlgorithmName.SHA256))
            {
                return PrefixSha256 + Iterations + "$" + Convert.ToBase64String(salt) + "$" + Convert.ToBase64String(derive.GetBytes(HashBytes));
            }
        }

        public static bool Verify(string password, string storedHash)
        {
            if (String.IsNullOrWhiteSpace(storedHash))
            {
                return false;
            }

            bool isSha1 = storedHash.StartsWith(PrefixSha1, StringComparison.Ordinal);
            bool isSha256 = storedHash.StartsWith(PrefixSha256, StringComparison.Ordinal);

            if (!isSha1 && !isSha256)
            {
                return false;
            }

            string[] parts = storedHash.Split('$');
            int iterations;
            if (parts.Length != 4
                || !Int32.TryParse(parts[1], out iterations)
                || iterations < 100000
                || iterations > MaximumIterations)
            {
                return false;
            }

            try
            {
                byte[] salt = Convert.FromBase64String(parts[2]);
                byte[] expected = Convert.FromBase64String(parts[3]);
                if (salt.Length < SaltBytes || expected.Length == 0 || expected.Length > 64)
                {
                    return false;
                }

                HashAlgorithmName algorithm = isSha256 ? HashAlgorithmName.SHA256 : HashAlgorithmName.SHA1;

                using (Rfc2898DeriveBytes derive = new Rfc2898DeriveBytes(password ?? "", salt, iterations, algorithm))
                {
                    return FixedTimeEquals(expected, derive.GetBytes(expected.Length));
                }
            }
            catch (Exception ex) when (ex is FormatException || ex is CryptographicException || ex is ArgumentException)
            {
                return false;
            }
        }

        public static bool VerifyLegacySha1(string password, string seed, string storedHash)
        {
            using (SHA1 sha = SHA1.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes((password ?? "") + (seed ?? "")));
                StringBuilder result = new StringBuilder(bytes.Length * 2);
                foreach (byte value in bytes) result.Append(value.ToString("x2"));
                return FixedTimeEquals(Encoding.ASCII.GetBytes(result.ToString()), Encoding.ASCII.GetBytes(storedHash ?? ""));
            }
        }

        private static bool FixedTimeEquals(byte[] left, byte[] right)
        {
            if (left == null || right == null || left.Length != right.Length) return false;
            int difference = 0;
            for (int i = 0; i < left.Length; i++) difference |= left[i] ^ right[i];
            return difference == 0;
        }
    }
}
