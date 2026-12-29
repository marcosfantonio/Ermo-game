using System.Collections;
using UnityEngine;

namespace Ermo
{
    // The loading-dock elevators of the false exit and the special elevator
    // at the back of cold room 13. Both share the same rig: call, enter, the
    // side panel inside starts the trip, and the doors always finish closing
    // before any animation begins. The player keeps free mouse look while the
    // ride camera shakes/floats, so the view is never stuck on the panel.
    //   Normal: ten seconds of ride music and metal shaking after the doors
    //           close, then the arrival ding and the doors reopen in the same
    //           vestibule.
    //   SchoolDescent: ten seconds of ride music and shaking with the lights
    //           still on, then the cab goes dark with red emergency lights and
    //           really free-falls down the shaft dug under the market floor;
    //           at the impact the cab and the player brake together with a
    //           violent jolt and strong motion blur, car_crash rings, the
    //           screen fades and the school wakes the player lying down.
    public sealed class AtacarejoElevator : MonoBehaviour
    {
        public enum Mode { Normal, SchoolDescent }

        public enum State
        {
            Closed, Opening, Open, Closing, ReadyInside,
            RidingNormal, Descending, Finished
        }

        const float DefaultDoorSeconds = 1.15f;
        const float AutoCloseDelay = .35f;
        const float RideAudioSeconds = 10f;
        const float DescendingStartSeconds = 20f;
        const float FinalFadeSeconds = .85f;

        static AudioClip elevatorDoorClip, elevatorSoundClip, metalShakingClip;
        static AudioClip descendingClip, crashClip, lightFlickerClip, lightZapClip;

        // The door animation lasts exactly as long as the recorded door cue.
        static float DoorSeconds =>
            elevatorDoorClip != null && elevatorDoorClip.length > .05f
                ? elevatorDoorClip.length
                : DefaultDoorSeconds;

        AtacarejoElevatorRig rig;
        Mode mode;
        State state;
        float doorOpen;
        bool autoCloseArmed;
        bool pendingTravel;
        float insideTimer;
        float cabDrop;

        Transform leftDoor, rightDoor, cabVisual;
        Vector3 leftClosed, rightClosed;
        Renderer indicator;
        Light cabin;
        float cabinBaseline;
        bool cabinBaselineEnabled;
        Color panelBaseEmission;
        Vector3 cabRestPosition;
        Quaternion cabRestRotation = Quaternion.identity;
        MaterialPropertyBlock indicatorBlock;
        MaterialPropertyBlock originalIndicatorBlock;
        bool hasOriginalIndicator;

        AudioSource effectsSource, doorSource, rideSoundSource, shakingSource;
        AudioSource descentSource, lightFlickerSource, lightZapSource;

        FirstPersonWalker rideWalker;
        PauseMenu ridePause;
        PixelDisplay rideDisplay;
        Vector3 ridePosition;
        bool ridePrevInputLocked;
        bool ridePrevPauseBlocked;
        float ridePrevSpeedBlur, ridePrevWindBlur, ridePrevFallBlur, ridePrevAbyssDarkness;

        public Mode ElevatorMode => mode;
        public State CurrentState => state;
        public float DoorOpen => doorOpen;
        public AtacarejoElevatorRig Rig => rig;
        public bool IsOpening => state == State.Opening;
        public bool IsOpen => state == State.Open || state == State.Opening || state == State.Closing ||
            state == State.RidingNormal || state == State.Descending;
        public bool IsTraveling => state == State.RidingNormal || state == State.Descending;
        public string Prompt => PromptFor(false);

        public void Configure(AtacarejoElevatorRig elevatorRig, Mode elevatorMode)
        {
            rig = elevatorRig;
            mode = elevatorMode;
            if (rig == null) return;
            leftDoor = rig.LeftDoor;
            rightDoor = rig.RightDoor;
            leftClosed = rig.LeftClosed;
            rightClosed = rig.RightClosed;
            cabVisual = rig.CabVisual;
            if (cabVisual != null)
            {
                cabRestPosition = cabVisual.localPosition;
                cabRestRotation = cabVisual.localRotation;
            }
            indicator = rig.Indicator;
            cabin = rig.CabinLight;
            cabinBaseline = rig.CabinIntensity;
            cabinBaselineEnabled = cabin != null && cabin.enabled;
            panelBaseEmission = rig.PanelEmission;
            if (indicator != null)
            {
                originalIndicatorBlock = new MaterialPropertyBlock();
                indicator.GetPropertyBlock(originalIndicatorBlock);
                hasOriginalIndicator = true;
            }
            if (elevatorDoorClip == null) elevatorDoorClip = Resources.Load<AudioClip>("Ermo/Audio/elevator_door");
            if (elevatorSoundClip == null) elevatorSoundClip = Resources.Load<AudioClip>("Ermo/Audio/elevator_sound");
            if (metalShakingClip == null) metalShakingClip = Resources.Load<AudioClip>("Ermo/Audio/metal-shaking");
            if (descendingClip == null) descendingClip = Resources.Load<AudioClip>("Ermo/Audio/descendo");
            if (crashClip == null) crashClip = Resources.Load<AudioClip>("Ermo/Audio/car_crash");
            if (lightFlickerClip == null) lightFlickerClip = Resources.Load<AudioClip>("Ermo/Audio/crepitacao_luz");
            if (lightZapClip == null) lightZapClip = Resources.Load<AudioClip>("Ermo/Audio/estalo_luz");
            state = State.Closed;
            doorOpen = 0f;
            autoCloseArmed = false;
            pendingTravel = false;
            insideTimer = 0f;
            cabDrop = 0f;
            rig.SetEmergencyLighting(false);
            ApplyDoors();
            SetIndicator(new Color(1f, .42f, .12f));
        }

        bool InternalPanelState =>
            state == State.Opening || state == State.Open || state == State.Closing || state == State.ReadyInside;

        public string PromptFor(bool inside)
        {
            if (rig == null) return null;
            var market = AtacarejoWorld.Instance;
            if (market == null || market.Looping || market.Departing || PhaseTransition.Busy) return null;
            if (!inside)
                return state == State.Closed ? $"Aperte {GameInput.InteractPrompt} para chamar o elevador" : null;
            if (!InternalPanelState || pendingTravel || !PlayerFullyInside()) return null;
            return mode == Mode.SchoolDescent
                ? $"Aperte {GameInput.InteractPrompt} para descer"
                : $"Aperte {GameInput.InteractPrompt} para subir";
        }

        public bool Use(bool inside)
        {
            var market = AtacarejoWorld.Instance;
            if (rig == null || market == null || !market.Started ||
                market.Looping || market.Departing || PhaseTransition.Busy) return false;
            if (!inside)
            {
                if (state != State.Closed) return false;
                BeginOpening(true, true);
                return true;
            }
            if (!InternalPanelState || pendingTravel || !PlayerFullyInside()) return false;
            var walker = market.Walker;
            if (walker == null) return false;
            if (mode == Mode.SchoolDescent && !market.CanLeaveToNextPhase) return false;
            if (state == State.ReadyInside && doorOpen <= 0f)
            {
                StartTravel(walker, market);
                return true;
            }
            // Pressed while the doors are still open or rolling: queue the
            // trip and let the doors finish closing before any animation.
            pendingTravel = true;
            if (state == State.Open || state == State.Opening) BeginClosing(market);
            return true;
        }

        void StartTravel(FirstPersonWalker walker, AtacarejoWorld market)
        {
            pendingTravel = false;
            BeginRideControls(walker);
            if (mode == Mode.SchoolDescent)
            {
                state = State.Descending;
                StartCoroutine(RideSchoolDescent(walker, market));
            }
            else
            {
                state = State.RidingNormal;
                StartCoroutine(RideNormal(walker));
            }
        }

        void BeginOpening(bool armAutoClose, bool playCall)
        {
            state = State.Opening;
            autoCloseArmed = armAutoClose;
            pendingTravel = false;
            insideTimer = 0f;
            SetIndicator(new Color(.32f, 1f, .45f));
            if (playCall) PlayElevatorDoor("door_open", .75f, true);
        }

        void BeginClosing(AtacarejoWorld market)
        {
            state = State.Closing;
            insideTimer = 0f;
            SetIndicator(new Color(.95f, .85f, .25f));
            PlayElevatorDoor("door_close", .9f, false);
        }

        void Update()
        {
            if (rig == null) return;
            float dt = Time.unscaledDeltaTime;
            switch (state)
            {
                case State.Opening:
                    doorOpen = Mathf.Min(1f, doorOpen + dt / DoorSeconds);
                    ApplyDoors();
                    if (doorOpen >= 1f)
                    {
                        if (doorSource != null) doorSource.Stop();
                        state = State.Open;
                        insideTimer = 0f;
                    }
                    break;
                case State.Open:
                {
                    var market = AtacarejoWorld.Instance;
                    if (market == null || market.Walker == null) break;
                    if (autoCloseArmed && PlayerFullyInside())
                    {
                        insideTimer += dt;
                        if (insideTimer >= AutoCloseDelay) BeginClosing(market);
                    }
                    else
                    {
                        insideTimer = 0f;
                        if (!autoCloseArmed && !PlayerFullyInside()) autoCloseArmed = true;
                    }
                    break;
                }
                case State.Closing:
                    if (!PlayerFullyInside())
                    {
                        pendingTravel = false;
                        state = State.Opening;
                        autoCloseArmed = true;
                        insideTimer = 0f;
                        PlayElevatorDoor("door_open", .75f, true);
                        break;
                    }
                    doorOpen = Mathf.Max(0f, doorOpen - dt / DoorSeconds);
                    ApplyDoors();
                    if (doorOpen <= 0f)
                    {
                        if (doorSource != null) doorSource.Stop();
                        state = State.ReadyInside;
                        autoCloseArmed = false;
                        SetIndicator(new Color(.95f, .55f, .18f));
                        if (pendingTravel)
                        {
                            pendingTravel = false;
                            var market = AtacarejoWorld.Instance;
                            var walker = market != null ? market.Walker : null;
                            if (walker != null &&
                                (mode != Mode.SchoolDescent || market.CanLeaveToNextPhase))
                                StartTravel(walker, market);
                        }
                    }
                    break;
            }
        }

        bool PlayerFullyInside()
        {
            var market = AtacarejoWorld.Instance;
            Transform player = market != null ? market.Player : null;
            if (player == null) return false;
            Vector3 local = transform.InverseTransformPoint(player.position);
            return local.z >= .40f && local.z <= 1.62f && Mathf.Abs(local.x) <= .73f;
        }

        void ApplyDoors()
        {
            float ease = doorOpen * doorOpen * (3f - 2f * doorOpen);
            if (leftDoor != null)
                leftDoor.localPosition = leftClosed + Vector3.left * (AtacarejoElevatorRig.DoorSlide * ease);
            if (rightDoor != null)
                rightDoor.localPosition = rightClosed + Vector3.right * (AtacarejoElevatorRig.DoorSlide * ease);
        }

        void BeginRideControls(FirstPersonWalker walker)
        {
            rideWalker = walker;
            ridePosition = walker.transform.position;
            ridePrevInputLocked = walker.InputLocked;
            ridePause = walker.GetComponent<PauseMenu>();
            if (ridePause == null) ridePause = walker.GetComponentInParent<PauseMenu>();
            ridePrevPauseBlocked = ridePause != null && ridePause.Blocked;
            rideDisplay = walker.GetComponentInParent<PixelDisplay>();
            if (rideDisplay != null)
            {
                ridePrevSpeedBlur = rideDisplay.SpeedBlur;
                ridePrevWindBlur = rideDisplay.WindBlur;
                ridePrevFallBlur = rideDisplay.FallBlur;
                ridePrevAbyssDarkness = rideDisplay.AbyssDarkness;
            }
            // Traversal locks movement and interaction but not the mouse look:
            // the player can keep looking around during the animations.
            walker.InputLocked = false;
            if (!walker.TraversalActive) walker.BeginTraversal(false);
            if (ridePause != null) ridePause.Blocked = true;
        }

        void ApplyElevatorLight(bool lit, float level)
        {
            if (cabin != null)
            {
                cabin.enabled = lit;
                cabin.intensity = lit ? cabinBaseline * level : 0f;
            }
            if (rig != null) rig.SetPanelEmission(lit ? panelBaseEmission * level : Color.black);
        }

        void RestoreElevatorLighting()
        {
            StopLightFlickerAudio();
            StopRideAudio();
            if (descentSource != null) descentSource.Stop();
            if (cabin != null)
            {
                cabin.enabled = cabinBaselineEnabled;
                cabin.intensity = cabinBaseline;
            }
            if (rig != null)
            {
                rig.SetEmergencyLighting(false);
                rig.RestorePanelEmission();
            }
        }

        void StopLightFlickerAudio()
        {
            if (lightFlickerSource != null) lightFlickerSource.Stop();
            if (lightZapSource != null) lightZapSource.Stop();
        }

        void SetRideBlur(float amount, float impact = 0f)
        {
            if (rideDisplay == null) return;
            amount = Mathf.Clamp01(amount);
            impact = Mathf.Clamp01(impact);
            rideDisplay.SpeedBlur = Mathf.Lerp(ridePrevSpeedBlur,
                Mathf.Lerp(1.25f, 1.80f, impact), amount);
            rideDisplay.WindBlur = Mathf.Lerp(ridePrevWindBlur,
                Mathf.Lerp(1.35f, 2.10f, impact), amount);
            rideDisplay.FallBlur = Mathf.Lerp(ridePrevFallBlur,
                Mathf.Lerp(.80f, 1.35f, impact), amount);
            rideDisplay.AbyssDarkness = Mathf.Lerp(ridePrevAbyssDarkness,
                Mathf.Lerp(.14f, .24f, impact), amount);
        }

        void RestoreRideBlur()
        {
            if (rideDisplay == null) return;
            rideDisplay.SpeedBlur = ridePrevSpeedBlur;
            rideDisplay.WindBlur = ridePrevWindBlur;
            rideDisplay.FallBlur = ridePrevFallBlur;
            rideDisplay.AbyssDarkness = ridePrevAbyssDarkness;
            rideDisplay = null;
        }

        void RestoreRideControls(bool restorePose)
        {
            if (rideWalker != null)
            {
                if (restorePose)
                {
                    rideWalker.ViewOrientation.localPosition = Vector3.up * 1.65f;
                    rideWalker.ViewOrientation.localRotation = Quaternion.Euler(rideWalker.LookPitch, 0f, 0f);
                    rideWalker.SetTraversalPose(ridePosition, rideWalker.LookPitch, 0f);
                }
                rideWalker.EndTraversal();
                rideWalker.InputLocked = ridePrevInputLocked;
            }
            if (ridePause != null) ridePause.Blocked = ridePrevPauseBlocked;
        }

        void SetRideCamera(float amp, float time, float eyeHeight, float absolutePitch, float roll,
            float shakeScale = 1f)
        {
            if (rideWalker == null || rideWalker.ViewOrientation == null) return;
            float sx = Mathf.Sin(time * 37f) * .014f * amp * shakeScale;
            float sy = Mathf.Abs(Mathf.Sin(time * 29f)) * .012f * amp * shakeScale;
            float pitchShake = Mathf.Sin(time * 33f) * 1.2f * amp * shakeScale;
            float rollShake = Mathf.Sin(time * 24f) * 1.0f * amp * shakeScale;
            float pitch = Mathf.Clamp(absolutePitch + pitchShake, -82f, 82f);
            rideWalker.ViewOrientation.localPosition =
                Vector3.up * (eyeHeight - cabDrop) + new Vector3(sx, sy, 0f);
            rideWalker.ViewOrientation.localRotation = Quaternion.Euler(pitch, 0f, roll + rollShake);
        }

        void RestoreCabinVisual()
        {
            cabDrop = 0f;
            if (cabVisual == null) return;
            cabVisual.localPosition = cabRestPosition;
            cabVisual.localRotation = cabRestRotation;
        }

        void SetCabinVisual(float x, float y, float roll, float pitch)
        {
            if (cabVisual == null) return;
            cabVisual.localPosition = cabRestPosition + new Vector3(x, y - cabDrop, 0f);
            cabVisual.localRotation = cabRestRotation * Quaternion.Euler(pitch, 0f, roll);
        }

        void SetIndicator(Color color)
        {
            if (indicator == null) return;
            if (indicatorBlock == null) indicatorBlock = new MaterialPropertyBlock();
            indicator.GetPropertyBlock(indicatorBlock);
            indicatorBlock.SetColor("_EmissionColor", color);
            indicator.SetPropertyBlock(indicatorBlock);
        }

        void RestoreIndicator()
        {
            if (indicator == null) return;
            if (hasOriginalIndicator)
                indicator.SetPropertyBlock(originalIndicatorBlock);
            else
                indicator.SetPropertyBlock(null);
        }

        void EnsureAudio()
        {
            if (effectsSource == null)
                effectsSource = AtacarejoAudio.Source(transform, "Efeitos do elevador", null, false);
            if (doorSource == null)
                doorSource = AtacarejoAudio.Source(transform, "Porta do elevador", elevatorDoorClip, false);
            if (rideSoundSource == null)
                rideSoundSource = AtacarejoAudio.Source(transform, "Som do elevador",
                    elevatorSoundClip != null ? elevatorSoundClip : AtacarejoSounds.ElevatorMotor, true);
            if (shakingSource == null)
                shakingSource = AtacarejoAudio.Source(transform, "Chacoalhada de metal do elevador",
                    metalShakingClip, true);
            if (descentSource == null)
                descentSource = AtacarejoAudio.Source(transform, "Vento da queda do elevador",
                    descendingClip != null ? descendingClip : AtacarejoSounds.ElevatorMotor, true);
            if (lightFlickerSource == null)
                lightFlickerSource = AtacarejoAudio.Source(transform, "Crepitação das luzes do elevador",
                    lightFlickerClip != null ? lightFlickerClip : AtacarejoSounds.Buzz, true);
            if (lightZapSource == null)
                lightZapSource = AtacarejoAudio.Source(transform, "Estalo das luzes do elevador",
                    lightZapClip, false);
        }

        static float VolumeOf(AtacarejoWorld market)
        {
            return market != null && market.Sound != null ? market.Sound.Volume : .7f;
        }

        void PlayElevatorDoor(string fallbackDoor, float gain, bool opening)
        {
            var market = AtacarejoWorld.Instance;
            EnsureAudio();
            if (doorSource != null && elevatorDoorClip != null)
            {
                doorSource.Stop();
                doorSource.clip = elevatorDoorClip;
                doorSource.loop = false;
                // Partial reversals keep the cue synced to the remaining travel:
                // the full clip always lasts exactly one full door animation.
                float start = (opening ? doorOpen : 1f - doorOpen) * elevatorDoorClip.length;
                doorSource.time = Mathf.Clamp(start, 0f, Mathf.Max(0f, elevatorDoorClip.length - .01f));
                doorSource.pitch = 1f;
                doorSource.volume = VolumeOf(market) * gain;
                doorSource.Play();
                return;
            }
            if (market != null && market.Sound != null)
                market.Sound.PlayDoor(fallbackDoor, gain);
        }

        void StartRideAudio(float volume)
        {
            if (effectsSource != null) effectsSource.Stop();
            if (rideSoundSource != null)
            {
                rideSoundSource.clip = elevatorSoundClip != null ? elevatorSoundClip : AtacarejoSounds.ElevatorMotor;
                rideSoundSource.loop = true;
                rideSoundSource.time = 0f;
                rideSoundSource.pitch = 1f;
                rideSoundSource.volume = volume;
                rideSoundSource.Play();
            }
            if (shakingSource != null)
            {
                shakingSource.Stop();
                shakingSource.clip = metalShakingClip;
                shakingSource.loop = true;
                shakingSource.time = 0f;
                shakingSource.pitch = 1f;
                shakingSource.volume = volume;
                if (shakingSource.clip != null) shakingSource.Play();
            }
        }

        void SetRideAudio(float volume, float u)
        {
            if (rideSoundSource != null)
                rideSoundSource.volume = volume * Mathf.Lerp(.70f, .95f, u);
            if (shakingSource != null)
                shakingSource.volume = volume * Mathf.Lerp(.45f, .85f, u);
        }

        void StopRideAudio()
        {
            if (rideSoundSource != null) rideSoundSource.Stop();
            if (shakingSource != null) shakingSource.Stop();
        }

        void PlayDing(AtacarejoWorld market)
        {
            EnsureAudio();
            if (effectsSource != null)
            {
                effectsSource.volume = VolumeOf(market);
                effectsSource.PlayOneShot(AtacarejoSounds.ElevatorDing, .9f);
            }
        }

        void PlayCrash(AtacarejoWorld market)
        {
            if (market == null) return;
            if (crashClip != null)
            {
                var source = AtacarejoAudio.Source(market.transform, "Impacto do elevador", crashClip, false);
                source.volume = VolumeOf(market);
                source.Play();
                Destroy(source.gameObject, crashClip.length + .5f);
            }
            else if (market.Sound != null)
                market.Sound.PlayDoor("car_crash", 1f);
        }

        IEnumerator RideNormal(FirstPersonWalker walker)
        {
            var market = AtacarejoWorld.Instance;
            EnsureAudio();
            float volume = VolumeOf(market);
            StartRideAudio(volume);
            float elapsed = 0f;
            while (elapsed < RideAudioSeconds)
            {
                float dt = Time.unscaledDeltaTime;
                elapsed += dt;
                float u = Mathf.Clamp01(elapsed / RideAudioSeconds);
                float amp = Mathf.Lerp(.35f, 1f, u);
                float look = walker != null ? walker.LookPitch : 0f;
                SetRideCamera(amp, elapsed, 1.65f, look, 0f);
                SetCabinVisual(Mathf.Sin(elapsed * 37f) * .006f * amp,
                    Mathf.Abs(Mathf.Sin(elapsed * 26f)) * .007f * amp,
                    Mathf.Sin(elapsed * 21f) * .35f * amp, 0f);
                float blinkRate = Mathf.Lerp(5.5f, 11f, u);
                bool blinkOn = Mathf.Repeat(elapsed * blinkRate, 1f) < .56f;
                float flicker = .84f + .16f * Mathf.Sin(elapsed * 71f);
                ApplyElevatorLight(blinkOn, blinkOn ? .95f + .25f * flicker : 0f);
                SetIndicator(blinkOn
                    ? Color.Lerp(new Color(1f, .55f, .14f), new Color(.95f, .88f, .35f),
                        Mathf.PingPong(elapsed * 3f, 1f))
                    : Color.black);
                SetRideAudio(volume, u);
                yield return null;
            }

            StopRideAudio();
            PlayDing(market);
            SetIndicator(new Color(.32f, 1f, .45f));
            ApplyElevatorLight(true, 1.15f);
            RestoreCabinVisual();
            RestoreElevatorLighting();
            RestoreIndicator();
            RestoreRideBlur();
            RestoreRideControls(true);
            rideWalker = null;
            state = State.Opening;
            doorOpen = 0f;
            autoCloseArmed = false;
            pendingTravel = false;
            insideTimer = 0f;
            PlayElevatorDoor("door_open", .8f, true);
        }

        IEnumerator RideSchoolDescent(FirstPersonWalker walker, AtacarejoWorld market)
        {
            PhaseDestination destination = market.NextPhase;
            AsyncOperation load = destination != null && destination.IsValid
                ? PhaseTransition.Preload(destination)
                : null;
            EnsureAudio();
            float volume = VolumeOf(market);
            if (market.Announcer != null) market.Announcer.Silence();
            if (effectsSource != null) effectsSource.Stop();
            StopRideAudio();
            if (descentSource != null) descentSource.Stop();
            if (lightFlickerSource != null) lightFlickerSource.Stop();
            if (lightZapSource != null) lightZapSource.Stop();

            // The special descent holds the lit cab for ten seconds with the
            // ride music and the metal shaking before the lights die and the
            // free fall starts.
            cabDrop = 0f;
            if (rig != null) rig.SetEmergencyLighting(false);
            ApplyElevatorLight(true, 1f);
            StartRideAudio(volume);
            float prelude = 0f;
            while (prelude < RideAudioSeconds)
            {
                float dt = Time.unscaledDeltaTime;
                prelude += dt;
                float u = Mathf.Clamp01(prelude / RideAudioSeconds);
                float amp = Mathf.Lerp(.35f, .95f, u);
                float look = walker != null ? walker.LookPitch : 0f;
                SetRideCamera(amp, prelude, 1.65f, look, 0f);
                SetCabinVisual(Mathf.Sin(prelude * 37f) * .008f * amp,
                    Mathf.Abs(Mathf.Sin(prelude * 26f)) * .008f * amp,
                    Mathf.Sin(prelude * 21f) * .4f * amp, 0f);
                SetRideAudio(volume, u);
                yield return null;
            }
            if (rideSoundSource != null) rideSoundSource.Stop();

            if (descentSource != null)
            {
                descentSource.clip = descendingClip != null ? descendingClip : AtacarejoSounds.ElevatorMotor;
                descentSource.loop = true;
                descentSource.time = descendingClip != null ? DescendingStartSeconds : 0f;
                descentSource.pitch = .82f;
                descentSource.volume = 0f;
                descentSource.Play();
            }
            if (lightFlickerSource != null)
            {
                lightFlickerSource.clip = lightFlickerClip != null ? lightFlickerClip : AtacarejoSounds.Buzz;
                lightFlickerSource.loop = true;
                lightFlickerSource.time = 0f;
                lightFlickerSource.pitch = .84f;
                lightFlickerSource.volume = 0f;
                lightFlickerSource.Play();
            }

            // The cab goes dark the moment the fall begins: the white lamp and
            // the buttons die at once and the red emergency lights take over
            // while the failing lights keep crackling.
            if (rig != null) rig.SetEmergencyLighting(true, 1f);
            ApplyElevatorLight(false, 0f);
            SetIndicator(Color.black);

            // True free fall: the cab accelerates all the way down the dark
            // shaft with blur and shake until the impact near the bottom.
            float elapsed = 0f;
            float fallSpeed = 0f;
            float zapTimer = .07f;
            var lightRandom = new System.Random(1907);
            while (cabDrop < AtacarejoElevatorRig.FreeFallDistance)
            {
                float dt = Time.unscaledDeltaTime;
                elapsed += dt;
                fallSpeed += AtacarejoElevatorRig.FallGravity * dt;
                cabDrop = Mathf.Min(AtacarejoElevatorRig.FreeFallDistance,
                    cabDrop + fallSpeed * dt);
                float u = Mathf.Clamp01(cabDrop / AtacarejoElevatorRig.FreeFallDistance);
                float amp = Mathf.Lerp(.28f, 1.75f, u);
                if (rig != null)
                    rig.SetEmergencyLighting(true,
                        .72f + .28f * Mathf.Sin(elapsed * Mathf.Lerp(5.4f, 15f, u)));
                float look = walker != null ? walker.LookPitch : 0f;
                SetRideCamera(amp, elapsed, 1.65f, look, 0f, Mathf.Lerp(1.05f, 1.4f, u));
                SetCabinVisual(Mathf.Sin(elapsed * 35f) * .014f * amp,
                    Mathf.Sin(elapsed * 28f) * .014f * amp,
                    Mathf.Sin(elapsed * 22f) * .85f * amp,
                    Mathf.Sin(elapsed * 18f) * .35f * amp);
                float blurAmount = Mathf.Clamp01(.35f + .65f * Mathf.Pow(u, .55f));
                SetRideBlur(blurAmount, Mathf.Pow(u, .75f));
                if (descentSource != null)
                {
                    descentSource.volume = Mathf.Clamp01(volume * Mathf.Lerp(.32f, 1f, u));
                    descentSource.pitch = Mathf.Lerp(.78f, 1.62f, Mathf.Pow(u, .8f));
                }
                if (shakingSource != null)
                {
                    shakingSource.volume = Mathf.Clamp01(volume * Mathf.Lerp(.75f, 1f, u));
                    shakingSource.pitch = Mathf.Lerp(1f, 1.38f, Mathf.Pow(u, .8f));
                }
                if (lightFlickerSource != null)
                {
                    float pulse = Mathf.Abs(Mathf.Sin(elapsed * Mathf.Lerp(8f, 20f, u)));
                    lightFlickerSource.volume = volume * Mathf.Lerp(.28f, .85f, u) *
                        Mathf.Lerp(.4f, 1f, pulse);
                    lightFlickerSource.pitch = Mathf.Lerp(.84f, 1.55f, u);
                }
                if (lightZapClip != null && lightZapSource != null)
                {
                    zapTimer -= dt;
                    if (zapTimer <= 0f)
                    {
                        lightZapSource.pitch = .88f + (float)lightRandom.NextDouble() * .24f;
                        float gain = volume * Mathf.Lerp(.22f, .62f, u) *
                            (.75f + (float)lightRandom.NextDouble() * .5f);
                        lightZapSource.PlayOneShot(lightZapClip, Mathf.Clamp01(gain));
                        zapTimer = Mathf.Lerp(.34f, .09f, u) *
                            (.7f + (float)lightRandom.NextDouble() * .6f);
                    }
                }
                yield return null;
            }
            StopLightFlickerAudio();

            // Impact near the tunnel floor: the crash rings and the cab plus
            // the player decelerate together over the final metres with strong
            // motion blur and a violent jolt.
            PlayCrash(market);
            float brakeStartDrop = cabDrop;
            float brakeSpeed = Mathf.Max(fallSpeed, 1f);
            float brakeSeconds = 2f * AtacarejoElevatorRig.ImpactBrakeDistance / brakeSpeed;
            float impactTime = 0f;
            float impactLook = walker != null ? walker.LookPitch : 0f;
            while (impactTime < brakeSeconds)
            {
                float dt = Time.unscaledDeltaTime;
                impactTime += dt;
                float s = Mathf.Clamp01(impactTime / Mathf.Max(brakeSeconds, .01f));
                cabDrop = brakeStartDrop +
                    AtacarejoElevatorRig.ImpactBrakeDistance * (2f * s - s * s);
                float ease = s * s * (3f - 2f * s);
                if (rig != null)
                    rig.SetEmergencyLighting(true, .95f - .35f * s);
                if (descentSource != null)
                {
                    descentSource.volume = Mathf.Clamp01(volume * .85f * (1f - ease));
                    descentSource.pitch = Mathf.Lerp(1.62f, .55f, ease);
                }
                if (shakingSource != null)
                {
                    shakingSource.volume = Mathf.Clamp01(volume * .95f * (1f - .45f * ease));
                    shakingSource.pitch = Mathf.Lerp(1.38f, .78f, ease);
                }
                float amp = Mathf.Lerp(2.2f, .45f, Mathf.Sqrt(s));
                float liveLook = walker != null ? walker.LookPitch : impactLook;
                float eye = Mathf.Lerp(1.65f, .28f, ease);
                float pitch = Mathf.Lerp(liveLook, 18f + (liveLook - impactLook), ease);
                float roll = Mathf.Lerp(0f, 38f, ease);
                SetRideCamera(amp, impactTime, eye, pitch, roll, 1.65f);
                SetCabinVisual(Mathf.Sin(impactTime * 85f) * .02f * amp,
                    Mathf.Sin(impactTime * 72f) * .02f * amp,
                    Mathf.Sin(impactTime * 60f) * 1.7f * amp,
                    Mathf.Sin(impactTime * 50f) * .6f * amp);
                SetRideBlur(1f, Mathf.Lerp(1f, .86f, s));
                yield return null;
            }
            if (descentSource != null) descentSource.Stop();
            cabDrop = AtacarejoElevatorRig.FallDropDistance;

            // Fade out while the impact blur and emergency red still ring.
            var fade = ScreenFade.Instance;
            fade.StartCoroutine(fade.To(1f, FinalFadeSeconds, Color.black));
            float fadeTime = 0f;
            float fadeReference = walker != null ? walker.LookPitch : impactLook;
            while (fadeTime < FinalFadeSeconds + .2f)
            {
                float dt = Time.unscaledDeltaTime;
                fadeTime += dt;
                float fadeU = Mathf.Clamp01(fadeTime / FinalFadeSeconds);
                float endShake = Mathf.Clamp01(1f - fadeTime / .35f);
                float livePitch = walker != null ? walker.LookPitch : fadeReference;
                float pitch = 18f + (livePitch - fadeReference);
                if (rig != null)
                    rig.SetEmergencyLighting(true, .60f + .18f * Mathf.Sin(fadeTime * 28f) * endShake);
                if (shakingSource != null)
                {
                    shakingSource.volume = Mathf.Clamp01(volume * .55f * (1f - fadeU));
                    shakingSource.pitch = Mathf.Lerp(.78f, .52f, fadeU);
                }
                SetRideCamera(endShake, fadeTime, .28f, pitch, 38f);
                SetCabinVisual(0f, 0f, Mathf.Sin(fadeTime * 45f) * .4f * endShake, 0f);
                SetRideBlur(1f, Mathf.Lerp(.70f, .20f, fadeU));
                yield return null;
            }
            StopRideAudio();

            state = State.Finished;
            RestoreRideBlur();
            if (destination != null && destination.scenePath == SchoolWorld.ScenePath)
                SchoolBootstrap.RequestLyingArrival();
            if (market.Announcer != null) market.Announcer.Silence();
            market.HandOffToNextPhase();
            bool started = load != null && destination != null && destination.IsValid &&
                PhaseTransition.ActivatePreloaded(load, destination, Color.black);
            if (!started && !PhaseTransition.Busy && destination != null && destination.IsValid)
                started = PhaseTransition.Go(destination, Color.black);
            if (!started && !PhaseTransition.Busy)
            {
                Debug.LogWarning("Atacarejo: o elevador especial não conseguiu carregar a próxima fase.");
                fade.StartCoroutine(fade.To(0f, .5f, Color.black));
                RestoreCabinVisual();
                RestoreElevatorLighting();
                RestoreIndicator();
                RestoreRideBlur();
                RestoreRideControls(false);
                state = State.ReadyInside;
            }
            rideWalker = null;
        }
    }
}
