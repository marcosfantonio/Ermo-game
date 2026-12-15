using UnityEngine;

namespace Ermo
{
    // Fio da cutscene final: acordar na rua, caminhar até o cansaço vencer,
    // apagar e acordar já sentado no ônibus em movimento. O controle é do
    // jogador só na caminhada; no ônibus resta olhar ao redor. Termina em
    // fade para preto, título ERMO e menu principal.
    public sealed class FinalSequence : MonoBehaviour
    {
        private enum Stage { Waking, Walking, Collapsing, BusWake, Departing, Ending, Leaving, Done }

        public float totalDistance = 100f;

        private FirstPersonWalker walker;
        private FinalStreetWorld street;
        private PrologoWorld busWorld;
        private WorldSettings settings;
        private PauseMenu pauseMenu;
        private FinalAudio streetAudio;
        private PrologoAudio busAudio;

        private Stage stage = Stage.Waking;
        private float stageTime;
        private float walked;
        private float fatigue;
        private float black = 1f;
        private float blink;
        private float blinkElapsed, blinkDuration, nextBlink = 4f;
        private Vector3 lastPosition;

        private Vector3 collapseFrom, collapseTo;
        private float collapseYaw;

        private const float SeatForwardOffset = .44f;

        private float seatedYaw, seatedPitch = -5f, seatedRoll;
        private float busAge;
        private float busBaseFov = 62f;
        private bool keepsakeMoment;
        private float breathAge;
        private bool breathingCut;
        private AudioSource memoryMusic;
        private AudioLowPassFilter memoryMusicFilter;
        private int busBlinkIndex;
        private static readonly float[] BusBlinkTimes = { 1.15f, 2.75f, 5.35f, 8.35f, 10.35f, 13.4f, 15.8f };
        private bool departureOutside;
        private Vector3 departureFeet;
        private Light moonLight;
        private float titleAlpha;
        private bool leaving;

        private GUIStyle titleStyle;
        private GUIStyle subtitleStyle;

        public float Fatigue => fatigue;
        public float Walked => walked;

        // Development shortcut ("pular"): jumps straight from the walk to the
        // collapse that cuts to the coach.
        public bool SkipWalk()
        {
            if (stage != Stage.Walking) return false;
            walked = totalDistance;
            fatigue = 1f;
            BeginCollapse();
            return true;
        }

        public void Initialize(FirstPersonWalker player, FinalStreetWorld streetWorld,
            PrologoWorld roadWorld, WorldSettings configuration, PauseMenu pause)
        {
            walker = player;
            street = streetWorld;
            busWorld = roadWorld;
            settings = configuration;
            pauseMenu = pause;

            walker.InputLocked = true;
            walker.AllowRunning = false;
            walker.SpeedMultiplier = 0f;
            lastPosition = walker.transform.position;
            black = 1f;
            blink = 0f;
            nextBlink = 5f;
            stage = Stage.Waking;
            stageTime = 0f;

            if (pauseMenu != null) pauseMenu.Blocked = false;
            streetAudio = player.gameObject.AddComponent<FinalAudio>();
            streetAudio.Initialize(walker, streetWorld, configuration);
            streetAudio.SetState(0f, false, 0f);
        }

        private void Update()
        {
            if (walker == null || settings == null || stage == Stage.Done) return;
            if (walker.MenuOpen) return;

            float dt = Mathf.Min(Time.deltaTime, .05f);
            if (dt <= 0f) return;
            stageTime += dt;

            switch (stage)
            {
                case Stage.Waking:
                    UpdateWaking();
                    break;
                case Stage.Walking:
                    UpdateWalking(dt);
                    break;
                case Stage.Collapsing:
                    UpdateCollapsing();
                    break;
                case Stage.BusWake:
                    UpdateBusWake(dt);
                    break;
                case Stage.Departing:
                    UpdateDeparting(dt);
                    break;
                case Stage.Ending:
                    UpdateEnding(dt);
                    break;
                case Stage.Leaving:
                    UpdateMemoryMusic(dt, true, true);
                    break;
            }
        }

        // ---------------- street ----------------

        private void UpdateWaking()
        {
            // O próprio walker sobe o olho pelos primeiros 2,2 s; o preto da
            // chegada da Escola some devagar por cima disso.
            float fade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.45f, 2.8f, stageTime));
            black = 1f - fade;
            if (streetAudio != null) streetAudio.SetState(0f, false, 0f);
            if (stageTime >= 3.15f)
            {
                black = 0f;
                stage = Stage.Walking;
                stageTime = 0f;
                walker.InputLocked = false;
                walker.SpeedMultiplier = .52f;
                lastPosition = walker.transform.position;
                nextBlink = Random.Range(4.2f, 6f);
            }
        }

        private void UpdateWalking(float dt)
        {
            Vector3 position = walker.transform.position;
            float dz = position.z - lastPosition.z;
            if (dz > 0f && dz < .6f) walked += dz;
            lastPosition = position;
            fatigue = Mathf.Clamp01(walked / Mathf.Max(1f, totalDistance));

            // 3,3 m/s é o passo padrão do walker. O multiplicador cai de ~1,7 m/s
            // para ~0,75 m/s: os 100 m ficam em torno de 1 minuto e 20 s.
            float scale;
            if (fatigue < .35f) scale = Mathf.Lerp(.52f, .44f, fatigue / .35f);
            else if (fatigue < .75f) scale = Mathf.Lerp(.44f, .33f, (fatigue - .35f) / .4f);
            else scale = Mathf.Lerp(.33f, .23f, (fatigue - .75f) / .25f);
            walker.SpeedMultiplier = scale;

            UpdateBlinks(dt);
            if (streetAudio != null) streetAudio.SetState(fatigue, true, 0f);

            if (walked >= totalDistance || position.z >= street.EndZ - 1.5f)
                BeginCollapse();
        }

        private void UpdateBlinks(float dt)
        {
            if (nextBlink > 0f) nextBlink -= dt;
            if (nextBlink <= 0f && blinkElapsed <= 0f)
            {
                blinkDuration = Mathf.Lerp(.16f, .95f, fatigue) * Random.Range(.85f, 1.15f);
                blinkElapsed = .0001f;
                nextBlink = Mathf.Lerp(Random.Range(5.2f, 8.5f), Random.Range(1.25f, 2.5f), fatigue);
            }
            if (blinkElapsed <= 0f)
            {
                blink = 0f;
                return;
            }
            blinkElapsed += dt;
            float t = Mathf.Clamp01(blinkElapsed / Mathf.Max(.01f, blinkDuration));
            blink = Mathf.Pow(Mathf.Sin(t * Mathf.PI), 1.15f) * Mathf.Lerp(.85f, .98f, fatigue);
            if (t >= 1f)
            {
                blinkElapsed = 0f;
                blink = 0f;
            }
        }

        private void LateUpdate()
        {
            if (walker == null || walker.ViewOrientation == null) return;

            // O ônibus e a estrada se movem no Update do PrologoRoad; a pose
            // do passageiro é reaplicada aqui, depois de todos os Updates,
            // para a câmera acompanhar o banco sem atrasar um quadro (o que
            // a jogava para trás e a fazia tremer dentro do ônibus).
            if (stage == Stage.BusWake)
            {
                ApplySeatedPose(false);
                return;
            }
            if (stage == Stage.Departing || stage == Stage.Ending)
            {
                if (departureOutside) UpdateOutsideCamera();
                else ApplySeatedPose(true);
                return;
            }

            if (stage != Stage.Walking || walker.LookPitch != walker.LookPitch) return;

            // O walker reescreve a pose no Update; aqui entram só o abatimento
            // dos ombros e a rolagem lenta do cansaço.
            float tired = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.2f, 1f, fatigue));
            float time = Time.time;
            float breath = Mathf.Sin(time * Mathf.Lerp(1.5f, 2.6f, tired)) * Mathf.Lerp(.006f, .018f, tired);
            float sway = Mathf.Sin(time * .83f + 1.4f) * Mathf.Lerp(.15f, 2.1f, tired) +
                         Mathf.Sin(time * 1.91f) * Mathf.Lerp(.05f, .65f, tired);
            float droop = Mathf.Lerp(0f, 4.2f, tired);
            walker.ViewOrientation.localPosition = Vector3.up * (1.65f - tired * .11f + breath);
            walker.ViewOrientation.localRotation = Quaternion.Euler(walker.LookPitch + droop, 0f, -sway);
        }

        private void BeginCollapse()
        {
            stage = Stage.Collapsing;
            stageTime = 0f;
            walker.InputLocked = true;
            walker.SpeedMultiplier = 0f;
            if (pauseMenu != null) pauseMenu.Blocked = true;
            collapseFrom = walker.transform.position;
            collapseYaw = walker.transform.eulerAngles.y;
            Vector3 forward = Quaternion.Euler(0f, collapseYaw, 0f) * Vector3.forward;
            Vector3 right = Quaternion.Euler(0f, collapseYaw, 0f) * Vector3.right;
            collapseTo = collapseFrom + forward * .42f + right * .72f;
            collapseTo.y = collapseFrom.y;
            if (streetAudio != null) streetAudio.SetState(1f, false, 0f);
            blink = 0f;
        }

        private void UpdateCollapsing()
        {
            float t = Mathf.Clamp01(stageTime / 3.2f);
            float body = Mathf.SmoothStep(0f, 1f, t);
            Vector3 position = Vector3.Lerp(collapseFrom, collapseTo, body);
            float eye = Mathf.Lerp(1.65f, .2f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .84f, t)));
            float roll = Mathf.Lerp(0f, 76f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.12f, .92f, t)));
            float pitch = Mathf.Lerp(-3f, 11f, body);
            walker.SetVortexPose(position, collapseYaw, pitch, roll, eye);

            float collapse = Mathf.Clamp01(t / .76f);
            if (streetAudio != null) streetAudio.SetState(1f, false, collapse);
            black = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.6f, .94f, t));
            if (t >= 1f) SwitchToBus();
        }

        // ---------------- bus ----------------

        private void SwitchToBus()
        {
            black = 1f;
            blink = 0f;
            if (street != null) street.SetVisible(false);
            if (busWorld == null || !busWorld.Ready)
            {
                Debug.LogError("Despertar: ônibus/rodovia do prólogo não foram construídos.");
                return;
            }
            busWorld.ShowBusOnRoad();
            EnsureMoonLight();
            moonLight.intensity = .42f;

            if (streetAudio != null)
            {
                Destroy(streetAudio);
                streetAudio = null;
            }
            if (walker.View != null && settings != null) walker.View.fieldOfView = settings.fieldOfView;

            busAudio = walker.gameObject.AddComponent<PrologoAudio>();
            busAudio.Initialize(walker, settings, busWorld, false);
            busAudio.StartEngine(false);
            busAudio.SetEngine(.17f);
            busAudio.SetRoad(.15f);

            // Acorda olhando para baixo; o despertar no ônibus é uma sequência
            // scriptada, sem controle do mouse.
            busBaseFov = settings != null ? settings.fieldOfView : 62f;
            if (walker.View != null) walker.View.fieldOfView = busBaseFov;
            seatedYaw = 0f;
            seatedPitch = 58f;
            seatedRoll = 0f;
            busAge = 0f;
            blink = 0f;
            blinkElapsed = 0f;
            busBlinkIndex = 0;
            keepsakeMoment = false;
            breathAge = 0f;
            breathingCut = false;
            departureOutside = false;
            stageTime = 0f;
            stage = Stage.BusWake;
            ApplySeatedPose(false);
        }

        private void UpdateBusWake(float dt)
        {
            busAge += dt;
            UpdateBusBlink(dt);

            float yaw, pitch;
            EvaluateBusCamera(out yaw, out pitch);
            float time = Time.time;
            float wakeSway = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.2f, 4f, busAge));
            float swayYaw = Mathf.Sin(time * 1.17f) * Mathf.Lerp(.5f, 2.2f, wakeSway);
            float swayRoll = Mathf.Sin(time * 1.63f + .7f) * Mathf.Lerp(.35f, 2.4f, wakeSway);
            float breathPitch = keepsakeMoment ? Mathf.Sin((busAge - 11f) * 1.7f) * .75f : 0f;
            seatedYaw = yaw + swayYaw;
            seatedPitch = pitch + breathPitch;
            seatedRoll = swayRoll;

            // O primeiro frame visível já é dentro do ônibus em movimento; a
            // cabeça sobe enquanto o preto some e os olhos piscam devagar.
            float fade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.45f, 2.55f, busAge));
            black = 1f - fade;

            // Aproxima as lembranças no banco ao lado.
            float zoom = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(10.25f, 12.25f, busAge));
            if (walker.View != null) walker.View.fieldOfView = Mathf.Lerp(busBaseFov, 27f, zoom);

            if (!keepsakeMoment && busAge >= 11f) BeginKeepsakeMoment();
            if (keepsakeMoment && busAudio != null && !breathingCut)
            {
                breathAge += dt;
                busAudio.SetBreathing(Mathf.Lerp(.72f, 1f, Mathf.Clamp01(breathAge / 9f)));
            }
            UpdateMemoryMusic(dt, false, false);

            if (busAge >= 17.4f)
            {
                stage = Stage.Departing;
                stageTime = 0f;
                departureOutside = false;
            }
        }

        private void EvaluateBusCamera(out float yaw, out float pitch)
        {
            float photoYaw, photoPitch;
            PhotoLookAngles(out photoYaw, out photoPitch);
            const float downPitch = 58f;
            yaw = 0f;
            pitch = downPitch;
            if (busAge < 1f) return;
            if (busAge < 3f)
            {
                pitch = Mathf.Lerp(downPitch, -4f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, 3f, busAge)));
                return;
            }
            if (busAge < 3.15f) { pitch = -4f; return; }
            if (busAge < 4.3f)
            {
                float s = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3.15f, 4.3f, busAge));
                yaw = Mathf.Lerp(0f, -58f, s);
                pitch = -4f;
                return;
            }
            if (busAge < 5.2f) { yaw = -58f; pitch = -4f; return; }
            if (busAge < 6.35f)
            {
                float s = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(5.2f, 6.35f, busAge));
                yaw = Mathf.Lerp(-58f, 64f, s);
                pitch = Mathf.Lerp(-4f, -2f, s);
                return;
            }
            if (busAge < 7.05f) { yaw = 64f; pitch = -2f; return; }
            if (busAge < 8.25f)
            {
                float s = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(7.05f, 8.25f, busAge));
                yaw = Mathf.Lerp(64f, -80f, s);
                pitch = Mathf.Lerp(-2f, -6f, s);
                return;
            }
            if (busAge < 9.35f) { yaw = -80f; pitch = -6f; return; }
            if (busAge < 11.15f)
            {
                float s = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(9.35f, 11.15f, busAge));
                yaw = Mathf.Lerp(-80f, photoYaw, s);
                pitch = Mathf.Lerp(-6f, photoPitch, s);
                return;
            }
            yaw = photoYaw;
            pitch = photoPitch;
        }

        private void PhotoLookAngles(out float yaw, out float pitch)
        {
            Vector3 eye = new Vector3(PrologoBusInterior.WindowSeatLocalX,
                PrologoBusInterior.FloorY, PrologoBusInterior.SeatLocalZ + SeatForwardOffset) +
                Vector3.up * 1.28f;
            Vector3 photos = new Vector3(-.71f, 1.734f, -.19f);
            Vector3 delta = photos - eye;
            float flat = Mathf.Sqrt(delta.x * delta.x + delta.z * delta.z);
            // As fotos ficam mais à esquerda do que o centro geométrico do
            // conjunto pede; compensa o olhar para a esquerda.
            yaw = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg - 40f;
            pitch = -Mathf.Atan2(delta.y, Mathf.Max(.001f, flat)) * Mathf.Rad2Deg;
        }

        private void UpdateBusBlink(float dt)
        {
            if (blinkElapsed <= 0f && busBlinkIndex < BusBlinkTimes.Length &&
                busAge >= BusBlinkTimes[busBlinkIndex])
            {
                blinkDuration = busBlinkIndex == 0 || busBlinkIndex == BusBlinkTimes.Length - 1 ? .7f : .22f;
                blinkElapsed = .0001f;
                busBlinkIndex++;
            }
            if (blinkElapsed <= 0f)
            {
                blink = 0f;
                return;
            }
            blinkElapsed += dt;
            float t = Mathf.Clamp01(blinkElapsed / Mathf.Max(.01f, blinkDuration));
            blink = Mathf.Pow(Mathf.Sin(t * Mathf.PI), 1.15f) * .95f;
            if (t >= 1f)
            {
                blinkElapsed = 0f;
                blink = 0f;
            }
        }

        private void BeginKeepsakeMoment()
        {
            keepsakeMoment = true;
            breathAge = 0f;
            breathingCut = false;
            if (busAudio != null) busAudio.PlayBreathingHeavy(.72f);
            StartMemoryMusic();
        }

        private void StartMemoryMusic()
        {
            if (memoryMusic != null || walker == null) return;
            var clip = Resources.Load<AudioClip>("Ermo/Audio/balneario");
            if (clip == null)
            {
                Debug.LogWarning("Despertar: música do Balneário ausente em Resources/Ermo/Audio/balneario.");
                return;
            }
            var musicObject = new GameObject("Música do Balneário — lembrança");
            musicObject.transform.SetParent(walker.transform, false);
            memoryMusic = musicObject.AddComponent<AudioSource>();
            memoryMusic.clip = clip;
            memoryMusic.loop = true;
            memoryMusic.playOnAwake = false;
            memoryMusic.spatialBlend = 0f;
            memoryMusic.volume = 0f;
            memoryMusicFilter = musicObject.AddComponent<AudioLowPassFilter>();
            memoryMusicFilter.cutoffFrequency = 700f;
            memoryMusicFilter.lowpassResonanceQ = .6f;
            memoryMusic.Play();
        }

        private void StopMemoryMusic()
        {
            if (memoryMusic != null)
            {
                memoryMusic.Stop();
                Destroy(memoryMusic.gameObject);
            }
            memoryMusic = null;
            memoryMusicFilter = null;
        }

        private void UpdateMemoryMusic(float dt, bool open, bool fadeOut)
        {
            if (memoryMusic == null) return;
            float master = settings != null ? settings.audioVolume : 1f;
            float target = fadeOut ? 0f : (open ? .5f : .16f) * master;
            float speed = fadeOut ? .4f * master : (open ? .35f : .18f);
            memoryMusic.volume = Mathf.MoveTowards(memoryMusic.volume, target, dt * speed);
            if (memoryMusicFilter != null)
            {
                float cutoff = open ? 22000f : 700f;
                memoryMusicFilter.cutoffFrequency = Mathf.MoveTowards(memoryMusicFilter.cutoffFrequency,
                    cutoff, dt * (open ? 30000f : 500f));
            }
        }

        // ---------------- the coach leaving ----------------

        private void UpdateDeparting(float dt)
        {
            if (!departureOutside)
            {
                black = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .55f, stageTime));
                if (keepsakeMoment && busAudio != null && !breathingCut)
                {
                    breathAge += dt;
                    busAudio.SetBreathing(Mathf.Lerp(.72f, 1f, Mathf.Clamp01(breathAge / 9f)));
                }
                UpdateMemoryMusic(dt, false, false);
                if (stageTime >= .55f) EnterOutside();
                return;
            }

            if (keepsakeMoment && busAudio != null && !breathingCut)
            {
                breathAge += dt;
                busAudio.SetBreathing(Mathf.Lerp(.72f, 1f, Mathf.Clamp01(breathAge / 9f)));
                if (stageTime >= 1.05f)
                {
                    breathingCut = true;
                    busAudio.StopBreathing();
                }
            }
            UpdateMemoryMusic(dt, true, false);
            float fadeIn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .95f, stageTime - .55f));
            black = 1f - fadeIn;

            // O nome surge sobre a estrada enquanto o ônibus se afasta.
            if (stageTime < 2.2f) titleAlpha = 0f;
            else if (stageTime < 3.4f)
                titleAlpha = Mathf.SmoothStep(0f, 1f, (stageTime - 2.2f) / 1.2f);
            else if (stageTime < 7.1f) titleAlpha = 1f;
            else titleAlpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(7.1f, 8.2f, stageTime));

            if (stageTime >= 8.2f)
            {
                stage = Stage.Ending;
                stageTime = 0f;
                titleAlpha = 0f;
            }
        }

        private void EnterOutside()
        {
            departureOutside = true;
            Transform root = busWorld != null && busWorld.Bus != null ? busWorld.Bus.Root : null;
            Vector3 forward = root != null
                ? Vector3.ProjectOnPlane(root.forward, Vector3.up).normalized
                : Vector3.forward;
            if (forward.sqrMagnitude < .01f) forward = Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            Vector3 origin = root != null
                ? root.position
                : new Vector3(PrologoRoad.CorridorX, 0f, 226f);
            departureFeet = origin - forward * 8.5f + right * 5.4f;
            departureFeet.y = .06f;
            black = 1f;

            if (busAudio != null) busAudio.FadeOutEngine();
            if (walker.View != null && settings != null) walker.View.fieldOfView = settings.fieldOfView;
            EnsureMoonLight();
            moonLight.intensity = .55f;
            RenderSettings.ambientLight = new Color(.045f, .055f, .08f);
            UpdateOutsideCamera();
        }

        private void EnsureMoonLight()
        {
            if (moonLight != null) return;
            var moonObject = new GameObject("Lua do despertar");
            if (busWorld != null) moonObject.transform.SetParent(busWorld.transform, false);
            moonObject.transform.rotation = Quaternion.Euler(38f, -35f, 0f);
            moonLight = moonObject.AddComponent<Light>();
            moonLight.type = LightType.Directional;
            moonLight.color = new Color(.56f, .66f, .86f);
            moonLight.intensity = .55f;
            moonLight.shadows = LightShadows.None;
        }

        private void UpdateOutsideCamera()
        {
            if (walker == null || walker.ViewOrientation == null) return;
            Transform root = busWorld != null && busWorld.Bus != null ? busWorld.Bus.Root : null;
            Vector3 target = root != null
                ? root.position + Vector3.up * 1.75f
                : departureFeet + Vector3.forward * 30f;
            Vector3 eye = departureFeet + Vector3.up * 1.55f;
            Vector3 direction = target - eye;
            float flat = new Vector2(direction.x, direction.z).magnitude;
            float yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(direction.y, Mathf.Max(.01f, flat)) * Mathf.Rad2Deg;
            float time = Time.time;
            pitch += Mathf.Sin(time * .9f) * .18f;
            walker.SetSlidePose(departureFeet, yaw, pitch, 1.55f);
            if (walker.ViewOrientation != null)
                walker.ViewOrientation.localRotation = Quaternion.Euler(pitch, 0f, Mathf.Sin(time * .63f) * .18f);
        }

        private void ApplySeatedPose(bool vibrate)
        {
            if (busWorld == null || busWorld.Bus == null || walker == null) return;
            Vector3 feet = busWorld.Bus.SeatFeet;
            Transform root = busWorld.Bus.Root;
            if (root != null)
            {
                Vector3 forward = Vector3.ProjectOnPlane(root.forward, Vector3.up).normalized;
                feet += forward * SeatForwardOffset;
            }
            if (vibrate)
            {
                float time = Time.time;
                feet += Vector3.up * (Mathf.Sin(time * 26f) * .006f + Mathf.Sin(time * 11.3f) * .003f);
                feet += Vector3.right * (Mathf.Sin(time * 17f) * .004f);
            }
            float heading = root != null ? root.eulerAngles.y : 0f;
            walker.SetSlidePose(feet, heading + seatedYaw, seatedPitch, 1.28f);
            if (walker.ViewOrientation != null)
                walker.ViewOrientation.localRotation = Quaternion.Euler(seatedPitch, 0f, seatedRoll);
        }

        private void UpdateEnding(float dt)
        {
            UpdateMemoryMusic(dt, true, false);
            black = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 1.2f, stageTime));
            titleAlpha = 0f;

            if (stageTime >= 1.2f && !leaving)
            {
                leaving = true;
                black = 1f;
                stage = Stage.Leaving;
                GameSession.MarkFinished();
                PhaseTransition.Go(new PhaseDestination
                {
                    scenePath = PhaseDestination.MainMenuScene,
                    useSceneSpawn = true
                }, Color.black);
            }
        }

        // ---------------- overlays ----------------

        private void OnGUI()
        {
            if (walker == null || stage == Stage.Done) return;
            if (titleStyle == null)
            {
                titleStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold,
                    fontSize = 68, wordWrap = false
                };
                titleStyle.normal.textColor = Color.white;
                subtitleStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Italic,
                    fontSize = 24, wordWrap = false
                };
                subtitleStyle.normal.textColor = new Color(.92f, .9f, .82f, 1f);
            }

            float scale = Mathf.Clamp(Screen.height / 800f, .8f, 1.8f);
            GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
            float width = Screen.width / scale, height = Screen.height / scale;

            float cover = Mathf.Clamp01(Mathf.Max(black,
                stage == Stage.Walking || stage == Stage.BusWake ? blink : 0f));
            if (cover > .001f && !walker.MenuOpen)
            {
                GUI.color = new Color(0f, 0f, 0f, cover);
                GUI.DrawTexture(new Rect(0f, 0f, width, height), Texture2D.whiteTexture);
            }

            if (titleAlpha > .001f)
            {
                GUI.color = new Color(0f, 0f, 0f, .55f * titleAlpha);
                GUI.Label(new Rect(1f, height * .5f - 62f, width, 100f), "ERMO", titleStyle);
                GUI.Label(new Rect(1f, height * .5f + 44f, width, 40f), "continua...", subtitleStyle);
                GUI.color = new Color(.92f, .9f, .82f, titleAlpha);
                GUI.Label(new Rect(0f, height * .5f - 63f, width, 100f), "ERMO", titleStyle);
                GUI.Label(new Rect(0f, height * .5f + 43f, width, 40f), "continua...", subtitleStyle);
            }
            GUI.color = Color.white;
        }

        private void OnDestroy() => StopMemoryMusic();
    }
}
