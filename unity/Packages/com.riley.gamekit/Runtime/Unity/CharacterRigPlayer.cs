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
        public bool RandomizeStartPhase = true;

        private Animation _anim;
        private Vector3 _lastPos;
        private string _current = "";
        private string _lockedPose = "";

        private void Start()
        {
            _anim = GetComponentInChildren<Animation>();
            _lastPos = transform.position;
            PlayClip(string.IsNullOrEmpty(_lockedPose) ? IdleClip : _lockedPose, true);
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0.0001f) return;
            Vector3 delta = transform.position - _lastPos;
            delta.y = 0f;
            float speed = delta.magnitude / dt;
            _lastPos = transform.position;

            if (speed > MoveThreshold)
            {
                _lockedPose = "";
                PlayClip(WalkClip, false);
            }
            else if (!string.IsNullOrEmpty(_lockedPose))
            {
                PlayClip(_lockedPose, false);
            }
            else
            {
                PlayClip(IdleClip, false);
            }
        }

        public void SetPose(string clipName)
        {
            _lockedPose = clipName ?? "";
            if (!string.IsNullOrEmpty(_lockedPose))
                PlayClip(_lockedPose, false);
            else
                PlayClip(IdleClip, false);
        }

        public void ClearPose()
        {
            _lockedPose = "";
            PlayClip(IdleClip, false);
        }

        public void PlayClip(string clipName)
        {
            PlayClip(clipName, false);
        }

        private void PlayClip(string clipName, bool initial)
        {
            if (_anim == null || string.IsNullOrEmpty(clipName) || _current == clipName)
                return;

            AnimationState target = FindState(clipName);
            if (target == null) return;

            target.wrapMode = WrapMode.Loop;
            if (initial && RandomizeStartPhase && target.length > 0.05f)
            {
                float hash = Mathf.Abs(Mathf.Sin(transform.position.x * 12.9898f + transform.position.z * 78.233f));
                target.time = (hash % 1f) * target.length;
                _anim.Play(target.name);
            }
            else
            {
                _anim.CrossFade(target.name, 0.15f);
            }
            _current = clipName;
        }

        private AnimationState FindState(string clipName)
        {
            AnimationState direct = _anim[clipName];
            if (direct != null) return direct;

            string want = clipName.ToLowerInvariant();
            string wantLoop = want + "-loop";
            foreach (AnimationState state in _anim)
            {
                string n = state.name.ToLowerInvariant();
                if (n == want || n == wantLoop || n.Contains(want))
                    return state;
            }
            return null;
        }
    }
}
