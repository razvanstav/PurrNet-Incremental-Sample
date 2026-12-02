using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProgressiveSample
{
    [Serializable]
    public sealed class ImpactBlockState
    {
        public Vector2 displacement;
        public float recovery;
    }

    [Serializable]
    public sealed class ImpactSalvageState
    {
        public int winchLevel, plates, oreInMill;
        public double rollingSeconds;
        public ImpactBlockState[] blocks;
    }

    internal sealed class ImpactSalvage
    {
        internal const int Grades = 3;
        internal const float RollSeconds = 4f;
        private const float RecoverySeconds = 26f;
        private const float RopeLength = 2.3f;
        private static readonly Vector3[] Seams = { Vector3.zero, new(3.2f, 0, 7.5f), new(-4.4f, 0, 13f) };
        private static readonly string[] Names = { "Bloc ușor", "Bloc compact", "Bloc masiv" };
        private readonly CoreExpedition _chapter;
        private ImpactSalvageState _state;
        private ImpactSalvageArt _art;
        private PlayerMovement _miner;
        private int _hook = -1;
        private Vector3 _lastRobot;

        internal ImpactSalvage(CoreExpedition chapter) => _chapter = chapter;
        internal int Level => _state.winchLevel;
        internal int Plates => _state.plates;
        internal int OreInMill => _state.oreInMill;
        internal float Rolling => (float)(_state.rollingSeconds / RollSeconds);
        internal int NextCost => Level == 0 ? 1 : Level == 1 ? 6 : 0;
        internal bool Equipped => Level == Grades - 1;
        internal int Hook => _hook;
        internal string UseName => Level == 0 ? "Scripete dublu" : Level == 1 ? "Tambur ranforsat" : "Expediere";
        internal Vector3 Center => _chapter.ImpactSurveyPosition;
        internal Vector3 MillPosition => Center + new Vector3(-8.5f, 0, 3f);
        internal Vector3 WinchPosition => Center + new Vector3(6f, 0, -3f);
        internal static int LoadUnits(int grade) => (grade + 1) * AlloyRefineryController.MeteoritePerPlate;
        internal static string BlockName(int grade) => Names[grade];
        internal static string PlateCount(int count) => count == 1 ? "1 placă" : $"{count} plăci";
        internal Vector3 BlockPosition(int grade)
        {
            var delta = _state.blocks[grade].displacement;
            return Center + Seams[grade] + new Vector3(delta.x, 0, delta.y);
        }
        internal bool Available(int i) => _state.blocks[i].recovery <= 0;
        internal static float Distance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
        internal bool InYard(Vector3 from) => Distance(from, Center) <= 32f;
        internal bool IsWorksite(Vector3 from, float padding)
        {
            var d = from - Center;
            return d.x > -12f - padding && d.x < 9f + padding && d.z > -6f - padding && d.z < 16f + padding;
        }

        internal void Restore(ImpactSalvageState state)
        {
            _state = state;
            _hook = -1;
            _state.winchLevel = Mathf.Clamp(Level, 0, Grades - 1);
            _state.plates = Math.Max(0, Plates);
            _state.oreInMill = Math.Max(0, OreInMill);
            _state.rollingSeconds = double.IsFinite(state.rollingSeconds) && OreInMill >= AlloyRefineryController.MeteoritePerPlate
                ? Math.Clamp(state.rollingSeconds, 0, RollSeconds) : 0;
            if (state.blocks == null || state.blocks.Length != Grades) Array.Resize(ref state.blocks, Grades);
            for (int i = 0; i < Grades; i++)
            {
                var block = state.blocks[i] ??= new ImpactBlockState();
                if (!float.IsFinite(block.recovery)) block.recovery = 0;
                block.recovery = Mathf.Clamp(block.recovery, 0, RecoverySeconds);
                var d = block.displacement;
                if (block.recovery > 0 || !float.IsFinite(d.x) || !float.IsFinite(d.y) || !InYard(BlockPosition(i)))
                    block.displacement = Vector2.zero;
            }
            _art?.Refresh();
        }

        internal void SetOpen(bool open)
        {
            if (open && _art == null) _art = new ImpactSalvageArt(_chapter.transform, this);
            if (!open) _hook = -1;
            _art?.SetOpen(open);
        }

        internal void Advance(double seconds)
        {
            if (!(seconds > 0) || !double.IsFinite(seconds)) return;
            for (int i = 0; i < Grades; i++)
                _state.blocks[i].recovery = Mathf.Max(0, _state.blocks[i].recovery - (float)seconds);
            int capacity = Math.Min(OreInMill / AlloyRefineryController.MeteoritePerPlate, int.MaxValue - Plates);
            if (capacity <= 0) return;
            double worked = _state.rollingSeconds + seconds;
            int made = (int)Math.Min(capacity, Math.Floor(worked / RollSeconds));
            _state.rollingSeconds = made == capacity ? 0 : worked - made * RollSeconds;
            if (made <= 0) return;
            _state.oreInMill -= made * AlloyRefineryController.MeteoritePerPlate;
            _state.plates += made;
            AlloyRefineryController.Instance?.RecordWorkshopAlloys(made);
        }

        internal int NearestBlock(Vector3 from, bool towable)
        {
            int nearest = -1;
            float best = float.MaxValue;
            for (int i = 0; i < Grades; i++)
            {
                if (!Available(i) || (towable && i > Level)) continue;
                float d = Distance(from, BlockPosition(i));
                if (d >= best) continue;
                best = d;
                nearest = i;
            }
            return nearest;
        }

        internal void Tick(PlayerSuck player)
        {
            Advance(Time.deltaTime);
            if (!player || !InYard(player.transform.position) || PlayerUpgrades.PiercingTier < 5 ||
                BiomeRingCatalog.GetAtPosition(player.transform.position).ResourceType != ResourceType.Meteorite)
            {
                if (_hook >= 0) Release();
                return;
            }
            var from = player.transform.position;
            var keys = Keyboard.current;
            if (!_miner || _miner.gameObject != player.gameObject) _miner = player.GetComponent<PlayerMovement>();
            bool control = keys != null && _miner && _miner.isCurrentState && !WorkshopUI.MenuOpen && !keys.altKey.isPressed &&
                InputManager.Instance && InputManager.Instance.GameControls.Move.enabled;
            if (control)
            {
                if (keys.vKey.wasPressedThisFrame) Interact(from);
                if (_hook >= 0) Tow(from);
            }
            _art?.Refresh();
            _art?.Cable(_hook, from);
        }

        private void Interact(Vector3 from)
        {
            if (_hook >= 0) { Release(); return; }
            if (Mathf.Abs(from.y - Center.y) > 3f) return;
            int i = NearestBlock(from, false);
            float blockDistance = i < 0 ? float.PositiveInfinity : Distance(from, BlockPosition(i));
            float winchDistance = Distance(from, WinchPosition);
            if (winchDistance <= 2.8f && winchDistance <= blockDistance)
            {
                UsePlates();
                return;
            }
            if (blockDistance > 3.2f) return;
            if (i > Level)
            {
                Hint(BlockPosition(i), i == 1 ? "Bloc compact · montează scripetele dublu" : "Bloc masiv · montează tamburul ranforsat");
                return;
            }
            _hook = i;
            _lastRobot = from;
            ProceduralAudioBank.PlayMaterialHit(ResourceType.Meteorite);
        }

        private void Tow(Vector3 from)
        {
            var block = BlockPosition(_hook);
            var offset = Vector3.ProjectOnPlane(from - block, Vector3.up);
            if (offset.magnitude > 10f || Distance(from, _lastRobot) > 8f || Mathf.Abs(from.y - block.y) > 3f)
            {
                Release();
                return;
            }
            _lastRobot = from;
            float pull = offset.magnitude - RopeLength;
            if (pull > 0)
            {
                float travel = Mathf.Max(pull - 1.65f, Mathf.Min(pull, (6.2f - .8f * _hook) * Time.deltaTime));
                block += offset.normalized * travel;
                var delta = block - Center - Seams[_hook];
                _state.blocks[_hook].displacement = new Vector2(delta.x, delta.z);
            }
            if (Distance(block, MillPosition) > 1.65f) return;
            int units = LoadUnits(_hook);
            if (OreInMill > int.MaxValue - units) { Release(); return; }
            _state.oreInMill += units;
            _state.blocks[_hook].recovery = RecoverySeconds;
            _state.blocks[_hook].displacement = Vector2.zero;
            _chapter.RecordMeteoriteDelivery(units);
            Release();
            Hint(MillPosition, $"+{units} meteorit la laminor");
            SaveManager.Instance?.SaveGame();
        }

        private void Release()
        {
            _hook = -1;
            _art?.Cable(-1, default);
        }

        private void UsePlates()
        {
            if (Equipped)
            {
                var economy = EconomyManager.Instance;
                if (Plates == 0 || !economy) { Hint(WinchPosition, "Paletul așteaptă plăci"); return; }
                var recipe = AlloyRefineryController.AllRecipes[(int)AlloyType.OrbitalTitaniumPlate];
                var price = AlloyRefineryController.SaleValue(recipe, Plates * recipe.InputUnits, ResearchManager.AlloyRefineryLevel, economy);
                _state.plates = 0;
                economy.AddCredits(price, countAsIncome: true);
                Hint(WinchPosition, $"Plăci expediate · +{price.Format()} Cr");
            }
            else
            {
                if (Plates < NextCost) { Hint(WinchPosition, $"{UseName} · {Plates}/{PlateCount(NextCost)}"); return; }
                _state.plates -= NextCost;
                _state.winchLevel++;
                Hint(WinchPosition, Level == 1 ? "Scripete montat · poți tracta blocuri compacte" : "Tambur montat · poți tracta blocuri masive");
            }
            ProceduralAudioBank.PlayAlloyCrafted();
            SaveManager.Instance?.SaveGame();
        }

        private static void Hint(Vector3 point, string text) => FloatingTextManager.Spawn(point + Vector3.up * 1.6f, text, WorkshopUI.Honey);
    }
}
