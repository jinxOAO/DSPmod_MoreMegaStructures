using DSPCore;
using System;
using System.Collections.Generic;
using System.IO;
using static MoreMegaStructure.StarAssembly;

namespace MoreMegaStructure
{
    // 主机保管巨构库存，每个背包只由所属玩家写入。每名玩家同一时刻最多有一笔未结交易。
    internal static class AssemblyTransfer
    {
        private const string Request = MmsSync.Prefix + "transfer";
        private const string Grant = MmsSync.Prefix + "grant";
        private const string Receipt = MmsSync.Prefix + "receipt";
        private const string Complete = MmsSync.Prefix + "complete";
        private const int Interval = 120;
        private enum Kind : byte { Withdraw, Deposit, Supply }

        private sealed class Order
        {
            internal long Id, Ticket;
            internal Kind Kind;
            internal int Star, Item, Count, Inc;
            internal long Sent;
            internal bool Applied;
            internal int Actual, Points;
            internal Dictionary<int, int> Warehouse;
        }

        private static readonly Dictionary<ushort, Order> offers = new Dictionary<ushort, Order>();
        private static readonly Dictionary<ushort, (long Id, bool Refund)> completed = new Dictionary<ushort, (long, bool)>();
        private static readonly Dictionary<ushort, long> lastSupply = new Dictionary<ushort, long>();
        private static readonly Queue<ushort> waiting = new Queue<ushort>();
        private static Order local, manual;
        private static long nextId, priorityUntil;

        internal static void Register()
        {
            MmsSync.Relay(Request, 37, (r, player) => Accept(player, new Order
            {
                Id = r.ReadInt64(), Kind = (Kind)r.ReadByte(), Star = r.ReadInt32(), Item = r.ReadInt32(), Count = r.ReadInt32()
            }));
            MmsSync.Packet(Grant, Receive);
            MmsSync.Relay(Receipt, 40, (r, player) => Settle(player, r.ReadInt64(), r.ReadInt64(), r.ReadInt32(), r.ReadInt32()));
            MmsSync.Packet(Complete, r => Close(r.ReadInt64(), r.ReadBoolean()));
        }

        internal static void Reset()
        {
            offers.Clear();
            completed.Clear();
            lastSupply.Clear();
            waiting.Clear();
            local = manual = null;
            nextId = priorityUntil = 0;
        }

        internal static void PlayerLeft(ushort player)
        {
            // 已发出的取货凭证可能已经入包。离线本身并不能证明未签收。
            offers.Remove(player);
            completed.Remove(player);
            lastSupply.Remove(player);
        }

        private static int Demand()
        {
            int limit = MoreMegaStructure.maxAutoReceiveGear;
            var package = GameMain.mainPlayer?.package;
            if (package == null || limit <= 0) return 0;
            return limit >= 3000 ? 10000 : Math.Max(0, limit - package.GetItemCount(MMSProtos.IntegratedComponentId));
        }

        internal static void Tick(long time)
        {
            if (local != null && Multiplayer.IsClient && time - local.Sent >= Interval) Submit();
            if (local == null && manual != null)
            {
                var next = manual;
                manual = null;
                if (MmsSync.AssemblyExists(next.Star)) Begin(next.Kind, next.Star, next.Item, next.Count);
            }
            if (time % Interval == 0 && local == null && MegaStructures.GetStarsWith(MoreMegaStructure.AssemblyKey).Count > 0)
            {
                int demand = Demand();
                if (demand > 0) Begin(Kind.Supply, -1, MMSProtos.IntegratedComponentId, demand);
            }
            if (!Multiplayer.IsHost) return;
            while (waiting.Count > 0)
            {
                ushort player = waiting.Peek();
                if (!offers.TryGetValue(player, out var order) || order.Star >= 0) { waiting.Dequeue(); continue; }
                if (time - order.Sent < Interval / 2) break;
                waiting.Dequeue();
                Finish(player, order.Id);
            }
            MoreMegaStructure.isRemoteReceiveingGear = waiting.Count > 0 || time < priorityUntil;
        }

        internal static void Click(int slot, bool deposit)
        {
            int star = MoreMegaStructure.curStar?.index ?? -1;
            if (!Multiplayer.IsMultiplayerActive || manual != null || !MmsSync.AssemblyExists(star)) return;
            if (slot != 0 && (recipeIds[star][slot] == 0 || products[star][slot].Count == 0)) return;
            int item = slot == 0 ? MMSProtos.IntegratedComponentId : products[star][slot][0];
            int count = LDB.items.Select(item).StackSize;
            if (deposit) count = Math.Min(count, GameMain.mainPlayer.package.GetItemCount(item));
            if (count <= 0) return;
            var kind = deposit ? Kind.Deposit : Kind.Withdraw;
            if (local == null) Begin(kind, star, item, count);
            else manual = new Order { Kind = kind, Star = star, Item = item, Count = count };
        }

        private static void Begin(Kind kind, int star, int item, int count)
        {
            if (nextId == 0) nextId = (long)BitConverter.ToUInt32(Guid.NewGuid().ToByteArray(), 0) << 30;
            local = new Order { Id = ++nextId, Star = star, Item = item, Kind = kind, Count = count };
            if (Multiplayer.IsClient) Submit();
            else Accept(0, new Order { Id = local.Id, Star = star, Item = item, Kind = kind, Count = count });
        }

        private static void Submit()
        {
            local.Sent = GameMain.gameTick;
            if (local.Applied)
                MmsSync.Request(Receipt, w => { w.Write(local.Id); w.Write(local.Ticket); w.Write(local.Actual); w.Write(local.Points); });
            else MmsSync.Request(Request, w =>
            {
                w.Write(local.Id); w.Write((byte)local.Kind); w.Write(local.Star); w.Write(local.Item); w.Write(local.Count);
            });
        }

        private static void Accept(ushort player, Order order)
        {
            if (order.Id <= 0) return;
            if (completed.TryGetValue(player, out var done) && order.Id <= done.Id) { Confirm(player, order.Id); return; }
            if (offers.TryGetValue(player, out var previous))
            {
                if (order.Id == previous.Id && previous.Star >= 0) Deliver(player, previous);
                return;
            }
            if (order.Count <= 0 || order.Count > 10000 || order.Item <= 0) { Finish(player, order.Id); return; }
            order.Sent = GameMain.gameTick;
            if (order.Kind == Kind.Supply)
            {
                if (order.Star != -1 || order.Item != MMSProtos.IntegratedComponentId
                    || lastSupply.TryGetValue(player, out long tick) && order.Sent - tick < Interval / 2)
                { Finish(player, order.Id); return; }
                lastSupply[player] = order.Sent;
                priorityUntil = order.Sent + Interval;
                offers.Add(player, order);
                waiting.Enqueue(player);
                return;
            }
            if ((order.Kind != Kind.Withdraw && order.Kind != Kind.Deposit) || !MmsSync.AssemblyExists(order.Star)
                || !productStorage[order.Star].ContainsKey(order.Item) || LDB.items.Select(order.Item) == null
                || order.Count > LDB.items.Select(order.Item).StackSize || !IsOutput(order.Star, order.Item))
            { Finish(player, order.Id); return; }
            offers.Add(player, order);
            Reserve(player, order);
        }

        private static bool IsOutput(int star, int item)
        {
            if (item == MMSProtos.IntegratedComponentId) return true;
            for (int i = 1; i < slotCount; i++)
                if (recipeIds[star][i] > 0 && products[star][i].Count > 0 && products[star][i][0] == item) return true;
            return false;
        }

        // 在原有优先输送到机甲的位置取货，避免交换站在下一次低频请求前拿空库存。
        internal static void SupplyFrom(int star)
        {
            if (waiting.Count == 0 || !MoreMegaStructure.isRemoteReceiveingGear) return;
            int item = MMSProtos.IntegratedComponentId;
            while (waiting.Count != 0 && productStorage[star][item] > 0)
            {
                ushort player = waiting.Dequeue();
                if (!offers.TryGetValue(player, out var order) || order.Star >= 0) continue;
                order.Star = star;
                Reserve(player, order);
            }
        }

        internal static int StockLimit(int star, int item, int maximum)
        {
            foreach (var order in offers.Values)
                if (order.Star == star && order.Item == item) maximum -= order.Count;
            return Math.Max(0, maximum);
        }

        private static void Reserve(ushort player, Order order)
        {
            int star = order.Star, item = order.Item;
            order.Warehouse = productStorage[star];
            int stock = order.Warehouse[item];
            if (order.Kind == Kind.Deposit)
            {
                int room = 10000 - stock;
                foreach (var other in offers.Values)
                    if (other != order && other.Star == star && other.Item == item) room -= other.Count;
                order.Count = Math.Min(order.Count, room);
            }
            else
            {
                order.Count = Math.Min(order.Count, stock);
                productStorageInc[star].TryGetValue(item, out int inc);
                inc = Math.Min(Math.Max(inc, 0), stock * 10);
                order.Inc = stock <= 0 ? 0 : (int)((long)inc * order.Count / stock);
                productStorage[star][item] -= order.Count;
                productStorageInc[star][item] = inc - order.Inc;
            }
            if (order.Count <= 0) { Finish(player, order.Id); return; }
            // 主机发出凭证后才接受回执。重发沿用同一凭证，库存只在此处预扣一次。
            order.Ticket = BitConverter.ToInt64(Guid.NewGuid().ToByteArray(), 0);
            if (player == 0) Apply(order.Id, order.Ticket, item, order.Count, order.Inc);
            else if (!Deliver(player, order)) Settle(player, order.Id, order.Ticket, 0, 0);
        }

        private static bool Deliver(ushort player, Order order) => MmsSync.Send(Grant, w =>
        {
            w.Write(order.Id); w.Write(order.Ticket); w.Write(order.Item); w.Write(order.Count); w.Write(order.Inc);
        }, player);

        private static void Receive(BinaryReader r) => Apply(r.ReadInt64(), r.ReadInt64(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32());

        private static void Apply(long id, long ticket, int item, int count, int inc)
        {
            if (local == null || local.Id != id || item != local.Item || count <= 0 || count > local.Count) return;
            if (!local.Applied)
            {
                local.Applied = true;
                local.Ticket = ticket;
                var package = GameMain.mainPlayer?.package;
                if (package != null && local.Kind == Kind.Deposit)
                    local.Actual = package.TakeItem(item, count, out local.Points);
                else if (package != null)
                {
                    int quantity = local.Kind == Kind.Supply ? Math.Min(count, Demand()) : count;
                    int points = (int)((long)inc * quantity / count);
                    local.Actual = package.AddItemStacked(item, quantity, points, out int remainder);
                    local.Points = points - remainder;
                }
                if (local.Kind != Kind.Deposit && local.Actual > 0 && !VFInput.inFullscreenGUI) UIItemup.Up(item, local.Actual);
            }
            if (Multiplayer.IsHost) Settle(0, id, ticket, local.Actual, local.Points);
            else Submit();
        }

        private static void Settle(ushort player, long id, long ticket, int actual, int points)
        {
            if (!offers.TryGetValue(player, out var order) || order.Id != id)
            {
                if (completed.TryGetValue(player, out var done) && id <= done.Id) Confirm(player, id);
                return;
            }
            if (order.Ticket != ticket || order.Star < 0 || (uint)actual > order.Count || (uint)points > actual * 10) return;
            bool deposit = order.Kind == Kind.Deposit;
            if (!deposit && (points > order.Inc || order.Inc - points > (order.Count - actual) * 10)) return;
            int star = order.Star, item = order.Item;
            // 拆除后同一颗星可以重建组装厂。旧交易只能写回原仓，存入失败则退给原玩家。
            bool sameWarehouse = MmsSync.AssemblyExists(star) && ReferenceEquals(order.Warehouse, productStorage[star]);
            if (sameWarehouse)
            {
                order.Warehouse[item] += deposit ? actual : order.Count - actual;
                productStorageInc[star].TryGetValue(item, out int inc);
                productStorageInc[star][item] = inc + (deposit ? points : order.Inc - points);
            }
            Finish(player, id, deposit && !sameWarehouse);
        }

        private static void Finish(ushort player, long id, bool refund = false)
        {
            offers.Remove(player);
            completed[player] = (id, refund);
            Confirm(player, id);
        }

        private static void Confirm(ushort player, long id)
        {
            bool refund = completed.TryGetValue(player, out var done) && done.Id == id && done.Refund;
            if (player == 0) Close(id, refund);
            else MmsSync.Send(Complete, w => { w.Write(id); w.Write(refund); }, player);
        }

        private static void Close(long id, bool refund)
        {
            if (local?.Id != id) return;
            var order = local;
            local = null;
            if (refund && order.Kind == Kind.Deposit && order.Actual > 0)
                GameMain.mainPlayer.TryAddItemToPackage(order.Item, order.Actual, order.Points, true);
        }
    }
}
