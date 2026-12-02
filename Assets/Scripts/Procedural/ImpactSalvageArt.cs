using UnityEngine;
using UnityEngine.Rendering;

namespace ProgressiveSample
{
    internal sealed class ImpactSalvageArt
    {
        private readonly ImpactSalvage _yard;
        private readonly Transform _root, _roller, _plate, _pulleys, _drum;
        private readonly Transform[] _blocks = new Transform[ImpactSalvage.Grades], _stock = new Transform[3];
        private readonly LineRenderer _cable;
        private readonly Vector3[] _rope = new Vector3[9];

        internal ImpactSalvageArt(Transform parent, ImpactSalvage yard)
        {
            _yard = yard;
            _root = new GameObject("Șantierul craterului").transform;
            _root.SetParent(parent, false);
            _root.position = yard.Center;
            var mill = RelayWorkshopArt.ImpactMill(_root, yard.MillPosition - yard.Center);
            _roller = RelayWorkshopArt.MillRoller(mill);
            _plate = RelayWorkshopArt.TitaniumPlate(mill, new(0,.61f,.28f));
            _plate.name = "Placă între role";
            for (int i = 0; i < _stock.Length; i++)
                _stock[i] = RelayWorkshopArt.TitaniumPlate(mill, new(1.76f, .52f + i * .12f, .16f));
            var winch = RelayWorkshopArt.ImpactWinch(_root, yard.WinchPosition - yard.Center);
            _pulleys = RelayWorkshopArt.DoublePulley(winch);
            _drum = RelayWorkshopArt.DrumReinforcement(winch);
            for (int i = 0; i < _blocks.Length; i++)
            {
                var block = RelayWorkshopArt.HaulBlock(_root);
                block.name = ImpactSalvage.BlockName(i);
                block.localRotation = Quaternion.Euler(0, 29 + i * 72, 0);
                block.localScale = Vector3.one * (1f + .32f * i);
                _blocks[i] = block;
            }
            var cable = new GameObject("Cablu de remorcare", typeof(LineRenderer));
            cable.transform.SetParent(_root, false);
            _cable = cable.GetComponent<LineRenderer>();
            _cable.useWorldSpace = true;
            _cable.positionCount = _rope.Length;
            _cable.startWidth = .092f;
            _cable.endWidth = .069f;
            _cable.numCapVertices = 3;
            _cable.numCornerVertices = 3;
            _cable.generateLightingData = true;
            _cable.shadowCastingMode = ShadowCastingMode.Off;
            _cable.sharedMaterial = MaterialPalette.Get(new Color32(236, 177, 81, 255), .51f, .48f, new Color(.22f,.12f,.03f));
            _cable.enabled = false;
            MachineStatusSign.Register(mill, new Vector3(1.8f,2.1f,0), () => new MachineStatus("Laminor de titan", "",
                yard.OreInMill > 0 ? "Laminează" : "Primește blocul între role", $"{yard.OreInMill} meteorit · {ImpactSalvage.PlateCount(yard.Plates)}", WorkshopUI.Honey, yard.OreInMill > 0 ? yard.Rolling : -1f));
            MachineStatusSign.Register(winch, new Vector3(1.8f,2.5f,0), () => new MachineStatus("Troliul craterului", yard.Equipped ? "V · Expediază" : "V · Montează",
                yard.UseName, yard.Equipped ? $"{ImpactSalvage.PlateCount(yard.Plates)} de expediat" : $"{yard.Plates}/{ImpactSalvage.PlateCount(yard.NextCost)}", WorkshopUI.Mint));
            Refresh();
        }

        internal void SetOpen(bool open)
        {
            _root.gameObject.SetActive(open);
            Refresh();
        }

        internal void Refresh()
        {
            for (int i = 0; i < _blocks.Length; i++)
            {
                _blocks[i].position = _yard.BlockPosition(i);
                SetVisible(_blocks[i], _yard.Available(i));
                SetVisible(_stock[i], i < _yard.Plates);
            }
            SetVisible(_pulleys, _yard.Level >= 1);
            SetVisible(_drum, _yard.Equipped);
            SetVisible(_plate, _yard.OreInMill > 0);
            _roller.localRotation = Quaternion.Euler(WorkshopUI.ReducedMotion ? 0f : _yard.Rolling * 360f, 0, 0);
            _plate.localPosition = new Vector3(0, .61f, Mathf.Lerp(-.72f, .94f, _yard.Rolling));
            _plate.localScale = new Vector3(1f, 1f, Mathf.Lerp(.35f, 1f, _yard.Rolling));
            if (_yard.Hook < 0) _cable.enabled = false;
        }

        private static void SetVisible(Transform part, bool show)
        {
            if (part.gameObject.activeSelf != show) part.gameObject.SetActive(show);
        }

        internal void Cable(int grade, Vector3 robot)
        {
            _cable.enabled = grade >= 0;
            if (grade < 0) return;
            Vector3 end = _blocks[grade].TransformPoint(Vector3.up * .94f);
            Vector3 start = robot + Vector3.up * .64f;
            float slack = Mathf.Lerp(.44f, .035f, Mathf.InverseLerp(.75f, 2.45f, ImpactSalvage.Distance(start, end)));
            for (int i = 0; i < _rope.Length; i++)
            {
                float t = i / (float)(_rope.Length - 1);
                _rope[i] = Vector3.Lerp(start, end, t) - Vector3.up * (slack * 4f * t * (1f - t));
            }
            _cable.SetPositions(_rope);
        }
    }

    internal sealed partial class RelayWorkshopArt
    {
        private static Material HotIron => MaterialPalette.Get(new Color32(212,109,66,255), .32f,.28f, new Color(.40f,.105f,.025f));
        private static Material Titanium => MaterialPalette.Get(new Color32(181,198,207,255), .66f,.55f);

        internal static Transform ImpactMill(Transform parent, Vector3 position) =>
            Cast(parent, "Laminor de titan", ResourceType.Meteorite, position, a =>
            {
                a.Box(a._deck, new(0,.10f,0), new(3.0f,.20f,3.8f));
                a.Box(a._iron, new(0,.38f,0), new(2.4f,.43f,2.65f));
                foreach (float x in new[] { -1.03f, 1.03f })
                {
                    a.Box(Brass, new(x,.83f,.05f), new(.32f,.84f,1.08f));
                    a.Box(a._iron, new(x,1.32f,.05f), new(.42f,.19f,1.19f));
                    a.Cylinder(a._steel, new(x,.74f,-1.23f), new(x,.74f,1.26f), .075f);
                }
                for (int i = 0; i < 5; i++)
                {
                    float z = -.98f + .46f*i;
                    a.Cylinder(a._steel, new(-.82f,.48f,z), new(.82f,.48f,z), .14f);
                }
                a.Box(a._deck, new(1.77f,.40f,.15f), new(1.25f,.22f,1.38f));
                for (int i = 0; i < 3; i++)
                    a.Box(Brass, new(-.72f + i * .69f, .214f, -1.63f), new(.28f,.024f,.12f), -28);
            });

        internal static Transform MillRoller(Transform mill) =>
            Cast(mill, "Rolă de presare", ResourceType.Meteorite, new(0,.94f,.03f), a =>
            {
                a.Cylinder(a._steel, Vector3.left * .94f, Vector3.right * .94f, .29f);
                for (int i = -2; i <= 2; i++)
                    a.Cylinder(i == 0 ? Brass : a._iron, new(i*.36f,0,0), new(i*.36f+.045f,0,0), .30f);
                a.Beam(HotIron, new(-.55f,.29f,0), new(.55f,.29f,0), .035f,.04f);
            });

        internal static Transform TitaniumPlate(Transform parent, Vector3 position) =>
            Cast(parent, "Placă de titan", ResourceType.Meteorite, position, a =>
            {
                a.Box(Titanium, Vector3.up * .055f, new(.96f,.11f,.68f));
                a.Box(a._iron, new(-.32f,.118f,0), new(.10f,.014f,.66f));
                for (int i = 0; i < 3; i++) a.Box(Brass, new(.07f + .10f*i,.119f,.13f), new(.045f,.014f,.22f), -27);
            });

        internal static Transform ImpactWinch(Transform parent, Vector3 position) =>
            Cast(parent, "Troliul craterului", ResourceType.Meteorite, position, a =>
            {
                a.Box(a._deck, new(0,.11f,0), new(3.32f,.22f,2.85f));
                foreach (float x in new[] { -.78f, .78f })
                {
                    a.Beam(a._iron, new(x,.24f,-.79f), new(x,1.36f,.25f), .22f,.21f);
                    a.Beam(a._iron, new(x,.24f,.91f), new(x,1.36f,.25f), .22f,.21f);
                }
                a.Cylinder(a._steel, new(-.94f,1.27f,.20f), new(.94f,1.27f,.20f), .32f);
                for (int i = -4; i <= 4; i++) a.Cylinder(Rubber, new(i*.105f,1.27f,.20f), new(i*.105f+.078f,1.27f,.20f), .36f);
                a.Beam(Brass,new(-.77f,.29f,.22f),new(-.77f,2.18f,-.49f),.14f,.22f);
                a.Box(a._iron, new(1.13f,.34f,-.48f),new(.84f,.24f,1.22f));
            });

        internal static Transform DoublePulley(Transform winch) =>
            Cast(winch, "Scripete dublu", ResourceType.Meteorite, new(-.77f,2.10f,-.46f), a =>
            {
                foreach (float x in new[] { -.14f,.14f })
                    a.Cylinder(Brass, new(x-.05f,0,0), new(x+.05f,0,0), .35f, true);
                a.Cylinder(Titanium, Vector3.left*.24f,Vector3.right*.24f,.12f);
            });

        internal static Transform DrumReinforcement(Transform winch) =>
            Cast(winch, "Banda de titan", ResourceType.Meteorite, new(0,1.27f,.20f), a =>
            {
                foreach (float x in new[] { -.58f,.52f })
                    a.Cylinder(Titanium, new(x,0,0), new(x+.095f,0,0), .50f, true);
            });

        internal static Transform HaulBlock(Transform parent) =>
            Cast(parent, "Bloc de impact cu inel", ResourceType.Meteorite, Vector3.zero, a =>
            {
                a.Add(a._iron, ProceduralMeshKit.GetSiloMoundMesh(), Matrix4x4.TRS(new(0,.02f,0),Quaternion.Euler(4,23,8),new(1.05f,1.42f,1.05f)));
                a.Add(HotIron, ProceduralMeshKit.GetOreNuggetMesh(), Matrix4x4.TRS(new(.21f,.31f,-.28f),Quaternion.Euler(10,31,17),new(2.45f,2.15f,1.25f)));
                a.Box(a._steel, new(0,.67f,0),new(.44f,.13f,.38f),13f);
                a.Cylinder(Brass, new(0,.91f,-.05f), new(0,.91f,.055f), .235f, true);
            });
    }
}
