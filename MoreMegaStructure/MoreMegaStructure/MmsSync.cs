using DSPCore;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MoreMegaStructure
{
    internal static class MmsSync
    {
        internal const string Prefix = MoreMegaStructure.GUID + ".mp2.";
        private const string Warp = Prefix + "warp";
        private const string Snapshot = Prefix + "snapshot";
        private static readonly Dictionary<ushort, long> requests = new Dictionary<ushort, long>();
        private static byte[] lastWarp;
        private static long room, sequence, received, nextSnapshot;
        private static bool ready, clientSession, localWarpEnabled, localFixSpeed;
        private static readonly Dictionary<ushort, long> lastSnapshot = new Dictionary<ushort, long>();

        internal static void Register(ModContext mod, string version)
        {
            string protocol = FormattableString.Invariant($"{version}/2.1/{MoreMegaStructure.StarCannonOnly.Value}/{MoreMegaStructure.IASpdFactor.Value:R}/{MoreMegaStructure.NoWasteResources.Value}/{MoreMegaStructure.NonlinearEnergy.Value}/{MoreMegaStructure.ReverseStarCannonShellAlignDirection.Value}/{MoreMegaStructure.EnableLandingProtection.Value}");
            mod.RegisterModSyncWhenWorldReady(protocol, WriteJoin, ReadJoin, (host, local) => host == local);
            Multiplayer.OnSessionChanged(SessionChanged);
            Multiplayer.OnPlayerLeft(PlayerLeft);
            Packet(mod, Warp, ReadWarp);
            Packet(mod, Snapshot, reader =>
            {
                ApplyState(reader);
                nextSnapshot = -1;
            });
            Relay(mod, Snapshot, 16, (reader, player) =>
            {
                if (lastSnapshot.TryGetValue(player, out long tick) && GameMain.gameTick - tick < 120) return;
                lastSnapshot[player] = GameMain.gameTick;
                Send(Snapshot, WriteState, player);
            });
            AssemblySync.Register(mod);
            AssemblyTransfer.Register(mod);
            CannonSync.Register(mod);
        }

        internal static void Unregister()
        {
            Multiplayer.OffSessionChanged(SessionChanged);
            Multiplayer.OffPlayerLeft(PlayerLeft);
        }

        private static void PlayerLeft(ushort player)
        {
            requests.Remove(player);
            lastSnapshot.Remove(player);
            AssemblyTransfer.PlayerLeft(player);
        }

        private static void SessionChanged(MultiplayerSessionState session)
        {
            if (session.IsActive)
            {
                if (session.IsClient) CaptureLocalWarp();
                return;
            }
            bool client = clientSession;
            ResetWorld();
            if (client) MoreMegaStructure.ClearClientWorld();
        }

        private static void CaptureLocalWarp()
        {
            if (clientSession) return;
            clientSession = true;
            localWarpEnabled = WarpArray.enabled;
            localFixSpeed = WarpArray.fixSailSpeed;
        }

        internal static void LandingProtectionChanged()
        {
            if (clientSession) localFixSpeed = LogisticShipBugCompat.Enabled;
            else
            {
                WarpArray.fixSailSpeed = LogisticShipBugCompat.Enabled;
                Logistics.Refresh();
            }
        }

        internal static void ResetWorld()
        {
            lastWarp = null;
            nextSnapshot = -1;
            requests.Clear();
            lastSnapshot.Clear();
            room = sequence = received = 0;
            ready = false;
            AssemblySync.Reset();
            AssemblyTransfer.Reset();
            CannonSync.Reset();
            MoreMegaStructure.isRemoteReceiveingGear = false;
            if (!clientSession) return;
            clientSession = Multiplayer.IsClient;
            WarpArray.InitBeforeLoad();
            WarpArray.enabled = localWarpEnabled;
            WarpArray.fixSailSpeed = localFixSpeed;
            Logistics.Refresh();
            UIWarpArray.IntoOtherSave();
        }

        internal static bool HasWorld => room != 0;

        internal static bool AssemblyExists(int star) => (uint)star < StarAssembly.recipeIds.Count
            && MoreMegaStructure.GetMegaType(star) == (int)EMegaType.InterstellarAssembly;

        internal static bool Request(string id, Action<BinaryWriter> write)
        {
            if (!ready || !Multiplayer.IsClient || DSPGame.IsMenuDemo) return false;
            return Multiplayer.SendHostRelay(id, w => { w.Write(room); w.Write(++sequence); write(w); });
        }

        internal static void Relay(ModContext mod, string id, int maxLength, Action<BinaryReader, ushort> handle)
        {
            mod.RegisterHostRelay(id, (bytes, context) =>
            {
                ushort sender = context.SenderPlayerId;
                if (!Multiplayer.IsHost || context.IsLocalEcho || context.SenderIsHost || sender == 0
                    || sender == Multiplayer.Session.LocalPlayerId || !GameMain.isRunning
                    || room == 0 || bytes.Length < 16 || bytes.Length > maxLength || DSPGame.IsMenuDemo || MoreMegaStructure.loading) return;
                var players = Multiplayer.Session.Players;
                if (players.Count > 0 && !players.Contains(sender)) return;
                try
                {
                    Multiplayer.Read(bytes, reader =>
                    {
                        if (reader.ReadInt64() != room) return;
                        long number = reader.ReadInt64();
                        requests.TryGetValue(sender, out long last);
                        if (number <= last) return;
                        requests[sender] = number;
                        handle(reader, sender);
                    });
                }
                catch (Exception ex) when (ex is IOException || ex is FormatException || ex is InvalidDataException)
                {
                    Diagnostics.Warn(MoreMegaStructure.GUID, id, ex.Message);
                }
            });
        }

        internal static bool Send(string id, Action<BinaryWriter> write, ushort player = 0)
        {
            if (!Multiplayer.IsHost || room == 0) return false;
            byte[] packet = Multiplayer.Write(w => { w.Write(room); w.Write(++sequence); write(w); });
            try { return player == 0 ? Multiplayer.SendPacket(id, packet) : Multiplayer.SendPacketToPlayer(player, id, packet); }
            catch (Exception ex)
            {
                Diagnostics.Warn(MoreMegaStructure.GUID, id, $"发送给玩家 {player} 时出错。{ex}");
                return false;
            }
        }

        internal static void Packet(ModContext mod, string id, Action<BinaryReader> handle, bool ordered = true)
        {
            mod.RegisterPacket(id, (bytes, context) =>
            {
                if (!ready || !Multiplayer.IsClient || !context.SenderIsHost || context.IsLocalEcho || bytes.Length < 16) return;
                Multiplayer.Read(bytes, reader =>
                {
                    if (reader.ReadInt64() != room) return;
                    long number = reader.ReadInt64();
                    // 结单独立按订单号和凭证去重，较新的状态帧不会覆盖迟到的结单。
                    if (ordered && number <= received) return;
                    if (ordered) received = number;
                    handle(reader);
                });
            });
        }

        private static void WriteJoin(BinaryWriter writer)
        {
            if (room == 0) room = BitConverter.ToInt64(Guid.NewGuid().ToByteArray(), 0) | 1;
            writer.Write(room);
            writer.Write(sequence);
            WriteState(writer);
        }

        private static void ReadJoin(BinaryReader reader)
        {
            ready = false;
            CaptureLocalWarp();
            room = reader.ReadInt64();
            received = reader.ReadInt64();
            ApplyState(reader);
            ready = true;
            // 巨构分配表最迟在首个星系帧恢复，届时再补齐载入期间错过的变更。
            nextSnapshot = 0;
        }

        private static void WriteState(BinaryWriter writer)
        {
            AssemblySync.WriteJoin(writer);
            CannonSync.Write(writer);
            WriteWarp(writer);
        }

        private static void ApplyState(BinaryReader reader)
        {
            AssemblySync.ReadJoin(reader, joining: !ready);
            CannonSync.Read(reader);
            ReadWarp(reader);
            MegaStructures.RefreshEditor();
        }

        private static void WriteWarp(BinaryWriter w)
        {
            w.Write(WarpArray.enabled);
            w.Write(WarpArray.fixSailSpeed);
            w.Write(WarpArray.arrays.Count);
            foreach (var field in WarpArray.arrays)
            {
                w.Write(field.starIndex);
                w.Write(field.radius);
                w.Write(field.tripEnergyCostRatio);
            }
        }

        private static void ReadWarp(BinaryReader r)
        {
            bool enabled = r.ReadBoolean(), fix = r.ReadBoolean();
            bool changed = WarpArray.enabled != enabled || WarpArray.fixSailSpeed != fix;
            WarpArray.enabled = enabled;
            WarpArray.fixSailSpeed = fix;
            var fields = new List<WarpArrayData>();
            int count = r.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                int star = r.ReadInt32();
                double radius = r.ReadDouble(), ratio = r.ReadDouble();
                if ((uint)star >= GameMain.galaxy.starCount || ready && MoreMegaStructure.GetMegaType(star) != (int)EMegaType.WarpArray) continue;
                fields.Add(new WarpArrayData { starIndex = star, uPos = GameMain.galaxy.stars[star].uPosition,
                    radius = radius, squaredRadius = radius * radius, tripEnergyCostRatio = ratio });
            }
            WarpArray.ReplaceArrays(fields);
            if (changed) Logistics.Refresh();
        }

        internal static void Tick(long time)
        {
            if (!GameMain.isRunning || DSPGame.IsMenuDemo || MoreMegaStructure.loading) return;
            if (Multiplayer.IsClient)
            {
                if (!ready) return;
                if (nextSnapshot >= 0 && time >= nextSnapshot)
                {
                    nextSnapshot = time + 180;
                    Request(Snapshot, _ => { });
                }
                AssemblySync.FlushStats();
                AssemblyTransfer.Tick(time);
                CannonSync.Render(time);
                return;
            }
            if (!Multiplayer.IsHost) return;
            AssemblyTransfer.Tick(time);
            if (room == 0) return;
            CannonSync.Tick(time);
            if (time % 30 == 0) AssemblySync.Broadcast();
            if (time % 60 != 45) return;
            byte[] warp = Multiplayer.Write(WriteWarp);
            if ((lastWarp == null || !warp.SequenceEqual(lastWarp)) && Send(Warp, w => w.Write(warp))) lastWarp = warp;
        }
    }
}
