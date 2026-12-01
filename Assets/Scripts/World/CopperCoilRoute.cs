using UnityEngine;

namespace ProgressiveSample
{
    internal enum CopperCoilStop { Ore, Forge, Wiring, Wedge }

    internal static class CopperCoilRoute
    {
        internal static MissionObjective Read(CopperCoilStop stop, PlayerSuck player)
        {
            var economy = EconomyManager.Instance;
            var quarry = CopperExpedition.Instance;
            var forest = ForestExpedition.Instance;
            if (!player || !economy || !quarry || !forest)
                return new MissionObjective(2, "Bobină de cupru", "", "Atelierul se pregătește.", "", null);
            if (!forest.CopperUnlocked)
                return new MissionObjective(1, "Drumul spre cupru", "Dincolo de Colos începe cariera. Acolo se află minereul din care forja va trage sârma.",
                    "Urmează misiunile din Codru și doboară Colosul.", "Arborele-Colos", forest.ColossusPosition);

            var relays = FieldRelayManager.Instance;
            var forge = AlloyRefineryController.Instance;
            switch (stop)
            {
                case CopperCoilStop.Ore:
                    var area = BiomeRingCatalog.GetByResource(ResourceType.Copper);
                    var ore = FieldWork.FindDeposit(area, player.transform.position);
                    string destination = ore ? "Filon de cupru" : "Intrarea în carieră";
                    string use = EconomyManager.RoutesToCopperForge(ResourceType.Copper)
                        ? "Du minereul la tocător sau la un releu. De acolo ajunge în forjă."
                        : "Cuprul pe care îl livrezi acum ajunge în siloz pentru vânzare.";
                    return new MissionObjective(2, "Filon de cupru", use,
                        CopperExpedition.MiningAction(ore), destination,
                        ore ? ore.transform.position : quarry.QuarryEntryPosition,
                        $"În rucsac · {MachineStatus.Quantity(player.GetCarriedUnits(ResourceType.Copper))} cupru");

                case CopperCoilStop.Forge:
                    return Production(economy, relays, forge);
                case CopperCoilStop.Wiring:
                    return Wiring(quarry, relays);
                default:
                    Vector3? station = forge ? forge.BaseForgePosition : (Vector3?)null;
                    bool useRelay = relays && relays.QuarryRelayBuilt && (!station.HasValue ||
                        DistanceSquared(player.transform.position, relays.QuarryRelayPosition) <
                        DistanceSquared(player.transform.position, station.Value));
                    if (useRelay) station = relays.QuarryRelayPosition;
                    return new MissionObjective(useRelay ? 2 : 1, "Pană de minerit",
                        "Pe fisură, pana dă de trei ori dauna de bază. O consumi doar dacă filonul ar rezista loviturii aliniate obișnuite.",
                        economy.HasCopperWedge ? "Ai o pană echipată. Aici o poți forja pe următoarea după folosire." :
                        "La stație, apasă [V] pentru a forja o pană dintr-o bobină.",
                        useRelay ? "Releul carierei" : "Forja de la bază", station, economy.HasCopperWedge ? "Pană echipată" : "Cost · 1 bobină");
            }
        }

        private static MissionObjective Production(EconomyManager economy, FieldRelayManager relays, AlloyRefineryController forge)
        {
            if (economy.CopperExtractorBuilt)
                return new MissionObjective(2, "Excavatorul de cupru", "Primul lingou din aur a pus excavatorul în funcțiune. Sârma se bobinează automat în carieră.",
                    economy.CopperCoils == int.MaxValue ? "Stocul este plin. Folosește bobine la montaj." :
                        "Urmărește tamburul la releul din carieră.",
                    "Excavatorul din carieră", relays && relays.QuarryRelayBuilt ? relays.QuarryRelayPosition : (Vector3?)null,
                    $"Produse de excavator · {MachineStatus.Quantity(economy.CopperExtractorLifetimeCoils)}");
            if (EconomyManager.RoutesToCopperForge(ResourceType.Copper))
                return new MissionObjective(1, "Forja de cupru", "Forja trage sârmă din minereul livrat și o înfășoară pe tambur. Piesele intră în stocul comun.",
                    "Descarcă minereul la tocător sau la releu. Bobina iese pe rastelul forjei.", "Forja de la bază",
                    forge ? forge.BaseForgePosition : (Vector3?)null,
                    $"Cupru în forjă · {MachineStatus.Quantity(economy.CopperOre)}");
            if (relays && relays.TryGetBuildMission(3, out var assembly)) return assembly;
            var gold = GoldExpedition.Instance;
            bool canBuild = EconomyManager.RoutesToGoldMint(ResourceType.Gold);
            return new MissionObjective(3, "Pornirea excavatorului", "Un lingou turnat din aur pornește excavatorul care va furniza bobinele din carieră.",
                !canBuild ? "Bobinele deja produse sunt în stoc." : economy.GoldIngots >= EconomyManager.ExtractorIngotCost
                    ? "Montează releul aurifer cu [G] în inelul de aur." : "Livrează aur la terminal pentru primul lingou.",
                "Intrarea în zona de aur", canBuild && gold ? gold.GoldEntryPosition : (Vector3?)null,
                canBuild ? $"Lingouri în stoc · {MachineStatus.Quantity(economy.GoldIngots)}" : "");
        }

        private static MissionObjective Wiring(CopperExpedition quarry, FieldRelayManager relays)
        {
            if (!quarry.GoldUnlocked)
            {
                if (relays && relays.TryGetBuildMission(2, out var assembly)) return assembly;
                if (!relays || !relays.QuarryRelayBuilt)
                    return new MissionObjective(2, "Primul releu de carieră", "Bobinele leagă releul de forjă. Așa poți livra cuprul lângă filon.",
                        $"Montează releul cu [G] în carieră pentru {FieldRelayManager.QuarryRelayCost} bobine.", "Intrarea în carieră",
                        quarry.QuarryEntryPosition);
                return new MissionObjective(2, "Bobinajul Monolitului", $"După cele două galerii, {CopperExpedition.MonolithCoilCost} de bobine închid circuitul Monolitului.",
                    quarry.Powered ? "Circuitul e alimentat. Lovește miezul aprins." : quarry.SurveyStage < 2
                        ? "Aici vei monta bobinajul după livrările din cele două galerii." : "Montează bobinajul la Monolit cu [Spațiu].",
                    "Monolitul de cupru", quarry.MonolithPosition, $"Galerii conectate · {quarry.SurveyStage}/2");
            }
            var gold = GoldExpedition.Instance;
            if (gold && gold.InstalledConductors < GoldExpedition.ConductorCount && !gold.CrystalUnlocked)
                return new MissionObjective(3, "Conductorul Obeliscului", "Bobinele duc curent la Obelisc prin contactele turnate din aur.",
                    "Montează conductorul la soclu cu [Spațiu].", "Soclul conductorului", gold.CurrentSitePosition,
                    $"{gold.NextCoilCost} bobine · {gold.NextIngotCost} lingouri");

            var core = CoreExpedition.Instance;
            if (core && core.Open && PlayerUpgrades.PiercingTier >= 6)
            {
                var state = core.CaptureState();
                if (state.regulatorInstalled && state.resonators < CoreExpedition.ResonatorCount)
                    return new MissionObjective(6, $"Rezonatorul {state.resonators + 1}", "Bobinele, lingourile și condensatoarele duc pulsul regulatorului până la reactor.",
                        "Adu piesele și materia la soclu. Montează cu [Spațiu].", "Soclul rezonatorului",
                        core.ResonatorPosition(state.resonators), core.ReadResonator(state.resonators).Detail);
            }
            return new MissionObjective(2, "Circuitul Monolitului", "Cu bobinele din carieră ai alimentat Monolitul și ai deschis trecerea spre aur.",
                "Aici ai montat bobinajul Monolitului.", "Monolitul de cupru", quarry.MonolithPosition);
        }

        private static float DistanceSquared(Vector3 from, Vector3 to) => new Vector2(from.x - to.x, from.z - to.z).sqrMagnitude;
    }
}
