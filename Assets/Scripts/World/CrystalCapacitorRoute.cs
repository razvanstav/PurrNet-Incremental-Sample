using UnityEngine;

namespace ProgressiveSample
{
    internal enum CapacitorStop { Facets, Charge, Tower }

    internal static class CrystalCapacitorRoute
    {
        private static readonly string[] TowerNames = { "Turnul I", "Turnul II", "Turnul III" };

        internal static string TowerLabel(CrystalExpedition cave) => cave.InstalledTowers < CrystalExpedition.TowerCount
            ? TowerNames[cave.InstalledTowers] : cave.MeteoriteUnlocked ? "Circuit închis" : "Hidră";

        internal static MissionObjective Read(CapacitorStop stop, PlayerSuck player)
        {
            var cave = CrystalExpedition.Instance;
            var econ = EconomyManager.Instance;
            var relays = FieldRelayManager.Instance;
            if (!cave || !econ || !player)
                return new MissionObjective(4, "Condensator fotonic", "", "Presa se pregătește.", "", null);
            if (stop == CapacitorStop.Facets)
            {
                var light = cave.Refraction;
                var ore = light.Deposit ? light.Deposit : FieldWork.FindDeposit(BiomeRingCatalog.GetByResource(ResourceType.Crystal), player.transform.position);
                return new MissionObjective(4, "Fațetele cavernei", "Lumina trece prin trei fețe ale aceluiași cristal. La a treia reflexie, piatra crapă.",
                    light.Instruction, light.Deposit ? "Rombul luminat" : ore ? "Filon de cristal" : "Intrarea în cavernă",
                    light.Deposit ? light.Marker : ore ? ore.transform.position : cave.CrystalEntryPosition,
                    light.Deposit ? light.Progress : $"În rucsac · {MachineStatus.Quantity(player.GetCarriedUnits(ResourceType.Crystal))} cristal");
            }
            if (stop == CapacitorStop.Charge)
            {
                bool handFed = EconomyManager.RoutesToCapacitorPress(ResourceType.Crystal);
                string action = handFed ? econ.GoldDrillBuilt ? "Descarcă cioburile la releu. Urmărește lumina dintre armături." :
                        "Adu cioburile la terminal. Aici se încarcă primul condensator." :
                    "Turnurile trimit cristal la această presă. Piesa încărcată apare pe suport.";
                string stock = $"Cristal în presă · {MachineStatus.Quantity(econ.CrystalOre)}";
                if (econ.IsChargingCapacitor) stock += $"   ·   {Mathf.FloorToInt(econ.CapacitorCharge * 100f)}% încărcat";
                return new MissionObjective(4, econ.GoldDrillBuilt ? "Presa releului fotonic" : "Presa de la intrare",
                    "Armăturile țin cioburile în fascicul până se aprinde miezul violet. Primul condensator pornește releul și sonda de aur.",
                    action, "Locașul de încărcare", relays?.CrystalChargingPosition, stock);
            }
            if (cave.InstalledTowers == CrystalExpedition.TowerCount)
            {
                if (!cave.MeteoriteUnlocked) return cave.ReadMission(player, econ);
                return new MissionObjective(4, "Trei turnuri aprinse", "Ultimul turn a închis circuitul spre Hidră. Presa continuă să încarce piese pentru rezonatoarele Miezului.",
                    "Circuitul din cavernă este complet.", "Turnul III", cave.TowerPosition(CrystalExpedition.TowerCount - 1), "3/3 turnuri aprinse");
            }
            string title = TowerLabel(cave);
            string story = cave.InstalledTowers switch
            {
                0 => "Primul turn trimite cioburi de cristal direct la presă.",
                1 => "Al doilea turn focalizează presa și scurtează încărcarea.",
                _ => "Al treilea turn trimite fasciculul spre capetele Hidrei."
            };
            string install = econ.GoldDrillBuilt ? "Adu piesele la soclul marcat și montează turnul cu [Spațiu]." :
                relays && relays.TryGetBuildMission(4, out _) ? "Releul se montează. Aici vei aduce piesele pentru turn." :
                    "Primul condensator pornește releul cu [G]. Următoarele merg la acest soclu.";
            string bill = $"{Mathf.Min(econ.PhotonicCapacitors, cave.NextCapacitorCost)}/{cave.NextCapacitorCost} condensatoare · " +
                $"{Mathf.Min(econ.GoldIngots, cave.NextIngotCost)}/{cave.NextIngotCost} lingouri";
            return new MissionObjective(4, title, story, install, title, cave.CurrentSitePosition, bill);
        }
    }
}
