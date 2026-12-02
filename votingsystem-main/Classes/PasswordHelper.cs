using System;
using System.Security.Cryptography;

namespace STIVotingSystem.Classes
{
    public static class PasswordHelper
    {
        private const int DefaultIterations = 20000;
        private const int SaltSize = 16;
        private const int HashSize = 32;

        public static string HashPassword(string password)
        {
            if (password == null) password = String.Empty;

            byte[] salt = new byte[SaltSize];
            using (RandomNumberGenerator rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(salt);
            }

            byte[] hash;
            using (Rfc2898DeriveBytes pbkdf2 = new Rfc2898DeriveBytes(password, salt, DefaultIterations, HashAlgorithmName.SHA256))
            {
                hash = pbkdf2.GetBytes(HashSize);
            }

            return String.Format(
                "{0}${1}${2}",
                DefaultIterations,
                Convert.ToBase64String(salt),
                Convert.ToBase64String(hash));
        }

        public static bool VerifyPassword(string password, string storedHash)
        {
            if (String.IsNullOrEmpty(password) || String.IsNullOrEmpty(storedHash))
            {
                return false;
            }

            string[] parts = storedHash.Split('$');
            if (parts == null)
            {
                return false;
            }

            int iterations;
            string saltPart;
            string hashPart;

            if (parts.Length == 3)
            {
                if (!Int32.TryParse(parts[0], out iterations) || iterations < 1)
                {
                    return false;
                }
                saltPart = parts[1];
                hashPart = parts[2];
            }
            else if (parts.Length == 4 && String.Equals(parts[0], "PBKDF2", StringComparison.OrdinalIgnoreCase))
            {
                if (!Int32.TryParse(parts[1], out iterations) || iterations < 1)
                {
                    return false;
                }
                saltPart = parts[2];
                hashPart = parts[3];
            }
            else
            {
                return false;
            }

            byte[] salt;
            byte[] expected;
            try
            {
                salt = Convert.FromBase64String(saltPart);
                expected = Convert.FromBase64String(hashPart);
            }
            catch (FormatException)
            {
                return false;
            }

            byte[] actual;
            using (Rfc2898DeriveBytes pbkdf2 = new Rfc2898DeriveBytes(password, salt, iterations, HashAlgorithmName.SHA256))
            {
                actual = pbkdf2.GetBytes(expected.Length);
            }

            return ConstantTimeEquals(expected, actual);
        }

        private static bool ConstantTimeEquals(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length)
            {
                return false;
            }

            int diff = 0;
            for (int i = 0; i < a.Length; i++)
            {
                diff |= a[i] ^ b[i];
            }
            return diff == 0;
        }

    }
}
