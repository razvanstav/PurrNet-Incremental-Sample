using UnityEngine;
using UnityEngine.InputSystem;

namespace ProgressiveSample
{
    // One detector and pan travel with the local robot. All extraction work belongs to the actual deposit.
    internal sealed class GoldProspecting
    {
        internal const float ScanRadius = 28f;
        internal const float RinseMinimum = .55f;
        internal const float CleanStart = 1.05f;
        internal const float CleanEnd = 1.85f;
        private readonly Transform _owner;
        private GoldPanArt _art;
        private BaseMineable _deposit;
        private PlayerMovement _miner;
        private float _washStart;
        private bool _washing, _heardCleanCue;

        internal GoldProspecting(Transform owner) => _owner = owner;
        internal BaseMineable Deposit => _deposit && _deposit.CanPanGold ? _deposit : null;
        private float Elapsed => Time.time - _washStart;
        private static bool IsClean(float elapsed) => elapsed >= CleanStart && elapsed <= CleanEnd;

        internal string Instruction(Vector3 from)
        {
            if (!Deposit) return "Apasă [V] în câmpul aurifer ca să cauți aur.";
            if (!WithinReach(from)) return "Urmează semnalul până la pietrișul marcat.";
            if (!_washing) return "Ține [V] ca să speli pietrișul. Eliberează când sita lucește.";
            if (IsClean(Elapsed)) return "Eliberează [V] acum. Aurul s-a separat.";
            return Elapsed < CleanStart ? "Ține [V]. Pietrișul alunecă din sită." : "Eliberează [V] și ia altă probă.";
        }

        internal void Tick(PlayerSuck player, bool inGold)
        {
            var keys = Keyboard.current;
            if (!inGold || !player || keys == null || PlayerUpgrades.PiercingTier < 3)
            {
                Clear();
                return;
            }
            if (_deposit && (!_deposit.CanPanGold || FlatDistance(player.transform.position, _deposit.transform.position) > ScanRadius * 1.5f))
                Clear();
            if (!_deposit) _art?.Mark(null);
            _art?.TickPulse();
            bool pressed = keys.vKey.wasPressedThisFrame;
            if (!pressed && !_washing) return;
            if (!_miner || _miner.gameObject != player.gameObject) _miner = player.GetComponent<PlayerMovement>();
            if (!_miner || !_miner.isCurrentState || WorkshopUI.MenuOpen || !InputManager.Instance ||
                !InputManager.Instance.GameControls.Move.enabled || keys.altKey.isPressed)
            {
                EndWash();
                return;
            }
            Vector3 from = player.transform.position;
            if (_washing)
            {
                if (!Deposit || !WithinReach(from)) { EndWash(); return; }
                float held = Elapsed;
                bool clean = IsClean(held);
                _art.Wash(from, _deposit.transform.position, held, clean);
                if (clean && !_heardCleanCue)
                {
                    _heardCleanCue = true;
                    ProceduralAudioBank.PlayMaterialHit(ResourceType.Gold);
                }
                if (keys.vKey.wasReleasedThisFrame)
                {
                    EndWash();
                    if (held < RinseMinimum) return;
                    var target = _deposit;
                    if (target.TryWashGold(clean))
                    {
                        Vector3 lip = _art.PanPosition;
                        WorldVfxManager.SpawnHitBurst(lip, ResourceType.Gold, clean ? 5 : 2);
                        if (!target.CanPanGold) Clear();
                    }
                }
                else if (!keys.vKey.isPressed) EndWash(); // Lost input focus.
                return;
            }
            if (!pressed) return;
            if (Deposit && WithinReach(from))
            {
                _washing = true;
                _heardCleanCue = false;
                _washStart = Time.time;
                _art.Wash(from, _deposit.transform.position, 0f, false);
                return;
            }
            var ore = FieldWork.FindDeposit(BiomeRingCatalog.GetByResource(ResourceType.Gold), from, rescan: true);
            _deposit = ore && ore.CanPanGold && FlatDistance(from, ore.transform.position) <= ScanRadius ? ore : null;
            _art ??= new GoldPanArt(_owner);
            _art.Scan(from, _deposit);
            if (!_deposit) FloatingTextManager.Spawn(from + Vector3.up * 1.4f, "Niciun semnal în apropiere", WorkshopUI.Muted);
        }

        private bool WithinReach(Vector3 from)
        {
            Vector3 delta = from - _deposit.transform.position;
            return Mathf.Abs(delta.y) <= 3f && new Vector2(delta.x, delta.z).sqrMagnitude <= 16f;
        }

        private static float FlatDistance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        private void EndWash()
        {
            _washing = false;
            _art?.HidePan();
        }

        internal void Clear()
        {
            _deposit = null;
            EndWash();
            _art?.Clear();
        }

        internal void Dispose() => _art?.Dispose();
    }
}
