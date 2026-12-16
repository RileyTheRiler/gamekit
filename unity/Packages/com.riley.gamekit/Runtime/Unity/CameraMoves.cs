using UnityEngine;

namespace GameKit.Unity
{
    /// <summary>
    /// Camera helpers for third-person story scenes, matching GameKit's staging/camera_moves.gd.
    /// </summary>
    public static class CameraMoves
    {
        public static void Shot(Transform cam, Vector3 from, Vector3 at)
        {
            cam.position = from;
            cam.LookAt(at, Vector3.up);
        }

        public static void Follow(Transform cam, Vector3 aim, Vector3 offset, float dt, float rate = 1.9f, float reach = 8.9f)
        {
            float weight = Mathf.Min(1f, dt * rate);
            cam.position = Vector3.Lerp(cam.position, aim + offset, weight);
            Vector3 lookTarget = Vector3.Lerp(cam.position + cam.forward * reach, aim, weight);
            cam.LookAt(lookTarget, Vector3.up);
        }
    }
}
