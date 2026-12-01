using System;
using System.Text;
using System.Security.Cryptography;

namespace Rock.Data.Database.PostgreSql
{
    internal static class PostgreSqlIdentifierNormalizer
    {
        internal static string NormalizeGeneratedName(string name)
        {
            if (string.IsNullOrEmpty(name) || name.IndexOf('\0') >= 0)
                throw new ArgumentException("Invalid identifier.", nameof(name));
            var encoding = new UTF8Encoding(false, true);
            var bytes = encoding.GetBytes(name);
            if (bytes.Length <= 63) return name;
            string suffix;
            using (var sha = SHA256.Create())
                suffix = "_" + BitConverter.ToString(sha.ComputeHash(bytes), 0, 8).Replace("-", "").ToLowerInvariant();
            int length = name.Length;
            while (length > 0)
            {
                if (char.IsHighSurrogate(name[length - 1])) { length--; continue; }
                if (encoding.GetByteCount(name.Substring(0, length)) + suffix.Length <= 63) break;
                length--;
            }
            return name.Substring(0, length) + suffix;
        }
    }
}
