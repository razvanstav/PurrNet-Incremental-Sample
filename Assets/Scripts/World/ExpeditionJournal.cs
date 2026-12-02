using System.Globalization;
using PurrNet;
using UnityEngine;

namespace ProgressiveSample
{
    public readonly struct MissionObjective
    {
        public readonly int Ring;
        public readonly string Title, Story, Action, Landmark, Progress, StepProgress;
        public readonly Vector3 Position;
        public readonly bool HasTarget;
        internal readonly bool AvailableAtWorkshop;
        internal readonly bool UsesCopperCoils;

        internal MissionObjective(int ring, string title, string story, string action, string landmark,
            Vector3? position, string progress = "", string stepProgress = null, bool availableAtWorkshop = false, bool usesCopperCoils = false)
        {
            Ring = ring;
            Title = title;
            Story = story;
            Action = action;
            Landmark = landmark;
            Progress = progress;
            StepProgress = stepProgress ?? progress;
            Position = position.GetValueOrDefault();
            HasTarget = position.HasValue;
            AvailableAtWorkshop = availableAtWorkshop;
            UsesCopperCoils = usesCopperCoils;
        }

        internal string Summary => string.IsNullOrEmpty(Progress) ? $"{Title}\n{Action}" : $"{Title} · {Progress}\n{Action}";
    }

    public static class ExpeditionJournal
    {
        private static readonly (string title, string story)[] Chapters =
        {
            ("Poiana care ascultă", "La marginea poienii clipește antena atelierului. Adu prima încărcătură de lemn la tocător și vei prinde semnalul unei drone prinse sub un trunchi."),
            ("Firul de cupru", "Dincolo de Colos, cuprul strălucește în fisurile calcarului. Din bobinele forjei poți face o pană pentru următorul filon sau poți duce curent prin galerii până la Monolit."),
            ("Aurul din circuit", "Sub cuarțul de lângă cablu s-a strâns pietriș aurifer. Detectorul te duce la el. Din pepitele separate cu sita, turnătoria face contactele celor doi conductori."),
            ("Lumina din cavernă", "În fiecare cristal, o rază caută ieșirea prin trei fațete. Din cioburile eliberate încarci condensatoarele celor trei turnuri. Ultimul turn îndreaptă lumina spre Hidră."),
            ("Ploaia de fier", "În crater au rămas blocuri de fier cu inele de prindere. Trage-le la laminor. Din plăcile de titan întărești troliul, iar meteoritul livrat pregătește burghiul pentru Miez."),
            ("Un drum înapoi", "Lângă tocător a rămas sămânța Colosului. Ca s-o trezești, vei porni reactorul și vei trimite un fragment din Miez acasă, prin releele ridicate pe drum.")
        };

        public static string ChapterTitle(int ring) => Chapters[Mathf.Clamp(ring, 1, Chapters.Length) - 1].title;
        public static string ChapterStory(int ring) => Chapters[Mathf.Clamp(ring, 1, Chapters.Length) - 1].story;
        public static int UnlockedRing => BiomeRingCatalog.AccessibleRing;

        public static string EntryRequirement(int ring)
        {
            switch (ring)
            {
                case 1: return "Pornești din poiana cu tocătorul.";
                case 2:
                    var forest = ForestExpedition.Instance;
                    if (forest && !forest.CopperUnlocked)
                        return $"Taie rădăcinile. Laser pentru Colos · {Mathf.Min(forest.LaserCharge, ForestExpedition.ColossusCharge)}/{ForestExpedition.ColossusCharge} din lemn și rășină.";
                    return $"Taie rădăcinile și doboară Colosul cu {ForestExpedition.ColossusCharge} energie din lemn și rășină.";
                case 3: return "Alimentează Monolitul de cupru și sparge-i miezul.";
                case 4: return "Montează cei doi conductori și sparge Obeliscul aurifer.";
                case 5: return "Montează cele trei turnuri și sparge fațetele Hidrei.";
                case 6:
                    string purchase = CoreExpedition.Instance && CoreExpedition.Instance.DrillMaterialsReady
                        ? "Cumpără Perforare T6 în [B] → Explorator"
                        : $"Livrează {CoreExpedition.MeteoriteDeliveryGoal} meteorit · T6 în [B] → Explorator";
                    var drill = InstanceHandler.TryGetInstance(out PlayerUpgrades upgrades)
                        ? upgrades.GetDefinition(UpgradeType.PiercingTier) : null;
                    if (drill == null) return purchase + ".";
                    int previousLevel = BiomeRingCatalog.GetByIndex(ring - 1).RequiredPiercingTier - 2;
                    return $"{purchase} · {CreditAmount(drill.GetCostBig(previousLevel))} Cr.";
                default: return "";
            }
        }

        // The abbreviated balance can round up to the displayed cost before the purchase is affordable.
        internal static string CreditAmount(BigDouble amount) => amount.exponent < 12
            ? amount.ToDouble().ToString("N0", CultureInfo.GetCultureInfo("ro-RO")) : amount.Format();

        public static bool TryGetCurrent(out MissionObjective objective)
        {
            objective = default;
            var forest = ForestExpedition.Instance;
            var player = PlayerSuck.LocalInstance;
            var economy = EconomyManager.Instance;
            if (!forest || !player || !economy) return false;
            if (FieldRelayManager.Instance && FieldRelayManager.Instance.TryGetBuildMission(UnlockedRing, out objective)) return true;
            if (!forest.CopperUnlocked) objective = forest.ReadMission(player, economy);
            else if (CopperExpedition.Instance && !CopperExpedition.Instance.GoldUnlocked)
                objective = CopperExpedition.Instance.ReadMission(player, economy);
            else if (GoldExpedition.Instance && !GoldExpedition.Instance.CrystalUnlocked)
                objective = GoldExpedition.Instance.ReadMission(player, economy);
            else if (CrystalExpedition.Instance && !CrystalExpedition.Instance.MeteoriteUnlocked)
                objective = CrystalExpedition.Instance.ReadMission(player, economy);
            else if (CoreExpedition.Instance && CoreExpedition.Instance.Open)
                objective = CoreExpedition.Instance.ReadMission(player, economy);
            return objective.Title != null;
        }

        public static bool TryGetSideMission(out MissionObjective objective)
        {
            objective = default;
            return ForestExpedition.Instance && ForestExpedition.Instance.TryGetLoggingMission(out objective);
        }

        public static bool TryGetFieldObjective(out MissionObjective objective)
        {
            if (!TryGetCurrent(out objective)) return false;
            if (TryGetLocalAlternative(objective, out var local)) objective = local;
            return true;
        }

        // The journal keeps the campaign bookmarked while the tracker follows the robot.
        internal static bool TryGetLocalAlternative(MissionObjective main, out MissionObjective local)
        {
            local = default;
            var player = PlayerSuck.LocalInstance;
            if (!player) return false;
            Vector3 from = player.transform.position;
            var area = BiomeRingCatalog.GetAtPosition(from);
            Vector3 home = ProceduralWorldRings.Instance ? ProceduralWorldRings.Instance.WorldCenter : Vector3.zero;
            bool atWorkshop = new Vector2(from.x - home.x, from.z - home.z).sqrMagnitude <= 81f;
            bool homeDelivery = area.RingNumber == 1 && main.HasTarget &&
                new Vector2(main.Position.x - home.x, main.Position.z - home.z).sqrMagnitude <= 81f;
            bool won = CoreExpedition.Instance && CoreExpedition.Instance.Won;
            if ((atWorkshop && main.AvailableAtWorkshop) || (!won && (area.RingNumber == main.Ring || homeDelivery))) return false;
            if (FieldRelayManager.Instance && FieldRelayManager.Instance.TryGetBuildMission(area.RingNumber, out local)) return true;
            if (area.RingNumber == 1 && TryGetSideMission(out local)) return true;
            local = FieldWork.Read(area, player, home);
            return true;
        }
    }
}
