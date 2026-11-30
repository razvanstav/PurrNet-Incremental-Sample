using UnityEngine;

namespace ProgressiveSample
{
    internal static class MineralLandmarkArt
    {
        private const string Directory = "Landmarks/";
        private static Material _paint;

        internal static Transform Model(Transform parent, string asset, string label)
        {
            if (!_paint) _paint = Resources.Load<Material>(Directory + "RelicEnamel");
            var prefab = Resources.Load<GameObject>(Directory + asset);
            var part = Object.Instantiate(prefab, parent, false);
            part.name = label;
            foreach (var renderer in part.GetComponentsInChildren<MeshRenderer>())
                renderer.sharedMaterial = _paint;
            return part.transform;
        }

        internal static void NeckSegment(Transform parent, Vector3 start, Vector3 end, float radius)
        {
            var neck = Model(parent, "HydraNeckPlate", "Gât cu solzi prismatici");
            Vector3 axis = end - start;
            neck.localPosition = start;
            neck.localRotation = Quaternion.LookRotation(axis, Vector3.up);
            neck.localScale = new Vector3(radius, radius, axis.magnitude);
        }
    }
}
