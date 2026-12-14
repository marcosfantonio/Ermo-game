namespace Ermo
{
    public enum RodoviariaPaCue
    {
        Arrival,
        FinalCall,
        Departure
    }

    // The terminal's night timetable. The five buses that take part in the
    // schedule wait on the far platform; the abandoned row nearer the hall
    // (including bus 23) never moves. Times are minutes after midnight and the
    // whole table repeats every two hours, so a missed bus always comes back at
    // another announced time.
    public static class RodoviariaTimetable
    {
        public const int StartMinute = 17 * 60;          // 17:00, when the player wakes.
        public const int CycleMinutes = 120;             // the table loops every two hours.
        public const float MinutesPerSecond = .6f;       // one game minute every 1.67 s.
        public const int ArrivalLeadMinutes = 15;        // the bus is at the platform this early.
        public const int FinalCallLeadMinutes = 3;       // last call before the doors close.
        public const float BoardingRadius = 4.2f;        // how close the player must stand to board.
        public const float PromptRadius = 9f;            // when the boarding prompt appears.
        public const float RideFadeOut = 2.2f;
        public const float RideBlack = 1.6f;
        public const float RideFadeIn = 2.4f;

        public struct Departure
        {
            public int Minute;
            public int Gate;
            public string Destination;
        }

        public const int Count = 5;

        public static Departure At(int index)
        {
            switch (index)
            {
                case 0: return new Departure { Minute = 17 * 60 + 40, Gate = 2, Destination = "SAO PAULO" };
                case 1: return new Departure { Minute = 18 * 60 + 10, Gate = 4, Destination = "JOAO PESSOA" };
                case 2: return new Departure { Minute = 18 * 60 + 40, Gate = 6, Destination = "RIO DE JANEIRO" };
                case 3: return new Departure { Minute = 19 * 60 + 5, Gate = 7, Destination = "BELO HORIZONTE" };
                default: return new Departure { Minute = 19 * 60 + 35, Gate = 10, Destination = "SALVADOR" };
            }
        }

        public static string Time(float minute)
        {
            int total = (int)(minute + .5f) % (24 * 60);
            if (total < 0) total += 24 * 60;
            return $"{total / 60:00}:{total % 60:00}";
        }

        public static string ArrivalLine(int index)
        {
            var departure = At(index);
            return $"Atenção, passageiros. O ônibus para {Display(departure.Destination)} chegou à plataforma. " +
                   $"Embarque no portão {GateWord(departure.Gate)}.";
        }

        public static string FinalCallLine(int index)
        {
            var departure = At(index);
            return $"Última chamada para {Display(departure.Destination)}, portão {GateWord(departure.Gate)}.";
        }

        public static string DepartureLine(int index)
        {
            var departure = At(index);
            return $"O ônibus para {Display(departure.Destination)} partiu do portão {GateWord(departure.Gate)}.";
        }

        public static string Line(int index, RodoviariaPaCue cue)
        {
            switch (cue)
            {
                case RodoviariaPaCue.Arrival: return ArrivalLine(index);
                case RodoviariaPaCue.FinalCall: return FinalCallLine(index);
                default: return DepartureLine(index);
            }
        }

        public static string LowerDestination(int index) =>
            Display(At(index).Destination).ToLowerInvariant();

        private static string Display(string destination)
        {
            switch (destination)
            {
                case "SAO PAULO": return "São Paulo";
                case "JOAO PESSOA": return "João Pessoa";
                case "RIO DE JANEIRO": return "Rio de Janeiro";
                case "BELO HORIZONTE": return "Belo Horizonte";
                case "SALVADOR": return "Salvador";
                default: return destination;
            }
        }

        private static string GateWord(int gate)
        {
            switch (gate)
            {
                case 2: return "dois";
                case 4: return "quatro";
                case 6: return "seis";
                case 7: return "sete";
                case 10: return "dez";
                default: return gate.ToString("00");
            }
        }
    }
}
