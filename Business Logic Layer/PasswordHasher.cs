using System.Security.Cryptography;

namespace Recruit_Pro.Business_Logic_Layer
{
    public class PasswordHasher
    {
        private const string Prefix = "PBKDF2";
        private const int Iterations = 600000;

        // format: PBKDF2$iterations$salt$hash
        public static string Hash(string password)
        {
            byte[] salt = RandomNumberGenerator.GetBytes(16);
            byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, 32);
            return Prefix + "$" + Iterations + "$" + Convert.ToBase64String(salt) + "$" + Convert.ToBase64String(hash);
        }

        public static bool IsHashed(string stored)
        {
            return stored != null && stored.StartsWith(Prefix + "$");
        }

        public static bool Verify(string password, string stored)
        {
            if (!IsHashed(stored))
            {
                return false;
            }
            string[] parts = stored.Split('$');
            if (parts.Length != 4)
            {
                return false;
            }
            int iterations;
            if (!int.TryParse(parts[1], out iterations) || iterations is < 100000 or > Iterations)
            {
                return false;
            }
            Span<byte> salt = stackalloc byte[16];
            Span<byte> expected = stackalloc byte[32];
            if (!Convert.TryFromBase64String(parts[2], salt, out var saltLength) || saltLength != salt.Length ||
                !Convert.TryFromBase64String(parts[3], expected, out var hashLength) || hashLength != expected.Length)
                return false;

            byte[] actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
    }
}
