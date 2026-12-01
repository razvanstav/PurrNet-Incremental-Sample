using UnityEngine;

namespace ProgressiveSample
{
    internal enum GoldIngotStop { Deposit, Mint, Conductor }

    internal static class GoldIngotRoute
    {
        internal static MissionObjective Read(GoldIngotStop stop, PlayerSuck player)
        {
            var gold = GoldExpedition.Instance;
            var economy = EconomyManager.Instance;
            var relays = FieldRelayManager.Instance;
            if (!gold || !economy || !player)
                return new MissionObjective(3, "Lingou de aur", "", "Atelierul se pregătește.", "", null);
            if (stop == GoldIngotStop.Deposit)
            {
                var from = player.transform.position;
                var node = gold.Prospecting.Deposit;
                if (!node) node = FieldWork.FindDeposit(BiomeRingCatalog.GetByResource(ResourceType.Gold), from);
                return new MissionObjective(3, "Pietriș aurifer", "Detectorul găsește cuarțul aurifer. La spălare, pietrișul ușor alunecă primul din sită.",
                    gold.Prospecting.Instruction(from), node ? "Zăcământ de aur" : "Intrarea în câmpul aurifer",
                    node ? node.transform.position : gold.GoldEntryPosition,
                    $"În rucsac · {MachineStatus.Quantity(player.GetCarriedUnits(ResourceType.Gold))} aur");
            }
            if (stop == GoldIngotStop.Conductor)
            {
                int installed = gold.InstalledConductors;
                if (installed >= GoldExpedition.ConductorCount)
                    return new MissionObjective(3, "Circuit închis", "Cele două contacte din aur duc curentul până la Obelisc.",
                        gold.CrystalUnlocked ? "Ai deschis trecerea spre cristal." : "Urmează cablul aprins și lovește miezul cu [Spațiu].",
                        "Obeliscul aurifer", gold.ObeliskPosition, "2/2 conductori montați");
                string destination = installed == 0 ? "Primul conductor" : "Al doilea conductor";
                string action = economy.CopperExtractorBuilt ? "Adu piesele la soclul marcat și montează contactul cu [Spațiu]." :
                    relays && relays.TryGetBuildMission(3, out _) ? "Releul se montează. Aici vei aduce piesele pentru contact." :
                        "Mai întâi, folosește primul lingou pentru releul aurifer [G].";
                string bill = $"{Mathf.Min(economy.GoldIngots, gold.NextIngotCost)}/{gold.NextIngotCost} lingouri · " +
                    $"{Mathf.Min(economy.CopperCoils, gold.NextCoilCost)}/{gold.NextCoilCost} bobine";
                return new MissionObjective(3, destination, installed == 0 ? "Primul contact alimentează a doua presă de turnare." :
                    "Al doilea contact închide circuitul și expune miezul Obeliscului.", action, destination, gold.CurrentSitePosition, bill);
            }
            if (EconomyManager.RoutesToGoldMint(ResourceType.Gold))
            {
                bool mobile = economy.CopperExtractorBuilt;
                return new MissionObjective(3, mobile ? "Turnătoria mobilă" : "Turnătoria de la intrare",
                    "Creuzetul varsă aur în matriță. Lingoul ștanțat de pe banc arată că ai piese în stoc.",
                    mobile ? "Descarcă aurul la releul mobil. Aici se umple matrița." : "Descarcă aurul la terminal. Lângă creuzet se umple prima matriță.",
                    "Matrița de lingouri", relays?.GoldCastingPosition,
                    $"Aur la turnare · {MachineStatus.Quantity(economy.GoldOre)}");
            }
            if (economy.GoldDrillBuilt)
                return new MissionObjective(3, "Sonda auriferă", "După Obelisc, sonda preia producția de lingouri pentru atelierele următoare.",
                    "Urmărește capul de foraj la releul aurifer.", "Sonda auriferă", relays?.GoldDrillPosition,
                    $"Produse de sondă · {MachineStatus.Quantity(economy.GoldDrillLifetimeIngots)}");
            if (relays && relays.TryGetBuildMission(4, out var assembly)) return assembly;
            return new MissionObjective(4, "Pornirea sondei", "După deschiderea cavernei, sonda va furniza lingourile pentru turnurile de cristal.",
                "Livrează cristal pentru primul condensator. Cu el montezi releul fotonic [G].", "Intrarea în cavernă",
                CrystalExpedition.Instance ? CrystalExpedition.Instance.CrystalEntryPosition : (Vector3?)null);
        }
    }
}
