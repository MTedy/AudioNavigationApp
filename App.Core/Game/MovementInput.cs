using System;
using System.Collections.Generic;
using System.Text;

namespace App.Core
{
    //Stan klawiszy ruchu
    public readonly record struct MovementInput(
        bool Forward,
        bool Backward,
        bool StrafeLeft,
        bool StrafeRight,
        bool TurnLeft,
        bool TurnRight);
}
