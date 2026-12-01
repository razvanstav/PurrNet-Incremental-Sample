using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ProgressiveSample
{
    // The machinery reflects the expedition's state. Interaction remains on the expedition.
    internal sealed class CoreFinaleLandmark
    {
        private readonly Transform _root;
        private readonly Transform _reactor;
        private readonly Transform _seedParent;
        private readonly Transform _fragment;
        private readonly GameObject _intakeSample;
        private readonly GameObject[] _resonators;
        private readonly MeshRenderer[] _phaseArcs;
        private readonly MeshRenderer _innerPlate;
        private readonly MeshRenderer _reactorLamp;
        private Transform _seed;
        private Transform _germFragment;
        private Transform _impactGauge;
        private Transform _impactNeedle;
        private MeshRenderer[] _shipmentLights;
        private int _litShipmentSteps = -1;
        private GameObject _chargedSeed;
        private GameObject _youngTree;
        private GameObject[] _sealCovers;
        private MeshRenderer[] _sealLights;
        private CoreFinalePulse _reactorPulse;
        private CoreFinalePulse _seedPulse;

        private readonly bool _detailed = ForestArtStyle.Detailed;
        private readonly Material _charcoal = MaterialPalette.Get(new Color(.115f, .14f, .18f), .38f, .34f);
        private readonly Material _slate = MaterialPalette.Get(new Color(.235f, .255f, .31f), .31f, .28f);
        private readonly Material _ceramic = MaterialPalette.Get(new Color(.68f, .69f, .70f), .38f, .1f);
        private readonly Material _ochre = MaterialPalette.Get(new Color(.86f, .57f, .22f), .44f, .33f);
        private readonly Material _dark = MaterialPalette.Get(new Color(.30f, .26f, .39f), .28f, .17f);
        private readonly Material _armed = MaterialPalette.Get(new Color(.78f, .48f, .90f), .45f, .14f, new Color(.41f, .14f, .64f));
        private readonly Material _active = MaterialPalette.Get(new Color(.48f, .91f, .91f), .47f, .16f, new Color(.19f, .79f, .87f));
        private readonly Material _amber = MaterialPalette.Get(new Color(1f, .77f, .34f), .38f, .12f, new Color(.71f, .32f, .065f));
        private readonly Mesh _pylon = ProceduralMeshKit.GetPylonMesh();
        private readonly Mesh _crystal = ProceduralMeshKit.GetCrystalMesh();
        private readonly Mesh _rock = ProceduralMeshKit.GetSiloMoundMesh();

        internal CoreFinaleLandmark(CoreExpedition expedition, Vector3 intake, Vector3[] anchors, Vector3 reactor)
        {
            _seedParent = expedition.transform;
            _root = Group(expedition.transform, "Expediția din miezul cuantic");
            _resonators = new GameObject[anchors.Length];
            _phaseArcs = new MeshRenderer[anchors.Length];

            var intakeRoot = At(_root, "Regulator cuantic", intake);
            _reactor = At(_root, "Ancoră Planetară", reactor);
            MachineStatusSign.Register(intakeRoot, new Vector3(1.7f, 1.4f, 0), expedition.ReadRegulator);
            MachineStatusSign.Register(_reactor, new Vector3(2.4f, 3f, .8f), expedition.ReadReactor);
            var detail = new Shapes();
            if (_detailed) BuildImpactSurvey(expedition, detail);
            _intakeSample = BuildIntake(intakeRoot, detail);
            for (int i = 0; i < anchors.Length; i++)
            {
                var mount = At(_root, $"Rezonator {i + 1}", anchors[i]);
                _resonators[i] = BuildResonator(mount, detail, i);
                int index = i;
                MachineStatusSign.Register(mount, new Vector3(1.4f, 1.8f, 0f), () => expedition.ReadResonator(index));
            }
            (_innerPlate, _reactorLamp, _fragment) = BuildReactor(detail);
            detail.Dispose();
            Refresh(false, false, 0, false);
        }

        internal void Refresh(bool unlocked, bool intakeInstalled, int installedAnchors, bool completed)
        {
            _root.gameObject.SetActive(unlocked);
            _intakeSample.SetActive(intakeInstalled);
            for (int i = 0; i < _resonators.Length; i++)
            {
                bool installed = i < installedAnchors;
                _resonators[i].SetActive(installed);
                _phaseArcs[i].sharedMaterial = completed ? _active : installed ? _armed : _dark;
            }
            _innerPlate.sharedMaterial = completed ? _active : _dark;
            _reactorLamp.sharedMaterial = completed ? _active : installedAnchors == _resonators.Length ? _armed : _dark;
            _fragment.gameObject.SetActive(!completed);
        }

        internal void Celebrate()
        {
            if (!_reactorPulse && !WorkshopUI.ReducedMotion)
                _reactorPulse = CoreFinalePulse.Spawn(_reactor, new Color(.31f, .93f, 1f), 5f, 44f, 2.45f);
        }

        internal void BuildSeals(Vector3[] positions)
        {
            if (_sealCovers != null) return;
            _sealCovers = new GameObject[positions.Length];
            _sealLights = new MeshRenderer[positions.Length];
            var detail = new Shapes();
            for (int i = 0; i < positions.Length; i++)
            {
                var socket = At(_reactor, $"Cuplajul sigiliului {i + 1}", positions[i]);
                detail.Round(_charcoal, new(0, .48f, 0), .93f, .16f);
                detail.Arc(_ceramic, .61f, .91f, .637f, .10f, 0, 360f, 12);
                detail.Bake(socket, "Marginea cuplajului");
                detail.Round(_dark, new(0, .643f, 0), .63f, .04f);
                _sealLights[i] = detail.Bake(socket, "Lampa sigiliului");
                var cover = Group(socket, "Capac de siguranță");
                detail.Box(_slate, new(0, .77f, 0), new(.87f, .23f, .78f), 45);
                detail.Box(_ochre, new(0, .904f, 0), new(.58f, .04f, .12f), 45);
                detail.Bake(cover, "Blindajul sigiliului");
                _sealCovers[i] = cover.gameObject;
            }
            detail.Dispose();
        }

        internal void RefreshSeals(int opened, bool ready)
        {
            if (_sealCovers == null) return;
            for (int i = 0; i < _sealCovers.Length; i++)
            {
                _sealCovers[i].SetActive(i >= opened);
                _sealCovers[i].transform.localPosition = ready && i == opened ? Vector3.forward * .36f : Vector3.zero;
                _sealLights[i].sharedMaterial = i < opened ? _armed : ready && i == opened ? _active : _dark;
            }
        }

        internal void BuildSeed(Vector3 seedPosition)
        {
            if (_seed) return;
            _seed = At(_seedParent, "Pepiniera Colosului", seedPosition);
            var detail = new Shapes();
            detail.Round(_charcoal, new(0, .04f, 0), 1.53f, .20f);
            detail.Round(MaterialPalette.Get(new Color(.30f, .19f, .11f), .08f), new(0, .24f, 0), 1.34f, .10f);
            if (_detailed)
            {
                detail.Arc(_ochre, 1.38f, 1.51f, .16f, .13f, 0, 360f, 24);
                for (int i = 0; i < 6; i++)
                    detail.Box(_ceramic, Ray(i * 60) * 1.42f + Vector3.up * .32f, new(.16f, .08f, .29f), i * 60);
            }
            detail.Bake(_seed, "Cuib de germinare");
            var charge = Group(_seed, "Sămânță încărcată");
            _chargedSeed = charge.gameObject;
            detail.Arc(_amber, .36f, .69f, .38f, .08f, 0, 360, 12);
            detail.Bake(charge, "Cuib luminat");
            _germFragment = Part(charge, "Fragment adus acasă", _crystal, _active, new(0, 1.28f, 0), new(1.5f, 1.5f, 1.5f)).transform;
            _germFragment.localRotation = Quaternion.Euler(18f, 32f, 12f);
            Part(charge, "Sămânță în repaus", _crystal, _amber, new(0, .57f, 0), new(.88f, .88f, .88f));
            _youngTree = GrowColossus(_seed, detail);
            detail.Dispose();
            RefreshSeed(false, false);
        }

        internal void RefreshSeed(bool fragmentHome, bool awakened)
        {
            if (!_seed) return;
            _seed.gameObject.SetActive(fragmentHome || awakened);
            _chargedSeed.SetActive(fragmentHome && !awakened);
            _youngTree.SetActive(awakened);
        }

        internal void CelebrateSeed()
        {
            if (_seed && !_seedPulse && !WorkshopUI.ReducedMotion)
                _seedPulse = CoreFinalePulse.Spawn(_seed, new Color(1f, .75f, .24f), 1.2f, 25f, 2.55f, _youngTree.transform);
        }

        private void BuildImpactSurvey(CoreExpedition expedition, Shapes detail)
        {
            var scar = At(_root, "Cicatrice de impact", expedition.ImpactSurveyPosition);
            var basalt = MaterialPalette.Get(new(.095f,.085f,.115f), .46f, .34f);
            var cinder = MaterialPalette.Get(new(.38f,.17f,.12f), .30f, .18f);
            var ember = MaterialPalette.Get(new(1f,.42f,.10f), .50f, .28f, new(.81f,.16f,.025f));
            detail.Round(basalt, Vector3.up * .13f, 1.56f, .18f);
            for (int i = 0; i < 9; i++)
            {
                float bearing = i * 40f + 7f;
                Vector3 ray = Ray(bearing);
                Vector3 rim = ray * (1.55f + i % 3 * .13f);
                detail.Arc(i % 2 == 0 ? basalt : cinder, 1.44f, 2.05f + .12f * (i % 3), .13f,
                    .20f + (i % 4) * .18f, bearing - 15f, 28f, 3);
                detail.Beam(ember, ray * .46f + Vector3.up * .32f, rim + Vector3.up * .33f, .07f);
                if (i % 2 == 0)
                    detail.Beam(cinder, rim + Vector3.up*.39f, ray * (2.62f + i%3*.14f) + Vector3.up*.09f, .23f);
            }
            detail.Bake(scar, "Buză de bazalt și zgură incandescentă");
            var fall = Part(scar, "Fragment înfipt în crater", _rock, basalt, new(.02f,.66f,.11f), new(1.43f,2.1f,1.31f)).transform;
            fall.localRotation = Quaternion.Euler(-14,28,21);
            Part(scar, "Crustă fierbinte", _crystal, ember, new(-.46f,.94f,-.41f), new(.54f,1.12f,.62f));
            _impactGauge = Group(scar, "Indicatorul comenzii de meteorit");
            _impactGauge.localPosition = new(-1.86f, 0, -1.93f);
            _impactGauge.localRotation = Quaternion.Euler(0, 28, 0);
            detail.Round(_charcoal, new(0,.14f,0), .80f, .22f);
            detail.Box(_slate, new(0,.79f,0), new(.63f,1.15f,.47f));
            detail.Box(_ochre, new(0,1.35f,0), new(1.57f,.23f,1.35f));
            detail.Box(_charcoal, new(0,1.48f,0), new(1.44f,.14f,1.24f));
            detail.Arc(_ceramic, .43f,.50f,1.56f,.038f,-74f,148f,12);
            detail.Bake(_impactGauge, "Carcasă și cadran de loturi");
            _shipmentLights = new MeshRenderer[4];
            for (int i = 0; i < _shipmentLights.Length; i++)
            {
                detail.Box(_dark, new((i - 1.5f) * .29f,1.575f,-.40f), new(.21f,.065f,.14f));
                _shipmentLights[i] = detail.Bake(_impactGauge, $"Lot {i + 1}");
            }
            _impactNeedle = Group(_impactGauge, "Acul comenzii");
            detail.Beam(ember, Vector3.up * 1.61f, new(0,1.61f,.48f), .08f);
            detail.Round(_ceramic, Vector3.up * 1.59f, .09f, .085f);
            detail.Bake(_impactNeedle, "Ac emailat");
            MachineStatusSign.Register(_impactGauge, new(0, 2f, 0), () =>
                new MachineStatus("Observator de impact", "Comanda atelierului", expedition.MeteoriteProgress,
                    expedition.DrillMaterialsReady ? "Lot complet" : "Livrare la tocător sau releu",
                    WorkshopUI.Honey, (float)(expedition.CaptureState().meteoriteDelivered / CoreExpedition.MeteoriteDeliveryGoal)));
        }

        internal void Animate(Vector3 observer, int anchors, int seals, float shipment)
        {
            if (!_detailed) return;
            bool still = WorkshopUI.ReducedMotion;
            if (_impactGauge && (_impactGauge.position - observer).sqrMagnitude < 6400f)
            {
                _impactNeedle.localRotation = Quaternion.Euler(0, Mathf.Lerp(-74f, 74f, shipment), 0);
                int steps = Mathf.Clamp(Mathf.FloorToInt(shipment * _shipmentLights.Length), 0, _shipmentLights.Length);
                if (steps != _litShipmentSteps)
                {
                    for (int i = 0; i < _shipmentLights.Length; i++)
                        _shipmentLights[i].sharedMaterial = i < steps ? _amber : _dark;
                    _litShipmentSteps = steps;
                }
            }
            if (seals < _resonators.Length && (_reactor.position - observer).sqrMagnitude < 10000f)
            {
                float charge = anchors / (float)_resonators.Length;
                float phase = still ? 0f : Time.time;
                _fragment.localPosition = Vector3.up * (4.12f + charge * (.27f + .18f * Mathf.Sin(phase * 2f)));
                _fragment.localRotation = Quaternion.Euler(-11f + 6f * charge, 28f + phase * charge * 26f, 16f - 9f * charge);
                if (anchors == _resonators.Length && _sealCovers != null)
                    _sealCovers[seals].transform.localPosition = Vector3.forward * (.39f + .13f * Mathf.Sin(phase * 2.1f));
            }
            if (_germFragment && _chargedSeed.activeInHierarchy && (_seed.position - observer).sqrMagnitude < 6400f)
            {
                float phase = still ? 0f : Time.time;
                _germFragment.localPosition = Vector3.up * (1.28f + .12f * Mathf.Sin(phase * 1.9f));
                _germFragment.localRotation = Quaternion.Euler(18f, 32f + phase * 25f, 12f);
            }
        }

        private GameObject BuildIntake(Transform root, Shapes detail)
        {
            detail.Box(_charcoal, new(0, .10f, 0), new(6.88f, .18f, 3.96f));
            detail.Box(_slate, new(0, .22f, 0), new(6.68f, .08f, 3.77f));
            detail.Box(_ochre, new(0, .272f, -1.84f), new(6.63f, .05f, .12f));
            detail.Round(_charcoal, new(-.46f, .24f, .07f), 1.42f, .87f);
            detail.Arc(_ceramic, .61f, 1.25f, 1.08f, .29f, 0, 360f, 12, new(-.46f, 0, .07f));
            detail.Round(_dark, new(-.46f, .97f, .07f), .64f, .13f);
            if (_detailed)
            {
                for (int i = 0; i < 3; i++)
                {
                    Vector3 pin = Ray(30 + 120 * i) * 1.11f + new Vector3(-.46f, 1.14f, .07f);
                    detail.Round(_ochre, pin, .18f, .65f);
                    detail.Round(_charcoal, pin + Vector3.up * .56f, .27f, .10f);
                }
                for (int i = 0; i < 4; i++)
                {
                    float x = 1.38f + i * .43f;
                    detail.Box(_slate, new(x, .68f, .35f), new(.33f, .88f, 1.22f));
                    detail.Box(_ceramic, new(x, .83f, .94f), new(.23f, .39f, .08f));
                }
                detail.Box(_charcoal, new(1.98f, .45f, .35f), new(1.96f, .43f, 1.53f));
                detail.Box(_ochre, new(-2.44f, .53f, -.66f), new(.61f, .62f, .70f), -18f);
                detail.Box(_dark, new(-2.44f, .87f, -.66f), new(.46f, .08f, .43f), -18f);
                for (int stripe = 0; stripe < 6; stripe++)
                    detail.Box(_ceramic, new(-2.83f + stripe * .26f, .274f, -1.45f), new(.108f, .016f, .31f), 35);
            }
            // The ring geometry sits over the receiving throat, which is offset from the control bank.
            detail.Bake(root, "Placă de serviciu și receptor");
            var sample = Group(root, "Probă cuantică montată");
            var gem = Part(sample, "Probă cuantică", _crystal, _armed, new(-.46f, 1.66f, .07f), new(1.75f, 1.90f, 1.75f));
            gem.transform.localRotation = Quaternion.Euler(-18f, 20f, 31f);
            detail.Box(_active, new(-2.44f, .92f, -.66f), new(.39f, .034f, .34f), -18f);
            detail.Bake(sample, "Indicator al receptorului");
            return sample.gameObject;
        }

        private GameObject BuildResonator(Transform root, Shapes detail, int index)
        {
            float yaw = 15f + index * 36f;
            detail.Round(_charcoal, new(0, .03f, 0), 2.84f, .35f);
            detail.Arc(_ochre, 2.54f, 2.66f, .32f, .08f, 0, 360, 12);
            detail.Round(_slate, new(0, .37f, 0), 1.31f, .40f);
            detail.Arc(_ceramic, .78f, 1.37f, .73f, .19f, 0, 360f, 12);
            if (_detailed)
            {
                for (int i = 0; i < 3; i++)
                {
                    float angle = yaw + i * 120f;
                    Vector3 direction = Ray(angle);
                    detail.Box(_slate, direction * 2.04f + Vector3.up * .37f, new(.6f, .26f, 1.19f), angle);
                    detail.Box(_dark, direction * 2.25f + Vector3.up * .52f, new(.46f, .16f, .56f), angle);
                }
                for (int i = 0; i <= index; i++)
                    detail.Box(_ceramic, new((i - index * .5f) * .28f, .393f, -1.91f), new(.15f, .03f, .45f));
            }
            detail.Bake(root, "Soclu pentru rezonator");
            var installed = Group(root, "Rezonator instalat");
            for (int i = 0; i < 3; i++)
            {
                float angle = yaw + i * 120f;
                Vector3 direction = Ray(angle);
                detail.Beam(_slate, direction * 2.14f + Vector3.up * .43f, direction * 1.24f + Vector3.up * 2.35f, .56f);
                detail.Box(_ochre, direction * 1.24f + Vector3.up * 2.29f, new(.53f, .34f, .72f), angle);
                detail.Arc(_armed, 1.17f, 1.32f, 2.34f, .09f, angle + 8f, 92f, 7);
                if (_detailed)
                {
                    detail.Box(_active, direction * 2.25f + Vector3.up * .61f, new(.38f, .042f, .46f), angle);
                    detail.Beam(_ceramic, direction * 1.55f + Vector3.up * 1.64f, direction * 1.29f + Vector3.up * 2.25f, .24f);
                }
            }
            detail.Bake(installed, "Arcuri de rezonanță");
            Part(installed, "Cristal în levitație", _crystal, _armed, new(0, 2.07f, 0), new(1.95f, 3.65f, 1.95f));
            return installed.gameObject;
        }

        private (MeshRenderer, MeshRenderer, Transform) BuildReactor(Shapes detail)
        {
            detail.Round(_charcoal, new(0, .035f, 0), 7.93f, .28f);
            detail.Round(_slate, new(0, .305f, 0), 7.64f, .10f);
            detail.Arc(_ochre, 7.37f, 7.55f, .406f, .04f, 0, 360, 36);
            detail.Round(_charcoal, new(0, .40f, 0), 3.10f, 1.12f);
            detail.Arc(_ceramic, 2.86f, 3.37f, 1.41f, .25f, 0, 360, 24);
            detail.Arc(_slate, 4.77f, 5.54f, .408f, .29f, 0, 360, 24);
            for (int i = 0; i < _phaseArcs.Length; i++)
            {
                float angle = 360f / _phaseArcs.Length * i;
                Vector3 radial = Ray(angle);
                detail.Box(_charcoal, radial * 6.42f + Vector3.up*.51f, new(1.12f, .23f, 2.02f), angle);
                detail.Beam(_slate, radial * 6.39f + Vector3.up*.56f, radial * 4.45f + Vector3.up*3.86f, .87f);
                detail.Beam(_ceramic, radial * 4.52f + Vector3.up*3.5f, radial * 3.12f + Vector3.up*4.06f, .56f);
                detail.Box(_ochre, radial * 4.33f + Vector3.up*3.83f, new(1.41f, .48f, 1.37f), angle);
                detail.Box(_slate, radial * 3.11f + Vector3.up*4.06f, new(.83f, .58f, .54f), angle);
                if (_detailed)
                {
                    Vector3 tangent = Quaternion.Euler(0, 90, 0) * radial;
                    foreach (float side in new[] { -.42f, .42f })
                        detail.Beam(_ochre, radial * 6.57f + Vector3.up*.62f + tangent * side,
                            radial * 4.71f + Vector3.up*3.62f + tangent * side, .11f);
                    detail.Arc(_ceramic, 5.4f, 5.63f, .70f, .11f, angle - 14f, 28f, 4);
                }
            }
            if (_detailed)
            {
                for (int i = 0; i < 12; i++)
                {
                    float angle = i * 30f;
                    detail.Arc(i % 2 == 0 ? _charcoal : _slate, 6.04f, 7.22f, .406f, .084f, angle + 2f, 26f, 3);
                    detail.Box(_ceramic, Ray(angle) * 7.28f + Vector3.up*.463f, new(.34f, .09f, .19f), angle);
                    detail.Box(_ochre, Ray(angle) * 3.71f + Vector3.up*.475f, new(.15f, .07f, .54f), angle);
                }
                for (int i = 0; i < 5; i++)
                    detail.Box(_ceramic, new((i - 2) * .40f, .48f, -6.68f), new(.13f, .075f, .58f));
                detail.Box(_charcoal, new(1.66f, .72f, -4.11f), new(1.26f, .63f, .88f), -20);
                detail.Box(_ceramic, new(1.66f, 1.08f, -4.11f), new(1.09f, .13f, .76f), -20);
            }
            detail.Bake(_reactor, "Platforma inelară și brațele ancorei");
            for (int i = 0; i < _phaseArcs.Length; i++)
            {
                detail.Arc(_dark, 4.95f, 5.30f, .696f, .06f, i * 360f / _phaseArcs.Length + 12f,
                    360f / _phaseArcs.Length - 24f, 12);
                detail.Arc(_dark, 2.81f, 2.95f, 4.00f, .17f, i * 360f / _phaseArcs.Length + 12f,
                    360f / _phaseArcs.Length - 24f, 12);
                _phaseArcs[i] = detail.Bake(_reactor, $"Circuit rezonant {i + 1}");
            }
            detail.Round(_dark, new(0, 1.515f, 0), 2.56f, .09f);
            var chamber = detail.Bake(_reactor, "Lichidul camerei de stabilizare");
            detail.Round(_dark, new(1.66f, 1.149f, -4.11f), .31f, .04f);
            var lamp = detail.Bake(_reactor, "Indicator al ancorei");
            var fragment = Part(_reactor, "Fragmentul Miezului", _crystal, _armed, new(0, 4.12f, 0), new(4.05f, 5.55f, 4.05f)).transform;
            fragment.localRotation = Quaternion.Euler(-11f, 28f, 16f);
            return (chamber, lamp, fragment);
        }

        private GameObject GrowColossus(Transform seed, Shapes detail)
        {
            var crown = Group(seed, "Colosul tânăr");
            var bark = MaterialPalette.Get(new Color(.32f, .18f, .087f), .18f);
            var brightBark = MaterialPalette.Get(new Color(.48f, .28f, .135f), .18f);
            var leaf = MaterialPalette.Get(new Color(.42f, .62f, .28f), .16f);
            var leafShade = MaterialPalette.Get(new Color(.23f, .44f, .24f), .16f);
            var leafTip = MaterialPalette.Get(new Color(.61f, .72f, .32f), .16f);
            Branch("Trunchi tânăr", new(0, .33f, 0), new(.16f, 2.39f, .06f), .46f, bark);
            Branch("Vârf fraged", new(.14f, 2.06f, .04f), new(-.31f, 3.46f, .24f), .22f, brightBark);
            if (_detailed)
            {
                for (int i = 0; i < 5; i++)
                {
                    Vector3 ray = Ray(i * 72f + 12f);
                    Branch("Rădăcină nouă", Vector3.up * .762f, ray * (1.09f + .12f * (i % 2)) + Vector3.up * .35f,
                        i % 2 == 0 ? .25f : .17f, bark);
                }
                Branch("Fisură luminoasă", new(-.09f, .82f, -.36f), new(.13f, 1.85f, -.32f), .049f, _amber);
                Branch("Licăr al Miezului", new(.13f, 1.83f, -.32f), new(.17f, 2.17f, -.29f), .04f, _active);
            }
            for (int i = 0; i < 5; i++)
            {
                float angle = i * 137.5f;
                Vector3 ray = Ray(angle);
                Vector3 perch = ray * (.99f + i % 2 * .31f) + Vector3.up * (2.18f + i * .25f);
                Branch("Ramură", Vector3.up * (1.29f + .28f * i), perch, .17f, brightBark);
                var leafBall = Part(crown, "Coroană", _rock, i % 2 == 0 ? leaf : leafShade,
                    perch + Vector3.up*.38f, new(1.74f, 1.30f, 1.55f));
                leafBall.transform.localRotation = Quaternion.Euler(17f, angle, -9f);
                if (_detailed)
                    Part(crown, "Frunziș nou", _rock, leafTip, perch + Vector3.up*.72f + ray*.22f, new(1.3f, .90f, 1.15f));
            }
            Part(crown, "Coroana Colosului tânăr", _rock, leaf, new(-.25f, 3.61f, .18f), new(1.63f, 1.48f, 1.80f));
            detail.Arc(_active, 1.29f, 1.37f, .354f, .052f, 0, 360, 24);
            detail.Bake(crown, "Miez stabil în pepinieră");
            return crown.gameObject;

            void Branch(string name, Vector3 from, Vector3 to, float radius, Material material)
            {
                Vector3 axis = to - from;
                var part = Part(crown, name, _pylon, material, from,
                    new(radius / .48f, axis.magnitude / 2.35f, radius / .48f));
                part.transform.localRotation = Quaternion.FromToRotation(Vector3.up, axis);
            }
        }

        private static Vector3 Ray(float degrees)
        {
            float angle = degrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle));
        }

        private static Transform Group(Transform parent, string name)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            return root;
        }

        private static Transform At(Transform parent, string name, Vector3 world)
        {
            var group = Group(parent, name);
            group.position = world;
            return group;
        }

        private static MeshRenderer Part(Transform parent, string name, Mesh mesh, Material material,
            Vector3 offset, Vector3 scale)
        {
            var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(parent, false);
            part.transform.localPosition = offset;
            part.transform.localScale = scale;
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }

        // Bake one renderer for each independently mutable part of the machines.
        private sealed class Shapes
        {
            private readonly Dictionary<Material, List<CombineInstance>> _parts = new();
            private readonly List<Mesh> _arcs = new();
            private readonly Mesh _box = ProceduralMeshKit.BuildTaperedPrism(4, .707107f, .707107f, 1);
            private readonly Mesh _round = ProceduralMeshKit.BuildTaperedPrism(24, 1f, 1f, 1);

            private void Add(Material material, Mesh mesh, Matrix4x4 matrix)
            {
                if (!_parts.TryGetValue(material, out var group))
                    _parts.Add(material, group = new List<CombineInstance>());
                group.Add(new CombineInstance { mesh = mesh, transform = matrix });
            }

            internal void Box(Material material, Vector3 center, Vector3 size, float yaw = 0) =>
                Box(material, center, size, Quaternion.Euler(0, yaw, 0));

            private void Box(Material material, Vector3 center, Vector3 size, Quaternion rotation)
            {
                var unit = Matrix4x4.TRS(Vector3.down * .5f, Quaternion.Euler(0, 45, 0), Vector3.one);
                Add(material, _box, Matrix4x4.TRS(center, rotation, size) * unit);
            }

            internal void Beam(Material material, Vector3 from, Vector3 to, float width)
            {
                Vector3 axis = to - from;
                Box(material, (from + to) * .5f, new(width, axis.magnitude, width),
                    Quaternion.FromToRotation(Vector3.up, axis));
            }

            internal void Round(Material material, Vector3 center, float radius, float height) =>
                Add(material, _round, Matrix4x4.TRS(center, Quaternion.identity, new(radius, height, radius)));

            internal void Arc(Material material, float inside, float outside, float bottom, float height,
                float start, float sweep, int segments, Vector3 offset = default)
            {
                var vertices = new List<Vector3>(segments * 16 + 8);
                var indices = new List<int>(segments * 24 + 12);
                for (int i = 0; i < segments; i++)
                {
                    Vector3 a = Ray(start + sweep * i / segments);
                    Vector3 b = Ray(start + sweep * (i + 1) / segments);
                    Vector3 low = offset + Vector3.up * bottom;
                    Vector3 high = low + Vector3.up * height;
                    Vector3 innerA = a * inside + low, innerB = b * inside + low;
                    Vector3 outerA = a * outside + low, outerB = b * outside + low;
                    Vector3 innerTopA = a * inside + high, innerTopB = b * inside + high;
                    Vector3 outerTopA = a * outside + high, outerTopB = b * outside + high;
                    Quad(innerTopA, outerTopA, outerTopB, innerTopB);
                    Quad(outerA, outerB, outerTopB, outerTopA);
                    Quad(innerB, innerA, innerTopA, innerTopB);
                    if (sweep < 360f && i == 0) Quad(innerA, outerA, outerTopA, innerTopA);
                    if (sweep < 360f && i == segments - 1) Quad(outerB, innerB, innerTopB, outerTopB);
                }
                var mesh = new Mesh();
                mesh.SetVertices(vertices);
                mesh.SetTriangles(indices, 0);
                mesh.RecalculateNormals();
                _arcs.Add(mesh);
                Add(material, mesh, Matrix4x4.identity);

                void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
                {
                    int startIndex = vertices.Count;
                    vertices.Add(a);
                    vertices.Add(b);
                    vertices.Add(c);
                    vertices.Add(d);
                    indices.Add(startIndex);
                    indices.Add(startIndex + 1);
                    indices.Add(startIndex + 2);
                    indices.Add(startIndex);
                    indices.Add(startIndex + 2);
                    indices.Add(startIndex + 3);
                }
            }

            internal MeshRenderer Bake(Transform parent, string name)
            {
                var meshes = new List<CombineInstance>(_parts.Count);
                var materials = new List<Material>(_parts.Count);
                foreach (var group in _parts)
                {
                    var mesh = new Mesh();
                    mesh.CombineMeshes(group.Value.ToArray());
                    meshes.Add(new CombineInstance { mesh = mesh, transform = Matrix4x4.identity });
                    materials.Add(group.Key);
                }
                var result = new Mesh { name = name };
                result.CombineMeshes(meshes.ToArray(), false, false);
                result.UploadMeshData(true);
                var renderer = Part(parent, name, result, materials[0], Vector3.zero, Vector3.one);
                renderer.sharedMaterials = materials.ToArray();
                renderer.gameObject.AddComponent<CoreFinaleMeshOwner>().Mesh = result;
                foreach (var mesh in meshes) Object.Destroy(mesh.mesh);
                foreach (var arc in _arcs) Object.Destroy(arc);
                _arcs.Clear();
                _parts.Clear();
                return renderer;
            }

            internal void Dispose()
            {
                Object.Destroy(_box);
                Object.Destroy(_round);
            }
        }
    }

    internal sealed class CoreFinaleMeshOwner : MonoBehaviour
    {
        internal Mesh Mesh;
        private void OnDestroy() => Destroy(Mesh);
    }

    internal sealed class CoreFinalePulse : MonoBehaviour
    {
        private Mesh _shape;
        private Material _material;
        private Transform _lead, _echo, _growth;
        private float _elapsed, _duration, _from, _to;
        private Color _color;

        internal static CoreFinalePulse Spawn(Transform root, Color color, float from, float to, float duration,
            Transform growth = null)
        {
            var effect = new GameObject("Undă de stabilizare");
            effect.transform.SetParent(root, false);
            var pulse = effect.AddComponent<CoreFinalePulse>();
            pulse._shape = ProceduralMeshKit.BuildFlatAnnulus(72, .96f, 1.04f);
            pulse._material = MaterialPalette.CreateDynamic(color, .2f, 0f, color);
            pulse._material.SetFloat("_Surface", 1f);
            pulse._material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            pulse._material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            pulse._material.SetFloat("_ZWrite", 0f);
            pulse._material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            pulse._material.SetOverrideTag("RenderType", "Transparent");
            pulse._material.renderQueue = (int)RenderQueue.Transparent;
            pulse._lead = pulse.Orbit("Undă principală", .488f);
            pulse._echo = pulse.Orbit("Ecoul undei", .485f);
            pulse._growth = growth;
            pulse._color = color;
            pulse._from = from;
            pulse._to = to;
            pulse._duration = duration;
            pulse.Draw(0f);
            return pulse;
        }

        private Transform Orbit(string name, float height)
        {
            var instance = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            instance.transform.SetParent(transform, false);
            instance.transform.localPosition = Vector3.up * height;
            instance.GetComponent<MeshFilter>().sharedMesh = _shape;
            var renderer = instance.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return instance.transform;
        }

        private void Update()
        {
            _elapsed += Time.unscaledDeltaTime;
            float t = WorkshopUI.ReducedMotion ? 1f : Mathf.Clamp01(_elapsed / _duration);
            Draw(t);
            if (t >= 1f) Destroy(gameObject);
        }

        private void Draw(float t)
        {
            float r = Mathf.Lerp(_from, _to, t);
            float echo = Mathf.Lerp(_from * .64f, _to * .86f, t);
            _lead.localScale = new Vector3(r, 1f, r);
            _echo.localScale = new Vector3(echo, 1f, echo);
            Color tint = _color;
            tint.a = 1f - Mathf.SmoothStep(0f, 1f, t);
            MaterialPalette.SetAlbedo(_material, tint);
            if (_growth) _growth.localScale = Vector3.one * Mathf.SmoothStep(.15f, 1f, Mathf.Min(1f,t * 1.24f));
        }

        private void OnDestroy()
        {
            if (_growth) _growth.localScale = Vector3.one;
            Destroy(_shape);
            Destroy(_material);
        }
    }
}
