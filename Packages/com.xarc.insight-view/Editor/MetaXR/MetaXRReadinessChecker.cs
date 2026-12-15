using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Xarc.InsightView.Editor;

namespace Xarc.InsightView.MetaXR.Editor
{
    /// <summary>
    /// Evaluates Quest / Meta XR project readiness (Hand Tracking, Passthrough, XR Loader, Build Target)
    /// without hard-referencing optional XR Management assemblies.
    /// </summary>
    public static class MetaXRReadinessChecker
    {
        public static IReadOnlyList<XRReadinessCheckItem> GetChecks(ExperienceMode mode)
        {
            var items = new List<XRReadinessCheckItem>();
            var projectConfig = OVRProjectConfig.CachedProjectConfig;

            // 1. Hand Tracking Support
            var handsEnabled = projectConfig != null &&
                               projectConfig.handTrackingSupport != OVRProjectConfig.HandTrackingSupport.ControllersOnly;
            items.Add(new XRReadinessCheckItem
            {
                Id = "hand-tracking",
                Label = "Hand Tracking Support",
                Status = handsEnabled ? ReadinessStatus.Pass : ReadinessStatus.Warning,
                Detail = handsEnabled
                    ? $"Enabled ({projectConfig.handTrackingSupport})"
                    : "Currently ControllersOnly — hand microgestures & hand grab require Hands.",
                FixLabel = "Enable Hands",
                FixAction = handsEnabled ? null : () =>
                {
                    var cfg = OVRProjectConfig.CachedProjectConfig;
                    cfg.handTrackingSupport = OVRProjectConfig.HandTrackingSupport.ControllersAndHands;
                    OVRProjectConfig.CommitProjectConfig(cfg);
                }
            });

            // 2. Passthrough Support (relevant for MR & Both)
            if (mode != ExperienceMode.VR)
            {
                var ptEnabled = projectConfig != null &&
                                projectConfig.insightPassthroughSupport != OVRProjectConfig.FeatureSupport.None;
                items.Add(new XRReadinessCheckItem
                {
                    Id = "passthrough",
                    Label = "Insight Passthrough",
                    Status = ptEnabled ? ReadinessStatus.Pass : ReadinessStatus.Warning,
                    Detail = ptEnabled
                        ? $"Enabled ({projectConfig.insightPassthroughSupport})"
                        : "Currently None — MR Passthrough requires Supported or Required.",
                    FixLabel = "Enable Passthrough",
                    FixAction = ptEnabled ? null : () =>
                    {
                        var cfg = OVRProjectConfig.CachedProjectConfig;
                        cfg.insightPassthroughSupport = OVRProjectConfig.FeatureSupport.Supported;
                        OVRProjectConfig.CommitProjectConfig(cfg);
                    }
                });
            }

            // 3. XR Plug-in Management (Android Quest Loader)
            items.Add(CheckXRLoader());

            // 4. Active Build Target
            var isAndroid = EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android;
            items.Add(new XRReadinessCheckItem
            {
                Id = "build-target",
                Label = "Quest Build Target",
                Status = isAndroid ? ReadinessStatus.Pass : ReadinessStatus.Warning,
                Detail = isAndroid
                    ? "Active target: Android (Meta Quest)"
                    : $"Active target: {EditorUserBuildSettings.activeBuildTarget} (switch to Android for Quest builds).",
                FixLabel = "Build Settings",
                FixAction = isAndroid ? null : () => EditorApplication.ExecuteMenuItem("File/Build Profiles")
            });

            // 5. Meta XR Project Setup Tool shortcut
            items.Add(new XRReadinessCheckItem
            {
                Id = "meta-setup-tool",
                Label = "Meta XR Project Setup",
                Status = ReadinessStatus.Pass,
                Detail = "Review Quest manifest & rendering recommendations in Project Settings.",
                FixLabel = "Open Meta XR",
                FixAction = () => SettingsService.OpenProjectSettings("Project/Meta XR")
            });

            return items;
        }

        private static XRReadinessCheckItem CheckXRLoader()
        {
            var perTargetType = Type.GetType("UnityEditor.XR.Management.XRGeneralSettingsPerBuildTarget, Unity.XR.Management.Editor");
            if (perTargetType == null)
            {
                return new XRReadinessCheckItem
                {
                    Id = "xr-loader",
                    Label = "XR Plug-in Management",
                    Status = ReadinessStatus.Fail,
                    Detail = "com.unity.xr.management is not installed.",
                    FixLabel = "Package Manager",
                    FixAction = () => UnityEditor.PackageManager.UI.Window.Open("com.unity.xr.management")
                };
            }

            var method = perTargetType.GetMethod(
                "XRGeneralSettingsForBuildTarget",
                BindingFlags.Public | BindingFlags.Static,
                null,
                new[] { typeof(BuildTargetGroup) },
                null);

            var androidSettings = method?.Invoke(null, new object[] { BuildTargetGroup.Android });
            var managerProp = androidSettings?.GetType().GetProperty("Manager", BindingFlags.Public | BindingFlags.Instance);
            var manager = managerProp?.GetValue(androidSettings);
            var loadersProp = manager?.GetType().GetProperty("activeLoaders", BindingFlags.Public | BindingFlags.Instance);
            var activeLoaders = loadersProp?.GetValue(manager) as IEnumerable;

            var loaderNames = new List<string>();
            if (activeLoaders != null)
            {
                foreach (var loader in activeLoaders)
                {
                    if (loader != null)
                        loaderNames.Add(loader.GetType().Name);
                }
            }

            if (loaderNames.Count > 0)
            {
                return new XRReadinessCheckItem
                {
                    Id = "xr-loader",
                    Label = "XR Loader (Android)",
                    Status = ReadinessStatus.Pass,
                    Detail = $"Active: {string.Join(", ", loaderNames)}",
                    FixLabel = "XR Settings",
                    FixAction = () => SettingsService.OpenProjectSettings("Project/XR Plug-in Management")
                };
            }

            return new XRReadinessCheckItem
            {
                Id = "xr-loader",
                Label = "XR Loader (Android)",
                Status = ReadinessStatus.Warning,
                Detail = "No active XR loader assigned for Android (enable OpenXR in XR Plug-in Management).",
                FixLabel = "Fix XR Plug-in",
                FixAction = () => SettingsService.OpenProjectSettings("Project/XR Plug-in Management")
            };
        }
    }
}
