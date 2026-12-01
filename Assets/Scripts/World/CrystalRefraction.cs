using UnityEngine;
using UnityEngine.InputSystem;

namespace ProgressiveSample
{
    internal sealed class CrystalRefraction
    {
        private readonly Transform _owner;
        private CrystalFacetArt _art;
        private BaseMineable _deposit;
        private PlayerMovement _miner;
        private int _face, _direction, _aligned;
        private float _radius;
        internal BaseMineable Deposit => _deposit && _deposit.CanRefractCrystal ? _deposit : null;
        internal Vector3 Marker => _art.MarkPosition;
        internal string Progress => $"Fațete aliniate · {_aligned}/3";
        internal string Instruction => Deposit ? "Mergi în dreptul rombului luminat." : "Apropie-te de un cristal și aprinde o fațetă cu [V].";

        internal CrystalRefraction(Transform owner) => _owner = owner;

        internal void Tick(PlayerSuck player, bool inCrystal)
        {
            if (!inCrystal || !player || PlayerUpgrades.PiercingTier < 4)
            {
                if (_deposit || _art?.Visible == true) Clear();
                return;
            }
            var from = player.transform.position;
            if (_art?.Visible == true && (!Deposit || (from - _deposit.transform.position).sqrMagnitude > (_radius + 5f) * (_radius + 5f)))
                Clear();
            var keys = Keyboard.current;
            if (keys == null || (!Deposit && !keys.vKey.wasPressedThisFrame)) return;
            if (!_miner || _miner.gameObject != player.gameObject) _miner = player.GetComponent<PlayerMovement>();
            if (!_miner || !_miner.isCurrentState || WorkshopUI.MenuOpen || keys.altKey.isPressed ||
                !InputManager.Instance || !InputManager.Instance.GameControls.Move.enabled) return;
            if (!Deposit)
            {
                var ore = FieldWork.FindDeposit(BiomeRingCatalog.GetByResource(ResourceType.Crystal), from, rescan: true);
                if (!ore || !ore.CanRefractCrystal || (ore.transform.position - from).sqrMagnitude > 36f)
                {
                    FloatingTextManager.Spawn(from + Vector3.up, "Apropie-te de un cristal", WorkshopUI.Muted);
                    return;
                }
                _art ??= new CrystalFacetArt(_owner);
                if (!_art.Bind(ore.transform)) return;
                _deposit = ore;
                _radius = Mathf.Max(2.35f, .8f * ore.transform.lossyScale.x + 1.65f);
                _direction = Mathf.Sin(ore.transform.eulerAngles.y * Mathf.Deg2Rad) >= 0 ? 1 : -1;
                var approach = Vector3.ProjectOnPlane(from - ore.transform.position, Vector3.up);
                _face = 0;
                for (int i = 1; i < 3; i++)
                    if (Vector3.Dot(approach, _art.Direction(i)) > Vector3.Dot(approach, _art.Direction(_face))) _face = i;
                _aligned = 0;
                NextFace(); // The first reflection always calls for movement.
                return;
            }

            _art.Tick();
            var offset = from - _deposit.transform.position;
            if (Mathf.Abs(offset.y) > 2.8f) return;
            offset.y = 0;
            float distance = offset.magnitude;
            // Read a generous sector around the light, including either side of a neighbouring rock.
            if (distance < Mathf.Max(.9f, _radius - 1.35f) || distance > _radius + 1.65f ||
                Vector3.Dot(offset, _art.Direction(_face)) < .80f * distance) return;
            ProceduralAudioBank.PlayMaterialHit(ResourceType.Crystal);
            _aligned++;
            if (_aligned == 3)
            {
                var source = _art.FacePosition;
                if (_deposit.TryRefractCrystal())
                {
                    WorldVfxManager.SpawnHitBurst(source, ResourceType.Crystal, 6);
                    if (_deposit && _deposit.CanRefractCrystal)
                        FloatingTextManager.Spawn(source + Vector3.up * .4f, $"Cristal fisurat · {_deposit.currentHealth}/{_deposit.maxHealth} PV", WorkshopUI.Mint);
                }
                if (!Deposit) { Clear(); return; }
                _aligned = 0;
                _direction = -_direction;
            }
            NextFace();
        }

        private void NextFace()
        {
            _face = (_face + _direction + 3) % 3;
            _art.Illuminate(_face, _radius);
        }

        internal void Clear()
        {
            _deposit = null;
            _aligned = 0;
            _art?.Hide();
        }

        internal void Dispose() => _art?.Dispose();
    }
}
