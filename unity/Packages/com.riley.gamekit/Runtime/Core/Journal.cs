using System.Collections.Generic;

namespace GameKit.Core
{
    /// <summary>
    /// Campaign journal. Stable section and entry keys keep player annotations separate from updated text.
    /// </summary>
    public sealed class Journal
    {
        public Dictionary<string, object> Sections { get; private set; }
        public Dictionary<string, object> Notes { get; private set; }

        public Journal()
        {
            Sections = new Dictionary<string, object>();
            Notes = new Dictionary<string, object>();
        }

        public void Put(string section, string key, string title, string body)
        {
            var entries = GetOrAddSection(Sections, section);
            entries[key] = new Dictionary<string, object>
            {
                { "title", title },
                { "body", body }
            };
        }

        public void Annotate(string section, string key, string text)
        {
            var entries = GetOrAddSection(Notes, section);
            if (string.IsNullOrEmpty(text))
                entries.Remove(key);
            else
                entries[key] = text;
        }

        public string Annotation(string section, string key)
        {
            object secObj;
            if (!Notes.TryGetValue(section, out secObj)) return "";
            var entries = secObj as Dictionary<string, object>;
            if (entries == null) return "";
            object noteObj;
            if (entries.TryGetValue(key, out noteObj))
            {
                var s = noteObj as string;
                if (s != null) return s;
            }
            return "";
        }

        public Dictionary<string, object> Snapshot()
        {
            return (Dictionary<string, object>)StoryJson.DeepCopy(new Dictionary<string, object>
            {
                { "sections", Sections },
                { "notes", Notes }
            });
        }

        public void Restore(Dictionary<string, object> data)
        {
            if (data == null)
            {
                Sections = new Dictionary<string, object>();
                Notes = new Dictionary<string, object>();
                return;
            }
            object secObj;
            var s = data.TryGetValue("sections", out secObj) ? secObj as Dictionary<string, object> : null;
            Sections = s != null ? (Dictionary<string, object>)StoryJson.DeepCopy(s) : new Dictionary<string, object>();

            object noteObj;
            var n = data.TryGetValue("notes", out noteObj) ? noteObj as Dictionary<string, object> : null;
            Notes = n != null ? (Dictionary<string, object>)StoryJson.DeepCopy(n) : new Dictionary<string, object>();
        }

        private static Dictionary<string, object> GetOrAddSection(Dictionary<string, object> root, string section)
        {
            object existing;
            if (root.TryGetValue(section, out existing))
            {
                var dict = existing as Dictionary<string, object>;
                if (dict != null) return dict;
            }
            var created = new Dictionary<string, object>();
            root[section] = created;
            return created;
        }
    }
}
