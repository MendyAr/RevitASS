using System;
using System.Security.Cryptography;
using System.Text;

namespace Structor.Core.Security
{
    public static class TokenProtector
    {
        private const string Prefix = "enc:";

        public static string Protect(string value)
        {
            if (string.IsNullOrEmpty(value))
                return value;

            if (value.StartsWith(Prefix, StringComparison.Ordinal))
                return value;

            var bytes = Encoding.UTF8.GetBytes(value);
            var protectedBytes = ProtectedData.Protect(bytes, null, DataProtectionScope.CurrentUser);
            return Prefix + Convert.ToBase64String(protectedBytes);
        }

        public static string Unprotect(string value)
        {
            if (string.IsNullOrEmpty(value))
                return value;

            if (!value.StartsWith(Prefix, StringComparison.Ordinal))
                return value;

            try
            {
                var base64 = value.Substring(Prefix.Length);
                var protectedBytes = Convert.FromBase64String(base64);
                var bytes = ProtectedData.Unprotect(protectedBytes, null, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(bytes);
            }
            catch
            {
                return "";
            }
        }
    }
}
