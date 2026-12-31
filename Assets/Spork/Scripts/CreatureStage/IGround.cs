using UnityEngine;

namespace Spork.CreatureStage
{
    /// The ground somebody walks on: the island, or a place on a planet in the space stage.
    public interface IGround
    {
        float HeightAt(float x, float z);
        /// Moves something this wide from one place toward another; returns where it ends.
        Vector3 Move(Vector3 from, Vector3 to, float radius, bool airborne);
        /// Is something solid there? For the camera.
        bool Blocked(Vector3 p, float radius);
    }
}
