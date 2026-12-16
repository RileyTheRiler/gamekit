using UnityEngine;

namespace GameKit.Unity
{
    /// <summary>
    /// Code-driven idle/walk clip player for glTFast-imported rigs (Legacy Animation component)
    /// without needing hand-wired Animator Controller graphs.
    /// </summary>
    public sealed class CharacterRigPlayer : MonoBehaviour
    {
        public string IdleClip = "idle";
        public string WalkClip = "walk";
        public float MoveThreshold = 0.08f;

        private Animation _anim;
        private Vector3 _lastPos;
        private string _current = "";

        private void Start()
        {
            _anim = GetComponentInChildren<Animation>();
            _lastPos = transform.position;
            PlayClip(IdleClip);
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0.0001f) return;
            Vector3 delta = transform.position - _lastPos;
            delta.y = 0f;
            float speed = delta.magnitude / dt;
            _lastPos = transform.position;

            PlayClip(speed > MoveThreshold ? WalkClip : IdleClip);
        }

        public void PlayClip(string clipName)
        {
            if (_anim == null || string.IsNullOrEmpty(clipName) || _current == clipName)
                return;
            if (_anim.GetClip(clipName) != null)
            {
                _anim.CrossFade(clipName, 0.15f);
                _current = clipName;
                return;
            }
            // Fallback: case-insensitive / -loop suffix match
            foreach (AnimationState state in _anim)
            {
                string n = state.name.ToLowerInvariant();
                if (n == clipName.ToLowerInvariant() || n == clipName.ToLowerInvariant() + "-loop")
                {
                    state.wrapMode = WrapMode.Loop;
                    _anim.CrossFade(state.name, 0.15f);
                    _current = clipName;
                    return;
                }
            }
        }
    }
}
