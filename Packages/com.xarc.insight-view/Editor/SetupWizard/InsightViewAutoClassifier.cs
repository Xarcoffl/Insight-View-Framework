using System;
using System.Collections.Generic;
using UnityEngine;

namespace Xarc.InsightView.Editor
{
    /// <summary>
    /// Provides CAD productivity tools for Page 3: bounds-normalized automatic direction assignment
    /// and small-part / fastener auto-grouping.
    /// </summary>
    public static class InsightViewAutoClassifier
    {
        private static readonly string[] FastenerTokens =
        {
            "bolt", "screw", "nut", "washer", "pin", "rivet", "chaflan", "chamfer", "fillet", "fastener", "stud"
        };

        /// <summary>
        /// Assigns Left/Right/Up/Down/Forward/Backward to non-root, non-grouped parts based on their
        /// dominant bounds-normalized offset from assembly center, keeping the largest central base part as Stay.
        /// </summary>
        public static int AutoAssignDirections(GameObject modelAsset, List<ScannedPartEntry> entries)
        {
            if (modelAsset == null || entries == null || entries.Count == 0)
                return 0;

            var root = modelAsset.transform;
            if (!InsightViewModelScanner.TryComputePartBoundsInRootSpace(root, root, out var totalBounds))
                return 0;

            var halfExtents = new Vector3(
                Mathf.Max(0.001f, totalBounds.extents.x),
                Mathf.Max(0.001f, totalBounds.extents.y),
                Mathf.Max(0.001f, totalBounds.extents.z));

            ScannedPartEntry coreCandidate = null;
            float bestCoreScore = -1f;
            var candidateBounds = new Dictionary<ScannedPartEntry, Bounds>();

            for (var i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (entry == null || entry.isRoot || entry.isGroupedDetail)
                    continue;

                var partTf = InsightViewModelScanner.FindPartByRelativePath(modelAsset, entry.relativePath);
                if (partTf == null) continue;
                if (!InsightViewModelScanner.TryComputePartBoundsInRootSpace(root, partTf, out var pBounds))
                    continue;

                candidateBounds[entry] = pBounds;

                var offset = pBounds.center - totalBounds.center;
                var normalizedDist = new Vector3(
                    offset.x / halfExtents.x,
                    offset.y / halfExtents.y,
                    offset.z / halfExtents.z).magnitude;

                // Favor large volume near the assembly center as the stationary core/base.
                var vol = Mathf.Max(0.000001f, pBounds.size.x * pBounds.size.y * pBounds.size.z);
                var score = vol / (0.25f + normalizedDist);
                if (score > bestCoreScore)
                {
                    bestCoreScore = score;
                    coreCandidate = entry;
                }
            }

            var assignedCount = 0;
            for (var i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (entry == null || entry.isRoot)
                    continue;

                if (entry.isGroupedDetail || entry == coreCandidate)
                {
                    entry.direction = PartExplosionDirection.Stay;
                    continue;
                }

                if (!candidateBounds.TryGetValue(entry, out var pBounds))
                    continue;

                var offset = pBounds.center - totalBounds.center;
                var nx = offset.x / halfExtents.x;
                var ny = offset.y / halfExtents.y;
                var nz = offset.z / halfExtents.z;

                var ax = Mathf.Abs(nx);
                var ay = Mathf.Abs(ny);
                var az = Mathf.Abs(nz);

                if (ax >= ay && ax >= az)
                    entry.direction = nx >= 0f ? PartExplosionDirection.Right : PartExplosionDirection.Left;
                else if (ay >= ax && ay >= az)
                    entry.direction = ny >= 0f ? PartExplosionDirection.Up : PartExplosionDirection.Down;
                else
                    entry.direction = nz >= 0f ? PartExplosionDirection.Forward : PartExplosionDirection.Backward;

                assignedCount++;
            }

            return assignedCount;
        }

        /// <summary>
        /// Groups small fasteners/chamfer parts below <paramref name="diagonalThresholdRatio"/>
        /// or matching common CAD fastener naming conventions as non-grabbable parent-following detail parts.
        /// </summary>
        public static int AutoGroupSmallParts(
            List<ScannedPartEntry> entries,
            float diagonalThresholdRatio,
            bool useNameHeuristics = true)
        {
            if (entries == null || entries.Count == 0)
                return 0;

            var threshold = Mathf.Clamp(diagonalThresholdRatio, 0.005f, 0.45f);
            var groupedCount = 0;

            for (var i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (entry == null || entry.isRoot)
                    continue;

                var matchesSize = entry.hasRenderer && entry.boundsDiagonalRatio > 0f && entry.boundsDiagonalRatio <= threshold;
                var matchesToken = useNameHeuristics && ContainsFastenerToken(entry.originalName);

                if (!matchesSize && !matchesToken)
                    continue;

                entry.isGroupedDetail = true;
                entry.direction = PartExplosionDirection.Stay;
                entry.displayName = string.Empty;
                groupedCount++;
            }

            return groupedCount;
        }

        private static bool ContainsFastenerToken(string rawName)
        {
            if (string.IsNullOrWhiteSpace(rawName))
                return false;

            for (var i = 0; i < FastenerTokens.Length; i++)
            {
                if (rawName.IndexOf(FastenerTokens[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }
    }
}
