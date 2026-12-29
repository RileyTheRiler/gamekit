using System.Collections.Generic;
using System.IO;
using GameKit.Core;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace GameKit.Unity
{
    /// <summary>
    /// Playable starter controller: WalkArea (WASD/arrows/click floor), StoryRunner + DialogueBox,
    /// CameraMoves ease-follow, MoodPresets cycling (M), and PauseMenu (Esc) with rotating SaveSlots + Journal.
    /// </summary>
    public sealed class StarterController : MonoBehaviour
    {
        public WalkArea WalkArea;
        public Transform Actor;
        public Transform CameraRig;
        public MoodPresets Mood;
        public DialogueBox Dialogue;
        public PauseMenu Pause;
        public TextAsset StoryJsonAsset;

        public Vector3 CameraOffset = new Vector3(0f, 5.2f, -6.8f);

        private StoryRunner _runner;
        private Journal _journal;
        private readonly string[] _moodNames = { "golden_hour", "overcast_rain", "moonlit_night", "warm_interior" };
        private int _moodIndex;
        private bool _autosaveRefused;

        private void Start()
        {
            _journal = new Journal();
            _journal.Put("Places", "door", "The Keeper's Door", "A wet stone courtyard lit by a steady lamp.");

            if (Dialogue != null)
            {
                Dialogue.ChoiceSelected += OnChoiceSelected;
                UpdateHint();
            }

            if (Pause != null)
            {
                Pause.JournalProvider = () => _journal;
                Pause.DescribeSlot = DescribeSlot;
                Pause.SaveRequested += OnSaveSlot;
                Pause.LoadRequested += OnLoadSlot;
            }

            if (StoryJsonAsset != null && Dialogue != null)
            {
                _runner = new StoryRunner { StoryName = "gamekit_starter" };
                _runner.StateInputs = new List<string> { "hour", "mood", "items", "shown" };
                if (_runner.LoadStoryText(StoryJsonAsset.text, StoryJsonAsset.name))
                {
                    _runner.State = new Dictionary<string, object>
                    {
                        { "hour", 6L },
                        { "mood", "calm" },
                        { "items", new List<object> { "map", "key" } },
                        { "shown", new List<object>() },
                        { "flags", new Dictionary<string, object>() },
                        { "transcript", new List<object>() }
                    };
                    var view = _runner.Enter("door");
                    Dialogue.ShowView(view, "GameKit Starter");
                }
            }
        }

        private void OnDestroy()
        {
            if (Dialogue != null) Dialogue.ChoiceSelected -= OnChoiceSelected;
            if (Pause != null)
            {
                Pause.SaveRequested -= OnSaveSlot;
                Pause.LoadRequested -= OnLoadSlot;
            }
        }

        private void OnChoiceSelected(int index)
        {
            if (_runner == null || Dialogue == null) return;
            if (Pause != null && Pause.IsOpen) return;
            var view = _runner.Choose(_runner.State, index);
            Dialogue.ShowView(view, "GameKit Starter");
            if (_runner.Has("metKeeper"))
                _journal.Put("People", "keeper", "The Keeper", "The keeper recognized you at the door.");
            var autosave = SaveToSlot(0, false);
            if (_autosaveRefused != (autosave != SaveResult.Saved))
            {
                _autosaveRefused = !_autosaveRefused;
                UpdateHint();
            }
        }

        private SaveSlot SlotFor(int index)
        {
            string dir = Path.Combine(Application.persistentDataPath, "GameKitStarterSaves");
            Directory.CreateDirectory(dir);
            var slot = new SaveSlot(Path.Combine(dir, "slot_" + index + "."));
            if (_runner != null) slot.Check = _runner.CheckSave;
            return slot;
        }

        private string DescribeSlot(int index)
        {
            var slot = SlotFor(index);
            string text = slot.LoadText();
            if (slot.Status == SaveStatus.Unreadable) return "Unreadable save";
            if (slot.Status == SaveStatus.TooNew) return "Save from a newer version";
            if (string.IsNullOrEmpty(text)) return "";
            string note = slot.Recovered ? " - recovered, may be older" : "";
            object parsed;
            string err;
            if (!StoryJson.TryParse(text, out parsed, out err)) return "Saved" + note;
            var d = parsed as Dictionary<string, object>;
            if (d != null && d.TryGetValue("state", out object stObj) && stObj is Dictionary<string, object> st)
            {
                string node = st.ContainsKey("node") ? StoryJson.FormatValue(st["node"]) : "?";
                string hour = st.ContainsKey("hour") ? StoryJson.FormatValue(st["hour"]) : "?";
                return "Node: " + node + " (hour " + hour + ")" + note;
            }
            return "Saved" + note;
        }

        private SaveResult SaveToSlot(int index, bool overwrite)
        {
            if (_runner == null) return SaveResult.Failed;
            var extra = new Dictionary<string, object>
            {
                { "journal", _journal.Snapshot() },
                { "moodIndex", (long)_moodIndex },
                { "posX", Actor != null ? (double)Actor.position.x : 0.0 },
                { "posZ", Actor != null ? (double)Actor.position.z : -3.0 }
            };
            return SlotFor(index).Save(_runner.ToSave(extra), overwrite);
        }

        private void OnSaveSlot(int index)
        {
            string ask = AskToReplace(index);
            bool agreed = Pause != null && Pause.StatusMessage == ask;
            var result = SaveToSlot(index, agreed);
            if (Pause == null) return;
            if (!agreed && (result == SaveResult.Unreadable || result == SaveResult.TooNew))
                Pause.StatusMessage = ask;
            else
                Pause.Home(result == SaveResult.Saved ? ("Saved to Slot " + index + ".") : "Save failed.");
        }

        /// <summary>Pressing the slot again while this is still showing means yes.</summary>
        private static string AskToReplace(int index)
        {
            return (index == 0 ? "The autosave" : "The save in Slot " + index)
                + " can't be used by this version of the game. Press it again to replace it with your current game.";
        }

        /// <summary>The autosave has no save button, so its unusable save is replaced from the load page.</summary>
        private void OnLoadUnusable(int index, SaveStatus status)
        {
            if (Pause == null) return;
            if (index != 0)
            {
                Pause.StatusMessage = status == SaveStatus.TooNew
                    ? "This save is from a newer version." : "This save can't be read.";
                return;
            }
            if (Pause.StatusMessage != AskToReplace(0))
            {
                Pause.StatusMessage = AskToReplace(0);
                return;
            }
            _autosaveRefused = SaveToSlot(0, true) != SaveResult.Saved;
            UpdateHint();
            Pause.StatusMessage = _autosaveRefused ? "Save failed." : "Autosave replaced with your current game.";
        }

        private void OnLoadSlot(int index)
        {
            if (_runner == null) return;
            var slot = SlotFor(index);
            string text = slot.LoadText();
            if (slot.Status == SaveStatus.Unreadable || slot.Status == SaveStatus.TooNew)
            {
                OnLoadUnusable(index, slot.Status);
                return;
            }
            if (string.IsNullOrEmpty(text))
            {
                if (Pause != null) Pause.StatusMessage = "Slot is empty.";
                return;
            }
            var extra = _runner.FromSave(text);
            if (extra == null)
            {
                if (Pause != null) Pause.StatusMessage = "Could not load save.";
                return;
            }
            if (extra.TryGetValue("journal", out object jObj) && jObj is Dictionary<string, object> jDict)
                _journal.Restore(jDict);
            if (extra.TryGetValue("moodIndex", out object mObj) && Mood != null)
            {
                _moodIndex = (int)(StoryJson.AsLong(mObj) % _moodNames.Length);
                Mood.BlendTo(_moodNames[_moodIndex], 0.4f);
                UpdateHint();
            }
            if (Actor != null && extra.ContainsKey("posX") && extra.ContainsKey("posZ"))
            {
                Actor.position = new Vector3(
                    (float)StoryJson.AsDouble(extra["posX"]),
                    Actor.position.y,
                    (float)StoryJson.AsDouble(extra["posZ"]));
            }
            if (Dialogue != null && _runner.State.TryGetValue("view", out object vObj) && vObj is Dictionary<string, object> view)
                Dialogue.ShowView(view, "GameKit Starter");
            if (Pause != null) Pause.Close();
        }

        private void Update()
        {
            if (Pause != null && Pause.IsOpen) return;

            if (Mood != null && WasCycleMoodPressed())
            {
                _moodIndex = (_moodIndex + 1) % _moodNames.Length;
                Mood.BlendTo(_moodNames[_moodIndex], 0.8f);
                UpdateHint();
            }

            if (WalkArea != null && WasToggleWalkmaskPressed())
            {
                WalkArea.SetDebugOverlayVisible(!WalkArea.ShowDebugOverlay, Actor != null ? (Vector3?)Actor.position : null);
                UpdateHint();
            }

            if (WalkArea != null && Actor != null)
            {
                if (WasPrimaryClickPressed())
                {
                    var cam = Camera.main;
                    if (cam != null)
                    {
                        Ray ray = cam.ScreenPointToRay(GetPointerPosition());
                        RaycastHit hit;
                        if (Physics.Raycast(ray, out hit, 100f) && hit.collider.name == "Floor")
                        {
                            WalkArea.PlanTo(Actor.position, hit.point);
                            if (WalkArea.ShowDebugOverlay)
                                WalkArea.RefreshDebugOverlay(Actor.position);
                        }
                    }
                }
                WalkArea.MoveActor(Actor, GetMoveInput(), Time.deltaTime);
            }

            if (CameraRig != null && Actor != null)
                CameraMoves.Follow(CameraRig, Actor.position + Vector3.up * 0.8f, CameraOffset, Time.deltaTime);
        }

        private void UpdateHint()
        {
            if (Dialogue == null) return;
            string maskState = (WalkArea != null && WalkArea.ShowDebugOverlay) ? "ON" : "off";
            Dialogue.SetStatusHint((_autosaveRefused ? "Autosave is off: open Esc > Load Game > Autosave | " : "") +
                "WASD/Click walk | 1-9 Choose | M Mood: " + _moodNames[_moodIndex] + " | G Walkmask: " + maskState + " | Esc Pause");
        }

        private static bool WasCycleMoodPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.M);
#endif
        }

        private static bool WasToggleWalkmaskPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.gKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.G);
#endif
        }

        private static bool WasPrimaryClickPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#else
            return Input.GetMouseButtonDown(0);
#endif
        }

        private static Vector2 GetPointerPosition()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
#else
            return Input.mousePosition;
#endif
        }

        private static Vector2 GetMoveInput()
        {
            float x = 0f;
            float y = 0f;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) y -= 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) y += 1f;
            }
#else
            x = Input.GetAxisRaw("Horizontal");
            y = Input.GetAxisRaw("Vertical");
#endif
            return new Vector2(x, y);
        }
    }
}
