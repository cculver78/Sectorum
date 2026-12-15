using System;
using System.Collections.Generic;
using System.Data;
using System.Security.Cryptography;
using System.Text;
using Sectorum.Database;
using Sectorum.Models;

namespace Sectorum.Services
{
    public static class PasswordResetService
    {
        public static string GenerateResetToken(SectorumUser user, string purpose)
        {
            if (user == null || String.IsNullOrWhiteSpace(purpose) || purpose.Length > 50)
            {
                return null;
            }

            string rawSecret = CreateRandomToken();
            string hashedToken = PasswordHasher.Hash(rawSecret);
            DatabaseHelper database = new DatabaseHelper();
            object tokenId = database.ExecuteScalar(@"
INSERT INTO PasswordResetToken (UserID, TokenHash, Purpose, ExpiresAt)
OUTPUT INSERTED.TokenID
VALUES (@UserID, @TokenHash, @Purpose, @ExpiresAt);", new Dictionary<string, object>
            {
                { "@UserID", user.userID },
                { "@TokenHash", hashedToken },
                { "@Purpose", purpose },
                { "@ExpiresAt", DateTime.UtcNow.AddMinutes(30) }
            });

            return tokenId == null || tokenId == DBNull.Value
                ? null
                : Convert.ToInt64(tokenId) + "." + rawSecret;
        }

        public static SectorumUser GetUserForResetToken(string rawToken, string purpose)
        {
            long tokenId;
            string secret;
            if (!TryParseToken(rawToken, out tokenId, out secret) || String.IsNullOrWhiteSpace(purpose))
            {
                return null;
            }

            DatabaseHelper database = new DatabaseHelper();
            DataTable token = database.ExecuteSQL(@"
SELECT UserID, TokenHash, ExpiresAt, ConsumedAt
FROM PasswordResetToken
WHERE TokenID = @TokenID AND Purpose = @Purpose;", TokenParameters(tokenId, purpose));

            long userId = GetValidTokenUserId(token, secret);
            return userId == 0 ? null : new SecurityManager().GetUserByID(userId);
        }

        public static SectorumUser ConsumeResetTokenAndSetPassword(string rawToken, string purpose, string passwordHash)
        {
            long tokenId;
            string secret;
            if (!TryParseToken(rawToken, out tokenId, out secret)
                || String.IsNullOrWhiteSpace(purpose)
                || !PasswordHasher.IsModernHash(passwordHash))
            {
                return null;
            }

            DatabaseHelper database = new DatabaseHelper();
            long userId = 0;
            database.ExecuteTransaction((connection, transaction) =>
            {
                DataTable token = database.ExecuteSQL(connection, transaction, @"
SELECT UserID, TokenHash, ExpiresAt, ConsumedAt
FROM PasswordResetToken WITH (UPDLOCK, ROWLOCK, HOLDLOCK)
WHERE TokenID = @TokenID AND Purpose = @Purpose;", TokenParameters(tokenId, purpose));

                long tokenUserId = GetValidTokenUserId(token, secret);
                if (tokenUserId == 0)
                {
                    return;
                }

                int consumed = database.ExecuteNonQuery(connection, transaction, @"
UPDATE PasswordResetToken
SET ConsumedAt = SYSUTCDATETIME()
WHERE TokenID = @TokenID AND Purpose = @Purpose
    AND ConsumedAt IS NULL AND ExpiresAt > SYSUTCDATETIME();", TokenParameters(tokenId, purpose));
                if (consumed != 1)
                {
                    return;
                }

                int updated = database.ExecuteNonQuery(connection, transaction, @"
UPDATE SectorumUser
SET Password = @Password, SessionGUID = '', UpdatedDate = GETDATE()
WHERE UserID = @UserID;", new Dictionary<string, object>
                {
                    { "@Password", passwordHash },
                    { "@UserID", tokenUserId }
                });
                if (updated != 1)
                {
                    throw new InvalidOperationException("The password-reset user could not be updated.");
                }

                userId = tokenUserId;
            });

            return userId == 0 ? null : new SecurityManager().GetUserByID(userId);
        }

        private static string CreateRandomToken()
        {
            byte[] bytes = new byte[32];
            using (RandomNumberGenerator random = RandomNumberGenerator.Create())
            {
                random.GetBytes(bytes);
            }

            StringBuilder token = new StringBuilder(bytes.Length * 2);
            foreach (byte value in bytes)
            {
                token.Append(value.ToString("x2"));
            }
            return token.ToString();
        }

        private static bool TryParseToken(string rawToken, out long tokenId, out string secret)
        {
            tokenId = 0;
            secret = null;
            if (String.IsNullOrWhiteSpace(rawToken))
            {
                return false;
            }

            string[] parts = rawToken.Split('.');
            if (parts.Length != 2 || !Int64.TryParse(parts[0], out tokenId) || parts[1].Length != 64)
            {
                return false;
            }

            secret = parts[1];
            return true;
        }

        private static Dictionary<string, object> TokenParameters(long tokenId, string purpose)
        {
            return new Dictionary<string, object>
            {
                { "@TokenID", tokenId },
                { "@Purpose", purpose }
            };
        }

        private static long GetValidTokenUserId(DataTable token, string secret)
        {
            if (token == null || token.Rows.Count != 1)
            {
                return 0;
            }

            DataRow row = token.Rows[0];
            if (row["ConsumedAt"] != DBNull.Value
                || Convert.ToDateTime(row["ExpiresAt"]) <= DateTime.UtcNow
                || !PasswordHasher.Verify(secret, Convert.ToString(row["TokenHash"])))
            {
                return 0;
            }

            return Convert.ToInt64(row["UserID"]);
        }
    }
}
