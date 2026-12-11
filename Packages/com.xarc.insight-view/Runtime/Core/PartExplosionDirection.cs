using UnityEngine;

namespace Xarc.InsightView
{
    /// <summary>
    /// Explosion axis for a 3D part when the assembly explodes.
    /// </summary>
    public enum PartExplosionDirection
    {
        Stay = 0,
        Left = 1,
        Right = 2,
        Up = 3,
        Down = 4,
        Forward = 5,
        Backward = 6
    }

    public static class PartExplosionDirectionExtensions
    {
        /// <summary>
        /// Converts a <see cref="PartExplosionDirection"/> into a unit direction vector, or zero for Stay.
        /// </summary>
        public static Vector3 ToVector(this PartExplosionDirection direction)
        {
            switch (direction)
            {
                case PartExplosionDirection.Left: return Vector3.left;
                case PartExplosionDirection.Right: return Vector3.right;
                case PartExplosionDirection.Up: return Vector3.up;
                case PartExplosionDirection.Down: return Vector3.down;
                case PartExplosionDirection.Forward: return Vector3.forward;
                case PartExplosionDirection.Backward: return Vector3.back;
                default: return Vector3.zero;
            }
        }
    }
}
