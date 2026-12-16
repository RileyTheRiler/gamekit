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
    /// Minimal game-neutral dialogue box overlay driven by StoryRunner views.
    /// Supports numbered hotkeys (1-9) and mouse clicks with zero prefab/font-asset dependencies.
    /// </summary>
    public sealed class DialogueBox : MonoBehaviour
    {
        public event Action<int> ChoiceSelected;

        private string _speaker = "";
        private readonly List<string> _paragraphs = new List<string>();
        private readonly List<string> _choices = new List<string>();
        private string _endingBanner = "";
        private string _statusHint = "WASD/Arrows or Click Floor to walk | 1-9 Choose | M Cycle Mood";
        private GUIStyle _boxStyle;
        private GUIStyle _bodyStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _hintStyle;
        private GUIStyle _buttonStyle;
        private Texture2D _bgTex;

        public void ShowView(Dictionary<string, object> view, string speaker = "")
        {
            _speaker = speaker ?? "";
            _paragraphs.Clear();
            _choices.Clear();
            _endingBanner = "";
            if (view == null) return;

            object parasObj;
            if (view.TryGetValue("paras", out parasObj))
            {
                var list = parasObj as List<object>;
                if (list != null)
                {
                    for (int i = 0; i < list.Count; i++)
                        _paragraphs.Add(StoryJson.FormatValue(list[i]));
                }
            }

            object kindObj;
            string kind = view.TryGetValue("kind", out kindObj) && kindObj != null ? StoryJson.FormatValue(kindObj) : "";
            if (kind == "ending")
            {
                object nameObj;
                _endingBanner = "ENDING: " + (view.TryGetValue("name", out nameObj) ? StoryJson.FormatValue(nameObj) : "");
            }
            else if (kind == "choices")
            {
                object chObj;
                var list = view.TryGetValue("choices", out chObj) ? chObj as List<object> : null;
                if (list != null)
                {
                    for (int i = 0; i < list.Count; i++)
                    {
                        var c = list[i] as Dictionary<string, object>;
                        if (c != null && c.ContainsKey("t"))
                            _choices.Add(StoryJson.FormatValue(c["t"]));
                    }
                }
            }
        }

        public void SetStatusHint(string hint)
        {
            _statusHint = hint ?? "";
        }

        private void Update()
        {
            if (_choices.Count == 0) return;
            for (int i = 0; i < _choices.Count && i < 9; i++)
            {
                if (WasDigitPressed(i + 1))
                {
                    var handler = ChoiceSelected;
                    if (handler != null) handler(i);
                    break;
                }
            }
        }

        private static bool WasDigitPressed(int number)
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return false;
            switch (number)
            {
                case 1: return kb.digit1Key.wasPressedThisFrame;
                case 2: return kb.digit2Key.wasPressedThisFrame;
                case 3: return kb.digit3Key.wasPressedThisFrame;
                case 4: return kb.digit4Key.wasPressedThisFrame;
                case 5: return kb.digit5Key.wasPressedThisFrame;
                case 6: return kb.digit6Key.wasPressedThisFrame;
                case 7: return kb.digit7Key.wasPressedThisFrame;
                case 8: return kb.digit8Key.wasPressedThisFrame;
                case 9: return kb.digit9Key.wasPressedThisFrame;
                default: return false;
            }
#else
            return Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1 + (number - 1)));
#endif
        }

        private void EnsureStyles()
        {
            if (_bgTex == null)
            {
                _bgTex = new Texture2D(1, 1);
                _bgTex.SetPixel(0, 0, new Color(0.06f, 0.08f, 0.11f, 0.86f));
                _bgTex.Apply();
            }
            if (_boxStyle == null)
            {
                _boxStyle = new GUIStyle(GUI.skin.box);
                _boxStyle.normal.background = _bgTex;
                _boxStyle.padding = new RectOffset(18, 18, 14, 14);
            }
            if (_titleStyle == null)
            {
                _titleStyle = new GUIStyle(GUI.skin.label);
                _titleStyle.fontSize = 18;
                _titleStyle.fontStyle = FontStyle.Bold;
                _titleStyle.normal.textColor = new Color(1f, 0.86f, 0.62f, 1f);
            }
            if (_bodyStyle == null)
            {
                _bodyStyle = new GUIStyle(GUI.skin.label);
                _bodyStyle.fontSize = 16;
                _bodyStyle.wordWrap = true;
                _bodyStyle.normal.textColor = new Color(0.95f, 0.95f, 0.97f, 1f);
            }
            if (_hintStyle == null)
            {
                _hintStyle = new GUIStyle(GUI.skin.label);
                _hintStyle.fontSize = 13;
                _hintStyle.normal.textColor = new Color(0.75f, 0.82f, 0.9f, 0.95f);
            }
            if (_buttonStyle == null)
            {
                _buttonStyle = new GUIStyle(GUI.skin.button);
                _buttonStyle.fontSize = 15;
                _buttonStyle.alignment = TextAnchor.MiddleLeft;
                _buttonStyle.padding = new RectOffset(12, 12, 6, 6);
            }
        }

        private void OnGUI()
        {
            EnsureStyles();

            // Top-left status hint
            if (!string.IsNullOrEmpty(_statusHint))
            {
                GUILayout.BeginArea(new Rect(16f, 12f, Screen.width - 32f, 36f));
                GUILayout.Label(_statusHint, _hintStyle);
                GUILayout.EndArea();
            }

            if (_paragraphs.Count == 0 && _choices.Count == 0 && string.IsNullOrEmpty(_endingBanner))
                return;

            float width = Mathf.Min(780f, Screen.width - 40f);
            float height = Mathf.Min(280f, Screen.height * 0.42f);
            var rect = new Rect((Screen.width - width) * 0.5f, Screen.height - height - 20f, width, height);

            GUILayout.BeginArea(rect, _boxStyle);
            if (!string.IsNullOrEmpty(_speaker))
                GUILayout.Label(_speaker, _titleStyle);
            for (int i = 0; i < _paragraphs.Count; i++)
                GUILayout.Label(_paragraphs[i], _bodyStyle);

            if (!string.IsNullOrEmpty(_endingBanner))
            {
                GUILayout.Space(8f);
                GUILayout.Label(_endingBanner, _titleStyle);
            }
            else if (_choices.Count > 0)
            {
                GUILayout.Space(8f);
                for (int i = 0; i < _choices.Count; i++)
                {
                    if (GUILayout.Button((i + 1) + ". " + _choices[i], _buttonStyle))
                    {
                        var handler = ChoiceSelected;
                        if (handler != null) handler(i);
                    }
                }
            }
            GUILayout.EndArea();
        }
    }
}
