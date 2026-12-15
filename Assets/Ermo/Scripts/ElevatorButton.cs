using UnityEngine;

namespace Ermo
{
    // Invisible generous hit box over an elevator call panel. The external
    // panel calls the elevator; the internal panel starts the trip once the
    // doors are closed with the player inside.
    public sealed class ElevatorButton : MonoBehaviour
    {
        public AtacarejoElevator Elevator { get; set; }
        public bool Inside { get; set; }

        public string Prompt => Elevator != null ? Elevator.PromptFor(Inside) : null;
        public bool Activate() => Elevator != null && Elevator.Use(Inside);
    }
}
