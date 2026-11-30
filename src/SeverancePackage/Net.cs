using System;
using GameNetcodeStuff;
using HarmonyLib;
using Newtonsoft.Json;
using Unity.Collections;
using Unity.Netcode;

namespace SeverancePackage
{
    /// <summary>What the host rolled when the crew was fired. Everyone needs the same one.</summary>
    internal class Plan
    {
        public int[] Kept;        // which furniture and suits are kept (their places in the game's unlockables list)
        public int Credits;       // how many credits are kept
        public bool CruiserLost;
    }

    /// <summary>Messages between players. The host decides everything, and guests only follow.</summary>
    internal static class Net
    {
        const string MPlan = "SeverancePackage.Plan", MLost = "SeverancePackage.Lost", MFine = "SeverancePackage.Fine", MHello = "SeverancePackage.Hello",
            MOptions = "SeverancePackage.Options", MAsk = "SeverancePackage.Ask", MAnswer = "SeverancePackage.Answer";

        /// <summary>The host's fine setting. 100 is the normal game, for when the host doesn't have this mod.</summary>
        static int hostFine = 100;
        internal static int Fine => Rules.IsHost ? Rules.Fine.Value : hostFine;

        static CustomMessagingManager Messages => NetworkManager.Singleton?.CustomMessagingManager;

        internal static void Init()
        {
            if (Messages == null) return;
            hostFine = 100;
            Listen<Plan>(MPlan, Furniture.Use);
            Listen<int[]>(MLost, Furniture.LoseNow);
            if (!Rules.IsHost) Conflicts.Set(false); // until we know the host has this mod
            Listen<int>(MFine, f => { hostFine = f; Conflicts.Set(true); });
            Messages.RegisterNamedMessageHandler(MHello, (sender, r) =>
            {
                if (!Rules.IsHost) return;
                Write(MFine, Rules.Fine.Value, sender);
                Write(MOptions, Options.ForMenu(), sender);
            });
            Listen<System.Collections.Generic.List<Shown>>(MOptions, o => Options.FromHost = o);
            Listen<string>(MAnswer, a => Options.LastAnswer = a);
            Messages.RegisterNamedMessageHandler(MAsk, (sender, r) =>
            {
                if (!Rules.IsHost) return;
                r.ReadValueSafe(out string json);
                Ask ask;
                try { ask = JsonConvert.DeserializeObject<Ask>(json); }
                catch (JsonException) { return; }
                if (ask != null) Write(MAnswer, Options.Change(sender, ask), sender);
            });
            if (!Rules.IsHost) Write(MHello, 0, NetworkManager.ServerClientId);
        }

        /// <summary>For guests only. The host already has its own copy, and only the host is listened to.</summary>
        static void Listen<T>(string name, Action<T> then) => Messages.RegisterNamedMessageHandler(name, (sender, r) =>
        {
            if (Rules.IsHost || sender != NetworkManager.ServerClientId) return;
            r.ReadValueSafe(out string json);
            then(JsonConvert.DeserializeObject<T>(json));
        });

        internal static void SendOptions() { if (Rules.IsHost) Write(MOptions, Options.ForMenu()); }

        internal static void SendAsk(Ask ask)
        {
            if (Rules.IsHost) Options.LastAnswer = Options.Change(NetworkManager.ServerClientId, ask);
            else Write(MAsk, ask, NetworkManager.ServerClientId);
        }

        internal static void SendPlan(Plan plan) => Write(MPlan, plan);
        internal static void SendLost(int[] ids) => Write(MLost, ids);
        internal static void SendFine() => Write(MFine, Rules.Fine.Value);

        static void Write(string name, object what, ulong? to = null)
        {
            if (Messages == null || (to == null && !Rules.IsHost)) return;
            string json = JsonConvert.SerializeObject(what);
            using (var w = new FastBufferWriter(FastBufferWriter.GetWriteSize(json) + 16, Allocator.Temp, 1 << 20))
            {
                w.WriteValueSafe(json);
                if (to == null) Messages.SendNamedMessageToAll(name, w, NetworkDelivery.ReliableFragmentedSequenced);
                else Messages.SendNamedMessage(name, to.Value, w, NetworkDelivery.ReliableFragmentedSequenced);
            }
        }

        [HarmonyPatch(typeof(PlayerControllerB), "ConnectClientToPlayerObject")]
        static class ConnectedPatch { static void Postfix() => Init(); }
    }
}
