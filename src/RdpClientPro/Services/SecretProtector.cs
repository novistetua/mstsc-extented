using System;
using System.Security.Cryptography;
using System.Text;

namespace RdpClientPro.Services
{
    /// <summary>
    /// Шифрование секретов (паролей) через Windows DPAPI, привязанное к текущему
    /// пользователю Windows. Это тот же механизм, которым Windows защищает пароли
    /// в Credential Manager — расшифровать такие данные может только тот же
    /// пользователь на той же машине.
    /// </summary>
    public static class SecretProtector
    {
        private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("RdpClientPro.v1.AddressBook");

        public static string Protect(string plainText)
        {
            if (string.IsNullOrEmpty(plainText)) return string.Empty;
            var plainBytes = Encoding.UTF8.GetBytes(plainText);
            var cipherBytes = ProtectedData.Protect(plainBytes, Entropy, DataProtectionScope.CurrentUser);
            return Convert.ToBase64String(cipherBytes);
        }

        public static string Unprotect(string protectedBase64)
        {
            if (string.IsNullOrEmpty(protectedBase64)) return string.Empty;
            try
            {
                var cipherBytes = Convert.FromBase64String(protectedBase64);
                var plainBytes = ProtectedData.Unprotect(cipherBytes, Entropy, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(plainBytes);
            }
            catch (Exception)
            {
                // Данные созданы другим пользователем/машиной либо повреждены.
                return string.Empty;
            }
        }
    }
}
