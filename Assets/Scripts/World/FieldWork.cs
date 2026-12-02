using UnityEngine;

namespace ProgressiveSample
{
    internal static class FieldWork
    {
        private static readonly (string title, string action, string landmark)[] Work =
        {
            ("Lemnul din poiană", "Taie un copac și strânge lemnul cu clic dreapta.", "Copac de tăiat"),
            ("Vâna de cupru", "Sparge un filon de cupru și aspiră minereul.", "Filon de cupru"),
            ("Aur din pietriș", "Caută pietriș aurifer cu [V].", "Filon de aur"),
            ("Fațetele cavernei", "Aprinde o fațetă cu [V].", "Filon de cristal"),
            ("Urme de impact", "Sparge o bucată de meteorit și aspiră fragmentele.", "Meteorit"),
            ("Materia din Miez", "Deschide un zăcământ și aspiră materia cuantică.", "Zăcământ cuantic")
        };
        private static Collider[] _nearby = new Collider[96];
        private static BaseMineable _marked;
        private static Vector3 _scanOrigin;
        private static int _scanRing, _resourceMask;
        private static float _nextScan;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetScan()
        {
            _marked = null;
            _scanRing = _resourceMask = 0;
            _nextScan = 0;
        }

        internal static BaseMineable FindDeposit(BiomeRingInfo area, Vector3 from, bool rescan = false)
        {
            if (rescan || _scanRing != area.RingNumber || Time.unscaledTime >= _nextScan || (from - _scanOrigin).sqrMagnitude > 100f)
            {
                if (_resourceMask == 0) _resourceMask = 1 << ProceduralNodeFactory.ResolveResourceLayer();
                _scanRing = area.RingNumber;
                _scanOrigin = from;
                _nextScan = Time.unscaledTime + .6f;
                _marked = NearestWithin(area, from, 6f);
                if (!_marked) _marked = NearestWithin(area, from, 45f);
            }
            return _marked && _marked.isActiveAndEnabled && _marked.currentHealth > 0 ? _marked : null;
        }

        private static BaseMineable NearestWithin(BiomeRingInfo area, Vector3 from, float radius)
        {
            // PhysX returns unsorted hits. A full buffer can omit the rock at the robot's feet.
            int count;
            while ((count = Physics.OverlapSphereNonAlloc(from, radius, _nearby, _resourceMask)) == _nearby.Length)
                System.Array.Resize(ref _nearby, _nearby.Length * 2);
            BaseMineable best = null;
            float nearest = radius * radius;
            for (int i = 0; i < count; i++)
            {
                var node = _nearby[i].GetComponentInParent<BaseMineable>();
                if (!node || !node.isActiveAndEnabled || node.currentHealth <= 0 || node.resourceType != area.ResourceType) continue;
                if (area.ResourceType == ResourceType.Gold && !node.CanPanGold) continue;
                if (area.ResourceType == ResourceType.Crystal && !node.CanHarvestAutomatically) continue;
                Vector3 position = node.transform.position;
                float distance = (position - from).sqrMagnitude;
                if (distance > nearest || BiomeRingCatalog.GetAtPosition(position).RingNumber != area.RingNumber) continue;
                nearest = distance;
                best = node;
            }
            return best;
        }

        internal static MissionObjective Read(BiomeRingInfo area, PlayerSuck player, Vector3 home)
        {
            var work = Work[area.RingNumber - 1];
            var type = area.ResourceType;
            string material = ResourceCatalog.Get(type).ShortNameRO.ToLowerInvariant();
            double units = player.GetCarriedUnits(type);
            string load = units > 0 ? $"În rucsac · {MachineStatus.Quantity(units)} {material}" : "";
            string story = EconomyManager.RoutesToCopperForge(type) ? "Forja trage cuprul adus din galerii în bobine." :
                EconomyManager.RoutesToGoldMint(type) ? "Turnătoria transformă aurul adus din filon în lingouri." :
                EconomyManager.RoutesToCapacitorPress(type) ? "Presa încarcă un condensator cu fragmentele strânse în cavernă." :
                type == ResourceType.CoreMatter && CoreExpedition.Instance && CoreExpedition.Instance.AcceptsMatter
                    ? "Regulatorul stochează materia pentru următorul rezonator."
                    : "Încărcătura ajunge în siloz. Tocătorul o vinde pe măsură ce o procesează.";
            Vector3 from = player.transform.position;
            if (type == ResourceType.Meteorite && CoreExpedition.Instance && CoreExpedition.Instance.Open &&
                CoreExpedition.Instance.Salvage.InYard(from) && (CoreExpedition.Instance.Salvage.Hook >= 0 || player.currentCapacity < player.maxCapacity))
                return TitaniumPlateRoute.Current(from);
            Vector3 receiver = home;
            int relayIndex = -1;
            float distance = new Vector2(from.x - home.x, from.z - home.z).sqrMagnitude;
            var relays = FieldRelayManager.Instance;
            if (relays)
            {
                var positions = relays.RelayPositions;
                for (int i = 0; i < positions.Count; i++)
                {
                    Vector3 site = positions[i];
                    float d = new Vector2(site.x - from.x, site.z - from.z).sqrMagnitude;
                    if (d >= distance || BiomeRingCatalog.GetAtPosition(site).RingNumber != area.RingNumber) continue;
                    receiver = site;
                    relayIndex = i;
                    distance = d;
                }
            }
            if (player.currentCapacity >= player.maxCapacity || (units > 0 &&
                (player.currentCapacity >= Mathf.CeilToInt(.85f * player.maxCapacity) || distance <= 36f)))
            {
                bool blocked = EconomyManager.Instance.IsSiloFull && !player.FirstForgeCargo().HasValue;
                string receiverName = relayIndex < 0 ? "Tocătorul din poiană" : relays.GetRelayStatus(relayIndex, out _).Name;
                string action = blocked ? "Siloz plin. Lasă tocătorul să vândă sau mărește silozul în [B]." :
                    relayIndex < 0 ? "Revino cu [H] și descarcă la tocător." : "Apropie-te de releul marcat ca să descarci.";
                string progress = units > 0 ? load : $"Rucsac · {player.currentCapacity}/{player.maxCapacity} locuri";
                return new MissionObjective(area.RingNumber, work.title, story, action, receiverName, receiver, progress);
            }
            var prospect = type == ResourceType.Gold ? GoldExpedition.Instance?.Prospecting : null;
            if (type == ResourceType.Crystal && CrystalExpedition.Instance && CrystalExpedition.Instance.Refraction is {} light)
            {
                var ore = light.Deposit ? light.Deposit : FindDeposit(area, from);
                return new MissionObjective(area.RingNumber, work.title, story, light.Instruction,
                    light.Deposit ? "Fațeta luminată" : work.landmark, light.Deposit ? light.Marker : ore ? ore.transform.position : (Vector3?)null,
                    load, light.Deposit ? light.Progress : load);
            }
            var node = type == ResourceType.Copper ? player.WorkedCopperVein : prospect?.Deposit;
            if (!node) node = FindDeposit(area, from);
            if (type == ResourceType.Copper)
                return new MissionObjective(area.RingNumber, work.title, story + " Lângă forjă sau la releul carierei, [V] transformă o bobină într-o pană pentru următorul filon dur.",
                    CopperExpedition.MiningAction(node), node ? work.landmark : "", node ? node.transform.position : (Vector3?)null,
                    load, CopperExpedition.MiningProgress(node, load));
            return new MissionObjective(area.RingNumber, work.title, story, prospect?.Instruction(from) ?? work.action, node ? work.landmark : "",
                node ? node.transform.position : (Vector3?)null, load);
        }
    }
}
