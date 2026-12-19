using System;
using System.Collections.Generic;
using System.Text;

namespace App.Core
{
    //Co się stało po wciśnięciu przycisku akcji
    public enum InteractionStatus
    {
        None, //nic w zasięgu
        Opened, //drzwi otwarte
        Closed, //drzwi zamknięte
        Blocked //akcja niemożliwa
    }

    //wynik akcji i punkt, w którym zagrać dźwięk
    public readonly record struct InteractionResult(InteractionStatus Status, Point2D Point);
}
