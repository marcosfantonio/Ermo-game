using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ermo
{
    // Runs the terminal clock and the departure table. Every scheduled bus
    // rolls in before its time, the PA calls the platform, and at departure the
    // bus either takes the player or pulls away empty. The bay stays empty
    // until the same line comes around on the next two-hour cycle.
    public sealed class RodoviariaSchedule : MonoBehaviour
    {
        public event Action<int, RodoviariaPaCue> Cue;
        public event Action<int> Arrived;
        public event Action<int> Departed;
        public event Action<int> BoardedEvent;

        public float ClockMinute { get; private set; }
        public string ClockText => RodoviariaTimetable.Time(ClockMinute);
        public bool Boarding { get; private set; }
        public RodoviariaBus NearBus { get; private set; }
        public bool Riding { get; private set; }
        public float RideFade { get; private set; }
        public string RideMessage { get; private set; }
        public string RideDetail { get; private set; }

        private RodoviariaWorld world;
        private FirstPersonWalker walker;
        private readonly List<RodoviariaBus> buses = new List<RodoviariaBus>();
        private readonly float[] nextDeparture = new float[RodoviariaTimetable.Count];
        private readonly bool[] visible = new bool[RodoviariaTimetable.Count];
        private readonly bool[] boarded = new bool[RodoviariaTimetable.Count];
        private readonly bool[] finalCalled = new bool[RodoviariaTimetable.Count];
        private int lastBoardMinute = -1;
        private int rideLine = -1;
        private float rideStarted;
        private bool rideTeleported;

        public void Initialize(RodoviariaWorld station)
        {
            world = station;
            buses.Clear();
            if (world != null)
                foreach (var bus in world.ScheduledBuses)
                    if (bus != null) buses.Add(bus);
            ClockMinute = RodoviariaTimetable.StartMinute;
            for (int i = 0; i < RodoviariaTimetable.Count; i++)
            {
                float departure = RodoviariaTimetable.At(i).Minute;
                while (departure <= ClockMinute) departure += RodoviariaTimetable.CycleMinutes;
                nextDeparture[i] = departure;
                visible[i] = false;
                boarded[i] = false;
                finalCalled[i] = false;
            }
            RefreshBoard(true);
            RefreshHands();
        }

        private void Update()
        {
            if (world == null) return;
            if (walker == null) walker = UnityEngine.Object.FindAnyObjectByType<FirstPersonWalker>();
            // Pausing the game should not cost the player a bus: the clock
            // waits while the options panel is open.
            bool frozen = walker != null && walker.MenuOpen;
            if (!frozen) ClockMinute += Time.deltaTime * RodoviariaTimetable.MinutesPerSecond;
            if (!frozen) TickBuses();
            TickRide();
            TickPrompt(frozen);
            RefreshBoard(false);
            RefreshHands();
        }

        private void TickBuses()
        {
            Boarding = false;
            for (int i = 0; i < buses.Count && i < RodoviariaTimetable.Count; i++)
            {
                var bus = buses[i];
                float departure = nextDeparture[i];
                if (!visible[i] && ClockMinute >= departure - RodoviariaTimetable.ArrivalLeadMinutes &&
                    ClockMinute < departure)
                {
                    visible[i] = true;
                    boarded[i] = false;
                    finalCalled[i] = false;
                    bus.Show();
                    Debug.Log($"RODOVIARIA BUS: {bus.Destination} chegou ao portão {bus.Gate:00} " +
                              $"({RodoviariaTimetable.Time(ClockMinute)}).");
                    Arrived?.Invoke(i);
                    Cue?.Invoke(i, RodoviariaPaCue.Arrival);
                }
                if (visible[i] && !finalCalled[i] &&
                    ClockMinute >= departure - RodoviariaTimetable.FinalCallLeadMinutes)
                {
                    finalCalled[i] = true;
                    Cue?.Invoke(i, RodoviariaPaCue.FinalCall);
                }
                if (visible[i] && ClockMinute >= departure)
                {
                    bool aboard = boarded[i] || (!Riding && AtDoor(bus));
                    visible[i] = false;
                    bus.Depart();
                    Debug.Log(aboard
                        ? $"RODOVIARIA BUS: {bus.Destination} partiu com o passageiro ({RodoviariaTimetable.Time(departure)})."
                        : $"RODOVIARIA BUS: {bus.Destination} partiu vazio do portão {bus.Gate:00} ({RodoviariaTimetable.Time(departure)}).");
                    Departed?.Invoke(i);
                    Cue?.Invoke(i, RodoviariaPaCue.Departure);
                    if (aboard) BeginRide(i);
                    else boarded[i] = false;
                    nextDeparture[i] = departure + RodoviariaTimetable.CycleMinutes;
                }
                if (visible[i] && bus.Present) Boarding = true;
            }
        }

        private void TickPrompt(bool frozen)
        {
            NearBus = null;
            if (Riding || frozen || world.Completed || walker == null) return;
            float best = RodoviariaTimetable.PromptRadius;
            for (int i = 0; i < buses.Count; i++)
            {
                var bus = buses[i];
                if (bus == null || !bus.Present) continue;
                float distance = FlatDistance(walker != null ? walker.transform.position : bus.Door, bus.Door);
                if (distance > best) continue;
                best = distance;
                NearBus = bus;
            }
            if (NearBus == null) return;
            if (GameInput.InteractPressed())
                Board(NearBus);
        }

        public void Board(RodoviariaBus bus)
        {
            if (bus == null || !bus.Present || Riding) return;
            int index = bus.Index;
            if (index < 0 || index >= boarded.Length) return;
            if (boarded[index]) return;
            boarded[index] = true;
            Debug.Log($"RODOVIARIA BOARD: {bus.Destination} no portão {bus.Gate:00}.");
            BoardedEvent?.Invoke(index);
        }

        public bool IsBoarded(RodoviariaBus bus) =>
            bus != null && bus.Index >= 0 && bus.Index < boarded.Length && boarded[bus.Index];

        private bool AtDoor(RodoviariaBus bus)
        {
            if (walker == null || bus == null) return false;
            return FlatDistance(walker.transform.position, bus.Door) <= RodoviariaTimetable.BoardingRadius;
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            float x = a.x - b.x, z = a.z - b.z;
            return Mathf.Sqrt(x * x + z * z);
        }

        private void BeginRide(int index)
        {
            if (world == null) return;
            Riding = true;
            rideLine = index;
            rideStarted = Time.time;
            rideTeleported = false;
            RideFade = 0f;
            RideMessage = "EMBARQUE";
            RideDetail = $"Ônibus para {RodoviariaTimetable.LowerDestination(index)}  •  " +
                         $"partida {RodoviariaTimetable.Time(nextDeparture[index])}";
        }

        private void TickRide()
        {
            if (!Riding) return;
            float age = Time.time - rideStarted;
            const float outTime = RodoviariaTimetable.RideFadeOut;
            const float blackTime = RodoviariaTimetable.RideBlack;
            const float inTime = RodoviariaTimetable.RideFadeIn;
            if (age < outTime) RideFade = age / outTime;
            else if (age < outTime + blackTime)
            {
                RideFade = 1f;
                if (!rideTeleported)
                {
                    rideTeleported = true;
                    RideMessage = "A RODOVIÁRIA SEM DESTINO";
                    RideDetail = "O ônibus não foi a lugar nenhum.";
                    if (walker != null && world != null)
                    {
                        walker.transform.position = world.Spawn;
                        walker.transform.rotation = Quaternion.Euler(0f, world.SpawnYaw, 0f);
                        Physics.SyncTransforms();
                    }
                }
            }
            else if (age < outTime + blackTime + inTime)
                RideFade = 1f - (age - outTime - blackTime) / inTime;
            else
            {
                Riding = false;
                RideFade = 0f;
                RideMessage = null;
                RideDetail = null;
                rideLine = -1;
            }
        }

        private void RefreshBoard(bool force)
        {
            if (world == null || world.DepartureBoard == null || world.Signs == null) return;
            int minute = Mathf.FloorToInt(ClockMinute);
            if (!force && minute == lastBoardMinute) return;
            lastBoardMinute = minute;
            // Four nearest departures, fixed-width by the pixel font.
            var order = new List<int>();
            for (int i = 0; i < RodoviariaTimetable.Count; i++) order.Add(i);
            order.Sort((a, b) => nextDeparture[a].CompareTo(nextDeparture[b]));
            string header = "PARTIDAS" + new string(' ', 25 - 8 - 5) + RodoviariaTimetable.Time(ClockMinute);
            var text = new System.Text.StringBuilder(header);
            for (int n = 0; n < 4 && n < order.Count; n++)
            {
                int i = order[n];
                var departure = RodoviariaTimetable.At(i);
                string destination = departure.Destination.PadRight(15);
                string row = (n == 0 ? ">" : " ") + RodoviariaTimetable.Time(nextDeparture[i]) + " " +
                             destination + " " + departure.Gate.ToString("00");
                text.Append('\n').Append(row);
            }
            world.Signs.SetPlateText(world.DepartureBoard, text.ToString(),
                new Color(1f, .67f, .13f), new Color(.03f, .035f, .03f), true, 2.2f);
        }

        private void RefreshHands()
        {
            if (world == null) return;
            float hourAngle = (ClockMinute / 60f % 12f) * 30f;
            float minuteAngle = (ClockMinute % 60f) * 6f;
            SetHands(world.ClockHourHands, hourAngle);
            SetHands(world.ClockMinuteHands, minuteAngle);
        }

        private static void SetHands(Transform[] hands, float degrees)
        {
            if (hands == null) return;
            for (int i = 0; i < hands.Length; i++)
                if (hands[i] != null) hands[i].localRotation = Quaternion.Euler(0f, 0f, -degrees);
        }

        public string PromptText()
        {
            if (NearBus == null) return null;
            if (IsBoarded(NearBus))
            {
                int index = NearBus.Index;
                return $"A bordo do ônibus para {RodoviariaTimetable.LowerDestination(index)}  •  " +
                       $"partida {RodoviariaTimetable.Time(nextDeparture[index])}";
            }
            float departure = nextDeparture[NearBus.Index];
            return $"{GameInput.InteractPrompt}   embarcar para {RodoviariaTimetable.LowerDestination(NearBus.Index)}  •  " +
                   $"portão {NearBus.Gate:00}  •  parte {RodoviariaTimetable.Time(departure)}";
        }
    }
}
