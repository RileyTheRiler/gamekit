using System;
using System.Collections.Generic;
using GameKit.Core;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace GameKit.Unity
{
    /// <summary>
    /// Pause, manual rotating SaveSlots, and Journal overlay matching GameKit's ui/pause_menu.gd + journal_view.gd.
    /// Esc toggles pause and restores the previous Time.timeScale on close.
    /// </summary>
    public sealed class PauseMenu : MonoBehaviour
    {
        public bool CanPause = true;
        public int SlotCount = 5;
        public Func<int, string> DescribeSlot;
        public Func<Journal> JournalProvider;

        public event Action<int> SaveRequested;
        public event Action<int> LoadRequested;
        public event Action JournalClosed;

        public bool IsOpen { get; private set; }
        public string Page { get; private set; }
        public string StatusMessage { get; set; }

        private float _previousTimeScale = 1f;
        private string _selectedSection = "My Notes";
        private string _selectedEntryKey = "general";
        private Vector2 _scroll;
        private GUIStyle _panelStyle;
        private GUIStyle _headerStyle;
        private GUIStyle _bodyStyle;
        private Texture2D _bgTex;

        private void Awake()
        {
            Page = "home";
            StatusMessage = "";
        }

        public void Open(string initialPage = "home")
        {
            if (!IsOpen)
            {
                _previousTimeScale = Time.timeScale;
                Time.timeScale = 0f;
                IsOpen = true;
            }
            Page = initialPage;
            StatusMessage = "";
        }

        public void Close()
        {
            if (!IsOpen) return;
            bool wasJournal = Page == "journal";
            IsOpen = false;
            Page = "home";
            Time.timeScale = _previousTimeScale;
            if (wasJournal && JournalClosed != null)
                JournalClosed();
        }

        public void Home(string message = "")
        {
            bool wasJournal = Page == "journal";
            Page = "home";
            StatusMessage = message ?? "";
            if (wasJournal && JournalClosed != null)
                JournalClosed();
        }

        private void Update()
        {
            if (!CanPause) return;
            if (WasEscapePressed())
            {
                if (!IsOpen) Open("home");
                else if (Page != "home") Home();
                else Close();
            }
        }

        private static bool WasEscapePressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Escape);
#endif
        }

        private void EnsureStyles()
        {
            if (_bgTex == null)
            {
                _bgTex = new Texture2D(1, 1);
                _bgTex.SetPixel(0, 0, new Color(0.05f, 0.06f, 0.09f, 0.94f));
                _bgTex.Apply();
            }
            if (_panelStyle == null)
            {
                _panelStyle = new GUIStyle(GUI.skin.box);
                _panelStyle.normal.background = _bgTex;
                _panelStyle.padding = new RectOffset(20, 20, 16, 16);
            }
            if (_headerStyle == null)
            {
                _headerStyle = new GUIStyle(GUI.skin.label);
                _headerStyle.fontSize = 20;
                _headerStyle.fontStyle = FontStyle.Bold;
                _headerStyle.normal.textColor = new Color(1f, 0.88f, 0.66f, 1f);
            }
            if (_bodyStyle == null)
            {
                _bodyStyle = new GUIStyle(GUI.skin.label);
                _bodyStyle.fontSize = 14;
                _bodyStyle.wordWrap = true;
                _bodyStyle.normal.textColor = new Color(0.92f, 0.94f, 0.96f, 1f);
            }
        }

        private void OnGUI()
        {
            if (!IsOpen) return;
            EnsureStyles();

            float w = Mathf.Min(680f, Screen.width - 60f);
            float h = Mathf.Min(460f, Screen.height - 60f);
            var area = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);

            GUILayout.BeginArea(area, _panelStyle);
            if (Page == "home") DrawHome();
            else if (Page == "save") DrawSlots(true);
            else if (Page == "load") DrawSlots(false);
            else if (Page == "journal") DrawJournal();
            GUILayout.EndArea();
        }

        private void DrawHome()
        {
            GUILayout.Label("Paused", _headerStyle);
            if (!string.IsNullOrEmpty(StatusMessage))
                GUILayout.Label(StatusMessage, _bodyStyle);
            GUILayout.Space(10f);

            if (GUILayout.Button("Resume (Esc)", GUILayout.Height(34f))) Close();
            if (GUILayout.Button("Save Game", GUILayout.Height(34f))) { StatusMessage = ""; Page = "save"; }
            if (GUILayout.Button("Load Game", GUILayout.Height(34f))) { StatusMessage = ""; Page = "load"; }
            if (JournalProvider != null && GUILayout.Button("Journal", GUILayout.Height(34f))) { StatusMessage = ""; Page = "journal"; }
        }

        private void DrawSlots(bool saving)
        {
            GUILayout.Label(saving ? "Save Slot" : "Load Slot", _headerStyle);
            if (!string.IsNullOrEmpty(StatusMessage))
                GUILayout.Label(StatusMessage, _bodyStyle);
            GUILayout.Space(8f);

            int start = saving ? 1 : 0;
            for (int i = start; i <= SlotCount; i++)
            {
                string desc = DescribeSlot != null ? DescribeSlot(i) : "";
                string label = (i == 0 ? "Autosave" : ("Slot " + i)) + (string.IsNullOrEmpty(desc) ? " — (empty)" : (" — " + desc));
                GUI.enabled = saving || !string.IsNullOrEmpty(desc);
                if (GUILayout.Button(label, GUILayout.Height(32f)))
                {
                    if (saving && SaveRequested != null) SaveRequested(i);
                    else if (!saving && LoadRequested != null) LoadRequested(i);
                }
            }
            GUI.enabled = true;
            GUILayout.Space(8f);
            if (GUILayout.Button("Back", GUILayout.Height(30f))) Home();
        }

        private void DrawJournal()
        {
            GUILayout.Label("Journal", _headerStyle);
            var journal = JournalProvider != null ? JournalProvider() : null;
            if (journal == null)
            {
                if (GUILayout.Button("Back")) Home();
                return;
            }

            GUILayout.BeginHorizontal();
            foreach (var sec in journal.Sections.Keys)
            {
                if (GUILayout.Button(sec, GUILayout.Height(28f)))
                {
                    _selectedSection = sec;
                    _selectedEntryKey = "";
                }
            }
            if (GUILayout.Button("My Notes", GUILayout.Height(28f)))
            {
                _selectedSection = "My Notes";
                _selectedEntryKey = "general";
            }
            GUILayout.EndHorizontal();

            _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.Height(260f));
            if (_selectedSection == "My Notes")
            {
                GUILayout.Label("Personal notes (plain text, saved with campaign):", _bodyStyle);
                string cur = journal.Annotation("My Notes", "general");
                string edited = GUILayout.TextArea(cur, GUILayout.Height(190f));
                if (edited != cur) journal.Annotate("My Notes", "general", edited);
            }
            else if (journal.Sections.TryGetValue(_selectedSection, out object secObj) && secObj is Dictionary<string, object> entries)
            {
                foreach (var kv in entries)
                {
                    var entry = kv.Value as Dictionary<string, object>;
                    if (entry == null) continue;
                    string title = entry.ContainsKey("title") ? StoryJson.FormatValue(entry["title"]) : kv.Key;
                    string body = entry.ContainsKey("body") ? StoryJson.FormatValue(entry["body"]) : "";
                    GUILayout.Label(title, _headerStyle);
                    GUILayout.Label(body, _bodyStyle);
                    string curNote = journal.Annotation(_selectedSection, kv.Key);
                    string nextNote = GUILayout.TextField(curNote);
                    if (nextNote != curNote) journal.Annotate(_selectedSection, kv.Key, nextNote);
                    GUILayout.Space(6f);
                }
            }
            GUILayout.EndScrollView();

            if (GUILayout.Button("Back", GUILayout.Height(30f))) Home();
        }
    }
}
