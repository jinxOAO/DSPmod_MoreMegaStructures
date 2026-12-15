using DSPCore;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MoreMegaStructure
{
    internal static class MmsSync
    {
        internal const string Prefix = MoreMegaStructure.GUID + ".mp1.";
        private const string Warp = Prefix + "warp";
        private const string Snapshot = Prefix + "snapshot";
        private static readonly Dictionary<ushort, long> requests = new Dictionary<ushort, long>();
        private static readonly Queue<Action> deferred = new Queue<Action>();
        private static byte[] pending, lastWarp;
        private static long room, sequence, received;
        private static bool ready;
        private static GameData assignedWorld;
        private static bool clientSession, localWarpEnabled, localFixSpeed;
        private static readonly Dictionary<ushort, long> lastSnapshot = new Dictionary<ushort, long>();

        internal static void Register(ModContext mod, string version)
        {
            string protocol = FormattableString.Invariant($"{version}/1/{MoreMegaStructure.StarCannonOnly.Value}/{MoreMegaStructure.IASpdFactor.Value:R}/{MoreMegaStructure.NoWasteResources.Value}/{MoreMegaStructure.NonlinearEnergy.Value}/{MoreMegaStructure.ReverseStarCannonShellAlignDirection.Value}/{MoreMegaStructure.EnableLandingProtection.Value}");
            mod.RegisterModSync(protocol, WriteJoin, ReadJoin, (host, local) => host == local);
            Multiplayer.OnSessionChanged(SessionChanged);
            MegaStructures.OnAssigned += _ =>
            {
                if (Multiplayer.IsClient) assignedWorld = GameMain.data;
            };
            Multiplayer.OnPlayerLeft(player =>
            {
                requests.Remove(player);
                lastSnapshot.Remove(player);
                AssemblyTransfer.PlayerLeft(player);
            });
            Packet(Warp, ReadWarp);
            Packet(Snapshot, ApplyState);
            // 握手之后，新玩家载入世界期间可能错过增量。就绪后单独补齐一次。
            Relay(Snapshot, 16, (reader, player) =>
            {
                if (lastSnapshot.TryGetValue(player, out long tick) && GameMain.gameTick - tick < 120) return;
                lastSnapshot[player] = GameMain.gameTick;
                Send(Snapshot, WriteState, player);
            });
            AssemblySync.Register(mod);
            AssemblyTransfer.Register();
            CannonSync.Register();
        }

        private static void SessionChanged(MultiplayerSessionState session)
        {
            if (session.IsActive)
            {
                if (session.IsClient && !clientSession)
                {
                    clientSession = true;
                    localWarpEnabled = WarpArray.enabled;
                    localFixSpeed = WarpArray.fixSailSpeed;
                }
                if (session.IsHost && room == 0) room = BitConverter.ToInt64(Guid.NewGuid().ToByteArray(), 0);
                return;
            }
            pending = lastWarp = null;
            assignedWorld = null;
            deferred.Clear();
            requests.Clear();
            lastSnapshot.Clear();
            room = sequence = received = 0;
            ready = false;
            AssemblySync.Reset();
            AssemblyTransfer.Reset();
            CannonSync.Reset();
            MoreMegaStructure.isRemoteReceiveingGear = false;
            if (!clientSession) return;
            clientSession = false;
            StarAssembly.ResetAndInitArchiveData();
            UIStarAssemblyTodoList.InitData();
            StarCannon.ResetClientState();
            WarpArray.InitBeforeLoad();
            WarpArray.enabled = localWarpEnabled;
            WarpArray.fixSailSpeed = localFixSpeed;
            Logistics.Refresh();
            UIWarpArray.IntoOtherSave();
        }

        internal static bool AssemblyExists(int star) => (uint)star < StarAssembly.recipeIds.Count
            && MoreMegaStructure.GetMegaType(star) == (int)EMegaType.InterstellarAssembly;

        internal static bool Request(string id, Action<BinaryWriter> write)
        {
            if (!ready || !Multiplayer.IsClient || DSPGame.IsMenuDemo) return false;
            return Multiplayer.SendHostRelay(id, w => { w.Write(room); w.Write(++sequence); write(w); });
        }

        internal static void Relay(string id, int maxLength, Action<BinaryReader, ushort> handle)
        {
            Multiplayer.RegisterHostRelay(id, MoreMegaStructure.GUID, (bytes, context) =>
            {
                ushort sender = context.SenderPlayerId;
                if (!Multiplayer.IsHost || context.IsLocalEcho || context.SenderIsHost || sender == 0 || !GameMain.isRunning
                    || bytes.Length < 16 || bytes.Length > maxLength || DSPGame.IsMenuDemo || MoreMegaStructure.loading) return;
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
            if (!Multiplayer.IsHost) return false;
            byte[] packet = Multiplayer.Write(w => { w.Write(room); w.Write(++sequence); write(w); });
            return player == 0 ? Multiplayer.SendPacket(id, packet) : Multiplayer.SendPacketToPlayer(player, id, packet);
        }

        internal static void Packet(string id, Action<BinaryReader> handle)
        {
            Multiplayer.RegisterPacket(id, MoreMegaStructure.GUID, (bytes, context) =>
            {
                if (!Multiplayer.IsClient || !context.SenderIsHost || context.IsLocalEcho || bytes.Length < 16) return;
                void Apply() => Multiplayer.Read(bytes, reader =>
                {
                    if (reader.ReadInt64() != room) return;
                    long number = reader.ReadInt64();
                    if (number <= received) return;
                    received = number;
                    handle(reader);
                });
                if (ready) Apply();
                else if (pending != null && deferred.Count < 256) deferred.Enqueue(Apply);
            });
        }

        private static void WriteJoin(BinaryWriter writer)
        {
            if (room == 0) room = BitConverter.ToInt64(Guid.NewGuid().ToByteArray(), 0);
            writer.Write(room);
            writer.Write(sequence);
            WriteState(writer);
        }

        private static void ReadJoin(BinaryReader reader)
        {
            ready = false;
            deferred.Clear();
            room = reader.ReadInt64();
            received = reader.ReadInt64();
            pending = reader.ReadBytes(checked((int)(reader.BaseStream.Length - reader.BaseStream.Position)));
        }

        internal static void TryApplyJoin(bool afterCoreTick = false)
        {
            if (pending == null || !Multiplayer.IsClient || MoreMegaStructure.loading || DSPGame.IsMenuDemo
                || !GameMain.isRunning || GameMain.data?.dysonSpheres == null || GameMain.galaxy?.stars == null
                || GameMain.data.spaceSector == null || GameMain.galaxy.starCount == 0) return;
            // Core 在第一个星系帧派发描述符前恢复分配表。UI 若更早刷新，只在相关巨构均已就绪时提前应用。
            if (!afterCoreTick && assignedWorld != GameMain.data) return;
            byte[] data = pending;
            pending = null;
            Multiplayer.Read(data, ApplyState);
            ready = true;
            while (deferred.Count > 0) deferred.Dequeue()();
            Request(Snapshot, _ => { });
        }

        private static void WriteState(BinaryWriter writer)
        {
            AssemblySync.WriteJoin(writer);
            CannonSync.Write(writer);
            WriteWarp(writer);
        }

        private static void ApplyState(BinaryReader reader)
        {
            AssemblySync.ReadJoin(reader);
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
                if (MoreMegaStructure.GetMegaType(star) != (int)EMegaType.WarpArray) continue;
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
                TryApplyJoin(true);
                if (!ready) return;
                AssemblySync.FlushStats();
                AssemblyTransfer.Tick(time);
                CannonSync.Render(time);
                return;
            }
            if (!Multiplayer.IsHost) return;
            AssemblyTransfer.Tick(time);
            CannonSync.Tick(time);
            if (time % 30 == 0) AssemblySync.Broadcast();
            if (time % 60 != 45) return;
            byte[] warp = Multiplayer.Write(WriteWarp);
            if ((lastWarp == null || !warp.SequenceEqual(lastWarp)) && Send(Warp, w => w.Write(warp))) lastWarp = warp;
        }
    }
}
