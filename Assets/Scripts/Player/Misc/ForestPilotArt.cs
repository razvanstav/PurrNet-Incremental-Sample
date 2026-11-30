using UnityEngine;

namespace ProgressiveSample
{
    public sealed class ForestPilotArt : MonoBehaviour
    {
        private Material _material;

        internal static GameObject Build(Transform parent)
        {
            var model = Resources.Load<GameObject>("ForestMechanic");
            var paint = Resources.Load<Texture2D>("ForestMechanicPaint");
            if (model == null || paint == null) return null;

            var pilot = Instantiate(model, parent, false);
            pilot.name = "Forest mechanic";
            var owner = pilot.AddComponent<ForestPilotArt>();
            owner._material = MaterialPalette.CreateDynamic(Color.white, 0.26f, 0.04f);
            MaterialPalette.SetTexture(owner._material, paint);
            foreach (var renderer in pilot.GetComponentsInChildren<MeshRenderer>())
                renderer.sharedMaterial = owner._material;
            return pilot;
        }

        private void OnDestroy()
        {
            if (_material != null) Destroy(_material);
        }
    }
}
