using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ProgressiveSample;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

// Start after Tools > Playtests > Forest to Copper (Fresh Save).
public static class VacuumBeamCheck
{
    static Run running;

    public static string Start()
    {
        var player = PlayerSuck.LocalInstance;
        var directory = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/ForestPlaytest"));
        var slot = SessionState.GetString("ForestPlaytest.SavePath", "");
        if (!Application.isPlaying || !player || !SaveManager.Instance || !BaseMineable.DefaultLootPrefab ||
            string.IsNullOrEmpty(slot) || !string.Equals(Path.GetFullPath(SaveManager.Instance.SaveFilePath),
                Path.GetFullPath(slot), StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(Path.GetDirectoryName(Path.GetFullPath(slot)), directory, StringComparison.OrdinalIgnoreCase) ||
            player.currentCapacity != 0 || !InputManager.Instance.GameControls.Suck.enabled || player.isCurrentState)
            return "Open Forest to Copper (Fresh Save) and wait for an idle player with an empty backpack.";
        if (running != null) return "Vacuum beam check is already running.";
        running = new Run(player, Path.Combine(directory, "vacuum-beam.txt"));
        player.StartCoroutine(running.Play());
        return "Started. Report in Library/ForestPlaytest/vacuum-beam.txt";
    }

    sealed class Run
    {
        readonly PlayerSuck player;
        readonly Rigidbody body;
        readonly string file;
        readonly Mouse previousMouse = Mouse.current;
        readonly EditorWindow previousWindow = EditorWindow.focusedWindow;
        readonly bool previousMagnet = PlayerSuck.AutoMagnetEnabled;
        readonly Vector3 position;
        readonly Quaternion rotation;
        readonly RigidbodyConstraints constraints;
        readonly RigidbodyInterpolation interpolation;
        readonly bool gravity;
        readonly List<Loot> fixtures = new();
        Mouse mouse;
        Renderer beam;
        bool openedMenu;

        public Run(PlayerSuck player, string file)
        {
            this.player = player;
            this.file = file;
            body = player.GetComponent<Rigidbody>();
            position = body.position;
            rotation = body.rotation;
            constraints = body.constraints;
            interpolation = body.interpolation;
            gravity = body.useGravity;
        }

        bool BeamVisible()
        {
            if (!beam)
            {
                var visual = player.transform.Find("Vacuum beam and return waves");
                if (visual) beam = visual.GetComponent<MeshRenderer>();
            }
            return beam && beam.enabled && beam.gameObject.activeInHierarchy;
        }

        void Button(bool down)
        {
            var state = new MouseState();
            if (down) state = state.WithButton(MouseButton.Right);
            InputSystem.QueueStateEvent(mouse, state);
        }

        Loot Drop(ResourceType type, float distance, double units = 1, int tier = 0)
        {
            var loot = Object.Instantiate(BaseMineable.DefaultLootPrefab,
                body.position + player.transform.forward * distance, Quaternion.identity);
            loot.ConfigureStack(type, units, tier);
            loot.rigidbody.useGravity = false;
            fixtures.Add(loot);
            return loot;
        }

        void PlacePlayer(Vector3 target)
        {
            body.constraints = RigidbodyConstraints.None;
            body.interpolation = RigidbodyInterpolation.None;
            body.useGravity = false;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.transform.SetPositionAndRotation(target, rotation);
            body.position = target;
            body.rotation = rotation;
            Physics.SyncTransforms();
        }

        IEnumerable<(string name, Func<bool> passed)> Steps()
        {
            var gameView = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
            if (gameView != null) EditorWindow.GetWindow(gameView).Focus();
            mouse = InputSystem.AddDevice<Mouse>();
            // Hold the fixture clear of terrain, other drops and automatic unloading triggers.
            Vector3 destination = position + Vector3.right * 30f + Vector3.up * 18f;
            PlacePlayer(destination);
            bool AtDestination() => Vector3.Distance(body.position, destination) < .1f &&
                Vector3.Distance(player.transform.position, destination) < .1f;
            float placed = Time.fixedTime;
            yield return ("fixture reached " + destination.ToString("F1"), () => Time.fixedTime > placed && AtDestination());
            body.constraints = RigidbodyConstraints.FreezeAll;
            PlayerSuck.AutoMagnetEnabled = true;
            float locked = Time.fixedTime;
            yield return ("fixture stayed at destination after locking", () => Time.fixedTime > locked && AtDestination());

            var probe = Drop(ResourceType.Wood, 5);
            probe.rigidbody.constraints = RigidbodyConstraints.FreezeAll;
            probe.rigidbody.useGravity = true;
            probe.rigidbody.linearDamping = .37f;
            var behind = Drop(ResourceType.Wood, -5);
            behind.rigidbody.linearDamping = .63f;
            Button(true);
            yield return ("RMB activates the beam and locks the forward drop", () =>
                player.isCurrentState && BeamVisible() && !probe.rigidbody.useGravity &&
                beam.sharedMaterial.shader.isSupported && beam.sharedMaterial.GetVector("_Motion").y > .5f);
            var emitter = Array.Find(player.GetComponentsInChildren<Transform>(), part => part.name == "Vacuum emitter");
            Require(emitter && Vector3.Distance(emitter.position, beam.transform.position) < .02f,
                "Beam origin is detached from the physical emitter.");
            yield return ("beam meets the physical target", () =>
                Vector3.Distance(beam.transform.TransformPoint((Vector3)beam.sharedMaterial.GetVector("_Tip")),
                    probe.rigidbody.worldCenterOfMass) < .25f);
            Button(false);
            yield return ("release restores physics and fades the beam", () => !player.isCurrentState && !BeamVisible() &&
                probe.rigidbody.useGravity && Mathf.Approximately(probe.rigidbody.linearDamping, .37f));
            Require(Mathf.Approximately(behind.rigidbody.linearDamping, .63f) && player.currentCapacity == 0,
                "Drop behind the player was attracted.");
            probe.DespawnLoot();
            behind.DespawnLoot();
            fixtures.Clear();

            Drop(ResourceType.Wood, -1.7f);
            yield return ("idle magnet picks up wood with the beam off", () =>
                !player.isCurrentState && !BeamVisible() && player.GetCarriedUnits(ResourceType.Wood) == 1);
            fixtures.Clear();
            player.ClearCapturedItems();

            foreach (ResourceType type in Enum.GetValues(typeof(ResourceType)))
            {
                int tier = 1;
                double units = 10 + (int)type;
                var loot = Drop(type, 5, units, tier);
                Button(true);
                yield return (type + " moves toward the robot on RMB", () => player.isCurrentState && BeamVisible() &&
                    loot && Vector3.Distance(loot.rigidbody.position, body.position) < 4.6f);
                yield return (type + " captured with its units", () => player.currentCapacity == 1 &&
                    player.GetCarriedUnits(type) == units);
                fixtures.Clear();
                Button(false);
                yield return (type + " released", () => !player.isCurrentState && !BeamVisible());
                Require(player.TryTakeOneLoot(out var returned, out var stack) && returned &&
                    stack.ResourceType == type && stack.StackAmount == units && stack.CompressionTier == tier,
                    type + " lost its stack metadata.");
                returned.DespawnLoot();
            }

            Button(true);
            yield return ("beam without targets", () => player.isCurrentState && BeamVisible());
            var menu = SettingsModalUI.Instance;
            Require(menu && !menu.IsOpen, "Settings must be closed at the start.");
            openedMenu = true;
            menu.Show();
            yield return ("opening settings cancels a held beam", () => menu.IsOpen && !player.isCurrentState && !BeamVisible());
            Button(false);
            yield return ("RMB up in menu", () => !mouse.rightButton.isPressed);
            menu.Hide();
            openedMenu = false;

            Button(true);
            yield return ("RMB works after closing settings", () => player.isCurrentState && BeamVisible());
            for (int count = 1; count <= player.maxCapacity; count++)
            {
                Drop(ResourceType.Wood, .75f);
                yield return ("backpack slot " + count, () => player.currentCapacity == count);
                fixtures.Clear();
            }
            yield return ("full backpack stops the beam while RMB remains held", () =>
                mouse.rightButton.isPressed && !player.isCurrentState && !BeamVisible());
            Button(false);
            yield return ("final RMB release", () => !mouse.rightButton.isPressed);
        }

        static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        string PhysicsSnapshot()
        {
            var report = new StringBuilder();
            report.Append($"player={player.transform.position:F2} physics={body.position:F2} " +
                $"forward={player.transform.forward:F2} owner={player.isOwner} active={player.isCurrentState} " +
                $"magnet={PlayerSuck.AutoMagnetEnabled} bag={player.currentCapacity}/{player.maxCapacity} " +
                $"wood={player.GetCarriedUnits(ResourceType.Wood)} beam={BeamVisible()} " +
                $"timeScale={Time.timeScale} fixedTime={Time.fixedTime:F2}");
            foreach (var loot in fixtures)
            {
                if (!loot) { report.Append(" | drop destroyed"); continue; }
                var rb = loot.rigidbody;
                var col = loot.GetComponentInChildren<Collider>(true);
                report.Append($" | {loot.resourceType} x{loot.stackAmount} at {rb.position:F2}, " +
                    $"distance={Vector3.Distance(player.transform.position, rb.position):F2} v={rb.linearVelocity:F2} " +
                    $"layer={(col ? col.gameObject.layer : -1)} collider={(col && col.enabled)} " +
                    $"kinematic={rb.isKinematic} gravity={rb.useGravity} constraints={rb.constraints} " +
                    $"spawned={loot.isSpawned} active={loot.gameObject.activeInHierarchy}");
            }
            float radius = Mathf.Clamp(2.5f + (player.EffectiveConeRange - 8f) * .08f, 2.5f, 5.2f);
            foreach (var col in Physics.OverlapSphere(player.transform.position, radius))
                report.Append($" | nearby {col.name} layer {col.gameObject.layer}");
            return report.ToString();
        }

        public IEnumerator Play()
        {
            using var steps = Steps().GetEnumerator();
            File.WriteAllText(file, "START vacuum beam gameplay check\n");
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            AssemblyReloadEvents.beforeAssemblyReload += Cleanup;
            try
            {
                bool advance = true;
                float deadline = 0;
                bool sampled = false;
                while (true)
                {
                    try
                    {
                        if (advance)
                        {
                            if (!steps.MoveNext()) { File.AppendAllText(file, "PASS\n"); break; }
                            deadline = Time.realtimeSinceStartup + 15;
                            sampled = false;
                        }
                        var step = steps.Current;
                        advance = step.passed();
                        if (advance) File.AppendAllText(file, "OK " + step.name + "\n");
                        else if (Time.realtimeSinceStartup > deadline)
                            throw new TimeoutException(step.name + "\n" + PhysicsSnapshot());
                        else if (!sampled && Time.realtimeSinceStartup >= deadline - 13f)
                        {
                            File.AppendAllText(file, "WAIT " + step.name + "\n" + PhysicsSnapshot() + "\n");
                            sampled = true;
                        }
                    }
                    catch (Exception ex) { File.AppendAllText(file, "FAIL " + ex + "\n"); break; }
                    yield return null;
                }
            }
            finally { Cleanup(); }
        }

        void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingPlayMode) Cleanup();
        }

        void Cleanup()
        {
            if (running != this) return;
            running = null;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            AssemblyReloadEvents.beforeAssemblyReload -= Cleanup;
            if (openedMenu && SettingsModalUI.Instance) SettingsModalUI.Instance.Hide();
            if (mouse != null && mouse.added)
            {
                InputSystem.ResetDevice(mouse);
                InputSystem.RemoveDevice(mouse);
            }
            if (previousMouse != null && previousMouse.added) previousMouse.MakeCurrent();
            if (player) player.ClearCapturedItems();
            foreach (var loot in fixtures)
                if (loot && loot.gameObject.activeInHierarchy && !loot.rigidbody.isKinematic) loot.DespawnLoot();
            PlayerSuck.AutoMagnetEnabled = previousMagnet;
            if (body)
            {
                PlacePlayer(position);
                body.constraints = constraints;
                body.useGravity = gravity;
                body.interpolation = interpolation;
            }
            if (previousWindow) previousWindow.Focus();
        }
    }
}
