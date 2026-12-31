using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ermo
{
    // Seamless additive hand-off from the park's closed special tube to the
    // separate cloud/sea transition scene. The same player rig survives with
    // its camera, capture stack, audio and traversal state.
    public static class TobogaTransitionFlow
    {
        public const string ScenePath = "Assets/Ermo/Scenes/TobogaTransicao.unity";

        static AsyncOperation pending;
        static bool busy;
        public static bool HandoffPending { get; private set; }
        public static bool Busy => busy;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            pending = null;
            busy = false;
            HandoffPending = false;
        }

        // Called as soon as the special descent begins so the separate scene is
        // already resident before the closed tube ends.
        public static void Preload()
        {
            if (pending != null) return;
            var loaded = SceneManager.GetSceneByPath(ScenePath);
            if (loaded.IsValid() && loaded.isLoaded) return;
            HandoffPending = true;
            pending = SceneManager.LoadSceneAsync(ScenePath, LoadSceneMode.Additive);
            if (pending != null) pending.allowSceneActivation = false;
        }

        public static void Enter(FirstPersonWalker walker, WaterSlideRide from)
        {
            if (busy || walker == null) return;
            if (MultiplayerSession.IsBlockedByActiveNetwork)
            {
                if (MultiplayerSession.IsClient)
                {
                    MultiplayerSession.RequestAction("toboga");
                    EnterLocal(walker, from);
                    return;
                }
                MultiplayerSession.BroadcastAction("toboga");
            }
            EnterLocal(walker, from);
        }

        public static void EnterFromNetwork()
        {
            if (busy) return;
            var walker = Object.FindAnyObjectByType<FirstPersonWalker>();
            if (walker == null) return;
            var from = Object.FindAnyObjectByType<WaterSlideRide>();
            EnterLocal(walker, from);
        }

        static void EnterLocal(FirstPersonWalker walker, WaterSlideRide from)
        {
            if (busy || walker == null) return;
            busy = true;
            HandoffPending = true;
            walker.StartCoroutine(Run(walker, from));
        }

        static IEnumerator Run(FirstPersonWalker walker, WaterSlideRide from)
        {
            bool riding = from != null && from.Riding;
            Vector3 exitPosition = riding ? from.CurrentPosition : walker.transform.position;
            Vector3 exitDirection = riding ? from.CurrentDirection : walker.transform.forward;
            Vector3 exitCurvature = riding ? from.CurrentCurvature : Vector3.zero;
            float exitSpeed = riding ? from.CurrentSpeed : 12f;
            float exitPitch = riding ? from.CurrentLookPitch : walker.LookPitch;
            float exitYaw = riding
                ? Mathf.Atan2(exitDirection.x, exitDirection.z) * Mathf.Rad2Deg
                : walker.transform.eulerAngles.y;

            AudioClip flowClip = riding ? from.RushClip : null;
            float flowTime = riding ? from.RushTime : 0f;
            float flowVolume = riding ? from.RushVolume : .42f;

            Scene source = walker.gameObject.scene;
            Transform rig = walker.transform;
            while (rig.parent != null && rig.parent.gameObject.scene == source) rig = rig.parent;
            var carry = rig.GetComponent<TobogaTransitionAudio>();
            if (carry == null) carry = rig.gameObject.AddComponent<TobogaTransitionAudio>();
            carry.Initialize(flowClip, flowTime, flowVolume);
            if (riding) from.StopRide(false);

            // Hold the rider in the closed tube mouth while the next scene
            // finishes activating. There is no black screen or loading card.
            walker.SetSlidePose(exitPosition, exitYaw, exitPitch, .38f);
            Physics.SyncTransforms();

            Preload();
            if (pending != null)
            {
                while (pending != null && pending.progress < .9f) yield return null;
                if (pending != null)
                {
                    pending.allowSceneActivation = true;
                    while (!pending.isDone) yield return null;
                }
                pending = null;
            }

            var scene = SceneManager.GetSceneByPath(ScenePath);
            TobogaTransitionWorld world = null;
            if (scene.IsValid())
                foreach (var root in scene.GetRootGameObjects())
                {
                    world = root.GetComponent<TobogaTransitionWorld>();
                    if (world == null) world = root.GetComponentInChildren<TobogaTransitionWorld>(true);
                    if (world != null) break;
                }
            if (world == null)
            {
                Debug.LogError("Ermo: a cena de transição do tobogã não carregou. " +
                    "Confira " + ScenePath + " na Scene List.");
                carry.Shutdown();
                HandoffPending = false; busy = false;
                yield break;
            }

            // Keep the old world dark while the new environment takes over.
            if (WaterWorld.Instance != null) WaterWorld.Instance.SetVisible(false);

            SceneManager.MoveGameObjectToScene(rig.gameObject, scene);
            SceneManager.SetActiveScene(scene);

            world.Activate();
            world.BeginRide(walker, exitSpeed, exitDirection, exitCurvature, exitPitch);

            if (source.IsValid() && source.isLoaded && source != scene)
                SceneManager.UnloadSceneAsync(source);

            HandoffPending = false;
            busy = false;
        }
    }
}
