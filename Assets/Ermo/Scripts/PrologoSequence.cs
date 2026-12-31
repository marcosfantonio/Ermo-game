using UnityEngine;

namespace Ermo
{
    // The last stretch of the prologue: earbuds, drive, sleep, waking to the
    // bus rattling to a crash, and the plunge into the Sítios.
    public sealed class PrologoSequence : MonoBehaviour
    {
        private enum Stage
        {
            Waiting, Earbuds, Departure, Ride, Sleep, BusRattle, Crash, CrashBlack, Done
        }

        private FirstPersonWalker walker;
        private PrologoWorld world;
        private PrologoAudio audio;
        private PixelDisplay display;

        private Stage stage = Stage.Waiting;
        private float stageTime;
        private float blackAmount;
        private bool seated;
        private float seatYaw, seatPitch = -5f, seatRoll;
        private bool autoFrame;
        private float autoFrameUntil;
        private float vibration;
        private float wakeFromPitch, wakeFromYaw, wakeAutoPitch, wakeAutoYaw;
        private Vector3 lastSeatedFeet;
        private bool arriving, tookOff;
        private string caption;
        private float captionUntil;
        private GUIStyle captionStyle;
        private float nextTimelineSendAt;

        public int StageIndex => (int)stage;
        public float StageTime => stageTime;
        public bool InSeatStage => stage >= Stage.Earbuds && stage <= Stage.CrashBlack;
        public float SeatVibration => vibration;
        public float SeatLookYaw => seatYaw;
        public float SeatLookPitch => seatPitch;

        private const float IgnitionHold = 1.1f;
        private const float SleepDuration = 6.0f;
        private const float SleepFadeStart = .5f;
        private const float SleepFadeDuration = 3.5f;
        private const float RattleDuration = 8.0f;
        private const float WakeDuration = .9f;
        private const float CrashDuration = 1.4f;
        // PhaseTransition still fades out for 1.6 s before loading, so this
        // hold plus that fade totals the requested 5 s of black.
        private const float CrashBlackDuration = 5.0f - 1.6f;

        public void Initialize(FirstPersonWalker player, PrologoWorld station, PrologoAudio sound,
            PixelDisplay lens = null)
        {
            walker = player;
            world = station;
            audio = sound;
            display = lens;
        }

        // Called by the opening film the moment the passenger sits down.
        public void BeginSleepSequence()
        {
            seated = true;
            seatYaw = 0f;
            seatPitch = -5f;
            seatRoll = 0f;
            vibration = 0f;
            stage = Stage.Earbuds;
            stageTime = 0f;
            ApplySeatedPose();
        }

        private void Update()
        {
            if (walker == null || world == null || stage == Stage.Waiting) return;
            if (walker.MenuOpen) return;

            if (MultiplayerSession.IsBlockedByActiveNetwork)
            {
                if (MultiplayerSession.IsHost)
                {
                    if (Time.unscaledTime >= nextTimelineSendAt)
                    {
                        nextTimelineSendAt = Time.unscaledTime + .08f;
                        MultiplayerSession.SendPrologueTimeline((int)stage, stageTime);
                    }
                }
                else
                {
                    ApplyRemoteTimeline();
                }
            }

            float dt = Mathf.Min(Time.deltaTime, .05f);
            stageTime += dt;

            switch (stage)
            {
                case Stage.Earbuds:
                    UpdateSeatedLook(dt);
                    if (stageTime > 2.2f) BeginDeparture();
                    break;

                case Stage.Departure:
                    UpdateSeatedLook(dt);
                    UpdateDeparture(dt);
                    break;

                case Stage.Ride:
                    UpdateSeatedLook(dt);
                    UpdateRide();
                    if (stageTime > 7.5f) BeginSleep();
                    break;

                case Stage.Sleep:
                    UpdateSleep(dt);
                    break;

                case Stage.BusRattle:
                    UpdateBusRattle(dt);
                    break;

                case Stage.Crash:
                    UpdateCrash(dt);
                    break;

                case Stage.CrashBlack:
                    if (stageTime > CrashBlackDuration) LoadSitios();
                    break;

                case Stage.Done:
                    break;
            }
        }

        // The host owns the prologue timeline. The client only corrects drift
        // and fast-forwards if the host is already in a later stage.
        private void ApplyRemoteTimeline()
        {
            if (!MultiplayerSession.TryGetPrologueTimeline(out int remoteStage, out float remoteTime,
                    out float receivedAt)) return;
            if (Time.unscaledTime - receivedAt > 2f) return;
            int localStage = (int)stage;
            if (remoteStage < localStage) return;
            if (remoteStage > localStage)
            {
                AdvanceToStage(remoteStage, remoteTime);
                return;
            }
            float diff = remoteTime - stageTime;
            if (Mathf.Abs(diff) > .22f) stageTime = Mathf.Max(0f, remoteTime);
        }

        private void AdvanceToStage(int target, float time)
        {
            int guard = 0;
            while ((int)stage < target && guard++ < 12)
            {
                switch (stage)
                {
                    case Stage.Waiting:
                        BeginSleepSequence();
                        break;
                    case Stage.Earbuds:
                        BeginDeparture();
                        break;
                    case Stage.Departure:
                        stage = Stage.Ride;
                        stageTime = 0f;
                        break;
                    case Stage.Ride:
                        BeginSleep();
                        break;
                    case Stage.Sleep:
                        blackAmount = 1f;
                        BeginBusRattle();
                        break;
                    case Stage.BusRattle:
                        blackAmount = 0f;
                        BeginCrash();
                        break;
                    case Stage.Crash:
                        blackAmount = 1f;
                        stage = Stage.CrashBlack;
                        stageTime = 0f;
                        break;
                    case Stage.CrashBlack:
                        LoadSitios();
                        break;
                    default:
                        stage = (Stage)target;
                        break;
                }
            }
            if ((int)stage == target) stageTime = Mathf.Max(0f, time);
        }

        // ---------------- seated look ----------------

        private void UpdateSeatedLook(float dt)
        {
            if (!seated) return;
            Vector2 look = GameInput.LookDelta(dt);
            if (autoFrame)
            {
                if (look.sqrMagnitude > .0001f || Time.time > autoFrameUntil) autoFrame = false;
                else
                {
                    seatYaw = Mathf.MoveTowards(seatYaw, -68f, dt * 52f);
                    seatPitch = Mathf.MoveTowards(seatPitch, 0f, dt * 28f);
                }
            }
            seatYaw = Mathf.Clamp(seatYaw + look.x, -84f, 84f);
            seatPitch = Mathf.Clamp(seatPitch - look.y, -72f, 72f);
            ApplySeatedPose();
        }

        private void ApplySeatedPose()
        {
            if (!seated || world.Bus == null || walker.ViewOrientation == null) return;
            Vector3 feet = world.Bus.SeatFeet;
            lastSeatedFeet = feet;
            float time = Time.time;
            if (vibration > .001f)
            {
                feet += Vector3.up * (Mathf.Sin(time * 26f) * .006f + Mathf.Sin(time * 11.3f) * .003f) * vibration;
                feet += Vector3.right * (Mathf.Sin(time * 17f) * .004f) * vibration;
            }
            walker.SetSlidePose(feet, PrologoWorld.BusYaw + seatYaw, seatPitch, 1.12f);
            float roll = seatRoll + (Mathf.Sin(time * 3.1f) * .35f + Mathf.Sin(time * 17f) * .12f) * vibration;
            walker.ViewOrientation.localRotation = Quaternion.Euler(seatPitch, 0f, roll);
        }

        // ---------------- the ride ----------------

        private void BeginDeparture()
        {
            if (display != null) display.Ethereal = 0f;
            audio.SetMuffled(false);
            audio.SetMuffledCutoff(22000f);
            audio.PlayEngineStart();
            audio.StartEngine();
            audio.SetEngine(.28f);
            audio.SetRoad(0f);
            audio.SetDrive(0f);
            autoFrame = true;
            autoFrameUntil = Time.time + 3.2f;
            stage = Stage.Departure;
            stageTime = 0f;
            tookOff = false;
            blackAmount = 0f;
            caption = "PLATAFORMA 2   O ônibus parte para JOÃO PESSOA.";
            captionUntil = Time.time + 4f;
            world.Road.SetSpeed(0f);
        }

        private void UpdateDeparture(float dt)
        {
            vibration = Mathf.MoveTowards(vibration, 1.2f, dt * .9f);
            if (!tookOff && stageTime >= IgnitionHold)
            {
                tookOff = true;
                audio.PlayTakeOff();
            }
            float u = Mathf.Clamp01((stageTime - IgnitionHold) / 5.5f);
            if (tookOff)
            {
                audio.SetRoad(Mathf.Lerp(.18f, .28f, u));
                audio.SetEngine(Mathf.Lerp(.28f, .36f, u));
                audio.SetDrive(Mathf.Lerp(.2f, .36f, u));
                world.Road.SetSpeed(Mathf.Lerp(16f, 28f, u));
            }
            else
            {
                audio.SetRoad(0f);
                audio.SetEngine(.28f);
                audio.SetDrive(0f);
                world.Road.SetSpeed(0f);
            }
            if (stageTime > IgnitionHold + 5.5f)
            {
                stage = Stage.Ride;
                stageTime = 0f;
            }
        }

        private void UpdateRide()
        {
            float u = Mathf.Clamp01(stageTime / 7.5f);
            vibration = 1.2f;
            audio.SetEngine(Mathf.Lerp(.36f, .46f, u));
            audio.SetRoad(Mathf.Lerp(.28f, .38f, u));
            audio.SetDrive(Mathf.Lerp(.36f, .5f, u));
            world.Road.SetSpeed(Mathf.Lerp(28f, 40f, u));
        }

        // ---------------- falling asleep ----------------

        private void BeginSleep()
        {
            stage = Stage.Sleep;
            stageTime = 0f;
            caption = null;
            autoFrame = false;
            if (display != null) display.Ethereal = 0f;
            audio.SetMuffled(false);
            audio.SetMuffledCutoff(22000f);
        }

        private void UpdateSleep(float dt)
        {
            seatPitch = Mathf.MoveTowards(seatPitch, 26f, dt * 9f);
            seatYaw = Mathf.MoveTowards(seatYaw, 0f, dt * 10f);
            vibration = Mathf.MoveTowards(vibration, 2.2f, dt * .5f);
            ApplySeatedPose();

            float u = Mathf.Clamp01(stageTime / SleepDuration);
            float fast = u * u;
            audio.SetEngine(Mathf.Lerp(.46f, 1f, u));
            audio.SetRoad(Mathf.Lerp(.38f, .95f, u));
            audio.SetDrive(Mathf.Lerp(.5f, 1f, fast));
            world.Road.SetSpeed(Mathf.Lerp(40f, 95f, fast));
            if (display != null)
                display.Ethereal = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(stageTime / (SleepDuration * .8f)));

            float fade = Mathf.Clamp01((stageTime - SleepFadeStart) / SleepFadeDuration);
            blackAmount = fade * fade * (3f - 2f * fade);

            if (stageTime > SleepDuration)
            {
                blackAmount = 1f;
                BeginBusRattle();
            }
        }

        // ---------------- waking to the rattling bus ----------------

        private void BeginBusRattle()
        {
            stage = Stage.BusRattle;
            stageTime = 0f;
            blackAmount = 1f;
            wakeFromPitch = seatPitch;
            wakeFromYaw = seatYaw;
            wakeAutoPitch = seatPitch;
            wakeAutoYaw = seatYaw;
            seatRoll = 0f;
            vibration = 1.6f;
            if (display != null) display.Ethereal = 0f;
            audio.SetMuffled(false);
            audio.SetMuffledCutoff(22000f);
            audio.BeginRattle();
            if (world.Bus != null) world.Bus.HidePassengers();
        }

        private void UpdateBusRattle(float dt)
        {
            blackAmount = Mathf.MoveTowards(blackAmount, 0f, dt / .55f);
            float wakeU = Mathf.Clamp01(stageTime / WakeDuration);
            float ease = 1f - Mathf.Pow(1f - wakeU, 3f);
            float targetPitch = Mathf.Lerp(wakeFromPitch, -5f, ease) - Mathf.Sin(wakeU * Mathf.PI) * 6f;
            float targetYaw = Mathf.LerpAngle(wakeFromYaw, 0f, ease);
            seatPitch += targetPitch - wakeAutoPitch;
            seatYaw += Mathf.DeltaAngle(wakeAutoYaw, targetYaw);
            wakeAutoPitch = targetPitch;
            wakeAutoYaw = targetYaw;

            float u = Mathf.Clamp01(stageTime / RattleDuration);
            float shake = Mathf.Clamp01(u * .78f + Mathf.Pow(u, 8f) * .55f);
            vibration = Mathf.Lerp(1.6f, 9.5f, shake);
            audio.SetRattle(shake);
            UpdateSeatedLook(dt);

            if (stageTime > RattleDuration)
            {
                blackAmount = 0f;
                BeginCrash();
            }
        }

        private void BeginCrash()
        {
            stage = Stage.Crash;
            stageTime = 0f;
            if (world.Road != null) world.Road.Brake(70f);
            audio.CutEngine();
            audio.PlayBrake();
            audio.PlayCrash();
        }

        private void UpdateCrash(float dt)
        {
            float u = Mathf.Clamp01(stageTime / CrashDuration);
            float thrown = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(stageTime / (CrashDuration * .55f)));
            vibration = Mathf.Lerp(18f, 0f, u);
            Vector3 feet = world.Bus != null ? world.Bus.SeatFeet : lastSeatedFeet;
            Vector3 forward = Quaternion.Euler(0f, PrologoWorld.BusYaw, 0f) * Vector3.forward;
            feet += forward * (thrown * 1.25f);
            feet += Vector3.up * (Mathf.Sin(thrown * Mathf.PI) * .12f);
            float time = Time.time;
            if (vibration > .001f)
            {
                feet += Vector3.up * (Mathf.Sin(time * 26f) * .006f + Mathf.Sin(time * 11.3f) * .003f) * vibration;
                feet += Vector3.right * (Mathf.Sin(time * 17f) * .004f) * vibration;
            }
            float pitch = Mathf.Lerp(seatPitch, 38f, thrown);
            float roll = Mathf.Sin(u * 18f) * 6f * (1f - u) + Mathf.Sin(time * 22f) * 2f * (1f - u);
            walker.SetSlidePose(feet, PrologoWorld.BusYaw + seatYaw, pitch, 1.12f);
            walker.ViewOrientation.localRotation = Quaternion.Euler(pitch, 0f, roll);
            float dark = Mathf.Clamp01(stageTime / (CrashDuration * .65f));
            blackAmount = dark * dark * (3f - 2f * dark);

            if (stageTime >= CrashDuration)
            {
                blackAmount = 1f;
                stage = Stage.CrashBlack;
                stageTime = 0f;
            }
        }

        private void LoadSitios()
        {
            arriving = true;
            if (display != null) { display.SpeedBlur = 0f; display.FallBlur = 0f; display.RevealFlash = 0f; }
            GameSession.ArrivingFromPrologue = true;
            PhaseTransition.Go(new PhaseDestination
            {
                scenePath = PhaseDestination.SitioScene,
                useSceneSpawn = true
            }, Color.black);
            stage = Stage.Done;
        }

        // ---------------- overlays ----------------

        private void OnGUI()
        {
            if (walker == null) return;
            if (captionStyle == null)
                captionStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 12, alignment = TextAnchor.MiddleCenter, wordWrap = true, fontStyle = FontStyle.Bold
                };

            float scale = Mathf.Clamp(Screen.height / 800f, .8f, 1.8f);
            GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
            float width = Screen.width / scale, height = Screen.height / scale;

            if (blackAmount > .001f)
            {
                GUI.color = new Color(0f, 0f, 0f, blackAmount);
                GUI.DrawTexture(new Rect(0f, 0f, width, height), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }
        }
    }
}
