using UnityEngine;
using UnityEngine.Rendering;

namespace ProgressiveSample
{
    internal sealed class GoldPanArt
    {
        private readonly Transform _echo, _mark, _pan, _arm, _gravel, _flakes;
        private readonly Mesh _circle, _bowl;
        private readonly MeshRenderer _lip;
        private readonly Material _brass, _bright;
        private float _pulseStart;
        internal Vector3 PanPosition => _pan.position;

        internal GoldPanArt(Transform owner)
        {
            var enamel = MaterialPalette.Get(new Color32(44, 87, 87, 255), .42f, .34f);
            var mud = MaterialPalette.Get(new Color32(129, 106, 83, 255), .16f, .06f);
            _brass = MaterialPalette.Get(new Color32(189, 142, 71, 255), .48f, .56f);
            _bright = MaterialPalette.Get(new Color32(255, 218, 112, 255), .62f, .42f, new Color(.52f, .30f, .045f));
            _circle = ProceduralMeshKit.BuildFlatAnnulus(64, .973f, 1f);
            _echo = Part(owner, "Unda detectorului", _circle, _brass, Vector3.zero, Vector3.one);
            _mark = Part(owner, "Semnal aurifer", _circle, _bright, Vector3.zero, Vector3.one);
            for (int i = 0; i < 3; i++)
            {
                var radial = Quaternion.Euler(0, i * 120f, 0) * Vector3.forward;
                Part(_mark, "Grăunte de reper", ProceduralMeshKit.GetOreNuggetMesh(), _bright,
                    radial * .98f + Vector3.up * .05f, new Vector3(.26f, .25f, .30f));
            }
            _bowl = ProceduralMeshKit.BuildHollowHopper(24, .61f, 1.08f, .34f, .075f);
            _pan = Part(owner, "Sită de prospecțiune", _bowl, enamel, Vector3.zero, Vector3.one * .64f);
            _arm = Part(owner, "Brațul sitei", ProceduralMeshKit.GetPylonMesh(), _brass, Vector3.zero, Vector3.one);
            Part(_pan, "Fund emailat", ProceduralMeshKit.GetCoinMesh(), enamel, Vector3.up * .04f, new Vector3(3.2f, .8f, 3.2f));
            _lip = Part(_pan, "Buza sitei", _circle, _brass, Vector3.up * .345f, Vector3.one * 1.09f).GetComponent<MeshRenderer>();
            _gravel = new GameObject("Pietriș").transform;
            _gravel.SetParent(_pan, false);
            _flakes = new GameObject("Pepite în sită").transform;
            _flakes.SetParent(_pan, false);
            for (int i = 0; i < 7; i++)
            {
                var offset = Quaternion.Euler(0f, i * 137.5f, 0f) * Vector3.forward * (.19f + .043f * i);
                Part(_gravel, "Pietriș", ProceduralMeshKit.GetOreNuggetMesh(), mud,
                    offset + Vector3.up * .20f, new Vector3(.81f, .43f, .73f));
                if (i < 4) Part(_flakes, "Pepită", ProceduralMeshKit.GetOreNuggetMesh(), _bright,
                    offset + Vector3.up * .15f, new Vector3(.52f, .23f, .42f));
            }
            Clear();
        }

        internal void Scan(Vector3 from, BaseMineable target)
        {
            Mark(target);
            _pulseStart = Time.time;
            _echo.position = from + Vector3.up * .12f;
            _echo.localScale = Vector3.one;
            _echo.gameObject.SetActive(!WorkshopUI.ReducedMotion);
        }

        internal void Mark(BaseMineable target)
        {
            if (_mark.gameObject.activeSelf != (bool)target) _mark.gameObject.SetActive(target);
            if (!target) return;
            _mark.position = target.transform.position + Vector3.up * .13f;
            _mark.localScale = Vector3.one * (1.42f * target.transform.lossyScale.x);
        }

        internal void TickPulse()
        {
            if (!_echo.gameObject.activeSelf) return;
            float t = Mathf.Clamp01((Time.time - _pulseStart) / .84f);
            _echo.localScale = Vector3.one * Mathf.Lerp(.5f, GoldProspecting.ScanRadius, t * (2f - t));
            if (t >= 1f || WorkshopUI.ReducedMotion) _echo.gameObject.SetActive(false);
        }

        internal void Wash(Vector3 from, Vector3 toward, float held, bool clean)
        {
            if (!_pan.gameObject.activeSelf) _pan.gameObject.SetActive(true);
            if (!_arm.gameObject.activeSelf) _arm.gameObject.SetActive(true);
            Vector3 direction = Vector3.ProjectOnPlane(toward - from, Vector3.up).normalized;
            if (direction.sqrMagnitude < .01f) direction = Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, direction);
            _pan.position = from + Vector3.up * .69f + direction * .47f + side * .85f;
            _arm.position = from + Vector3.up * .57f + side * .18f;
            Vector3 reach = _pan.position - _arm.position;
            _arm.rotation = Quaternion.FromToRotation(Vector3.up, reach.normalized);
            _arm.localScale = new Vector3(.20f, reach.magnitude / 2.35f, .20f);
            float progress = Mathf.Clamp01(held / GoldProspecting.CleanStart);
            float tilt = WorkshopUI.ReducedMotion ? 0f : Mathf.Sin(held * 12f) * 7f;
            _pan.rotation = Quaternion.LookRotation(direction) * Quaternion.Euler(8f + tilt, 0f, -8f - 9f * progress);
            _gravel.localScale = Vector3.one * (1f - progress);
            _flakes.localScale = Vector3.one * Mathf.Lerp(.32f, 1.25f, progress);
            _lip.sharedMaterial = clean ? _bright : _brass;
        }

        internal void HidePan()
        {
            if (_pan.gameObject.activeSelf) _pan.gameObject.SetActive(false);
            if (_arm.gameObject.activeSelf) _arm.gameObject.SetActive(false);
        }

        internal void Clear()
        {
            HidePan();
            Mark(null);
            if (_echo.gameObject.activeSelf) _echo.gameObject.SetActive(false);
        }

        internal void Dispose()
        {
            Object.Destroy(_circle);
            Object.Destroy(_bowl);
        }

        private static Transform Part(Transform parent, string name, Mesh mesh, Material material, Vector3 position, Vector3 scale)
        {
            var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return part.transform;
        }
    }
}
