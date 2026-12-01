using UnityEngine;

namespace ProgressiveSample
{
    internal sealed class GoldDrillVisual : MonoBehaviour
    {
        private Transform _spindle;
        private Transform _winch;

        internal static GoldDrillVisual Build(Transform relay)
        {
            var mast = new GameObject("Sondă auriferă").AddComponent<GoldDrillVisual>();
            mast.transform.SetParent(relay, false);
            mast.transform.localPosition = Vector3.right * 3f;
            mast.BuildDerrick();
            return mast;
        }

        private void BuildDerrick()
        {
            var iron = MaterialPalette.Get(new Color(.16f, .22f, .28f), .55f, .70f);
            var brass = MaterialPalette.Get(new Color(.9f, .62f, .17f), .63f, .68f);
            var tip = MaterialPalette.Get(new Color(.76f, .42f, .98f), .6f, .5f);
            var footing = ProceduralMeshKit.GetChassisMesh();

            Part("Masă de foraj", transform, ProceduralMeshKit.GetPylonHaloMesh(), iron,
                Vector3.up * .32f, new Vector3(1.7f, 1.8f, 1.7f));
            const int legs = 3;
            for (int i = 0; i < legs; i++)
            {
                var radial = Quaternion.Euler(0, i * 120f, 0) * Vector3.forward;
                var next = Quaternion.Euler(0, (i + 1) * 120f, 0) * Vector3.forward;
                Vector3 foot = radial * 1.45f;
                Vector3 head = radial * .44f + Vector3.up * 3.8f;
                Part("Talpă de sprijin", transform, footing, iron, foot, new Vector3(.38f, .38f, .38f));
                Brace("Picior de sondă", foot, head, .37f, brass);
                Brace("Contravântuire", Vector3.Lerp(foot, head, .22f),
                    Vector3.Lerp(next * 1.45f, next * .44f + Vector3.up * 3.8f, .61f), .16f, iron);
            }
            Part("Motor troliu", transform, footing, iron, Vector3.up * 3.65f, new Vector3(.75f, .8f, .75f));
            Part("Capac troliu", transform, footing, brass, Vector3.up * 4.25f, new Vector3(.62f, .28f, .62f));
            _spindle = new GameObject("Burghiu cu lame elicoidale").transform;
            _spindle.SetParent(transform, false);
            Part("Tijă", _spindle, ProceduralMeshKit.GetPylonMesh(), iron, Vector3.up * .14f,
                new Vector3(.7f, 1.58f, .7f));
            for (int i = 0; i < 10; i++)
            {
                float phase = i * 60f;
                var offset = Quaternion.Euler(0, phase, 0) * Vector3.forward * .19f;
                var tooth = Part("Dinte de foraj", _spindle, ProceduralMeshKit.GetCrystalMesh(), tip,
                    offset + Vector3.up * (.22f + i * .12f), new Vector3(.85f, .95f, .85f));
                tooth.localRotation = Quaternion.Euler(0, phase, 0) * Quaternion.Euler(65, 0, 0);
            }
            Part("Colier de antrenare", _spindle, footing, brass, Vector3.up * 2.92f, new Vector3(.38f, .38f, .38f));
            if (ForestArtStyle.Detailed) _winch = RelayWorkshopArt.DrillWinch(transform);
        }

        private void Brace(string name, Vector3 from, Vector3 to, float width, Material material)
        {
            Vector3 axis = to - from;
            var bar = Part(name, transform, ProceduralMeshKit.GetPylonMesh(), material, from,
                new Vector3(width, axis.magnitude / 2.35f, width));
            bar.localRotation = Quaternion.FromToRotation(Vector3.up, axis);
        }

        private static Transform Part(string name, Transform parent, Mesh mesh, Material material, Vector3 position, Vector3 scale)
        {
            var part = new GameObject(name).transform;
            part.SetParent(parent, false);
            part.localPosition = position;
            part.localScale = scale;
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            return part;
        }

        private void Update()
        {
            var economy = EconomyManager.Instance;
            if (!economy || !economy.GoldDrillBuilt || economy.GoldIngots == int.MaxValue) return;
            float phase = (float)(economy.CaptureCrystalIndustry().goldDrillSeconds / EconomyManager.GoldDrillSecondsPerIngot);
            float descent = .5f - .5f * Mathf.Cos(phase * Mathf.PI * 4f);
            _spindle.localPosition = Vector3.up * (.27f - .36f * descent);
            _spindle.localRotation = Quaternion.Euler(0, phase * (WorkshopUI.ReducedMotion ? 360f : 1080f), 0);
            if (_winch) _winch.localRotation = Quaternion.Euler(descent * 93f, 0, 0);
        }
    }
}
