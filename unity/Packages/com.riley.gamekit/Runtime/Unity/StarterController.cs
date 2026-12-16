using System.Collections.Generic;
using GameKit.Core;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace GameKit.Unity
{
    /// <summary>
    /// Minimal starter scene controller: WASD/arrow or click-floor movement via WalkArea,
    /// story choices via StoryRunner + DialogueBox, and M key to cycle URP MoodPresets.
    /// </summary>
    public sealed class StarterController : MonoBehaviour
    {
        public WalkArea WalkArea;
        public Transform Actor;
        public MoodPresets Mood;
        public DialogueBox Dialogue;
        public TextAsset StoryJsonAsset;

        private StoryRunner _runner;
        private readonly string[] _moodNames = { "golden_hour", "overcast_rain", "moonlit_night", "warm_interior" };
        private int _moodIndex;

        private void Start()
        {
            if (Dialogue != null)
            {
                Dialogue.ChoiceSelected += OnChoiceSelected;
                UpdateHint();
            }

            if (StoryJsonAsset != null && Dialogue != null)
            {
                _runner = new StoryRunner();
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
        }

        private void OnChoiceSelected(int index)
        {
            if (_runner == null || Dialogue == null) return;
            var view = _runner.Choose(_runner.State, index);
            Dialogue.ShowView(view, "GameKit Starter");
        }

        private void Update()
        {
            if (Mood != null && WasCycleMoodPressed())
            {
                _moodIndex = (_moodIndex + 1) % _moodNames.Length;
                Mood.BlendTo(_moodNames[_moodIndex], 0.8f);
                UpdateHint();
            }

            if (WalkArea == null || Actor == null) return;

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
                    }
                }
            }

            Vector2 move = GetMoveInput();
            WalkArea.MoveActor(Actor, move, Time.deltaTime);
        }

        private void UpdateHint()
        {
            if (Dialogue == null) return;
            Dialogue.SetStatusHint(
                "WASD/Arrows or Click Floor to walk | 1-9 Choose | M Mood: " + _moodNames[_moodIndex]);
        }

        private static bool WasCycleMoodPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.M);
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
