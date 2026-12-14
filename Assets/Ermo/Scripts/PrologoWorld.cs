using System;
using UnityEngine;

namespace Ermo
{
    // Real, daylight version of the Estação set. It is authored as its own
    // world (not a variation of the dusk Rodoviária) so the prologue can be
    // faithful to the reference photographs, and so the infinite terminal can
    // later reuse this same shell in a different state. Everything is built at
    // runtime from the same primitives and textures as the rest of Ermo.
    public sealed partial class PrologoWorld : MonoBehaviour
    {
        public const float HallWest = -22f, HallEast = 22f;
        public const float HallSouth = -32f, HallNorth = 26f;
        public const float CeilingY = 8.6f;
        public const float PlatformWest = -16f, PlatformEast = 16f, PlatformEnd = 76f;
        public const float TurnstileZ = 4f;
        public const float BusCenterZ = 52f;

        public Vector3 Spawn { get; private set; }
        public float SpawnYaw => 0f;
        public bool Ready { get; private set; }
        public string LastError { get; private set; }
        public EstacaoAssets Art { get; private set; }
        public RodoviariaSignage Signs { get; private set; }
        public WorldSettings Settings { get; private set; }
        public PrologoBusInterior Bus { get; private set; }
        public PrologoRoad Road { get; private set; }
        public Transform StationRoot => station;
        public Vector3 TurnstilePoint => new Vector3(0f, 1.1f, TurnstileZ);
        public Vector3 BusDoorPoint => new Vector3(-5.7f, 1.25f, BusCenterZ + 4.4f);
        public bool TurnstilePassed { get; private set; }

        private Transform station, structure, props, models, lights, upper;
        private RodoviariaGeometry geo;
        private GameObject busExterior;
        private BusDoor busDoor;
        private Transform armPivot;
        private BoxCollider turnstileBarrier;
        private float armAngle, armTarget;
        private bool disposed;

        // includeStation = false builds only the bus interior and the scrolling
        // road, so the final awakening can reuse them without the station.
        public void Initialize(WorldSettings settings, bool includeStation = true)
        {
            Settings = settings;
            try
            {
                transform.position = Vector3.zero;
                Spawn = new Vector3(0f, .06f, -27f);

                var rodoviaria = new RodoviariaAssets();
                rodoviaria.Initialize();
                Art = new EstacaoAssets(rodoviaria, settings);
                Art.Initialize();
                Signs = new RodoviariaSignage(rodoviaria.LitShader, rodoviaria.UnlitShader);

                station = Child("Estação — dia");
                structure = Child(station, "Casca e arquitetura");
                props = Child(station, "Mobiliário");
                models = Child(station, "Modelos");
                lights = Child(station, "Luzes");
                geo = new RodoviariaGeometry(rodoviaria, structure, props, models, lights);

                if (includeStation)
                {
                    BuildGround();
                    BuildHall();
                    BuildCounters();
                    BuildBenches();
                    BuildTurnstiles();
                    BuildPlatform();
                    BuildPeople();
                    BuildStationSigns();
                    BuildStationLights();
                }
                BuildBusExterior();

                var busObject = new GameObject("Interior do ônibus");
                busObject.transform.SetParent(transform, false);
                Bus = busObject.AddComponent<PrologoBusInterior>();
                Bus.Build(Art, geo);
                Bus.SetVisible(false);

                var roadObject = new GameObject("Rodovia — diorama rolante");
                roadObject.transform.SetParent(transform, false);
                Road = roadObject.AddComponent<PrologoRoad>();
                Road.Build(Art, Signs);
                Road.SetVisible(false);

                if (includeStation)
                {
                    BuildUpperWorld();
                    if (upper != null) upper.gameObject.SetActive(false);
                }

                Physics.SyncTransforms();
                Ready = true;
                Debug.Log(includeStation
                    ? "PRÓLOGO PRONTO: estação, ônibus e rodovia construídos. Spawn " + Spawn + "."
                    : "DESPERTAR PRONTO: ônibus e rodovia construídos.");
            }
            catch (Exception error)
            {
                LastError = error.ToString();
                Debug.LogError("Prologo construction failed: " + LastError);
            }
        }

        public void PassTurnstile()
        {
            if (TurnstilePassed) return;
            TurnstilePassed = true;
            if (turnstileBarrier != null) turnstileBarrier.enabled = false;
            armTarget = armAngle + 120f;
        }

        public void HideStation() 
        {
            if (station != null) station.gameObject.SetActive(false);
        }

        // 0 = closed, 1 = fully open. The cutscene drives this while the
        // passenger climbs aboard.
        public void SetBusDoorOpen(float amount)
        {
            if (busDoor != null) busDoor.SetOpen(amount);
        }

        public void ShowInterior()
        {
            if (Bus != null) Bus.SetVisible(true);
        }

        public void ShowRoad()
        {
            if (Road != null) Road.SetVisible(true);
        }

        public void RevealUpperWorld()
        {
            if (upper != null) upper.gameObject.SetActive(true);
        }

        public void HideInterior()
        {
            if (Bus != null) Bus.SetVisible(false);
        }

        public void HideEverything()
        {
            if (station != null) station.gameObject.SetActive(false);
            if (upper != null) upper.gameObject.SetActive(false);
            if (busExterior != null) busExterior.SetActive(false);
            if (Bus != null) Bus.SetVisible(false);
            if (Road != null) Road.SetVisible(false);
        }

        // Acorda já sentado, com o ônibus andando e a mochila no corredor.
        public void ShowBusOnRoad()
        {
            if (station != null) station.gameObject.SetActive(false);
            if (upper != null) upper.gameObject.SetActive(false);
            if (busExterior != null) busExterior.SetActive(true);
            if (Bus != null)
            {
                Bus.SetVisible(true);
                Bus.ShowBackpack();
            }
            if (Road != null)
            {
                Road.SetVisible(true);
                Road.SnapSpeed(16f);
            }
        }

        private void Update()
        {
            if (armPivot == null) return;
            armAngle = Mathf.MoveTowards(armAngle, armTarget, Time.deltaTime * 420f);
            armPivot.localRotation = Quaternion.Euler(0f, armAngle, 0f);
        }

        private Transform Child(string name) => Child(transform, name);

        private Transform Child(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private void OnDestroy()
        {
            if (disposed) return;
            disposed = true;
            if (Bus != null) Destroy(Bus.gameObject);
            if (Road != null) Destroy(Road.gameObject);
            if (Signs != null) Signs.Dispose();
            if (Art != null) Art.Dispose();
            FirstPersonWalker.LockCursor(false);
        }
    }
}
