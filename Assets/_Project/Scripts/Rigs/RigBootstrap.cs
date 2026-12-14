using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Management;

namespace RoadCross.Rigs
{
    public enum RigModeOverride
    {
        Auto = 0,
        ForceVR = 1,
        ForceFPS = 2
    }

    /// <summary>
    /// Selects and spawns either the VR rig (primary) or desktop FPS rig (fallback) at startup.
    /// </summary>
    public sealed class RigBootstrap : MonoBehaviour
    {
        [Header("Mode Selection")]
        [SerializeField] private RigModeOverride modeOverride = RigModeOverride.Auto;

        [Header("Spawn References")]
        [SerializeField] private Transform playerStart;
        [SerializeField] private GameObject vrRigPrefab;
        [SerializeField] private GameObject fpsRigPrefab;

        public static IPlayerRig CurrentRig { get; private set; }
        public static bool IsVRMode { get; private set; }

        public event Action<IPlayerRig> RigReady;

        private GameObject _spawnedRigObject;

        private void Awake()
        {
            ResolveMode(out bool useVR, out string reason);
            IsVRMode = useVR;
            Debug.Log($"[RoadCross] Rig mode = {(useVR ? "VR" : "FPS")} (reason: {reason})");

            SpawnRig(useVR);
        }

        private void OnDestroy()
        {
            if (_spawnedRigObject != null && ReferenceEquals(CurrentRig, _spawnedRigObject.GetComponentInChildren<IPlayerRig>()))
            {
                CurrentRig = null;
            }
        }

        private void ResolveMode(out bool useVR, out string reason)
        {
            string cliMode = GetCommandLineMode();
            if (string.Equals(cliMode, "vr", StringComparison.OrdinalIgnoreCase))
            {
                useVR = true;
                reason = "command-line -mode vr";
                return;
            }
            if (string.Equals(cliMode, "fps", StringComparison.OrdinalIgnoreCase))
            {
                useVR = false;
                reason = "command-line -mode fps";
                return;
            }

            if (modeOverride == RigModeOverride.ForceVR)
            {
                useVR = true;
                reason = "inspector override ForceVR";
                return;
            }
            if (modeOverride == RigModeOverride.ForceFPS)
            {
                useVR = false;
                reason = "inspector override ForceFPS";
                return;
            }

            bool hasActiveLoader = XRGeneralSettings.Instance != null
                && XRGeneralSettings.Instance.Manager != null
                && XRGeneralSettings.Instance.Manager.activeLoader != null;

            bool hasRunningDisplay = false;
            if (hasActiveLoader)
            {
                var displays = new List<XRDisplaySubsystem>();
                SubsystemManager.GetSubsystems(displays);
                for (int i = 0; i < displays.Count; i++)
                {
                    if (displays[i] != null && displays[i].running)
                    {
                        hasRunningDisplay = true;
                        break;
                    }
                }
            }

            if (hasActiveLoader && hasRunningDisplay)
            {
                useVR = true;
                reason = $"Auto (activeLoader={XRGeneralSettings.Instance.Manager.activeLoader.name}, XRDisplaySubsystem running)";
            }
            else
            {
                useVR = false;
                reason = hasActiveLoader
                    ? "Auto (XR loader present but no XRDisplaySubsystem running)"
                    : "Auto (no active XR loader)";
            }
        }

        private void SpawnRig(bool useVR)
        {
            GameObject prefab = useVR ? vrRigPrefab : fpsRigPrefab;
            if (prefab == null)
            {
                Debug.LogWarning($"[RoadCross] RigBootstrap: {(useVR ? "vrRigPrefab" : "fpsRigPrefab")} is not assigned yet.");
                return;
            }

            Vector3 spawnPos = playerStart != null ? playerStart.position : Vector3.zero;
            Quaternion spawnRot = playerStart != null ? playerStart.rotation : Quaternion.identity;

            _spawnedRigObject = Instantiate(prefab, spawnPos, spawnRot, transform);
            var rig = _spawnedRigObject.GetComponentInChildren<IPlayerRig>();
            if (rig == null)
            {
                Debug.LogError($"[RoadCross] Spawned rig prefab '{prefab.name}' does not implement IPlayerRig.");
                return;
            }

            rig.PlaceAt(new Pose(spawnPos, spawnRot));
            CurrentRig = rig;
            RigReady?.Invoke(rig);
        }

        private static string GetCommandLineMode()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], "-mode", StringComparison.OrdinalIgnoreCase))
                {
                    return args[i + 1];
                }
            }
            return null;
        }
    }
}
