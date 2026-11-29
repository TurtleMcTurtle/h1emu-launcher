using System;
using System.Security.Cryptography;
using System.Text;

namespace H1Emu_Launcher.Classes
{
    // The server identifies a player by the session ID the game sends it. Each install gets its own
    // random key, created on first use and saved in the user's settings, and only its hash is sent.
    static class SessionKey
    {
        private const string ALLOWED_CHARS = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";

        public static string GetSessionId()
        {
            // The setting keeps its original name so that keys from the full launcher carry over
            if (string.IsNullOrEmpty(Properties.Settings.Default.sessionIdKey))
            {
                Properties.Settings.Default.sessionIdKey = RandomNumberGenerator.GetString(ALLOWED_CHARS, 64);
                Properties.Settings.Default.Save();
            }

            byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(Properties.Settings.Default.sessionIdKey));
            return Convert.ToHexString(hash).ToLowerInvariant();
        }
    }
}
