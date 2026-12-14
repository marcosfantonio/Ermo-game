using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ermo
{
    [DefaultExecutionOrder(30)]
    public sealed class WaterSlideRide : MonoBehaviour
    {
        private Vector3[] path;
        private float[] distances;
        private float distance, speed, diveTime, startDistance, rideTime;
        private Vector3 posePosition, poseDirection = Vector3.forward, poseCurvature;
        private float poseLookPitch;
        private float surface, floor;
        private FirstPersonWalker walker;
        private Vector3 entry, diveStart, diveEnd;
        private bool riding, diving;
        private bool transitionToAtacarejo;
        private bool transitionStarted;
        private bool autoSlide;
        private AudioSource rush;
        private TobogaSequence specialExit;
        private System.Action skyEnd;
        private bool skyEnded;

        public void Initialize(List<Vector3> points, float waterSurface, float poolFloor, bool transitionAtEnd = false, AudioClip rushClip = null, bool autoStart = false)
        {
            path = points.ToArray(); surface = waterSurface; floor = poolFloor;
            transitionToAtacarejo = transitionAtEnd;
            autoSlide = autoStart;
            startDistance = 0f;
            skyEnded = false;
            distances = new float[path.Length];
            for (int i = 1; i < path.Length; i++) distances[i] = distances[i-1]+Vector3.Distance(path[i-1],path[i]);
            // The flume itself is a reverberant pipe: keep an intimate 3D rush
            // source travelling with the rider for the whole descent.
            if (rushClip != null)
            {
                var source = new GameObject("Rider flume rush",typeof(AudioSource));
                source.transform.SetParent(transform,false);
                rush = source.GetComponent<AudioSource>();
                rush.clip = rushClip; rush.loop = true; rush.spatialBlend = 1;
                rush.volume = .42f; rush.minDistance = 1.2f; rush.maxDistance = 18f;
                rush.dopplerLevel = 0; rush.rolloffMode = AudioRolloffMode.Logarithmic;
                rush.playOnAwake = false;
            }
        }
        private void Update()
        {
            if (path == null) return;
            if (walker == null) walker = FindFirstObjectByType<FirstPersonWalker>();
            if (walker == null) return;
            if (walker.MenuOpen)
            {
                if (rush != null && rush.isPlaying) rush.Pause();
                return;
            }
            if (!riding)
            {
                if (Keyboard.current == null || Cursor.lockState != CursorLockMode.Locked) return;
                bool pressed = Keyboard.current.eKey.wasPressedThisFrame;
                float insideAlong = 0f;
                bool walkedIn = autoSlide && InsideTube(walker,out insideAlong);
                if (!pressed && !walkedIn) return;
                if (!TryBegin(walker,walkedIn,walkedIn ? insideAlong : 0f)) return;
            }
            if (rush != null && !rush.isPlaying && riding) rush.UnPause();
            Advance(Time.deltaTime);
        }
        public Vector3 Launch => transform.TransformPoint(path[0]-Vector3.up*1.12f);
        public bool Riding => riding;
        public float RideTime => rideTime;
        public float CurrentSpeed => speed;
        public Vector3 CurrentPosition => posePosition;
        public Vector3 CurrentDirection => poseDirection;
        public Vector3 CurrentCurvature => poseCurvature;
        public float CurrentLookPitch => poseLookPitch;
        public AudioClip RushClip => rush != null ? rush.clip : null;
        public float RushTime => rush != null ? rush.time : 0f;
        public float RushVolume => rush != null ? rush.volume : .42f;
        public void HandOffSpecial()
        {
            if (specialExit != null && walker != null) specialExit.Enter(walker,this);
        }
        public Vector3 ExitPosition => path != null && path.Length > 0
            ? transform.TransformPoint(path[path.Length-1]-Vector3.up*1.08f) : transform.position;
        public Vector3 ExitDirection
        {
            get
            {
                if (path == null || path.Length < 2) return transform.forward;
                Vector3 d = path[path.Length-1]-path[path.Length-2];
                return d.sqrMagnitude > .000001f ? transform.TransformDirection(d.normalized) : transform.forward;
            }
        }
        public float ExitLookPitch
        {
            get
            {
                Vector3 d = path != null && path.Length >= 2
                    ? (path[path.Length-1]-path[path.Length-2]).normalized : Vector3.forward;
                return -Mathf.Asin(Mathf.Clamp(d.y,-1f,1f))*Mathf.Rad2Deg-7f;
            }
        }

        // The special park lane hands the same rig to the sky sequence.
        public void SetSpecialExit(TobogaSequence sequence) => specialExit = sequence;
        // The sky lane hands the rig to the vortex when the dark water closes.
        public void SetSkyEnd(System.Action action) => skyEnd = action;

        // Used by the sequence for both hand-offs: keep the traversal alive,
        // only stop the current path. The caller already posed the walker.
        public void StopRide(bool endTraversal)
        {
            riding = false; diving = false;
            if (rush != null) rush.Stop();
            if (endTraversal && walker != null) walker.EndTraversal();
        }

        public void BeginRide(FirstPersonWalker player, float initialSpeed)
        {
            if (path == null || player == null) return;
            walker = player;
            if (!player.TraversalActive) player.BeginTraversal(true);
            entry = transform.InverseTransformPoint(player.transform.position);
            distance = startDistance = 0; diveTime = 0; rideTime = 0; riding = true; diving = false;
            speed = Mathf.Max(2f, initialSpeed);
            posePosition = Launch; poseDirection = transform.forward; poseLookPitch = 0f;
            transitionStarted = false; skyEnded = false;
            if (rush != null) { rush.time = 0; rush.Play(); }
        }
        public bool TryBegin(FirstPersonWalker player) => TryBegin(player,false,0f);
        bool TryBegin(FirstPersonWalker player,bool inside,float startAt)
        {
            if (path == null || riding || player == null) return false;
            if (!inside && Vector3.Distance(player.transform.position,Launch) > 2.1f) return false;
            if (!player.BeginTraversal(true)) return false;
            walker = player; entry = transform.InverseTransformPoint(player.transform.position);
            distance = startDistance = Mathf.Max(0f,startAt); diveTime = 0; rideTime = 0; speed = 2;
            riding = true; diving = false; transitionStarted = false;
            posePosition = Launch; poseDirection = transform.forward; poseCurvature = Vector3.zero; poseLookPitch = 0f;
            if (rush != null) { rush.time = 0; rush.Play(); }
            return true;
        }
        // The authored tobogã is a solid tube now, so a player who walks in
        // starts the descent from wherever they are along the centreline.
        private bool InsideTube(FirstPersonWalker player,out float distanceAlong)
        {
            distanceAlong = 0f;
            if (path == null || player == null || path.Length == 0) return false;
            Vector3 point = transform.InverseTransformPoint(player.transform.position+Vector3.up*.9f);
            float limit = 1.02f*1.02f;
            float endGuard = distances[distances.Length-1]-2.5f;
            int nearest = -1;
            for (int i = 0; i < path.Length; i++)
            {
                if (distances[i] > endGuard) break;
                float delta = (path[i]-point).sqrMagnitude;
                if (delta >= limit) continue;
                limit = delta; nearest = i;
            }
            if (nearest < 0) return false;
            distanceAlong = distances[nearest];
            return true;
        }
        private Vector3 LocalPointAt(float arc)
        {
            if (path == null || path.Length == 0) return Vector3.zero;
            float max = distances[distances.Length - 1];
            arc = Mathf.Clamp(arc, 0f, max);
            int index = 1;
            while (index < distances.Length - 1 && distances[index] < arc) index++;
            float t = Mathf.InverseLerp(distances[index - 1], distances[index], arc);
            return Vector3.Lerp(path[index - 1], path[index], t);
        }

        private Vector3 LocalTangentAt(float arc)
        {
            if (path == null || path.Length < 2) return Vector3.forward;
            float max = distances[distances.Length - 1];
            float h = Mathf.Min(1.35f, Mathf.Max(.15f, max * .01f));
            float a = Mathf.Max(0f, arc - h), b = Mathf.Min(max, Mathf.Max(a + h, arc + h));
            Vector3 delta = LocalPointAt(b) - LocalPointAt(a);
            return delta.sqrMagnitude > .000001f ? delta.normalized : Vector3.forward;
        }

        public void Advance(float dt)
        {
            if (!riding || walker == null || walker.MenuOpen || dt <= 0) return;
            if (diving) { TickDive(dt); return; }
            rideTime += dt;
            int index = 1;
            while (index < distances.Length-1 && distances[index] < distance) index++;
            float t = Mathf.InverseLerp(distances[index-1],distances[index],distance);
            Vector3 tangent = (path[index]-path[index-1]).normalized;
            speed = Mathf.Clamp(speed+(2.2f-9.81f*tangent.y)*dt,2,17);
            Vector3 p = Vector3.Lerp(path[index-1],path[index],t)-Vector3.up*1.08f;
            float blend = Mathf.SmoothStep(0,1,(distance-startDistance)/1.5f);
            p = Vector3.Lerp(entry,p,blend);
            Pose(p,tangent,Mathf.Lerp(1.65f,.38f,blend));
            posePosition = transform.TransformPoint(p);
            float totalLength = distances[distances.Length - 1];
            const float curveSample = 2.2f;
            float before = Mathf.Max(0f, distance - curveSample);
            float after = Mathf.Min(totalLength, distance + curveSample);
            Vector3 smoothDirection = LocalTangentAt(distance);
            Vector3 beforeDirection = LocalTangentAt(before);
            Vector3 afterDirection = LocalTangentAt(after);
            poseDirection = transform.TransformDirection(smoothDirection);
            poseCurvature = transform.TransformDirection(
                (afterDirection - beforeDirection) / Mathf.Max(.01f, after - before));
            poseLookPitch = -Mathf.Asin(Mathf.Clamp(tangent.y,-1f,1f))*Mathf.Rad2Deg-12f;
            if (rush != null) rush.transform.position = transform.TransformPoint(p);
            distance += speed*dt;
            if (distance >= distances[distances.Length-1])
            {
                // The special lane leaves the park instead of diving into the
                // runout; the closed tube hides the hand-off to the sky.
                if (specialExit != null)
                {
                    specialExit.Enter(walker,this);
                    return;
                }
                diving = true; diveTime = 0; diveStart = path[path.Length-1]-Vector3.up*1.08f;
                // Remain inside the runout pool instead of launching across its far wall.
                diveEnd = diveStart; diveEnd.y = floor+.025f;
            }
        }
        private void TickDive(float dt)
        {
            diveTime += dt;
            float t = Mathf.Clamp01(diveTime/1.45f);
            Vector3 p = Vector3.Lerp(diveStart,diveEnd,Mathf.SmoothStep(0,1,Mathf.Clamp01(t*2)));
            if (surface-floor > 1.7f && t > .5f)
                p.y = Mathf.Lerp(diveEnd.y,surface-1.25f,Mathf.SmoothStep(0,1,(t-.5f)*2));
            float eye = Mathf.Lerp(.25f,1.65f,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.45f,1,t)));
            Vector3 forward = path[path.Length-1]-path[path.Length-2]; forward.y = 0;
            Pose(p,forward,eye);
            if (rush != null) rush.transform.position = transform.TransformPoint(p);
            bool submerged = p.y+eye < surface;
            var passage = walker.GetComponentInParent<WaterPassage>();
            passage?.SetSlideImmersion(submerged);
            // The sky lane's dark water starts the vortex instead of the old
            // direct phase change.
            if (submerged && skyEnd != null && !skyEnded)
            {
                skyEnded = true;
                skyEnd();
            }
            // Start the phase change on the first face-first water impact, so the
            // splash/water-on-lens effect leads directly into the blackout.
            if (submerged && transitionToAtacarejo && !transitionStarted)
                transitionStarted = PhaseTransition.Go(
                    new PhaseDestination { scenePath = AtacarejoWorld.ScenePath, useSceneSpawn = true },Color.black);
            if (t >= 1)
            {
                riding = false; if (rush != null) rush.Stop();
                // WaterPassage takes over on the next frame and reads the real
                // head position, so the exit splash only plays on surfacing.
                walker.EndTraversal();
            }
        }
        private void Pose(Vector3 local, Vector3 tangent, float eye)
        {
            Vector3 forward = transform.TransformDirection(tangent);
            float yaw = Mathf.Atan2(forward.x,forward.z)*Mathf.Rad2Deg;
            float pitch = -Mathf.Asin(Mathf.Clamp(forward.normalized.y,-1,1))*Mathf.Rad2Deg-12;
            walker.SetSlidePose(transform.TransformPoint(local),yaw,pitch,eye);
        }
        private void OnDisable()
        {
            if (rush != null) rush.Stop();
            if (!riding || walker == null) return;
            walker.GetComponentInParent<WaterPassage>()?.SetSlideImmersion(false);
            walker.EndTraversal(); riding = false;
        }
    }
}
