using UnityEngine;

namespace ProgressiveSample
{
    // One finished spool represents the shared stock. Only a live batch rolls out of the furnace.
    internal sealed class CopperCoilRack
    {
        private readonly Transform _spool;
        private float _arrival = float.NegativeInfinity;
        private static readonly Vector3 Rest = new(0, .59f, -.34f);
        private static readonly Vector3 Mouth = new(0, .76f, .32f);

        internal CopperCoilRack(Transform furnace)
        {
            var tray = RelayWorkshopArt.CoolingRack(furnace, new Vector3(.26f, .03f, -1.14f));
            _spool = RelayWorkshopArt.CopperSpool(tray, Rest);
            _spool.gameObject.SetActive(false);
        }

        internal void ReceiveBatch() => _arrival = Time.time;
        internal void FinishMotion()
        {
            _arrival = float.NegativeInfinity;
            _spool.localPosition = Rest;
            _spool.localRotation = Quaternion.identity;
        }

        internal void Tick(bool inStock)
        {
            if (_spool.gameObject.activeSelf != inStock) _spool.gameObject.SetActive(inStock);
            if (float.IsNegativeInfinity(_arrival)) return;
            if (!inStock) { FinishMotion(); return; }
            float t = WorkshopUI.ReducedMotion ? 1f : Mathf.Clamp01((Time.time - _arrival) / .55f);
            float travel = Mathf.SmoothStep(0f, 1f, t);
            _spool.localPosition = Vector3.Lerp(Mouth, Rest, travel);
            _spool.localRotation = Quaternion.Euler((1f - travel) * 74f, 0f, 0f);
            if (t >= 1f) FinishMotion();
        }
    }

    internal sealed partial class RelayWorkshopArt
    {
        internal static Transform CoolingRack(Transform parent, Vector3 position) =>
            Cast(parent, "Rastel de răcire", ResourceType.Copper, position, art =>
            {
                art.Box(art._iron, new(0, .06f, 0), new(1.33f, .12f, 1.16f));
                foreach (float x in new[] { -.47f, .47f })
                {
                    art.Beam(art._steel, new(x, .12f, -.49f), new(x, .30f, .44f), .095f, .095f);
                    art.Box(Brass, new(x, .14f, -.48f), new(.16f, .21f, .10f));
                }
            });

        internal static Transform CopperSpool(Transform parent, Vector3 position) =>
            Cast(parent, "Bobină de cupru", ResourceType.Copper, position, art =>
            {
                var winding = MaterialPalette.Get(new Color(.96f, .44f, .17f), .60f, .57f);
                var undercoat = MaterialPalette.Get(new Color(.52f, .19f, .09f), .48f, .46f);
                art.Cylinder(undercoat, new(-.48f, 0, 0), new(.48f, 0, 0), .37f);
                foreach (float side in new[] { -1f, 1f })
                {
                    float x = side * .51f;
                    art.Cylinder(art._iron, new(x-.044f, 0, 0), new(x+.044f, 0, 0), .55f, true);
                    art.Cylinder(Brass, new(x-.014f, 0, 0), new(x+.014f, 0, 0), .57f, true);
                    art.Cylinder(art._steel, new(x-.08f, 0, 0), new(x+.08f, 0, 0), .19f, true);
                    for (int spoke = 0; spoke < 4; spoke++)
                    {
                        Vector3 radius = Quaternion.Euler(45f + spoke * 90f, 0f, 0f) * Vector3.up;
                        var hub = new Vector3(x, 0, 0);
                        art.Beam(art._iron, hub + radius * .14f, hub + radius * .49f, .075f, .064f);
                    }
                }

                // A single pitched conductor with an exposed end, wound over a darker first layer.
                const int turns = 8, stepsPerTurn = 18, steps = turns * stepsPerTurn;
                Vector3 previous = new(-.46f, .406f, 0);
                for (int i = 1; i <= steps; i++)
                {
                    float angle = i * 2f * Mathf.PI / stepsPerTurn;
                    Vector3 next = new(Mathf.Lerp(-.46f, .46f, i / (float)steps), .406f * Mathf.Cos(angle), .406f * Mathf.Sin(angle));
                    art.Cylinder(winding, previous, next, .050f);
                    previous = next;
                }
                var bend = new Vector3(.55f, .41f, .18f);
                art.Cylinder(winding, previous, bend, .050f);
                art.Cylinder(winding, bend, new(.61f, .31f, .28f), .050f);
            });
    }
}
