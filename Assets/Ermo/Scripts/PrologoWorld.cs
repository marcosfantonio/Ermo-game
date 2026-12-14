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
        public const float HallWest = -20f, HallEast = 20f;
        public const float HallSouth = -33f, HallNorth = 20f;
        public const float CeilingY = 8.6f;
        public const float TurnstileZ = 20.2f;
        public const float BusYaw = 45f;
        public static readonly Vector3 BusCenter = new Vector3(4f, 0f, 48f);

        // Named points of the film, so the cutscene follows the new terminal
        // instead of keeping coordinates from the old station.
        public Vector3 Spawn => HallStart;
        public Vector3 HallStart => new Vector3(.45f, .06f, -30.2f);
        public Vector3 HallEnd => new Vector3(.2f, .06f, -21.8f);
        public Vector3 CatracaStart => new Vector3(0f, .06f, 11.5f);
        public Vector3 CatracaEnd => new Vector3(0f, .06f, 24.6f);
        public Vector3 PlatformStart => new Vector3(.2f, .06f, 25f);
        public Vector3 PlatformEnd => new Vector3(1.2f, .06f, 32.5f);
        public Vector3 BusApproach => BusPoint(new Vector3(2.8f, .06f, -4f));
        public Vector3 BusStop => BusPoint(new Vector3(3.15f, .06f, 3.95f));
        public float BusDoorYaw => BusYaw - 76f;
        public Vector3 BusSillFeet => BusPoint(new Vector3(1.58f, .06f, 4.35f));
        public Vector3 BusTopFeet => BusPoint(new Vector3(.64f, 1.01f, 4.35f));
        public Vector3 BusAisleStart => BusPoint(new Vector3(0f, 1.284f, 3.4f));
        public Vector3 BusAisleEnd => BusPoint(new Vector3(0f, 1.284f, -.28f));
        public Vector3 BusSeatFallback => BusPoint(new Vector3(PrologoBusInterior.WindowSeatLocalX,
            PrologoBusInterior.FloorY, PrologoBusInterior.SeatLocalZ));

        public float SpawnYaw => 0f;
        public bool Ready { get; private set; }
        public string LastError { get; private set; }
        public EstacaoAssets Art { get; private set; }
        public RodoviariaSignage Signs { get; private set; }
        public WorldSettings Settings { get; private set; }
        public WorldSettings SitiosSettings { get; private set; }
        public PrologoBusInterior Bus { get; private set; }
        public PrologoRoad Road { get; private set; }
        public Transform StationRoot => station;
        public Vector3 TurnstilePoint => new Vector3(0f, 1.1f, TurnstileZ);
        public Vector3 BusDoorPoint => BusPoint(new Vector3(1.7f, 1.25f, 4.35f));
        public bool TurnstilePassed { get; private set; }

        public Vector3 BusPoint(Vector3 local)
        {
            if (busExterior != null) return busExterior.transform.TransformPoint(local);
            return BusCenter + Quaternion.Euler(0f, BusYaw, 0f) * local;
        }

        public bool IsPastTurnstile(Vector3 feet) => feet.z > TurnstileZ - 1.45f;

        private Transform station, structure, props, models, lights, laneFrame;
        private RodoviariaGeometry geo;
        private GameObject busExterior;
        private BusDoor busDoor;
        private Transform armPivot;
        private BoxCollider turnstileBarrier;
        private GameObject turnstileRed, turnstileGreen;
        private float armAngle, armStartAngle, armTarget, armSweep = 1f;
        private bool disposed;

        public void Initialize(WorldSettings settings, WorldSettings sitiosSettings = null)
        {
            Settings = settings;
            SitiosSettings = sitiosSettings;
            try
            {
                transform.position = Vector3.zero;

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

                BuildGround();
                BuildHall();
                BuildCounters();
                BuildBenches();
                BuildSnackBars();
                BuildTurnstiles();
                BuildPlatform();
                BuildPeople();
                BuildStationSigns();
                BuildStationLights();
                BuildBusExterior();

                var busObject = new GameObject("Interior do ônibus");
                busObject.transform.SetParent(transform, false);
                Bus = busObject.AddComponent<PrologoBusInterior>();
                Bus.Build(Art, busExterior != null ? busExterior.transform : null);
                Bus.SetVisible(false);

                var roadObject = new GameObject("Rodovia — diorama rolante");
                roadObject.transform.SetParent(transform, false);
                Road = roadObject.AddComponent<PrologoRoad>();
                Road.Build(Art, Signs, busExterior != null ? busExterior.transform : null, BusCenter, BusYaw);

                Physics.SyncTransforms();
                Ready = true;
                Debug.Log("PRÓLOGO PRONTO: estação, ônibus e rodovia construídos. Spawn " + Spawn + ".");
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
            armStartAngle = armAngle;
            armTarget = armAngle + 120f;
            armSweep = 0f;
            if (turnstileRed != null) turnstileRed.SetActive(false);
            if (turnstileGreen != null) turnstileGreen.SetActive(true);
        }

        public void HideStation() 
        {
            if (station != null) station.gameObject.SetActive(false);
        }

        public void HideEverything()
        {
            if (station != null) station.gameObject.SetActive(false);
            if (busExterior != null) busExterior.SetActive(false);
            if (Bus != null) Bus.SetVisible(false);
            if (Road != null) Road.SetVisible(false);
        }

        // Acorda já sentado, com o ônibus andando e a mochila no corredor.
        public void ShowBusOnRoad()
        {
            if (station != null) station.gameObject.SetActive(false);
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

        public void HideInterior()
        {
            if (Bus != null) Bus.SetVisible(false);
        }

        private void Update()
        {
            if (armPivot == null || armSweep >= 1f) return;
            armSweep = Mathf.Min(1f, armSweep + Time.deltaTime / .9f);
            float k = armSweep * armSweep * (3f - 2f * armSweep);
            armAngle = Mathf.Lerp(armStartAngle, armTarget, k);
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
