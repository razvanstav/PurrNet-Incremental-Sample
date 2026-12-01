using UnityEngine;

namespace ProgressiveSample
{
    internal sealed class ForestLandmarks
    {
        private readonly Transform _wreck, _frame, _trunk, _stump, _seed;
        private readonly Transform[] _roots;
        private readonly Transform[] _wounds = new Transform[3];
        private readonly Transform[,] _barkFlaps = new Transform[3, 2];
        private Transform _survivingRotor;
        private readonly Vector3 _wreckFrame, _workshop;

        private readonly Material _bark = MaterialPalette.Get(new Color(.30f, .16f, .08f));
        private readonly Material _heartwood = MaterialPalette.Get(new Color(.75f, .46f, .19f));
        private readonly Material _foliage = MaterialPalette.Get(new Color(.19f, .42f, .21f));
        private readonly Material _moss = MaterialPalette.Get(new Color(.35f, .57f, .25f));
        private readonly Material _resin = MaterialPalette.Get(new Color(.98f, .65f, .20f), .45f, .1f, new Color(.74f, .35f, .06f));

        public ForestLandmarks(Transform owner, Vector3 center, Vector3 wreck, Vector3 colossus, Vector3[] roots, ForestExpedition expedition)
        {
            var root = Group(owner, "Expediția din codru", center);
            _workshop = center + new Vector3(4.3f, .22f, -3.2f);
            _wreckFrame = wreck + new Vector3(.65f, .32f, -.9f);
            _frame = Group(root, "Șasiul dronei", _wreckFrame);
            if (ForestArtStyle.Detailed) BuildDamagedDrone();
            else BuildFrame(_frame);

            _wreck = Group(root, "Trunchi peste epavă", wreck);
            if (ForestArtStyle.Detailed)
            {
                var fallen = ForestMachineArt.Timber("Trunchi peste nacelă", _wreck, 4.65f, 1.22f);
                fallen.localPosition = new Vector3(0, .69f, .38f);
                fallen.localRotation = Quaternion.Euler(-5f, 73f, -4f);
            }
            else Limb(_wreck, new Vector3(-2.1f, .55f, -.2f), new Vector3(2.1f, .75f, .7f), .69f);
            Limb(_wreck, Vector3.up * .55f, new Vector3(-.35f, 1.5f, -.4f), .25f);
            MeshPart(_wreck, "Fisură", ProceduralMeshKit.GetCrystalMesh(), _resin, new Vector3(0, .89f, -.33f), new Vector3(.68f, 1.30f, .52f));
            AddTarget(_wreck, 2.3f, expedition, -1);

            _roots = new Transform[roots.Length];
            for (int i = 0; i < roots.Length; i++)
            {
                var anchor = Group(root, ForestExpedition.RootName(i), center + roots[i]);
                _roots[i] = anchor;
                if (ForestArtStyle.Detailed)
                {
                    ForestColossusArt.BuildRoot(anchor, i == 0);
                    if (i == 1)
                    {
                        var stone = MaterialPalette.Get(new Color(.49f, .50f, .46f), .24f);
                        var rock = MeshPart(anchor, "Bloc crăpat de rădăcină", ProceduralMeshKit.GetSiloMoundMesh(),
                            stone, new(.76f, .95f, .78f), new(1.95f, 2.45f, 2.06f));
                        rock.localRotation = Quaternion.Euler(-9,33,12);
                        rock = MeshPart(anchor, "Jumătate deplasată", ProceduralMeshKit.GetSiloMoundMesh(),
                            stone, new(-.86f,.86f,.88f), new(1.38f, 2.09f, 1.81f));
                        rock.localRotation = Quaternion.Euler(12,-29,-20);
                    }
                    BuildWound(anchor, i, i == 0 ? new(.50f, .68f, -1.02f) : new(-.39f, 1.14f, -1.43f));
                }
                else
                {
                    Limb(anchor, new Vector3(-2.3f, -.18f, 0), new Vector3(-.25f, 1.45f, .25f), .77f);
                    Limb(anchor, new Vector3(.05f, 1.45f, .20f), new Vector3(2.6f, -.2f, .6f), .74f);
                    Limb(anchor, new Vector3(.2f, .95f, .35f), new Vector3(.5f, -.1f, 2f), .5f);
                    MeshPart(anchor, "Fisură de rășină", ProceduralMeshKit.GetCrystalMesh(), _resin, Vector3.up, new Vector3(2.4f, 2.9f, 2.4f));
                }
                AddTarget(anchor, 2.2f, expedition, i);
            }

            _trunk = Group(root, "Arborele-Colos", colossus);
            _stump = Group(root, "Ciotul Colosului", colossus);
            if (ForestArtStyle.Detailed)
            {
                ForestColossusArt.Build(_trunk, _stump);
                BuildWound(_trunk, 2, new(-.10f, 1.46f, -2.02f));
            }
            else
                BuildClassicColossus();
            AddTarget(_trunk, 2.65f, expedition, roots.Length);

            _seed = Group(root, "Sămânța Colosului", center + new Vector3(4.3f, 0f, -3.2f));
            MeshPart(_seed, "Cuib", ProceduralMeshKit.GetPylonHaloMesh(), _heartwood, Vector3.up * .12f, Vector3.one);
            MeshPart(_seed, "Sâmbure", ProceduralMeshKit.GetOreNuggetMesh(), _resin, Vector3.up * .48f, new Vector3(.74f, 1.40f, .74f));
            MeshPart(_seed, "Mugur", ProceduralMeshKit.GetCrystalMesh(), _moss, new Vector3(.09f, 1.14f, 0), new Vector3(1.08f, 1.1f, .82f));
        }

        private void BuildWound(Transform anchor, int index, Vector3 face)
        {
            var socket = Group(anchor, "Tăietură în scoarță", anchor.TransformPoint(face));
            socket.localRotation = Quaternion.Euler(18f, index == 0 ? -12f : 7f, index == 1 ? -11f : 12f);
            socket.localScale = Vector3.one * (index == 2 ? 1.42f : 1f);
            _wounds[index] = MeshPart(socket, "Miez de chihlimbar", ProceduralMeshKit.GetCrystalMesh(),
                _resin, Vector3.zero, new(1.2f, 1.26f, .97f));
            for (int j = 0; j < 2; j++)
            {
                var flap = MeshPart(socket, "Solz de scoarță", ProceduralMeshKit.GetPylonMesh(), _bark,
                    new(0, -.62f, -.14f), new(.54f, .53f, .34f));
                _barkFlaps[index, j] = flap;
            }
            PoseWound(index, 0f, false);
        }

        private void BuildDamagedDrone()
        {
            var shell = Group(_frame, "Dronă avariată", _frame.position);
            shell.localRotation = Quaternion.Euler(2f, 158f, -6f);
            var visor = MaterialPalette.Get(new Color(.13f,.64f,.66f), .54f, .15f, new(.04f,.28f,.33f));
            ForestMachineArt.BuildDrone(shell, HarvestDrone.GetRotorMesh(), visor,
                out _survivingRotor, out var damaged, out var claw, out _);
            claw.localRotation = Quaternion.Euler(14f, 10f, -32f);
            // The whole damaged nacelle hangs below its original mounting point, including its shroud.
            Vector3 socket = damaged.localPosition;
            var mount = Group(shell, "Nacelă dislocată", shell.TransformPoint(socket));
            for (int i = shell.childCount - 1; i >= 0; i--)
            {
                Transform part = shell.GetChild(i);
                if (part != mount && Mathf.Abs(part.localPosition.x - socket.x) < .24f)
                    part.SetParent(mount, true);
            }
            mount.localRotation = Quaternion.Euler(11f, -8f, -39f);
            mount.localPosition += new Vector3(.10f, -.12f, .13f);
            damaged.localRotation *= Quaternion.Euler(-10, 0, 17);
            damaged.localScale = Vector3.Scale(damaged.localScale, new(.80f,1f,.43f));
        }

        private void PoseWound(int index, float cut, bool laserReady)
        {
            float pulse = laserReady && !WorkshopUI.ReducedMotion ? .065f * Mathf.Sin(Time.time * 2.8f) : 0f;
            _wounds[index].localScale = new Vector3(.97f + cut * 1.75f + pulse, 1.26f + cut * .78f, .97f);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1 : 1;
                var flap = _barkFlaps[index, i];
                flap.localPosition = new(side * (.16f + .26f * cut), -.58f, -.22f);
                flap.localRotation = Quaternion.Euler(-9f, side * 13f, -side * (9f + 32f * cut));
            }
        }

        internal void Animate(ForestStage stage, int roots, float cut, bool ready, Vector3 observer)
        {
            if (!ForestArtStyle.Detailed) return;
            if (stage == ForestStage.Wreck && _survivingRotor && (_frame.position - observer).sqrMagnitude < 6400f)
            {
                float signal = WorkshopUI.ReducedMotion ? 0f : Mathf.Sin(Time.time * 11f) * Mathf.Pow(Mathf.Max(0, Mathf.Cos(Time.time * 2f)), 8);
                _survivingRotor.localRotation = Quaternion.Euler(0, -27f + 14f * signal, 0);
            }
            if (stage == ForestStage.Repaired && (_wounds[roots].position - observer).sqrMagnitude < 10000f)
                PoseWound(roots, cut, ready);
        }

        private void BuildClassicColossus()
        {
            var shaft = Limb(_trunk, Vector3.zero, new Vector3(-.65f, 8.9f, .6f), 2.1f);
            shaft.name = "Trunchi străvechi";
            for (int i = 0; i < 5; i++)
            {
                Vector3 spoke = Quaternion.Euler(0f, i * 72 + 15, 0f) * Vector3.forward;
                Limb(_trunk, spoke * 4.2f, Vector3.up * 1.7f, .65f);
                Vector3 branch = spoke * (2.6f + .25f * (i % 2)) + Vector3.up * (7.3f + i * .45f);
                Limb(_trunk, Vector3.up * (4.45f + i * .44f), branch, .84f);
                MeshPart(_trunk, "Coroană", ProceduralMeshKit.GetSiloMoundMesh(), i % 2 == 0 ? _foliage : _moss,
                    branch + Vector3.up, new Vector3(4.7f, 3.6f, 4.3f));
            }
            MeshPart(_trunk, "Inima de rășină", ProceduralMeshKit.GetCrystalMesh(), _resin, new Vector3(0, 2.15f, -1.6f), new Vector3(2.2f, 4.0f, 2.2f));
            MeshPart(_stump, "Scoarță", ProceduralMeshKit.GetChassisMesh(), _bark, Vector3.zero, new Vector3(2.0f, 1.08f, 2f));
            MeshPart(_stump, "Lemn", ProceduralMeshKit.GetChassisMesh(), _heartwood, Vector3.up * .80f, new Vector3(1.70f, .13f, 1.7f));
        }

        private void BuildFrame(Transform frame)
        {
            Material shell = MaterialPalette.Get(new Color(.26f, .31f, .30f), .42f, .52f);
            Material hull = MaterialPalette.Get(new Color(.83f, .53f, .13f), .45f, .30f);
            Material lamp = MaterialPalette.Get(new Color(.16f, .89f, .97f), .65f, .2f, new Color(.16f, .91f, 1.18f));
            MeshPart(frame, "Carcasă", ProceduralMeshKit.GetChassisMesh(), hull, Vector3.zero, new Vector3(.54f, .46f, .7f));
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 offset = new(.79f * side, .19f, 0f);
                MeshPart(frame, "Protecție rotor", ProceduralMeshKit.GetPylonHaloMesh(), shell, offset, new Vector3(.54f, 1f, .54f));
                MeshPart(frame, "Elice ruptă", ProceduralMeshKit.GetCoinMesh(), shell, offset, new Vector3(.95f, .15f, .27f));
            }
            MeshPart(frame, "Baliză", ProceduralMeshKit.GetCrystalMesh(), lamp, new Vector3(.16f, .44f, -.34f), new Vector3(.65f, .85f, .65f));
        }

        private Transform Limb(Transform parent, Vector3 a, Vector3 b, float radius)
        {
            Vector3 segment = b - a;
            var part = MeshPart(parent, "Lemn", ProceduralMeshKit.GetPylonMesh(), _bark, a,
                new Vector3(radius / .48f, segment.magnitude / 2.35f, radius / .48f));
            part.localRotation = Quaternion.FromToRotation(Vector3.up, segment.normalized);
            return part;
        }

        private static Transform MeshPart(Transform parent, string name, Mesh mesh, Material material, Vector3 local, Vector3 size)
        {
            Transform part = new GameObject(name).transform;
            part.SetParent(parent, false);
            part.localPosition = local;
            part.localScale = size;
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            return part;
        }

        private static Transform Group(Transform parent, string name, Vector3 world)
        {
            Transform group = new GameObject(name).transform;
            group.SetParent(parent, false);
            group.position = world;
            return group;
        }

        private static void AddTarget(Transform root, float radius, ForestExpedition expedition, int id)
        {
            root.gameObject.layer = ProceduralNodeFactory.ResolveResourceLayer();
            var collider = root.gameObject.AddComponent<SphereCollider>();
            collider.center = Vector3.up * .65f;
            collider.radius = radius;
            collider.isTrigger = true;
            var target = root.gameObject.AddComponent<ForestDashTarget>();
            target.Expedition = expedition;
            target.Landmark = id;
        }

        public void CarryFrame(Transform player)
        {
            _frame.position = player.position - player.forward * 1.4f + Vector3.up * .75f;
            _frame.rotation = player.rotation * Quaternion.Euler(0, 15, 12);
        }

        public void Refresh(ForestStage stage, int severedRoots)
        {
            _wreck.gameObject.SetActive(stage == ForestStage.Wreck);
            _frame.gameObject.SetActive(stage == ForestStage.Wreck || stage == ForestStage.Carrying || stage == ForestStage.AtBase);
            if (stage == ForestStage.Wreck || stage == ForestStage.AtBase)
            {
                _frame.position = stage == ForestStage.Wreck ? _wreckFrame : _workshop;
                _frame.rotation = Quaternion.Euler(0, 20, stage == ForestStage.Wreck ? -18 : 0);
            }
            for (int i = 0; i < _roots.Length; i++)
                _roots[i].gameObject.SetActive(stage == ForestStage.Repaired && i == severedRoots);
            _trunk.gameObject.SetActive(stage != ForestStage.Copper);
            _stump.gameObject.SetActive(stage == ForestStage.Copper);
            RefreshSeed(stage);
        }

        internal void RefreshSeed(ForestStage stage) =>
            _seed.gameObject.SetActive(stage == ForestStage.Copper && CoreExpedition.Instance?.FragmentHome != true);
    }
}
