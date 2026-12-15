using System.Collections;
using UnityEngine;

namespace Ermo
{
    // Drives the real descent of the open giant tobogã: high-speed slide,
    // dive toward the dark vortex, splash/submersion and the spiral current
    // pull that ends in the existing Atacarejo freezer arrival.
    [DefaultExecutionOrder(30)]
    public sealed class TobogaTransitionRide : MonoBehaviour
    {
        enum RideState { Idle, Descent, Dive, Current, Finishing }

        const float EntryEyeHeight = .38f;
        const float RiderEyeHeight = .80f;

        TobogaTransitionWorld world;
        FirstPersonWalker walker;
        WaterPassage passage;
        WaterImmersionEffects effects;
        PixelDisplay display;
        TobogaTransitionAudio audioCarry;
        Vector3[] path;
        float[] distances;
        RideState state = RideState.Idle;
        float distance, speed, descentTime, diveTime, diveDuration, currentTime;
        float submergedAmount, entryLookPitch;
        bool transitionStarted;
        Vector3 diveStart, diveImpact;

        public void Configure(TobogaTransitionWorld owner) => world = owner;

        public void Begin(TobogaTransitionWorld owner, FirstPersonWalker player,
            float initialSpeed, Vector3 entryDirection, Vector3 entryCurvature, float entryPitch)
        {
            world = owner; walker = player;
            path = world != null ? world.Path : null;
            if (path == null || path.Length < 4 || walker == null) return;
            passage = walker.GetComponentInParent<WaterPassage>();
            effects = passage != null ? passage.Effects : walker.GetComponentInParent<WaterImmersionEffects>();
            display = walker.GetComponentInParent<PixelDisplay>();
            audioCarry = walker.GetComponentInParent<TobogaTransitionAudio>();
            distances = new float[path.Length];
            for (int i = 1; i < path.Length; i++)
                distances[i] = distances[i - 1] + Vector3.Distance(path[i - 1], path[i]);
            distance = 0f;
            speed = Mathf.Clamp(initialSpeed, 4f, 70f);
            entryLookPitch = entryPitch;
            descentTime = 0f;
            diveTime = 0f; currentTime = 0f; submergedAmount = 0f;
            transitionStarted = false;
            state = RideState.Descent;
            if (!walker.TraversalActive) walker.BeginTraversal(true);
            float startNorm = Mathf.Clamp01(Mathf.InverseLerp(7f, 50f, speed));
            if (display != null)
            {
                display.SpeedBlur = Mathf.Max(display.SpeedBlur, Mathf.Lerp(.04f, .82f, startNorm));
                display.WindBlur = Mathf.Max(display.WindBlur, Mathf.Lerp(.08f, .58f, startNorm));
                display.SetExternalImmersion(0f);
            }
            if (display != null) display.AbyssDarkness = 0f;
            if (audioCarry != null) audioCarry.SetDescent(startNorm, 0f);
            if (world.Wind != null)
            {
                world.Wind.time = TobogaTransitionWorld.DescentStartSeconds;
                world.Wind.pitch = Mathf.Lerp(.85f, 1.22f, startNorm);
                world.Wind.volume = Mathf.Lerp(.22f, .95f, startNorm) * world.AudioVolume;
                if (!world.Wind.isPlaying) world.Wind.Play();
            }
            Vector3 dir = (path[1] - path[0]).normalized;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            walker.SetSlidePose(path[0] - Vector3.up * 1.08f, yaw, entryPitch, EntryEyeHeight);
            Physics.SyncTransforms();
        }

        void Update()
        {
            if (state == RideState.Idle || walker == null || world == null) return;
            if (walker.MenuOpen)
            {
                if (world.Wind != null && world.Wind.isPlaying) world.Wind.Pause();
                return;
            }
            if (world.Wind != null && !world.Wind.isPlaying) world.Wind.UnPause();
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            switch (state)
            {
                case RideState.Descent: TickDescent(dt); break;
                case RideState.Dive: TickDive(dt); break;
                case RideState.Current: TickCurrent(dt); break;
            }
            if (passage == null && effects != null)
                effects.Tick(submergedAmount, walker.MenuOpen, dt);
        }

        void TickDescent(float dt)
        {
            int index = 1;
            while (index < distances.Length - 1 && distances[index] < distance) index++;
            float t = Mathf.InverseLerp(distances[index - 1], distances[index], distance);
            Vector3 tangent = (path[index] - path[index - 1]).normalized;
            speed = Mathf.Clamp(speed + (6.5f - 9.81f * tangent.y) * dt, 4f, 68f);
            Vector3 feet = Vector3.Lerp(path[index - 1], path[index], t) - Vector3.up * 1.08f;
            float norm = Mathf.Clamp01(Mathf.InverseLerp(7f, 50f, speed));
            float heading = Mathf.Atan2(tangent.x, tangent.z) * Mathf.Rad2Deg;
            float pathPitch = -Mathf.Asin(Mathf.Clamp(tangent.y, -1f, 1f)) * Mathf.Rad2Deg - 7f;
            float pitchBlend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 18f, distance));
            float lookPitch = Mathf.Lerp(entryLookPitch, pathPitch, pitchBlend);
            float time = Time.time;
            float shakeYaw = Mathf.Sin(time * 37f) * 1.3f * norm;
            float shakePitch = Mathf.Sin(time * 43f + 1.7f) * 1.1f * norm;
            float roll = Mathf.Sin(time * 29f) * 2.2f * norm;
            descentTime += dt;
            float eye = Mathf.Lerp(EntryEyeHeight, RiderEyeHeight,
                Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 1.2f, descentTime)));
            walker.SetVortexPose(feet, heading + shakeYaw, lookPitch + shakePitch, roll, eye);
            ApplySpeedEffects(dt, norm);
            if (audioCarry != null) audioCarry.SetDescent(norm, 0f);
            distance += speed * dt;
            if (distance >= distances[distances.Length - 1]) BeginDive();
        }

        void BeginDive()
        {
            state = RideState.Dive;
            diveTime = 0f;
            diveStart = path[path.Length - 1] - Vector3.up * 1.08f;
            diveImpact = new Vector3(world.VortexCenter.x, world.SeaY + .12f, world.VortexCenter.z);
            diveDuration = Mathf.Clamp(Vector3.Distance(diveStart, diveImpact) / 21f, .95f, 3.1f);
            if (audioCarry != null) audioCarry.SetDescent(1f, 0f);
        }

        void TickDive(float dt)
        {
            diveTime += dt;
            float t = Mathf.Clamp01(diveTime / diveDuration);
            float fall = t * t;
            Vector3 p = Vector3.Lerp(diveStart, diveImpact, fall);
            Vector3 toCenter = world.VortexCenter + Vector3.down * Mathf.Lerp(4f, 24f, t) - p;
            if (toCenter.sqrMagnitude < .01f) toCenter = Vector3.down;
            toCenter.Normalize();
            float heading = Mathf.Atan2(toCenter.x, toCenter.z) * Mathf.Rad2Deg;
            float lookPitch = -Mathf.Asin(Mathf.Clamp(toCenter.y, -1f, 1f)) * Mathf.Rad2Deg;
            float roll = Mathf.Lerp(0f, 28f, t);
            float time = Time.time;
            float shake = Mathf.Lerp(.92f, 1.18f, t);
            float shakeYaw = Mathf.Sin(time * 37f) * 1.3f * shake;
            float shakePitch = Mathf.Sin(time * 43f + 1.7f) * 1.1f * shake;
            float shakeRoll = Mathf.Sin(time * 29f) * 2.2f * shake;
            walker.SetVortexPose(p, heading + shakeYaw, lookPitch + shakePitch,
                roll + shakeRoll, Mathf.Lerp(RiderEyeHeight, .24f, t));
            ApplySpeedEffects(dt, 1f);
            float approachWater = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.60f, 1f, t));
            if (audioCarry != null) audioCarry.SetDescent(1f, approachWater);
            if (t >= 1f) BeginSubmerged();
        }

        void BeginSubmerged()
        {
            state = RideState.Current;
            currentTime = 0f;
            submergedAmount = 1f;
            Vector3 impact = new Vector3(diveImpact.x, world.SeaY, diveImpact.z);
            world.PlaySplash(impact);
            walker.SetVortexPose(diveImpact - Vector3.up * .25f, 0f, 35f, 12f, 1.1f);
            if (passage != null) passage.SetSlideImmersion(true);
            else if (effects != null) effects.Enter();
            if (audioCarry != null) audioCarry.EnterWater();
            if (display != null) display.SetExternalImmersion(1f);
        }

        void TickCurrent(float dt)
        {
            currentTime += dt;
            const float duration = 5.2f;
            float u = Mathf.Clamp01(currentTime / duration);
            float ease = Mathf.SmoothStep(0f, 1f, u);
            Vector3 offset = diveImpact - world.VortexCenter;
            offset.y = 0f;
            float startAngle = Mathf.Atan2(offset.x, offset.z);
            float startRadius = Mathf.Max(2.5f, new Vector2(offset.x, offset.z).magnitude);
            float angle = startAngle + u * Mathf.PI * 2f * 2.7f;
            float radius = Mathf.Lerp(startRadius, 1.25f, ease);
            float depth = Mathf.Lerp(.9f, 88f, u * u);
            Vector3 p = world.VortexCenter + new Vector3(
                Mathf.Sin(angle) * radius, -depth, Mathf.Cos(angle) * radius);
            float heading = Mathf.Atan2(Mathf.Cos(angle), -Mathf.Sin(angle)) * Mathf.Rad2Deg;
            float lookPitch = Mathf.Lerp(18f, 56f, ease);
            float roll = Mathf.Lerp(12f, 48f, ease);
            walker.SetVortexPose(p, heading, lookPitch, roll, 1.15f);

            if (world.Wind != null)
            {
                world.Wind.volume = Mathf.MoveTowards(world.Wind.volume, 0f, dt * .85f);
                if (world.Wind.volume <= .001f && world.Wind.isPlaying) world.Wind.Stop();
            }
            if (display != null)
            {
                display.SpeedBlur = Mathf.MoveTowards(display.SpeedBlur, 0f, dt * 1.5f);
                display.WindBlur = Mathf.MoveTowards(display.WindBlur, 0f, dt * 1.8f);
                display.AbyssDarkness = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.20f, .90f, u));
            }
            if (walker.View != null)
                walker.View.fieldOfView = Mathf.Lerp(walker.View.fieldOfView, 68f,
                    1f - Mathf.Exp(-dt * 2f));

            // Start the black fade around 70% of the current so the last
            // part of the spiral plays underneath the fade to Atacarejo.
            if (!transitionStarted && u >= .70f)
            {
                transitionStarted = true;
                StartCoroutine(FinishRoutine());
            }
        }

        void ApplySpeedEffects(float dt, float norm)
        {
            if (display != null)
            {
                display.SpeedBlur = Mathf.Lerp(display.SpeedBlur,
                    Mathf.Lerp(.04f, .82f, norm), 1f - Mathf.Exp(-dt * 4f));
                display.WindBlur = Mathf.Lerp(display.WindBlur,
                    Mathf.Lerp(.08f, .58f, norm), 1f - Mathf.Exp(-dt * 3.2f));
            }
            if (walker != null && walker.View != null)
                walker.View.fieldOfView = Mathf.Lerp(walker.View.fieldOfView,
                    Mathf.Lerp(world.BaseFieldOfView, 86f, norm), 1f - Mathf.Exp(-dt * 2.2f));
            if (world.Wind != null && world.Wind.clip != null)
            {
                if (!world.Wind.isPlaying)
                {
                    world.Wind.time = TobogaTransitionWorld.DescentStartSeconds;
                    world.Wind.Play();
                }
                float target = Mathf.Lerp(.22f, .95f, norm) * world.AudioVolume;
                world.Wind.volume = Mathf.MoveTowards(world.Wind.volume, target, dt * 2.6f);
                world.Wind.pitch = Mathf.Lerp(.85f, 1.22f, norm);
            }
        }

        IEnumerator FinishRoutine()
        {
            FreezerArrival.RequestArrival();
            if (PhaseTransition.Go(new PhaseDestination
                { scenePath = AtacarejoWorld.ScenePath, useSceneSpawn = true }, Color.black)) yield break;
            transitionStarted = false;
            if (display != null)
            {
                display.SpeedBlur = 0f;
                display.WindBlur = 0f;
                display.AbyssDarkness = 0f;
                display.SetExternalImmersion(0f);
            }
            if (passage != null) passage.SetSlideImmersion(false);
            else if (effects != null) effects.Emerge();
            if (audioCarry != null) audioCarry.Shutdown();
            if (walker != null) walker.EndTraversal();
            state = RideState.Idle;
        }
    }
}
