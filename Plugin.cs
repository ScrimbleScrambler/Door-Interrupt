using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using EFT;
using EFT.Interactive;
using EFT.UI;
using HarmonyLib;

namespace DoorInterrupt
{
    /// <summary>
    /// Lets the local player re-interact with a door while it is still swinging.
    /// The vanilla game hides the door (DoorState == Interacting) for the whole
    /// open/close animation; this plugin keeps it visible and offers the opposite
    /// action. The in-flight interaction is re-initialised from the door's current
    /// angle, so the existing coroutine smoothly reverses direction.
    /// </summary>
    [BepInPlugin(PluginInfo.Guid, PluginInfo.Name, PluginInfo.Version)]
    public sealed class DoorInterruptPlugin : BaseUnityPlugin
    {
        internal static ConfigEntry<bool> _enabled;
        internal static ConfigEntry<bool> _verbose;
        internal static ManualLogSource LogSource;

        internal static bool Enabled => _enabled != null && _enabled.Value;

        private void Awake()
        {
            _enabled = Config.Bind("General", "Enabled", true,
                "Allow interrupting a door's opening/closing animation by pressing the interact key again.");
            _verbose = Config.Bind("Debug", "Verbose log", false,
                "Log when the door interaction is reversed.");

            LogSource = Logger;

            try
            {
                new Harmony(PluginInfo.Guid).PatchAll();
                Logger.LogInfo($"{PluginInfo.Name} {PluginInfo.Version} loaded. F12 opens the config menu.");
            }
            catch (Exception ex)
            {
                Logger.LogError($"Failed to apply patches: {ex}");
            }
        }

        internal static void Log(string message)
        {
            if (_verbose != null && _verbose.Value)
                LogSource?.LogInfo(message);
        }
    }

    internal static class PluginInfo
    {
        internal const string Guid = "com.doorinterrupt";
        internal const string Name = "Door Interrupt";
        internal const string Version = "1.0.0";
    }

    /// <summary>
    /// Vanilla drops the door from the interaction ray as soon as DoorState becomes
    /// Interacting. Replace the "state == Interacting" comparison with a runtime
    /// check so the door stays interactable; the action list still decides whether
    /// a reversal is actually offered.
    /// </summary>
    [HarmonyPatch(typeof(Player), nameof(Player.InteractionRaycast))]
    internal static class InteractionRaycastPatch
    {
        private static readonly MethodInfo CheckMethod =
            typeof(InteractionRaycastPatch).GetMethod(
                nameof(InteractingCheck), BindingFlags.NonPublic | BindingFlags.Static);

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var codes = new List<CodeInstruction>(instructions);
            int replaced = 0;

            for (int i = 0; i < codes.Count - 1; i++)
            {
                if (codes[i].opcode != OpCodes.Ldc_I4_8)
                    continue;
                if (codes[i + 1].opcode != OpCodes.Beq && codes[i + 1].opcode != OpCodes.Beq_S)
                    continue;

                var replacement = new CodeInstruction(OpCodes.Call, CheckMethod);
                replacement.labels.AddRange(codes[i].labels);
                replacement.blocks.AddRange(codes[i].blocks);
                codes[i] = replacement;
                replaced++;
            }

            if (replaced == 0)
                DoorInterruptPlugin.LogSource?.LogWarning(
                    "InteractionRaycast: Interacting check not found; door will still be hidden mid-swing.");

            return codes;
        }

        // Original code compares DoorState with (int)EDoorState.Interacting.
        // Returning Interacting preserves vanilla; returning anything else lets the
        // door through so GetAvailableActions can offer the reverse action.
        private static int InteractingCheck()
        {
            return DoorInterruptPlugin.Enabled ? 0 : (int)EDoorState.Interacting;
        }
    }

    /// <summary>
    /// While a door is mid-swing, replace the (empty) vanilla interaction list with
    /// a single action that reverses the swing.
    /// </summary>
    [HarmonyPatch(typeof(InteractionContextHelper), "GetAvailableActions",
        new[] { typeof(GamePlayerOwner), typeof(Door) })]
    internal static class DoorActionsPatch
    {
        private static bool Prefix(GamePlayerOwner owner, Door door, ref AvailableInteractionState __result)
        {
            if (!DoorInterruptPlugin.Enabled || owner == null || door == null)
                return true;
            if (!door.Operatable || door.DoorState != EDoorState.Interacting)
                return true;
            if (!DoorInterrupt.TryGetReversibleState(door, out EDoorState target))
                return true;

            __result = new AvailableInteractionState
            {
                Actions = new List<InteractionAction>
                {
                    new InteractionAction
                    {
                        Name = target == EDoorState.Shut ? "CloseDoor" : "OpenDoor",
                        Action = delegate { DoorInterrupt.Reverse(owner, door); },
                        Disabled = false
                    }
                }
            };

            return false;
        }
    }

    internal static class DoorInterrupt
    {
        private static readonly AccessTools.FieldRef<WorldInteractiveObject, WorldInteractiveObject.InteractionState> InteractionOf =
            AccessTools.FieldRefAccess<WorldInteractiveObject, WorldInteractiveObject.InteractionState>("_interaction");

        private static readonly AccessTools.FieldRef<WorldInteractiveObject, bool> ShutPlayedOf =
            AccessTools.FieldRefAccess<WorldInteractiveObject, bool>("_shutPlayed");

        internal static bool TryGetReversibleState(Door door, out EDoorState target)
        {
            target = EDoorState.None;

            WorldInteractiveObject.InteractionState interaction = InteractionOf(door);
            if (interaction == null || !interaction.IsInProgress)
                return false;

            // Only reverse a normal swing. Lock/unlock and breach animations are
            // left exactly as vanilla.
            if (interaction.ResultState == EDoorState.Open)
            {
                target = EDoorState.Shut;
                return true;
            }

            if (interaction.ResultState == EDoorState.Shut)
            {
                target = EDoorState.Open;
                return true;
            }

            return false;
        }

        internal static bool Reverse(GamePlayerOwner owner, Door door)
        {
            if (!TryGetReversibleState(door, out EDoorState target))
                return false;

            WorldInteractiveObject.InteractionState interaction = InteractionOf(door);

            // Capture the authoritative animated angle before re-arming. This also
            // works for SlidingDoor, whose CurrentAngle getter does not track the
            // in-flight position.
            float currentAngle = interaction.CurrentAngle;

            // Re-arm the interaction that is already being animated by the door's
            // running coroutine. Starting a second coroutine would double the
            // animation speed and fight over DoorState.
            interaction.InitSmoothOpen(target, currentAngle, door.GetAngle(target), door.ProgressCurve,
                confirmed: true);
            interaction.StartTime = UnityEngine.Time.time;

            if (target == EDoorState.Shut)
                ShutPlayedOf(door) = false;

            // Make the interaction prompt switch to the new direction immediately.
            owner?.Player?.UpdateInteractionCast();

            DoorInterruptPlugin.Log($"Reversed door '{door.Id}' to {target} from {currentAngle:F1} degrees.");
            return true;
        }
    }
}
