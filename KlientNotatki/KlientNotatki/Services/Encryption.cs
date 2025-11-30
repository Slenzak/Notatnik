using System;
using System.Text;

namespace KlientNotatki.Services
{
    internal static class Encryption
    {
        public static string Encrypt(string plainText, string password)
        {
            if (string.IsNullOrEmpty(plainText)) return plainText;
            if (string.IsNullOrEmpty(password)) return plainText;
            byte[] key = GenerateKey(password);
            byte[] data = Encoding.UTF8.GetBytes(plainText);
            byte[] encrypted = new byte[data.Length];

            for (int i = 0; i < data.Length; i++)
            {
                encrypted[i] = (byte)(data[i] ^ key[i % key.Length]);
            }
            return Convert.ToBase64String(encrypted);
        }

        public static string Decrypt(string encryptedText, string password)
        {
            if (string.IsNullOrEmpty(encryptedText)) return encryptedText;
            if (string.IsNullOrEmpty(password)) return encryptedText;

            try
            {
                byte[] encrypted = Convert.FromBase64String(encryptedText);
                byte[] key = GenerateKey(password);
                byte[] decrypted = new byte[encrypted.Length];
                for (int i = 0; i < encrypted.Length; i++)
                {
                    decrypted[i] = (byte)(encrypted[i] ^ key[i % key.Length]);
                }

                return Encoding.UTF8.GetString(decrypted);
            }
            catch
            {
                return encryptedText;
            }
        }

        private static byte[] GenerateKey(string password)
        {
            byte[] passwordBytes = Encoding.UTF8.GetBytes(password);
            byte[] key = new byte[256];

            for (int i = 0; i < key.Length; i++)
            {
                int passwordIndex = i % passwordBytes.Length;
                int hashValue = (passwordBytes[passwordIndex] + i) % 256;
                key[i] = (byte)hashValue;
            }

            return key;
        }
    }
}

