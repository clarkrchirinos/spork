using System.Collections.Generic;
using Spork.ModernWarStage;
using UnityEngine;

namespace Spork.UI
{
    /// The stage a maker is opened in: what it needs of it.
    public interface IMakerHost
    {
        Camera Eye { get; }
        /// The player's own color, and the number of their game.
        Color Colour { get; }
        int Number { get; }
        /// The light over the table (null: none).
        Light Sun { get; }
        /// The designs of this kind: 0 land vehicles, 1 boats, 2 aircraft, 3 the great ship.
        List<Design> Book(int kind);
        /// Do you have this part?
        bool Has(DesignPartDef d);
        void Sound(string name, float loud, float pause);
    }
}
