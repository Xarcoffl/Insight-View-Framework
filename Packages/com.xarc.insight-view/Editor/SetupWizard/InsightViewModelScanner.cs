using System.Collections.Generic;
using UnityEngine;

namespace Xarc.InsightView.Editor
{
    /// <summary>
    /// Scans a single 3D model asset hierarchy into editable <see cref="ScannedPartEntry"/> records.
    /// </summary>
    public static class InsightViewModelScanner
    {
        public static List<ScannedPartEntry> ScanModel(GameObject modelAsset)
        {
            var results = new List<ScannedPartEntry>();
            if (modelAsset == null) return results;

            ScanRecursive(modelAsset.transform, "", 0, isRoot: true, results);
            return results;
        }

        private static void ScanRecursive(
            Transform current,
            string parentPath,
            int depth,
            bool isRoot,
            List<ScannedPartEntry> results)
        {
            var relPath = isRoot
                ? string.Empty
                : (string.IsNullOrEmpty(parentPath) ? current.name : $"{parentPath}/{current.name}");

            var hasRenderer = current.GetComponent<Renderer>() != null;

            results.Add(new ScannedPartEntry
            {
                relativePath = relPath,
                depth = depth,
                originalName = current.name,
                editedName = current.name,
                displayName = isRoot ? current.name : string.Empty,
                direction = PartExplosionDirection.Stay,
                isRoot = isRoot,
                hasRenderer = hasRenderer
            });

            for (var i = 0; i < current.childCount; i++)
                ScanRecursive(current.GetChild(i), relPath, depth + 1, isRoot: false, results);
        }

        /// <summary>
        /// Resolves a scanned entry's Transform on an instantiated model copy before renaming is applied.
        /// </summary>
        public static Transform FindPartByRelativePath(GameObject instanceRoot, string relativePath)
        {
            if (instanceRoot == null) return null;
            if (string.IsNullOrEmpty(relativePath)) return instanceRoot.transform;
            return instanceRoot.transform.Find(relativePath);
        }
    }
}
