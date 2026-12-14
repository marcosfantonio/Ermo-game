using UnityEngine;

namespace Ermo
{
    // Fio da cutscene final: acordar na rua, caminhar até o cansaço vencer,
    // apagar e acordar já sentado no ônibus em movimento. O controle é do
    // jogador só na caminhada; no ônibus resta olhar ao redor. Termina em
    // fade para preto, título ERMO e menu principal.
    public sealed class FinalSequence : MonoBehaviour
    {
        private enum Stage { Waking, Walking, Collapsing, BusWake, Ending, Done }

        public float totalDistance = 200f;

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

        private float seatedYaw, seatedPitch = -5f, seatedRoll;
        private float busAge;
        private float titleAlpha;
        private bool leaving;

        private GUIStyle titleStyle;

        public float Fatigue => fatigue;
        public float Walked => walked;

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
                case Stage.Ending:
                    UpdateEnding(dt);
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
            // para ~0,75 m/s: os 200 m ficam em torno de 2 minutos e meio.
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

            seatedYaw = 0f;
            seatedPitch = -5f;
            seatedRoll = 0f;
            busAge = 0f;
            stageTime = 0f;
            stage = Stage.BusWake;
            ApplySeatedPose(false);
        }

        private void UpdateBusWake(float dt)
        {
            busAge += dt;
            Vector2 look = GameInput.LookDelta(dt);
            seatedYaw = Mathf.Clamp(seatedYaw + look.x, -84f, 84f);
            seatedPitch = Mathf.Clamp(seatedPitch - look.y, -72f, 72f);
            ApplySeatedPose(true);

            // O primeiro frame visível já é dentro do ônibus em movimento.
            float fade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.55f, 2.55f, busAge));
            black = 1f - fade;
            if (busAge >= 9.2f)
            {
                stage = Stage.Ending;
                stageTime = 0f;
                titleAlpha = 0f;
            }
        }

        private void ApplySeatedPose(bool vibrate)
        {
            if (busWorld == null || busWorld.Bus == null || walker == null) return;
            Vector3 feet = busWorld.Bus.SeatFeet;
            if (vibrate)
            {
                float time = Time.time;
                feet += Vector3.up * (Mathf.Sin(time * 26f) * .006f + Mathf.Sin(time * 11.3f) * .003f);
                feet += Vector3.right * (Mathf.Sin(time * 17f) * .004f);
            }
            walker.SetSlidePose(feet, seatedYaw, seatedPitch, 1.12f);
            if (walker.ViewOrientation != null)
                walker.ViewOrientation.localRotation = Quaternion.Euler(seatedPitch, 0f, seatedRoll);
        }

        private void UpdateEnding(float dt)
        {
            ApplySeatedPose(true);
            black = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.25f, 1.85f, stageTime));

            if (stageTime < 1.9f) titleAlpha = 0f;
            else if (stageTime < 3.2f) titleAlpha = Mathf.SmoothStep(0f, 1f, (stageTime - 1.9f) / 1.3f);
            else if (stageTime < 6.4f) titleAlpha = 1f;
            else titleAlpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(6.4f, 7.35f, stageTime));

            if (stageTime >= 7.35f && !leaving)
            {
                leaving = true;
                stage = Stage.Done;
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
            }

            float scale = Mathf.Clamp(Screen.height / 800f, .8f, 1.8f);
            GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
            float width = Screen.width / scale, height = Screen.height / scale;

            float cover = Mathf.Clamp01(Mathf.Max(black, stage == Stage.Walking ? blink : 0f));
            if (cover > .001f && !walker.MenuOpen)
            {
                GUI.color = new Color(0f, 0f, 0f, cover);
                GUI.DrawTexture(new Rect(0f, 0f, width, height), Texture2D.whiteTexture);
            }

            if (stage == Stage.Ending && titleAlpha > .001f)
            {
                GUI.color = new Color(0f, 0f, 0f, .55f * titleAlpha);
                GUI.Label(new Rect(1f, height * .5f - 62f, width, 100f), "ERMO", titleStyle);
                GUI.color = new Color(.92f, .9f, .82f, titleAlpha);
                GUI.Label(new Rect(0f, height * .5f - 63f, width, 100f), "ERMO", titleStyle);
            }
            GUI.color = Color.white;
        }
    }
}
