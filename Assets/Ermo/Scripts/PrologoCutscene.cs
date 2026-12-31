using System.Collections;
using UnityEngine;

namespace Ermo
{
    // The prologue is a first-person film from the first frame to the last:
    // the camera is the passenger's own eyes. He walks the hall, passes the
    // catraca, crosses the gate, reaches the bus, watches the door swing open,
    // climbs the stairs, walks the aisle, sets the backpack down and sits.
    // Nothing here is playable; Enter/Esc skips straight to the seat, where the
    // sleep sequence takes over.
    public sealed class PrologoCutscene : MonoBehaviour
    {
        private FirstPersonWalker walker;
        private PrologoWorld world;
        private PrologoSequence sequence;
        private PrologoAudio audio;
        private PauseMenu menu;

        // The walk before a cut fades out on its last steps and the walk after
        // it fades in already moving, so the passenger never stands still
        // between shots.
        private const float CutFadeOut = 1.1f;
        private const float CutFadeIn = 1f;
        private const float BusEyeHeight = 1.50f;

        private float black = 1f;
        private string caption;
        private float captionUntil, stepTimer, walkPhase;
        private bool skipping, finished, releaseMenu;
        private GUIStyle captionStyle, skipStyle;

        public void Initialize(FirstPersonWalker player, PrologoWorld station, PrologoSequence sleep,
            PrologoAudio sound, PauseMenu pause)
        {
            walker = player;
            world = station;
            sequence = sleep;
            audio = sound;
            menu = pause;
            if (walker != null) walker.InputLocked = true;
            if (menu != null) menu.Blocked = true;
        }

        private void Start()
        {
            if (walker != null && world != null) StartCoroutine(WaitThenPlay());
        }

        private IEnumerator WaitThenPlay()
        {
            while (MultiplayerSession.IsBlockedByActiveNetwork && !MultiplayerSession.BothReady)
                yield return null;
            yield return Play();
        }

        private void Update()
        {
            if (finished || walker == null) return;
            // The film owns the camera, so the controller stays inert: no
            // gravity or depenetration while the camera is inside the coach.
            // BeginTraversal refuses while the player is still "waking up", so
            // it is retried until the walker accepts it.
            if (!walker.TraversalActive) walker.BeginTraversal(true);
            bool networked = MultiplayerSession.IsBlockedByActiveNetwork;
            if (networked && MultiplayerSession.ConsumeCutsceneSkip()) skipping = true;
            if ((!networked || MultiplayerSession.BothReady) &&
                (GameInput.SubmitPressed() || GameInput.CancelPressed()))
            {
                if (!skipping && networked) MultiplayerSession.RequestCutsceneSkip();
                skipping = true;
            }
        }

        // Unblock the pause screen one frame after the film so the Esc that
        // skipped it does not open the menu on the same press.
        private void LateUpdate()
        {
            if (!releaseMenu) return;
            releaseMenu = false;
            if (menu != null) menu.Blocked = false;
        }

        private IEnumerator Play()
        {
            // Fade in already walking into the hall.
            var walkStart = world.HallStart;
            Pose(walkStart, 6f, -2f, 1.65f);
            for (float time = 0f; time < 1.2f; time += Time.deltaTime)
            {
                if (skipping) break;
                black = 1f - Mathf.Clamp01(time / 1.1f);
                yield return null;
            }
            black = 0f;
            if (skipping) { yield return EndFilm(); yield break; }

            // 1. The hall.
            if (audio != null) audio.PlayPA(0, .28f);
            Caption("RODOVIÁRIA MUNICIPAL · 14:32", 5f);
            yield return Walk(walkStart, world.HallEnd, 5.0f, 6f, -2f, -2f, -3f, cutOut: true);
            if (skipping) { yield return EndFilm(); yield break; }

            // Corte 1 com fade antigo: escurece no fim do saguão e clareia
            // já em movimento na catraca.
            yield return CutTo(world.CatracaStart, 0f, -5f);
            yield return null;
            if (skipping) { yield return EndFilm(); yield break; }

            Caption("PASSAGEM · TRANSBROTHERS · BOX 2 · 14:40", 6f);
            float busYaw = PrologoWorld.BusYaw;
            // One continuous walk from the turnstile across the platform to
            // the coach door: no mid-route black frames or extra cuts.
            yield return WalkRoute(new[]
            {
                world.CatracaStart, world.CatracaEnd, world.PlatformStart,
                world.PlatformEnd, world.BusApproach
            }, 14f, 0f, busYaw - 8f, -5f, -3f, cutIn: true);
            if (skipping) { yield return EndFilm(); yield break; }

            Caption("PLATAFORMA 2 · EMBARQUE PELO BOX 2", 4f);
            // Smooth approach: the door starts opening while the passenger is
            // still a few steps away and the body turns only near the end.
            yield return ApproachBus();
            if (skipping) { yield return EndFilm(); yield break; }

            // Brief settling beat in front of the open door.
            for (float time = 0f; time < .3f; time += Time.deltaTime)
            {
                if (skipping) break;
                PoseWithRoll(world.BusStop, world.BusDoorYaw, -9f, 0f, 1.65f);
                yield return null;
            }
            if (skipping) { yield return EndFilm(); yield break; }

            // Approach and climb the stairs, still in his eyes.
            yield return Board();
            if (skipping) { yield return EndFilm(); yield break; }

            // Corte 2 com fade antigo: a subida já escureceu; troca para o
            // corredor em preto e clareia enquanto ele começa a andar.
            world.ShowInterior();
            Pose(world.BusAisleStart, busYaw + 180f, -3f, BusEyeHeight);
            yield return null;
            if (skipping) { yield return EndFilm(); yield break; }

            yield return Walk(world.BusAisleStart, world.BusAisleEnd, 3.8f,
                busYaw + 180f, busYaw + 180f, -3f, -5f, cutIn: true, eyeHeight: BusEyeHeight);
            if (skipping) { yield return EndFilm(); yield break; }

            // Turn to seat 14.
            yield return Look(world.BusAisleEnd, busYaw + 180f, world.BusDoorYaw, -5f, -16f, .6f,
                BusEyeHeight);
            if (skipping) { yield return EndFilm(); yield break; }

            // Set the backpack on the floor.
            yield return BagShot();
            if (skipping) { yield return EndFilm(); yield break; }

            // Sit down.
            yield return SitShot();
            if (skipping) { yield return EndFilm(); yield break; }

            yield return EndFilm();
        }

        // ---------------- shots ----------------

        // A cut between two places. The shot before it has already faded out
        // over its last steps; this only holds the black for a beat and jumps,
        // and the next walk fades back in while the passenger is walking.
        private IEnumerator CutTo(Vector3 feet, float yaw, float pitch)
        {
            black = 1f;
            Pose(feet, yaw, pitch, 1.65f);
            // A single black frame hides the jump; the very next walk is already
            // in motion when the fade-in starts.
            yield return null;
        }

        // Continuous walk through a polyline, keeping the camera moving from
        // the first step to the last without easing to a stop at waypoints.
        private IEnumerator WalkRoute(Vector3[] points, float duration, float yawFrom, float yawTo,
            float pitchFrom, float pitchTo, bool cutIn = false)
        {
            float[] cumulative = new float[points.Length];
            for (int i = 1; i < points.Length; i++)
                cumulative[i] = cumulative[i - 1] + Vector3.Distance(points[i - 1], points[i]);
            float total = cumulative[cumulative.Length - 1];
            float speed = duration > .01f ? total / duration : 0f;
            float stepInterval = Mathf.Clamp(.85f / Mathf.Max(speed, .2f), .48f, .85f);
            stepTimer = 0f;
            for (float time = 0f; time < duration; time += Time.deltaTime)
            {
                if (skipping) yield break;
                float u = Mathf.Clamp01(time / duration);
                if (cutIn) black = Mathf.Clamp01(1f - time / CutFadeIn);
                float k = 1f - Mathf.Pow(1f - u, 1.5f);
                float distance = total * k;
                int segment = 0;
                while (segment < points.Length - 2 && distance > cumulative[segment + 1]) segment++;
                float span = Mathf.Max(.0001f, cumulative[segment + 1] - cumulative[segment]);
                float local = Mathf.Clamp01((distance - cumulative[segment]) / span);
                Vector3 feet = Vector3.Lerp(points[segment], points[segment + 1], local);
                walkPhase += Time.deltaTime * speed * 5.6f;
                StepBob(ref feet);
                float yaw = Mathf.LerpAngle(yawFrom, yawTo, k) + Mathf.Sin(walkPhase * .5f) * .7f;
                float pitch = Mathf.Lerp(pitchFrom, pitchTo, k) + Mathf.Sin(walkPhase) * .35f;
                Pose(feet, yaw, pitch, 1.65f);

                stepTimer += Time.deltaTime;
                if (stepTimer > stepInterval)
                {
                    stepTimer = 0f;
                    if (audio != null) audio.PlayStep();
                }
                yield return null;
            }
            if (cutIn) black = 0f;
            Pose(points[points.Length - 1], yawTo, pitchTo, 1.65f);
        }

        private IEnumerator Walk(Vector3 fromFeet, Vector3 toFeet, float duration,
            float yawFrom, float yawTo, float pitchFrom, float pitchTo,
            bool cutIn = false, bool cutOut = false, float eyeHeight = 1.65f)
        {
            float speed = duration > .01f ? Vector3.Distance(fromFeet, toFeet) / duration : 0f;
            float stepInterval = Mathf.Clamp(.85f / Mathf.Max(speed, .2f), .48f, .85f);
            stepTimer = 0f;
            for (float time = 0f; time < duration; time += Time.deltaTime)
            {
                if (skipping) yield break;
                // Motion starts at full speed and eases down to the stop, so the
                // fade-in always lands on a shot that is clearly walking.
                float u = Mathf.Clamp01(time / duration);
                float k = 1f - Mathf.Pow(1f - u, 1.6f);
                Vector3 feet = Vector3.Lerp(fromFeet, toFeet, k);
                walkPhase += Time.deltaTime * speed * 5.6f;
                StepBob(ref feet);

                if (cutIn) black = Mathf.Clamp01(1f - time / CutFadeIn);
                if (cutOut) black = Mathf.Max(black, Mathf.Clamp01(1f - (duration - time) / CutFadeOut));

                float yaw = Mathf.LerpAngle(yawFrom, yawTo, k) + Mathf.Sin(walkPhase * .5f) * .7f;
                float pitch = Mathf.Lerp(pitchFrom, pitchTo, k) + Mathf.Sin(walkPhase) * .35f;
                Pose(feet, yaw, pitch, eyeHeight);

                stepTimer += Time.deltaTime;
                if (stepTimer > stepInterval)
                {
                    stepTimer = 0f;
                    if (audio != null) audio.PlayStep();
                }
                yield return null;
            }
            if (cutIn || cutOut) black = cutOut ? 1f : 0f;
            Pose(toFeet, yawTo, pitchTo, eyeHeight);
        }

        private IEnumerator Look(Vector3 feet, float yawFrom, float yawTo, float pitchFrom, float pitchTo,
            float duration, float eyeHeight = 1.65f)
        {
            for (float time = 0f; time < duration; time += Time.deltaTime)
            {
                if (skipping) yield break;
                float k = Mathf.SmoothStep(0f, 1f, time / duration);
                Pose(feet, Mathf.LerpAngle(yawFrom, yawTo, k), Mathf.Lerp(pitchFrom, pitchTo, k), eyeHeight);
                yield return null;
            }
            Pose(feet, yawTo, pitchTo, eyeHeight);
        }

        private IEnumerator ApproachBus()
        {
            Vector3 from = world.BusApproach;
            Vector3 to = world.BusStop;
            float yawFrom = PrologoWorld.BusYaw - 8f;
            float yawTo = world.BusDoorYaw;
            const float pitchFrom = -3f, pitchTo = -9f;
            const float duration = 3.8f;
            float averageSpeed = Mathf.Max(Vector3.Distance(from, to) / duration, .1f);
            float yawStartTime = duration * .2f;
            float doorTime = duration * .56f;
            bool doorOpened = false;
            Vector3 previous = from;
            stepTimer = 0f;

            for (float time = 0f; time < duration; time += Time.deltaTime)
            {
                if (skipping) yield break;
                float u = Mathf.Clamp01(time / duration);
                float k = Mathf.SmoothStep(0f, 1f, u);
                Vector3 feet = Vector3.Lerp(from, to, k);

                float planar = new Vector2(feet.x - previous.x, feet.z - previous.z).magnitude;
                previous = feet;
                float speed = Time.deltaTime > .0001f ? planar / Time.deltaTime : 0f;
                float speedNorm = Mathf.Clamp01(speed / averageSpeed);
                walkPhase += planar * 5.6f;
                float bob = Mathf.Sin(walkPhase) * Mathf.Sin(walkPhase) * .022f * speedNorm;
                feet.y += bob;

                float turn = Mathf.Clamp01((time - yawStartTime) / Mathf.Max(.01f, duration - yawStartTime));
                float turnK = Mathf.SmoothStep(0f, 1f, turn);
                float yaw = Mathf.LerpAngle(yawFrom, yawTo, turnK);
                float pitch = Mathf.Lerp(pitchFrom, pitchTo, k) +
                    Mathf.Sin(walkPhase) * .25f * speedNorm;
                float roll = Mathf.Sin(walkPhase * .5f) * .65f * speedNorm;
                PoseWithRoll(feet, yaw, pitch, roll, 1.65f);

                if (!doorOpened && time >= doorTime)
                {
                    doorOpened = true;
                    world.SetBusDoorOpen(1f);
                    if (audio != null) audio.PlayDoor();
                }

                stepTimer += Time.deltaTime;
                if (stepTimer > Mathf.Lerp(.85f, .55f, speedNorm))
                {
                    stepTimer = 0f;
                    if (audio != null) audio.PlayStep(.11f);
                }
                yield return null;
            }

            if (!doorOpened)
            {
                world.SetBusDoorOpen(1f);
                if (audio != null) audio.PlayDoor();
            }
            PoseWithRoll(to, yawTo, pitchTo, 0f, 1.65f);
        }

        private IEnumerator Board()
        {
            // The imported coach has a high cabin: the door sill is at 0.53
            // and the aisle at 1.28, with treads at 0.68, 0.85 and 1.01 just
            // inside the door. Climb them as one continuous path, turning to
            // the aisle while the black closes, so the interior cut matches
            // the heading without a hidden spin.
            Vector3 sill = world.BusSillFeet;
            Vector3 top = world.BusTopFeet;
            var path = new[]
            {
                world.BusStop,
                sill,
                Vector3.Lerp(sill, top, .25f) + Vector3.up * .01f,
                Vector3.Lerp(sill, top, .5f) + Vector3.up * .01f,
                Vector3.Lerp(sill, top, .75f) + Vector3.up * .01f,
                top
            };
            float[] cumulative = new float[path.Length];
            for (int i = 1; i < path.Length; i++)
                cumulative[i] = cumulative[i - 1] + Vector3.Distance(path[i - 1], path[i]);
            float total = cumulative[cumulative.Length - 1];
            const float duration = 3.2f;
            float averageSpeed = Mathf.Max(total / duration, .1f);
            float startYaw = world.BusDoorYaw;
            float endYaw = PrologoWorld.BusYaw + 180f;
            Vector3 previous = world.BusStop;
            stepTimer = 0f;

            for (float time = 0f; time < duration; time += Time.deltaTime)
            {
                if (skipping) yield break;
                float u = Mathf.Clamp01(time / duration);
                float k = Mathf.SmoothStep(0f, 1f, u);
                float distance = total * k;
                int segment = 0;
                while (segment < path.Length - 2 && distance > cumulative[segment + 1]) segment++;
                float span = Mathf.Max(.0001f, cumulative[segment + 1] - cumulative[segment]);
                float local = Mathf.Clamp01((distance - cumulative[segment]) / span);
                Vector3 feet = Vector3.Lerp(path[segment], path[segment + 1], local);

                float moved = Vector3.Distance(feet, previous);
                previous = feet;
                float speed = Time.deltaTime > .0001f ? moved / Time.deltaTime : 0f;
                float speedNorm = Mathf.Clamp01(speed / averageSpeed);
                walkPhase += moved * 6.2f;
                feet.y += Mathf.Sin(walkPhase) * Mathf.Sin(walkPhase) * .018f * speedNorm;

                float turn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - .42f) / .58f));
                float yaw = Mathf.LerpAngle(startYaw, endYaw, turn);
                float lookDown = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / .38f));
                float lookUp = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - .42f) / .58f));
                float pitch = Mathf.Lerp(-9f, -15f, lookDown);
                pitch = Mathf.Lerp(pitch, -3f, lookUp);
                float roll = Mathf.Sin(walkPhase * .5f) * .55f * speedNorm;
                float eye = Mathf.Lerp(1.65f, BusEyeHeight, k);
                PoseWithRoll(feet, yaw, pitch, roll, eye);

                // The black starts after the feet are on the first treads and
                // fully covers the last step and the turn.
                float dark = Mathf.Clamp01((time - duration * .52f) / (duration * .3f));
                black = Mathf.Max(black, dark);
                if (time < duration - Time.deltaTime)
                {
                    stepTimer += Time.deltaTime;
                    if (stepTimer > .34f)
                    {
                        stepTimer = 0f;
                        if (audio != null) audio.PlayStep(.10f);
                    }
                }
                yield return null;
            }

            black = 1f;
            PoseWithRoll(top, endYaw, -3f, 0f, BusEyeHeight);
            if (audio != null) audio.PlayStep(.11f);
        }

        private IEnumerator BagShot()
        {
            Vector3 feet = world.BusAisleEnd;
            float faceSeat = world.BusDoorYaw;
            bool bagDropped = false;
            for (float time = 0f; time < 1.9f; time += Time.deltaTime)
            {
                if (skipping) yield break;
                float phase = time / 1.9f;
                float bend = phase < .35f ? Mathf.SmoothStep(0f, 1f, phase / .35f)
                    : phase < .58f ? 1f
                    : Mathf.SmoothStep(1f, 0f, (phase - .58f) / .42f);
                if (!bagDropped && bend > .85f)
                {
                    bagDropped = true;
                    if (world.Bus != null) world.Bus.ShowBackpack();
                    if (audio != null) audio.PlayRustle();
                }
                Pose(feet, faceSeat, Mathf.Lerp(-16f, -58f, bend),
                    Mathf.Lerp(BusEyeHeight, 1.05f, bend));
                yield return null;
            }
            Pose(feet, faceSeat, -16f, BusEyeHeight);
        }

        private IEnumerator SitShot()
        {
            Vector3 from = world.BusAisleEnd;
            Vector3 seat = world.Bus != null ? world.Bus.SeatFeet : world.BusSeatFallback;
            for (float time = 0f; time < 1.3f; time += Time.deltaTime)
            {
                if (skipping) yield break;
                float k = Mathf.SmoothStep(0f, 1f, time / 1.3f);
                Pose(Vector3.Lerp(from, seat, k),
                    Mathf.LerpAngle(world.BusDoorYaw, PrologoWorld.BusYaw, k),
                    Mathf.Lerp(-16f, -5f, k),
                    Mathf.Lerp(BusEyeHeight, 1.12f, k));
                yield return null;
            }
            Pose(seat, PrologoWorld.BusYaw, -5f, 1.12f);
        }

        // ---------------- transition into the interior ----------------

        // Cut into the bus: the door shot fades out, the switch happens in
        // black, and the aisle walk fades back in already walking.
        private IEnumerator FlashCut(System.Action action)
        {
            float from = black;
            for (float time = 0f; time < .3f; time += Time.deltaTime)
            {
                black = Mathf.Lerp(from, 1f, Mathf.Clamp01(time / .3f));
                yield return null;
            }
            black = 1f;
            action?.Invoke();
            for (float time = 0f; time < .08f; time += Time.deltaTime)
                yield return null;
        }

        private IEnumerator EndFilm()
        {
            for (float time = 0f; time < .45f; time += Time.deltaTime)
            {
                black = Mathf.Clamp01(time / .45f);
                yield return null;
            }
            black = 1f;
            world.SetBusDoorOpen(0f);

            // If the film was skipped before boarding, make sure the cabin is
            // the one the player wakes into.
            world.ShowInterior();
            if (world.Bus != null) world.Bus.ShowBackpack();

            if (walker != null && world != null && world.Bus != null)
            {
                walker.InputLocked = false;
                walker.BeginTraversal(true);
                walker.SetSlidePose(world.Bus.SeatFeet, PrologoWorld.BusYaw, -5f, 1.12f);
            }
            if (sequence != null) sequence.BeginSleepSequence();

            finished = true;
            releaseMenu = true;
            for (float time = 0f; time < .8f; time += Time.deltaTime)
            {
                black = 1f - Mathf.Clamp01(time / .8f);
                yield return null;
            }
            black = 0f;
        }

        // ---------------- camera ----------------

        private void StepBob(ref Vector3 feet)
        {
            float step = Mathf.Sin(walkPhase);
            feet.y += step * step * .022f;
        }

        private void Pose(Vector3 feet, float yaw, float pitch, float eyeHeight)
        {
            if (walker == null) return;
            walker.SetSlidePose(feet, yaw, pitch, eyeHeight);
            if (walker.ViewOrientation != null)
                walker.ViewOrientation.localRotation =
                    Quaternion.Euler(pitch, 0f, Mathf.Sin(walkPhase * .5f) * .8f);
        }

        private void PoseWithRoll(Vector3 feet, float yaw, float pitch, float roll, float eyeHeight)
        {
            if (walker == null) return;
            walker.SetSlidePose(feet, yaw, pitch, eyeHeight);
            if (walker.ViewOrientation != null)
                walker.ViewOrientation.localRotation = Quaternion.Euler(pitch, 0f, roll);
        }

        private void Caption(string text, float seconds)
        {
            caption = text;
            captionUntil = Time.time + seconds;
        }

        private void OnGUI()
        {
            if (captionStyle == null)
            {
                captionStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 12, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold
                };
                skipStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, alignment = TextAnchor.MiddleRight };
            }

            Matrix4x4 previous = GUI.matrix;
            float scale = Mathf.Clamp(Screen.height / 800f, .8f, 1.8f);
            GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
            float width = Screen.width / scale, height = Screen.height / scale;
            float bar = height * .10f;

            if (!finished)
            {
                GUI.color = Color.black;
                GUI.DrawTexture(new Rect(0f, 0f, width, bar), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(0f, height - bar, width, bar), Texture2D.whiteTexture);
            }

            if (black > .001f)
            {
                GUI.color = new Color(0f, 0f, 0f, black);
                GUI.DrawTexture(new Rect(0f, 0f, width, height), Texture2D.whiteTexture);
            }

            GUI.color = Color.white;
            GUI.matrix = previous;
        }
    }
}
