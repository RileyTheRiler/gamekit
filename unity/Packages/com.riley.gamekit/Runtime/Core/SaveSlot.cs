using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace GameKit.Core
{
    /// <summary>What a game's own check makes of a save whose checksum is right.</summary>
    public enum SaveCheck
    {
        Ok,
        Broken,
        /// <summary>Written by a newer version of the game.</summary>
        TooNew
    }

    /// <summary>What the last load found.</summary>
    public enum SaveStatus
    {
        /// <summary>Nothing has been saved here.</summary>
        Empty,
        Good,
        /// <summary>A save loaded, but a file is missing, damaged or locked, so it may not be the newest one.</summary>
        Recovered,
        /// <summary>There are files, but none can be read.</summary>
        Unreadable,
        /// <summary>The newest save is from a newer version of the game.</summary>
        TooNew
    }

    public enum SaveResult
    {
        Saved,
        /// <summary>Refused: a file is locked, or no file here can be read.</summary>
        Unreadable,
        /// <summary>Refused: the newest save is from a newer version of the game.</summary>
        TooNew,
        /// <summary>Refused: there is a newer save than the one this object loaded or wrote.</summary>
        ChangedOnDisk,
        /// <summary>The text was empty or the file could not be written.</summary>
        Failed
    }

    /// <summary>
    /// Two-generation durable save slot with SHA-256 verification and atomic rotation. Loading says what it
    /// found (Status); saving refuses to replace files it can't account for unless told to overwrite.
    /// </summary>
    public sealed class SaveSlot
    {
        private enum FileState { Missing, Locked, Broken, TooNew, Good }

        private sealed class SlotFile
        {
            public FileState State;
            public int Revision;
            public string Body;
        }

        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        private readonly string _pathPrefix;
        private bool _known;

        public string PathPrefix { get { return _pathPrefix; } }
        public int Revision { get; private set; }
        public int Latest { get; private set; }
        public SaveStatus Status { get; private set; }
        /// <summary>True when the last load met files it could not use.</summary>
        public bool Recovered { get { return Status == SaveStatus.Recovered || Status == SaveStatus.Unreadable; } }

        /// <summary>
        /// Optional check of what a save says, such as StoryRunner.CheckSave. Without it, any text with the
        /// right checksum counts as good.
        /// </summary>
        public Func<string, SaveCheck> Check;

        public SaveSlot(string slotPathPrefix)
        {
            _pathPrefix = slotPathPrefix;
            Latest = -1;
        }

        private SlotFile Read(string file)
        {
            var result = new SlotFile { State = FileState.Missing };
            if (!File.Exists(file)) return result;
            string raw;
            try
            {
                raw = File.ReadAllText(file, Utf8NoBom);
            }
            catch (FileNotFoundException)
            {
                return result;
            }
            catch (Exception)
            {
                result.State = FileState.Locked;
                return result;
            }

            result.State = FileState.Broken;
            int nl = raw.IndexOf('\n');
            if (nl < 0) return result;
            string[] parts = raw.Substring(0, nl).TrimEnd('\r').Split(' ');
            string body = raw.Substring(nl + 1);
            int revision;
            if (parts.Length != 2 || !int.TryParse(parts[0], out revision) || revision < 1) return result;
            if (!string.Equals(Sha256Hex(parts[0] + "\n" + body), parts[1], StringComparison.OrdinalIgnoreCase))
                return result;

            var check = Check == null ? SaveCheck.Ok : Check(body);
            result.Revision = revision;
            result.Body = body;
            if (check == SaveCheck.Ok) result.State = FileState.Good;
            else if (check == SaveCheck.TooNew) result.State = FileState.TooNew;
            return result;
        }

        private SlotFile[] ReadBoth()
        {
            return new[] { Read(_pathPrefix + 0), Read(_pathPrefix + 1) };
        }

        /// <summary>The file with the newest save that this or a newer game can use, or -1.</summary>
        private static int Newest(SlotFile[] files)
        {
            int newest = -1;
            for (int i = 0; i < files.Length; i++)
            {
                if (files[i].State != FileState.Good && files[i].State != FileState.TooNew) continue;
                if (newest < 0 || files[i].Revision > files[newest].Revision) newest = i;
            }
            return newest;
        }

        private static SaveStatus StatusOf(SlotFile[] files, int newest)
        {
            if (newest < 0)
                return files[0].State == FileState.Missing && files[1].State == FileState.Missing
                    ? SaveStatus.Empty : SaveStatus.Unreadable;
            if (files[newest].State == FileState.TooNew) return SaveStatus.TooNew;
            var other = files[1 - newest].State;
            // The first save has no second file yet; after that, a missing file is a lost one.
            bool lost = other == FileState.Locked || other == FileState.Broken
                || (other == FileState.Missing && files[newest].Revision > 1);
            return lost ? SaveStatus.Recovered : SaveStatus.Good;
        }

        /// <summary>The newest usable save, or "" when there is none. Status says why.</summary>
        public string LoadText()
        {
            var files = ReadBoth();
            int newest = Newest(files);
            Status = StatusOf(files, newest);
            _known = true;
            if (Status == SaveStatus.Good || Status == SaveStatus.Recovered)
            {
                Revision = files[newest].Revision;
                Latest = newest;
                return files[newest].Body;
            }
            Revision = 0;
            Latest = -1;
            return "";
        }

        public bool SaveText(string body)
        {
            return Save(body) == SaveResult.Saved;
        }

        /// <summary>
        /// Writes a new save over the older file. Pass overwrite only once the player has agreed to replace
        /// what the refusal named. A locked file is refused either way, because it may hold the newest save.
        /// </summary>
        public SaveResult Save(string body, bool overwrite = false)
        {
            if (string.IsNullOrEmpty(body)) return SaveResult.Failed;

            var files = ReadBoth();
            if (files[0].State == FileState.Locked || files[1].State == FileState.Locked) return SaveResult.Unreadable;
            int newest = Newest(files);
            int revision = newest < 0 ? 0 : files[newest].Revision;
            if (!overwrite)
            {
                var status = StatusOf(files, newest);
                if (status == SaveStatus.Unreadable) return SaveResult.Unreadable;
                if (status == SaveStatus.TooNew) return SaveResult.TooNew;
                if (_known && revision > Revision) return SaveResult.ChangedOnDisk;
            }

            int target = newest == 0 ? 1 : 0;
            string file = _pathPrefix + target;
            string temp = file + ".tmp";
            string number = (revision + 1).ToString();
            string payload = number + " " + Sha256Hex(number + "\n" + body) + "\n" + body;

            try
            {
                File.WriteAllText(temp, payload, Utf8NoBom);
                if (File.ReadAllText(temp, Utf8NoBom) != payload) return SaveResult.Failed;

                if (File.Exists(file))
                    File.Replace(temp, file, null);
                else
                    File.Move(temp, file);
            }
            catch (Exception)
            {
                return SaveResult.Failed;
            }
            Revision = revision + 1;
            Latest = target;
            _known = true;
            return SaveResult.Saved;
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
