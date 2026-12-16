using System.Collections.Generic;
using UnityEngine;

namespace Xarc.InsightView.Editor
{
    /// <summary>
    /// Scans a single 3D model asset hierarchy into editable <see cref="ScannedPartEntry"/> records,
    /// including normalized mesh diagonal ratios for small-part / fastener auto-grouping.
    /// </summary>
    public static class InsightViewModelScanner
    {
        public static List<ScannedPartEntry> ScanModel(GameObject modelAsset)
        {
            var results = new List<ScannedPartEntry>();
            if (modelAsset == null) return results;

            var totalDiag = ComputeHierarchyDiagonal(modelAsset.transform);
            ScanRecursive(modelAsset.transform, modelAsset.transform, "", 0, isRoot: true, totalDiag, results);
            return results;
        }

        private static void ScanRecursive(
            Transform root,
            Transform current,
            string parentPath,
            int depth,
            bool isRoot,
            float totalDiagonal,
            List<ScannedPartEntry> results)
        {
            var relPath = isRoot
                ? string.Empty
                : (string.IsNullOrEmpty(parentPath) ? current.name : $"{parentPath}/{current.name}");

            var hasRenderer = current.GetComponent<Renderer>() != null;
            var diagRatio = 1f;
            if (!isRoot && TryComputePartBoundsInRootSpace(root, current, out var partBounds) && totalDiagonal > 0.0001f)
                diagRatio = Mathf.Clamp01(partBounds.size.magnitude / totalDiagonal);
            else if (!isRoot && !hasRenderer && current.childCount == 0)
                diagRatio = 0f;

            results.Add(new ScannedPartEntry
            {
                relativePath = relPath,
                depth = depth,
                originalName = current.name,
                editedName = current.name,
                displayName = isRoot ? current.name : string.Empty,
                direction = PartExplosionDirection.Stay,
                stage = 1,
                isRoot = isRoot,
                hasRenderer = hasRenderer,
                boundsDiagonalRatio = diagRatio
            });

            for (var i = 0; i < current.childCount; i++)
                ScanRecursive(root, current.GetChild(i), relPath, depth + 1, isRoot: false, totalDiagonal, results);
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

        public static float ComputeHierarchyDiagonal(Transform root)
        {
            return TryComputePartBoundsInRootSpace(root, root, out var bounds)
                ? Mathf.Max(0.0001f, bounds.size.magnitude)
                : 1f;
        }

        public static bool TryComputePartBoundsInRootSpace(Transform root, Transform part, out Bounds rootSpaceBounds)
        {
            rootSpaceBounds = default;
            if (root == null || part == null) return false;

            var meshFilters = part.GetComponentsInChildren<MeshFilter>(true);
            var hasAny = false;
            var rootWorldToLocal = root.worldToLocalMatrix;

            for (var i = 0; i < meshFilters.Length; i++)
            {
                var mf = meshFilters[i];
                if (mf == null || mf.sharedMesh == null) continue;

                var localToRoot = rootWorldToLocal * mf.transform.localToWorldMatrix;
                var meshBounds = mf.sharedMesh.bounds;
                var transformed = TransformBounds(localToRoot, meshBounds);

                if (!hasAny)
                {
                    rootSpaceBounds = transformed;
                    hasAny = true;
                }
                else
                {
                    rootSpaceBounds.Encapsulate(transformed);
                }
            }

            if (hasAny) return true;

            var skinned = part.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (var i = 0; i < skinned.Length; i++)
            {
                var smr = skinned[i];
                if (smr == null || smr.sharedMesh == null) continue;
                var localToRoot = rootWorldToLocal * smr.transform.localToWorldMatrix;
                var transformed = TransformBounds(localToRoot, smr.sharedMesh.bounds);
                if (!hasAny)
                {
                    rootSpaceBounds = transformed;
                    hasAny = true;
                }
                else
                {
                    rootSpaceBounds.Encapsulate(transformed);
                }
            }

            return hasAny;
        }

        private static Bounds TransformBounds(Matrix4x4 matrix, Bounds localBounds)
        {
            var c = localBounds.center;
            var e = localBounds.extents;

            var min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            var max = new Vector3(float.MinValue, float.MinValue, float.MinValue);

            for (var sx = -1; sx <= 1; sx += 2)
            for (var sy = -1; sy <= 1; sy += 2)
            for (var sz = -1; sz <= 1; sz += 2)
            {
                var corner = matrix.MultiplyPoint3x4(new Vector3(c.x + sx * e.x, c.y + sy * e.y, c.z + sz * e.z));
                min = Vector3.Min(min, corner);
                max = Vector3.Max(max, corner);
            }

            var b = new Bounds();
            b.SetMinMax(min, max);
            return b;
        }
    }
}
