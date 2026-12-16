using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace GameKit.Core
{
    /// <summary>
    /// Two-generation durable save slot with SHA-256 verification and atomic rotation.
    /// </summary>
    public sealed class SaveSlot
    {
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        private readonly string _pathPrefix;
        public string PathPrefix { get { return _pathPrefix; } }
        public int Revision { get; private set; }
        public int Latest { get; private set; }
        public bool Recovered { get; private set; }

        public SaveSlot(string slotPathPrefix)
        {
            _pathPrefix = slotPathPrefix;
            Latest = -1;
        }

        private bool TryRead(string file, out int revision, out string body)
        {
            revision = 0;
            body = null;
            if (!File.Exists(file)) return false;
            try
            {
                string raw = File.ReadAllText(file, Utf8NoBom);
                int nl = raw.IndexOf('\n');
                if (nl < 0) return false;
                string headerLine = raw.Substring(0, nl).TrimEnd('\r');
                string rest = raw.Substring(nl + 1);
                string[] parts = headerLine.Split(' ');
                if (parts.Length != 2) return false;
                if (!int.TryParse(parts[0], out revision)) return false;
                if (!string.Equals(Sha256Hex(parts[0] + "\n" + rest), parts[1], StringComparison.OrdinalIgnoreCase))
                    return false;
                body = rest;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public string LoadText()
        {
            Revision = 0;
            Latest = -1;
            Recovered = false;
            string text = "";
            for (int i = 0; i < 2; i++)
            {
                string file = _pathPrefix + i;
                int rev;
                string body;
                if (!TryRead(file, out rev, out body))
                {
                    if (File.Exists(file)) Recovered = true;
                }
                else if (rev > Revision)
                {
                    Revision = rev;
                    Latest = i;
                    text = body;
                }
            }
            return text;
        }

        public bool SaveText(string body)
        {
            if (Latest < 0) LoadText();
            if (string.IsNullOrEmpty(body)) return false;

            int target = Latest == 0 ? 1 : 0;
            string file = _pathPrefix + target;
            string temp = file + ".tmp";
            string number = (Revision + 1).ToString();
            string payload = number + " " + Sha256Hex(number + "\n" + body) + "\n" + body;

            try
            {
                File.WriteAllText(temp, payload, Utf8NoBom);
                int verifyRev;
                string verifyBody;
                if (!TryRead(temp, out verifyRev, out verifyBody) || verifyBody != body)
                    return false;

                if (File.Exists(file))
                    File.Replace(temp, file, null);
                else
                    File.Move(temp, file);

                Revision += 1;
                Latest = target;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static string Sha256Hex(string input)
        {
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Utf8NoBom.GetBytes(input));
                var sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                    sb.Append(hash[i].ToString("x2"));
                return sb.ToString();
            }
        }
    }
}
