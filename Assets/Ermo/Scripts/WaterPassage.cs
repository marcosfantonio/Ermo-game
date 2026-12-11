using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Ermo
{
    // Loads one additive destination on demand; the same player, camera,
    // capture/history and output/UI survive the crossing. No loading screen,
    // second player or fade.
    [DefaultExecutionOrder(40)]
    public sealed class WaterPassage : MonoBehaviour
    {
        public enum PassageState { Exploring, Climbing, Diving, Emerging, WaterWorld }
        public PassageState State { get; private set; }
        public float Immersion { get; private set; }
        public WaterImmersionEffects Effects { get; private set; }
        public bool InWaterWorld => State == PassageState.WaterWorld || State == PassageState.Emerging;
        private static AsyncOperation preload;
        private FirstPersonWalker walker;
        private GameObject sourceEnvironment;
        private WorldSettings worldSettings;
        private Scene sourceScene;
        private bool sourceReleased;
        private bool waterLoadStarted;
        private WaterTowerAccess ladder, candidate;
        private PoolLadderAccess poolLadder, poolCandidate;
        private PassageState stateAfterClimb = PassageState.Exploring;
        private float climbHeight, elapsed, entryPitch, sourceYaw;
        private Vector3 entryPosition, deepPosition, destinationDeep;
        private Vector3 previousWaterPosition;
        private float climbStepDistance;
        private float poolStepFrom, poolStepTo, poolStepElapsed, poolStepDuration, poolStepPause;
        private bool poolStepActive;
        private readonly StepCadence waterCadence = new StepCadence();
        private GUIStyle prompt;
        private Vector3 previousHead;
        private bool mantling;
        private bool jumpingToWaterWorld;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPreload() => preload = null;

        public void Initialize(FirstPersonWalker player, GameObject source, WorldSettings settings)
        {
            walker = player; sourceEnvironment = source; worldSettings = settings;
            sourceScene = source != null ? source.scene : default;
            Effects = gameObject.AddComponent<WaterImmersionEffects>(); Effects.Initialize(settings);
            previousHead = player.View.transform.position;
            previousWaterPosition = player.transform.position;
            // The Balneário is no longer preloaded with the Sítios. It is only
            // requested when the player actually jumps into a water tower.
        }

        // Loads the water phase on first use. The dive routine keeps the
        // player under the surface until the destination is ready, so there
        // is never a loading screen or a teleport into missing colliders.
        private void EnsureWaterLoaded()
        {
            if (waterLoadStarted || worldSettings == null) return;
            waterLoadStarted = true;
            WaterWorld.RequestSeed(worldSettings.seed, worldSettings.waterfallClip);
            if (WaterWorld.Instance == null && (preload == null || preload.isDone))
                preload = SceneManager.LoadSceneAsync(WaterWorld.ScenePath, LoadSceneMode.Additive);
        }

        // The rural phase is not kept alive behind the water phase. The player
        // rig already lives in the destination scene at this point.
        private void ReleaseSourceScene()
        {
            if (sourceReleased) return;
            sourceReleased = true;
            if (!sourceScene.IsValid() || !sourceScene.isLoaded) return;
            if (sourceScene == gameObject.scene) return;
            SceneManager.UnloadSceneAsync(sourceScene);
        }

        private void Update()
        {
            if (walker == null) return;
            Effects.Tick(Immersion,walker.MenuOpen,Time.deltaTime);
            if (walker.MenuOpen || walker.WakingUp || !walker.enabled)
            {
                previousWaterPosition = walker.transform.position;
                waterCadence.Reset();
                return;
            }
            if (State == PassageState.Climbing) { TickLadder(); return; }
            if (State == PassageState.Diving || State == PassageState.Emerging) { TickCrossing(); return; }
            if (State == PassageState.WaterWorld)
            {
                candidate = null;
                if (!walker.TraversalActive)
                {
                    poolCandidate = NearPoolLadder(walker.transform.position);
                    if (poolCandidate != null && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                    {
                        AttachPoolLadder(poolCandidate); return;
                    }
                }
                if (!walker.TraversalActive && WaterWorld.Instance != null)
                    SetSlideImmersion(WaterWorld.Instance.IsWater(walker.View.transform.position));
                TickWaterSteps(); return;
            }
            poolCandidate = null;
            candidate = null;
            foreach (var tower in WaterTowerAccess.Live)
            {
                if (tower.NearLadder(walker.transform.position)) candidate = tower;
                if (tower.ContainsHead(walker.View.transform.position) && previousHead.y > tower.SurfaceCenter.y && walker.VerticalSpeed < 0)
                {
                    BeginDive(tower); return;
                }
            }
            if (candidate != null && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                AttachLadder(candidate);
        }

        public void JumpToWaterWorld()
        {
            if (State == PassageState.WaterWorld || State == PassageState.Emerging || jumpingToWaterWorld || walker == null) return;
            EnsureWaterLoaded();
            StartCoroutine(JumpToWaterWorldRoutine());
        }

        private System.Collections.IEnumerator JumpToWaterWorldRoutine()
        {
            jumpingToWaterWorld = true;
            float waited = 0f;
            while (WaterWorld.Instance == null && waited < 15f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            if (WaterWorld.Instance == null)
            {
                Debug.LogError("Não foi possível carregar o Balneário para a troca de fase.");
                jumpingToWaterWorld = false;
                yield break;
            }

            var destination = WaterWorld.Instance;
            transform.SetParent(null, true);
            SceneManager.MoveGameObjectToScene(gameObject, destination.gameObject.scene);
            if (sourceEnvironment != null) sourceEnvironment.SetActive(false);
            SceneManager.SetActiveScene(destination.gameObject.scene);
            destination.ActivateEnvironment();
            destination.Follow(walker.transform);
            var rural = walker.GetComponent<RuralAudio>();
            if (rural != null) { rural.Breeze.Stop(); rural.Footsteps.Stop(); rural.enabled = false; }
            walker.SetSlidePose(destination.Arrival, 0f, -3f, 1.65f);
            State = PassageState.WaterWorld;
            Immersion = 0f;
            previousWaterPosition = walker.transform.position;
            waterCadence.Reset();
            Physics.SyncTransforms();
            ReleaseSourceScene();
            jumpingToWaterWorld = false;
        }

        private void TickWaterSteps()
        {
            if (walker.TraversalActive) { previousWaterPosition = walker.transform.position; waterCadence.Reset(); return; }
            Vector3 position = walker.transform.position;
            float distance = Vector2.Distance(new Vector2(position.x,position.z),
                new Vector2(previousWaterPosition.x,previousWaterPosition.z));
            previousWaterPosition = position;
            if (WaterWorld.Instance == null || !WaterWorld.Instance.IsWater(position))
            { waterCadence.Reset(); return; }
            if (!waterCadence.Advance(distance,walker.Grounded,walker.MenuOpen,walker.IsRunning)) return;
            Effects.PlayWaterStep(walker.IsRunning);
        }

        public void SetSlideImmersion(bool submerged)
        {
            if (submerged && Immersion < .5f) Effects.Enter();
            if (!submerged && Immersion >= .5f) Effects.Emerge();
            Immersion = submerged ? 1 : 0;
        }

        private void LateUpdate() { if (walker != null) previousHead = walker.View.transform.position; }

        private PoolLadderAccess NearPoolLadder(Vector3 position)
        {
            foreach (var access in PoolLadderAccess.Live)
                if (access.NearLadder(position)) return access;
            return null;
        }

        public bool AttachLadder(WaterTowerAccess tower)
        {
            if (tower == null || !tower.NearLadder(walker.transform.position) || !walker.BeginTraversal(false)) return false;
            ladder = tower; poolLadder = null; State = PassageState.Climbing;
            stateAfterClimb = PassageState.Exploring;
            mantling = false; climbStepDistance = 0;
            climbHeight = Mathf.Clamp(tower.transform.InverseTransformPoint(walker.transform.position).y,.05f,WaterTowerAccess.RimHeight);
            return true;
        }

        public bool AttachPoolLadder(PoolLadderAccess access)
        {
            if (access == null || !access.NearLadder(walker.transform.position) || !walker.BeginTraversal(false)) return false;
            poolLadder = access; ladder = null; State = PassageState.Climbing;
            stateAfterClimb = PassageState.WaterWorld;
            SetSlideImmersion(false);
            mantling = false; climbStepDistance = 0;
            poolStepActive = false; poolStepPause = 0;
            climbHeight = Mathf.Clamp(access.transform.InverseTransformPoint(walker.transform.position).y,.05f,access.RimHeight);
            return true;
        }

        private void ReleaseLadder(bool jump = false)
        {
            walker.EndTraversal(jump); State = stateAfterClimb;
            ladder = null; poolLadder = null; poolCandidate = null;
            mantling = false; poolStepActive = false; poolStepPause = 0;
        }

        private bool OnLadder => ladder != null || poolLadder != null;
        private Transform LadderTransform => ladder != null ? ladder.transform : poolLadder.transform;
        private float LadderRim => ladder != null ? WaterTowerAccess.RimHeight : poolLadder.RimHeight;
        private Vector3 LadderPoint(float height) => ladder != null ? ladder.LadderPoint(height) : poolLadder.LadderPoint(height);
        private Vector3 LadderTop => ladder != null ? ladder.TopLanding : poolLadder.TopLanding;

        private void TickLadder()
        {
            if (!OnLadder) { walker.EndTraversal(); State = stateAfterClimb; return; }
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (poolLadder != null)
            {
                // E grips and climbs the treaded pool ladder; Space releases.
                if (keyboard.spaceKey.wasPressedThisFrame) { ReleaseLadder(true); return; }
                bool up = keyboard.eKey.isPressed || keyboard.wKey.isPressed;
                float poolInput = (up ? 1 : 0)-(keyboard.sKey.isPressed ? 1 : 0);
                AdvanceClimb(poolInput,Time.deltaTime);
                return;
            }
            if (keyboard.eKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame)
            {
                ReleaseLadder(keyboard.spaceKey.wasPressedThisFrame); return;
            }
            float input = (keyboard.wKey.isPressed ? 1 : 0)-(keyboard.sKey.isPressed ? 1 : 0);
            AdvanceClimb(input,Time.deltaTime);
        }

        public void AdvanceClimb(float input, float dt)
        {
            if (State != PassageState.Climbing || !OnLadder) return;
            if (poolLadder != null) { AdvanceTreadedClimb(input,dt); return; }
            float previousHeight = climbHeight;
            climbHeight = Mathf.Clamp(climbHeight+input*2.4f*dt/LadderTransform.lossyScale.y,.05f,LadderRim+.18f);
            if (!mantling && input != 0)
            {
                climbStepDistance += Mathf.Abs(climbHeight-previousHeight)*LadderTransform.lossyScale.y;
                if (climbStepDistance >= .55f)
                {
                    climbStepDistance %= .55f;
                    Effects?.PlayLadderStep();
                }
            }
            Vector3 target = mantling ? LadderTop : LadderPoint(climbHeight);
            walker.MoveOnLadder(Vector3.ClampMagnitude(target-walker.transform.position,dt*6));
            if (mantling && Vector3.Distance(walker.transform.position,target) < .06f)
            {
                ReleaseLadder();
            }
            else if (!mantling && input > 0 && climbHeight >= LadderRim+.17f && Vector3.Distance(walker.transform.position,target) < .08f)
                mantling = true;
            else if (input < 0 && climbHeight <= .06f)
            {
                ReleaseLadder();
            }
        }

        private void AdvanceTreadedClimb(float input, float dt)
        {
            if (mantling)
            {
                walker.MoveOnLadder(Vector3.ClampMagnitude(LadderTop-walker.transform.position,dt*6));
                if (Vector3.Distance(walker.transform.position,LadderTop) < .06f) ReleaseLadder();
                return;
            }
            if (poolStepActive)
            {
                poolStepElapsed += dt;
                float t = Mathf.Clamp01(poolStepElapsed/poolStepDuration);
                climbHeight = Mathf.Lerp(poolStepFrom,poolStepTo,t*t*(3-2*t));
                walker.MoveOnLadder(Vector3.ClampMagnitude(LadderPoint(climbHeight)-walker.transform.position,dt*6));
                if (t < 1) return;
                poolStepActive = false;
                poolStepPause = .10f;
                Effects?.PlayLadderStep();
                return;
            }
            if (poolStepPause > 0) { poolStepPause -= dt; if (input != 0) return; }
            if (input > 0)
            {
                if (poolLadder.TryNextStep(climbHeight,true,out float next)) BeginPoolStep(next);
                else mantling = true; // no higher tread: pull up over the coping
            }
            else if (input < 0)
            {
                if (poolLadder.TryNextStep(climbHeight,false,out float next)) BeginPoolStep(next);
                else ReleaseLadder();
            }
        }

        private void BeginPoolStep(float next)
        {
            poolStepFrom = climbHeight; poolStepTo = next;
            poolStepElapsed = 0;
            // Slow, deliberate tread-to-tread motion; long first reaches still
            // resolve in under half a second.
            poolStepDuration = Mathf.Clamp(Mathf.Abs(next-climbHeight)/1.15f,.16f,.55f);
            poolStepActive = true;
        }

        public bool BeginDive(WaterTowerAccess tower)
        {
            if (State != PassageState.Exploring || tower == null || !walker.BeginTraversal(true)) return false;
            // Jumping into the tower water is the only trigger for the load.
            EnsureWaterLoaded();
            ladder = tower; candidate = null; elapsed = 0; State = PassageState.Diving;
            entryPosition = walker.transform.position; entryPitch = walker.LookPitch; sourceYaw = walker.transform.eulerAngles.y;
            // The lower water is a second, real mesh surface. End the source-side
            // dive just beneath it, then emerge upward through the destination sea.
            deepPosition = entryPosition;
            deepPosition.y = tower.BottomSurfaceCenter.y-1.72f*tower.transform.lossyScale.y;
            Immersion = .85f; Effects.Enter();
            return true;
        }

        private void TickCrossing()
        {
            elapsed += Time.deltaTime;
            if (State == PassageState.Diving)
            {
                float t = Mathf.Clamp01(elapsed/1.2f), ease = t*t*(3-2*t);
                Immersion = Mathf.Lerp(.85f,1,Mathf.SmoothStep(0,1,t));
                // First half is an ordinary fall through water; over the second
                // half the body/camera turn over as gravity changes sides.
                float inversion = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.48f,1,t));
                walker.SetTraversalPose(Vector3.Lerp(entryPosition,deepPosition,ease),
                    Mathf.Lerp(entryPitch,-entryPitch,inversion),180*inversion);
                // If loading is slower than the physical dive, hold under water,
                // never show a loading screen or teleport into missing colliders.
                if (t >= 1 && WaterWorld.Instance != null) TransferToWaterWorld();
            }
            else
            {
                float t = Mathf.Clamp01(elapsed/1.15f), ease = t*t*(3-2*t);
                Vector3 arrival = WaterWorld.Instance.Arrival;
                walker.SetTraversalPose(Vector3.Lerp(destinationDeep,arrival,ease),Mathf.Lerp(-entryPitch,-5,ease),180*(1-ease));
                float headDepth = WaterWorld.Instance.SurfaceY-walker.View.transform.position.y;
                Immersion = Mathf.SmoothStep(0,1,Mathf.Clamp01((headDepth+.08f)/1.4f));
                if (headDepth <= 0) Effects.Emerge();
                if (t >= 1)
                {
                    Immersion = 0; walker.EndTraversal(); State = PassageState.WaterWorld;
                    previousWaterPosition = walker.transform.position; waterCadence.Reset();
                }
            }
        }

        private void OnDisable()
        {
            if (Effects != null) Effects.Tick(0,true,0);
        }

        private void TransferToWaterWorld()
        {
            var destination = WaterWorld.Instance;
            transform.SetParent(null,true);
            SceneManager.MoveGameObjectToScene(gameObject,destination.gameObject.scene);
            sourceEnvironment.SetActive(false);
            SceneManager.SetActiveScene(destination.gameObject.scene);
            destination.ActivateEnvironment();
            destination.Follow(walker.transform);
            var rural = walker.GetComponent<RuralAudio>();
            if (rural != null) { rural.Breeze.Stop(); rural.Footsteps.Stop(); rural.enabled = false; }
            destinationDeep = destination.Arrival+Vector3.down*3.45f;
            previousWaterPosition = destinationDeep;
            waterCadence.Reset();
            walker.transform.rotation = Quaternion.Euler(0,sourceYaw,0);
            walker.SetTraversalPose(destinationDeep,-entryPitch,180);
            elapsed = 0; State = PassageState.Emerging;
            ReleaseSourceScene();
        }

        private void OnGUI()
        {
            if (walker == null || walker.MenuOpen ||
                (candidate == null && poolCandidate == null && State != PassageState.Climbing)) return;
            if (prompt == null) prompt = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, fontSize = 16 };
            string text = State == PassageState.Climbing
                ? (poolLadder != null ? "E / W — subir degrau • S — descer • Espaço — soltar" : "W / S subir e descer • E soltar • Espaço saltar")
                : poolCandidate != null ? "E — subir pela escada da piscina" : "E — usar escada";
            GUI.Box(new Rect((Screen.width-430)*.5f,Screen.height*.78f,430,36),text,prompt);
        }
    }
}
