using System;
using System.Collections.Generic;
using GameKit.Core;
using UnityEngine;

namespace GameKit.Unity
{
    /// <summary>
    /// Reusable cast staging director:
    /// 1. Player awareness: idle NPCs smoothly turn to look at the player when nearby.
    /// 2. Organic daily check-ins: nearby NPCs record a once-per-visit check-in and share topics via SocialMemory.
    /// 3. Group summon ("Town Hall"): walks registered cast along WalkArea to assigned seats, faces a focal point,
    ///    and plays the "sit" clip via CharacterRigPlayer before firing AllMembersSeated.
    /// </summary>
    public sealed class CastDirector : MonoBehaviour
    {
        [Serializable]
        public sealed class Member
        {
            public string Id = "";
            public Transform Actor;
            public CharacterRigPlayer Rig;
            public Vector3 AssignedSeat;
            public bool SitOnArrive = true;

            [NonSerialized] public readonly List<Vector3> Path = new List<Vector3>();
            [NonSerialized] public bool Summoned;
            [NonSerialized] public bool Seated;
            [NonSerialized] public Vector3 TargetSeat;
        }

        public WalkArea WalkArea;
        public Transform Player;
        public SocialMemory Memory;

        [Header("Player Awareness & Proximity Check-In")]
        public float AwarenessRadius = 3.2f;
        public float AwarenessTurnRate = 6.0f;
        public float CheckInRadius = 1.6f;

        public List<Member> Members = new List<Member>();

        public bool IsSummonActive { get; private set; }
        public bool AllSeated { get; private set; }

        public event Action<string, string> CheckInOccurred;
        public event Action AllMembersSeated;

        private Vector3 _summonFocus;

        public Member Register(string id, Transform actor, Vector3 assignedSeat = default(Vector3), bool sitOnArrive = true)
        {
            var m = new Member
            {
                Id = id,
                Actor = actor,
                Rig = actor != null ? actor.GetComponent<CharacterRigPlayer>() : null,
                AssignedSeat = assignedSeat,
                SitOnArrive = sitOnArrive
            };
            Members.Add(m);
            return m;
        }

        /// <summary>
        /// Summons all registered cast members to walk to their assigned (or overridden) seats
        /// and turn toward focusPoint. Fires AllMembersSeated once every summoned member arrives.
        /// </summary>
        public void SummonAll(Vector3 focusPoint, IReadOnlyDictionary<string, Vector3> seatOverrides = null, bool sitOnArrive = true)
        {
            _summonFocus = focusPoint;
            IsSummonActive = true;
            AllSeated = false;

            int summonedCount = 0;
            for (int i = 0; i < Members.Count; i++)
            {
                Member m = Members[i];
                if (m == null || m.Actor == null) continue;

                Vector3 seat = m.AssignedSeat;
                if (seatOverrides != null && seatOverrides.TryGetValue(m.Id, out Vector3 customSeat))
                    seat = customSeat;

                m.TargetSeat = seat;
                m.SitOnArrive = sitOnArrive;
                m.Summoned = true;
                m.Seated = false;
                m.Path.Clear();
                if (m.Rig != null) m.Rig.ClearPose();

                bool planned = WalkArea != null && WalkArea.PlanPath(m.Actor.position, seat, m.Path);
                if (!planned)
                    m.Path.Add(new Vector3(seat.x, m.Actor.position.y, seat.z));

                summonedCount++;
            }

            if (summonedCount == 0)
            {
                AllSeated = true;
                AllMembersSeated?.Invoke();
            }
        }

        public void DismissSummon()
        {
            IsSummonActive = false;
            AllSeated = false;
            for (int i = 0; i < Members.Count; i++)
            {
                Member m = Members[i];
                if (m == null) continue;
                m.Summoned = false;
                m.Seated = false;
                m.Path.Clear();
                if (m.Rig != null) m.Rig.ClearPose();
            }
        }

        private void Update()
        {
            Step(Time.deltaTime);
        }

        /// <summary>
        /// Deterministic simulation step (callable directly from tests or Update).
        /// </summary>
        public void Step(float dt)
        {
            if (dt <= 0f) return;

            int summonedCount = 0;
            int seatedCount = 0;

            for (int i = 0; i < Members.Count; i++)
            {
                Member m = Members[i];
                if (m == null || m.Actor == null) continue;

                if (m.Summoned)
                {
                    summonedCount++;
                    if (!m.Seated)
                    {
                        bool moving = MoveMember(m, dt);
                        if (!moving)
                        {
                            m.Actor.position = new Vector3(m.TargetSeat.x, m.Actor.position.y, m.TargetSeat.z);
                            m.Seated = true;
                            if (m.SitOnArrive && m.Rig != null)
                                m.Rig.SetPose("sit");
                            TurnToward(m.Actor, _summonFocus, AwarenessTurnRate, dt);
                        }
                    }
                    else
                    {
                        TurnToward(m.Actor, _summonFocus, AwarenessTurnRate, dt);
                    }

                    if (m.Seated) seatedCount++;
                }
                else if (Player != null && m.Path.Count == 0)
                {
                    float distSq = HorizontalDistSq(m.Actor.position, Player.position);
                    if (distSq <= AwarenessRadius * AwarenessRadius && distSq > 0.0025f)
                        TurnToward(m.Actor, Player.position, AwarenessTurnRate, dt);
                }
            }

            if (IsSummonActive && !AllSeated && summonedCount > 0 && seatedCount == summonedCount)
            {
                AllSeated = true;
                AllMembersSeated?.Invoke();
            }

            if (Memory != null && CheckInRadius > 0f && Members.Count > 1)
            {
                float rSq = CheckInRadius * CheckInRadius;
                for (int i = 0; i < Members.Count; i++)
                {
                    Member a = Members[i];
                    if (a == null || a.Actor == null || string.IsNullOrEmpty(a.Id)) continue;
                    for (int j = i + 1; j < Members.Count; j++)
                    {
                        Member b = Members[j];
                        if (b == null || b.Actor == null || string.IsNullOrEmpty(b.Id)) continue;
                        if (HorizontalDistSq(a.Actor.position, b.Actor.position) <= rSq)
                        {
                            if (Memory.TryCheckIn(a.Id, b.Id))
                                CheckInOccurred?.Invoke(a.Id, b.Id);
                        }
                    }
                }
            }
        }

        private bool MoveMember(Member m, float dt)
        {
            if (WalkArea != null)
                return WalkArea.MoveActorAlongPath(m.Actor, m.Path, dt);

            if (m.Path.Count == 0) return false;
            Vector3 target = m.Path[0];
            Vector3 delta = new Vector3(target.x - m.Actor.position.x, 0f, target.z - m.Actor.position.z);
            float dist = delta.magnitude;
            if (dist <= 0.06f)
            {
                m.Actor.position = new Vector3(target.x, m.Actor.position.y, target.z);
                m.Path.RemoveAt(0);
                return m.Path.Count > 0;
            }
            Vector3 dir = delta / dist;
            TurnToward(m.Actor, target, AwarenessTurnRate, dt);
            m.Actor.position += dir * Mathf.Min(2.0f * dt, dist);
            return true;
        }

        private static void TurnToward(Transform actor, Vector3 worldTarget, float turnRate, float dt)
        {
            Vector3 delta = new Vector3(worldTarget.x - actor.position.x, 0f, worldTarget.z - actor.position.z);
            if (delta.sqrMagnitude < 0.0001f) return;
            Quaternion targetRot = Quaternion.LookRotation(delta.normalized, Vector3.up);
            float t = 1f - Mathf.Exp(-turnRate * dt);
            actor.rotation = Quaternion.Slerp(actor.rotation, targetRot, t);
        }

        private static float HorizontalDistSq(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return dx * dx + dz * dz;
        }
    }
}
