using UnityEngine;

namespace RoadCross.Rigs
{
    /// <summary>
    /// Platform-agnostic player rig interface (VR room-scale or desktop FPS fallback).
    /// </summary>
    public interface IPlayerRig
    {
        Transform Head { get; }
        Vector3 FeetPosition { get; }
        void PlaceAt(Pose start);
        void SetLocomotionEnabled(bool on);
    }
}
