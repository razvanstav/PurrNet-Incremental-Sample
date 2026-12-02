using UnityEngine;

namespace ProgressiveSample
{
    internal enum TitaniumStop { Blocks, Mill, Winch, Furnace }

    internal static class TitaniumPlateRoute
    {
        internal static MissionObjective Current(Vector3 from)
        {
            var yard = CoreExpedition.Instance.Salvage;
            if (yard.Hook >= 0) return Read(TitaniumStop.Blocks, from);
            if (yard.Plates > 0 && (yard.Equipped || yard.Plates >= yard.NextCost)) return Read(TitaniumStop.Winch, from);
            if (yard.NearestBlock(from, true) < 0 && yard.OreInMill > 0) return Read(TitaniumStop.Mill, from);
            return Read(TitaniumStop.Blocks, from);
        }

        internal static MissionObjective Read(TitaniumStop stop, Vector3 from)
        {
            var yard = CoreExpedition.Instance.Salvage;
            const string trade = "Cuptorul de aliaje din poiană vinde automat titanul produs din meteoritul aflat în siloz.";
            switch (stop)
            {
                case TitaniumStop.Blocks:
                    if (yard.Hook >= 0)
                        return new MissionObjective(5, "Bloc în remorcă", "Cablul se întinde între robot și inelul de fier. Blocul te urmează când cablul este întins.",
                            "Trage blocul printre rolele laminorului. Cu [V] îl poți lăsa pe sol.", "Rolele laminorului", yard.MillPosition,
                            $"{ImpactSalvage.BlockName(yard.Hook)} · {ImpactSalvage.LoadUnits(yard.Hook)} meteorit");
                    int i = yard.NearestBlock(from, true);
                    if (i < 0) return new MissionObjective(5, "Filonul din crater", "Un alt bloc se desprinde în locul celui ridicat.",
                        "Poți extrage meteorit în jurul craterului cât timp aștepți.", "Craterul de impact", yard.Center);
                    return new MissionObjective(5, "Blocurile din crater", "În crusta de meteorit se văd inele de prindere. Troliul mai puternic poate ridica blocuri mai grele.",
                        "Apropie-te de inel și agață blocul cu [V].", ImpactSalvage.BlockName(i), yard.BlockPosition(i),
                        $"Încărcătură · {ImpactSalvage.LoadUnits(i)} meteorit");
                case TitaniumStop.Mill:
                    return new MissionObjective(5, "Laminorul din crater", yard.Equipped ? "Troliul e complet echipat. Poți vinde surplusul de plăci la paletul de lângă el." :
                        "Montează plăcile la troliu ca să poți remorca blocuri mai grele.",
                        yard.OreInMill > 0 ? "Urmărește placa între role. Piesele gata ajung pe suport." :
                        "Remorchează un bloc și treci cu el printre role.", "Rolele laminorului", yard.MillPosition,
                        yard.OreInMill > 0 ? $"{yard.OreInMill} meteorit în lucru · {Mathf.FloorToInt(yard.Rolling * 100f)}%" : "Role libere");
                case TitaniumStop.Winch:
                    if (yard.Equipped) return new MissionObjective(5, "Expedierea plăcilor", "Troliul poate trage toate cele trei greutăți. Atelierul cumpără plăcile rămase.",
                        "La paletul de lângă troliu, apasă [V] pentru a vinde plăcile din stoc.", "Paletul troliului", yard.WinchPosition,
                        $"Pentru expediere · {ImpactSalvage.PlateCount(yard.Plates)}");
                    return new MissionObjective(5, yard.UseName, yard.Level == 0 ? "Prima placă întărește prinderea scripetelui. Cablul va putea trage și blocul compact." :
                        "Benzile de titan rigidizează tamburul. Cu el poți scoate și blocul masiv.",
                        "Mergi la troliu și montează piesa cu [V].", "Troliul craterului", yard.WinchPosition,
                        $"{Mathf.Min(yard.Plates, yard.NextCost)}/{ImpactSalvage.PlateCount(yard.NextCost)} · bloc de {ImpactSalvage.LoadUnits(yard.Level + 1)} meteorit");
                default:
                    return new MissionObjective(5, "Cuptorul din poiană", trade,
                        "Livrează meteorit la siloz pentru vânzare. La laminorul din crater obții plăcile de montaj.",
                        "Cuptorul de aliaje", AlloyRefineryController.Instance?.BaseForgePosition,
                        $"Cuptor industrial · nivel {ResearchManager.AlloyRefineryLevel}");
            }
        }
    }
}
