using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using ProgressiveSample;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Run in the isolated Forest to Copper playtest, before the drone has been repaired.
public static class PacingCheck
{
    public static async Task<string> Run()
    {
        var save = SaveManager.Instance;
        var player = PlayerSuck.LocalInstance;
        var economy = EconomyManager.Instance;
        var upgrades = Object.FindAnyObjectByType<PlayerUpgrades>();
        var shop = Object.FindAnyObjectByType<UpgradeShopView>();
        var forest = ForestExpedition.Instance;
        string slot = SessionState.GetString("ForestPlaytest.SavePath", "");
        string directory = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/ForestPlaytest"));
        if (!Application.isPlaying || !save || !player || !economy || !upgrades || !shop || !forest ||
            forest.Stage >= ForestStage.Repaired || shop.IsOpen || !InputManager.Instance.GameControls.Suck.enabled ||
            string.IsNullOrEmpty(slot) || Path.GetFullPath(slot) != Path.GetFullPath(save.SaveFilePath) ||
            Path.GetDirectoryName(Path.GetFullPath(slot)) != directory)
            throw new InvalidOperationException("Needs a fresh isolated forest run with the game controls active.");

        var savedLevels = new List<SavedNodeLevel>();
        upgrades.CollectSavedLevels(savedLevels);
        var wallet = typeof(EconomyManager).GetField("_credits", BindingFlags.Instance | BindingFlags.NonPublic);
        BigDouble originalCredits = economy.Credits;
        var oldWindow = EditorWindow.focusedWindow;
        var oldKeyboard = Keyboard.current;
        var oldMouse = Mouse.current;
        var settings = InputSystem.settings;
        var routing = settings.editorInputBehaviorInPlayMode;
        var background = settings.backgroundBehavior;
        Keyboard keyboard = null;
        Mouse mouse = null;
        var checks = new List<string>();
        void Check(string name, bool pass)
        {
            if (!pass) throw new InvalidOperationException(name);
            checks.Add(name);
        }
        void Apply(params (UpgradeType type, int rank)[] levels)
        {
            var legacy = new GameSaveData { version = 4, upgradeLevels = new List<SavedNodeLevel>() };
            foreach (var level in levels)
                legacy.upgradeLevels.Add(new SavedNodeLevel { id = (int)level.type, level = level.rank });
            upgrades.ApplySavedLevels(JsonUtility.FromJson<GameSaveData>(JsonUtility.ToJson(legacy)).upgradeLevels);
        }
        void SetWallet(int credits)
        {
            // Only change spendable credits. Earned totals drive the quest and remain untouched.
            wallet.SetValue(economy, new BigDouble(credits));
            economy.TrySpendCredits(BigDouble.Zero);
        }
        static Button Card(UpgradeType type) => GameObject.Find("Card_" + type).GetComponent<Button>();
        static string Price(Button card) => card.transform.Find("PriceChip/Price").GetComponent<TMP_Text>().text;
        try
        {
            var view = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
            EditorWindow.GetWindow(view).Focus();
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
            Apply();
            var bag = upgrades.GetDefinition(UpgradeType.InventorySpace);
            var impact = upgrades.GetDefinition(UpgradeType.Damage);
            var dash = upgrades.GetDefinition(UpgradeType.DashDistance);
            var speed = upgrades.GetDefinition(UpgradeType.MoveSpeed);
            var playerDash = player.GetComponent<PlayerDash>();
            Check("fresh bag 20 and silo 72", player.maxCapacity == 20 && PlayerUpgrades.SiloCapacity == 72);
            Check("bag rank 1 costs 75 and gives six slots", bag.GetCost(0) == 75 && bag.GetStatValue(1) == 26);
            Check("first impact and propulsion prices are 65 and 520 credits", impact.GetCost(0) == 65 && dash.GetCost(0) == 520);
            var wood = BiomeRingCatalog.GetByResource(ResourceType.Wood);
            int outerTreeHealth = Mathf.RoundToInt(wood.NodeMaxHealth * BiomeRingCatalog.GetDepthHealthMultiplier(wood, wood.OuterRadius));
            int[] openingDamage = { 5, 6, 7, 10, 15, 20 };
            for (int rank = 0; rank < openingDamage.Length; rank++)
            {
                Apply((UpgradeType.Damage, rank), (UpgradeType.DashDistance, rank));
                Check($"rank {rank} direct hit deals {openingDamage[rank]} damage", playerDash.damage == openingDamage[rank]);
                Check($"rank {rank} keeps the inner and outer forest thresholds", (playerDash.damage >= wood.NodeMaxHealth) == (rank >= 3) &&
                    (playerDash.damage >= outerTreeHealth) == (rank >= 5));
                float speedGain = PlayerUpgrades.DashDistance - dash.GetStatValue(Mathf.Max(0, rank - 1));
                Check($"rank {rank} propulsion has a gradual increase", rank == 0 ? Mathf.Approximately(PlayerUpgrades.DashDistance, 20f) :
                    speedGain > 1f && speedGain <= 1.61f);
            }
            Apply();
            Check("normal equipment available before first root", upgrades.GetExpeditionLock(UpgradeType.InventorySpace, 9) == null &&
                upgrades.GetExpeditionLock(UpgradeType.Damage, 5) == null && upgrades.GetExpeditionLock(UpgradeType.ShredderRpm, 5) == null &&
                upgrades.GetExpeditionLock(UpgradeType.PiercingTier, 0) != null);

            shop.Show();
            Check("workshop header has no quantity selector",
                !GameObject.Find("CS_TacticalBuyMenu").transform.Find("Window/Header/BuyMultBtn"));
            var drillCard = Card(UpgradeType.PiercingTier);
            var missionLink = drillCard.transform.Find("PriceChip").GetComponent<Button>();
            Check("story-gated drill shows current tier, boss and map link",
                drillCard.transform.Find("Level").GetComponent<TMP_Text>().text == "Perforare T1/6" &&
                drillCard.transform.Find("Stat").GetComponent<TMP_Text>().text.Contains("Arborele-Colos") &&
                !drillCard.IsInteractable() && missionLink.isActiveAndEnabled && missionLink.IsInteractable());
            await Press(keyboard, Key.Digit1);
            await Press(keyboard, Key.Digit6);
            Check("equipment shortcut respects story lock", upgrades.GetLevel(UpgradeType.PiercingTier) == 0 &&
                shop.IsOpen && economy.Credits == originalCredits);
            await Click(mouse, missionLink);
            Check("opening the drilling mission spends nothing and hands control to the map",
                MissionMapUI.IsOpen && !shop.IsOpen && upgrades.GetLevel(UpgradeType.PiercingTier) == 0 &&
                economy.Credits == originalCredits);
            MissionMapUI.Instance.Hide();
            shop.Show();
            SetWallet(65);
            var firstImpact = Card(UpgradeType.Damage);
            Check("first impact card quotes actual rounded damage", firstImpact.IsInteractable() &&
                firstImpact.transform.Find("Stat").GetComponent<TMP_Text>().text.Contains("5 → 6 daune"));
            await Click(mouse, firstImpact);
            Check("one impact purchase delivers the quoted hit and spends 65 credits", playerDash.damage == 6 &&
                upgrades.GetLevel(UpgradeType.Damage) == 1 && economy.Credits == BigDouble.Zero);
            SetWallet(74);
            var firstBag = Card(UpgradeType.InventorySpace);
            Check("unaffordable bag shows its equipment level, destination and missing credit",
                !firstBag.IsInteractable() &&
                firstBag.transform.Find("Level").GetComponent<TMP_Text>().text.StartsWith("Nivel piesă 0") &&
                firstBag.transform.Find("Stat").GetComponent<TMP_Text>().text.Contains("20 → 26 locuri") &&
                firstBag.transform.Find("Stat").GetComponent<TMP_Text>().text.Contains("1 Cr"));
            await Press(keyboard, Key.Digit1);
            await Press(keyboard, Key.Digit4);
            await Click(mouse, firstBag);
            Check("keyboard and click reject an unaffordable level",
                upgrades.GetLevel(UpgradeType.InventorySpace) == 0 && economy.Credits.ToIntSafe() == 74);
            SetWallet(3260); // Last recorded five-minute forest run's total earnings before this balance pass.
            var propulsion = Card(UpgradeType.DashDistance);
            string initialPrice = dash.GetCostBig(0).Format() + " Cr";
            await Press(keyboard, Key.Q);
            Check("Q leaves wallet, level and single-rank price intact", shop.IsOpen &&
                upgrades.GetLevel(UpgradeType.DashDistance) == 0 && economy.Credits.ToIntSafe() == 3260 &&
                Price(propulsion) == initialPrice);
            await Click(mouse, propulsion);
            Check("one click buys one propulsion level and shows the next exact price",
                upgrades.GetLevel(UpgradeType.DashDistance) == 1 && economy.Credits.ToIntSafe() == 3260 - dash.GetCost(0) &&
                Price(propulsion) == dash.GetCostBig(1).Format() + " Cr");
            await Press(keyboard, Key.Digit2);
            Check("a second purchase via keyboard buys one more level at its own price",
                upgrades.GetLevel(UpgradeType.DashDistance) == 2 && !propulsion.IsInteractable() &&
                economy.Credits.ToIntSafe() == 3260 - dash.GetCost(0) - dash.GetCost(1) && PlayerUpgrades.DashDistance < 25f);

            Apply((UpgradeType.SiloCapacity, 40));
            Check("10.26K silo gives 656 slots without a bag purchase", player.maxCapacity == 656 &&
                PlayerUpgrades.SiloBagSlots == 636 && PlayerUpgrades.SiloCapacity > 10000);
            Apply((UpgradeType.SiloCapacity, 49), (UpgradeType.InventorySpace, 3));
            Check("old 12-slot bag and 9.57K silo levels load with 855 slots", player.maxCapacity == 855 &&
                upgrades.GetLevel(UpgradeType.InventorySpace) == 3 && upgrades.GetLevel(UpgradeType.SiloCapacity) == 49);
            SetWallet(100000);
            var card = Card(UpgradeType.InventorySpace);
            var stat = card.transform.Find("Stat").GetComponent<TMP_Text>().text;
            BigDouble quote = bag.GetCostBig(3);
            Check("shop quotes next bag level including linked silo capacity",
                stat.Contains("855 → 861") && Price(card) == quote.Format() + " Cr");
            BigDouble before = economy.Credits;
            await Click(mouse, card);
            Check("one click with ample funds buys six permanent slots at the quoted price",
                player.maxCapacity == 861 && upgrades.GetLevel(UpgradeType.InventorySpace) == 4 &&
                (before - economy.Credits).ToIntSafe() == quote.ToIntSafe());
            Check("milestone only multiplies purchased bag capacity",
                Mathf.Approximately(bag.GetStatValue(10), 108 + PlayerUpgrades.SiloBagSlots));
            Apply((UpgradeType.DashDistance, 50), (UpgradeType.MoveSpeed, 50));
            Check("legacy higher ranks respect current mobility caps", upgrades.GetLevel(UpgradeType.DashDistance) == 50 &&
                Mathf.Approximately(PlayerUpgrades.DashDistance, dash.GetStatValue(30)) &&
                Mathf.Approximately(PlayerUpgrades.MoveSpeed, speed.GetStatValue(35)));
            return "PASS (" + checks.Count + "): " + string.Join(" | ", checks);
        }
        finally
        {
            if (MissionMapUI.IsOpen) MissionMapUI.Instance.Hide();
            if (shop.IsOpen) shop.Hide();
            if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
            if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
            if (oldKeyboard != null && oldKeyboard.added) oldKeyboard.MakeCurrent();
            if (oldMouse != null && oldMouse.added) oldMouse.MakeCurrent();
            settings.editorInputBehaviorInPlayMode = routing;
            settings.backgroundBehavior = background;
            if (oldWindow) oldWindow.Focus();
            wallet.SetValue(economy, originalCredits);
            upgrades.ApplySavedLevels(savedLevels);
            economy.TrySpendCredits(BigDouble.Zero);
        }
    }

    static async Task Press(Keyboard keyboard, Key key)
    {
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
        await Frames();
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        await Frames();
    }

    static async Task Click(Mouse mouse, Button button)
    {
        Canvas.ForceUpdateCanvases();
        var rect = (RectTransform)button.transform;
        var canvas = button.GetComponentInParent<Canvas>().rootCanvas;
        var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        var position = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
        var pointer = new MouseState { position = position };
        InputSystem.QueueStateEvent(mouse, pointer);
        await Frames();
        InputSystem.QueueStateEvent(mouse, pointer.WithButton(MouseButton.Left, true));
        await Frames();
        InputSystem.QueueStateEvent(mouse, pointer.WithButton(MouseButton.Left, false));
        await Frames();
    }

    static async Task Frames()
    {
        await Awaitable.NextFrameAsync();
        await Awaitable.NextFrameAsync();
    }
}
