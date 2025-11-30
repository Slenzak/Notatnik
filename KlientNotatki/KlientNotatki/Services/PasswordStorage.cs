using System;
using System.Collections.Generic;

namespace KlientNotatki.Services
{
    internal static class PasswordStorage
    {
        private static Dictionary<string, string> _notePasswords = new Dictionary<string, string>();

        public static void StorePassword(string noteFilename, string password)
        {
            if (!string.IsNullOrWhiteSpace(noteFilename) && !string.IsNullOrWhiteSpace(password))
            {
                _notePasswords[noteFilename] = password;
            }
        }

        public static string? GetPassword(string noteFilename)
        {
            if (string.IsNullOrWhiteSpace(noteFilename))
                return null;

            return _notePasswords.TryGetValue(noteFilename, out string? password) ? password : null;
        }

        public static void ClearPassword(string noteFilename)
        {
            if (!string.IsNullOrWhiteSpace(noteFilename))
            {
                _notePasswords.Remove(noteFilename);
            }
        }

        public static void ClearAll()
        {
            _notePasswords.Clear();
        }
    }
}

