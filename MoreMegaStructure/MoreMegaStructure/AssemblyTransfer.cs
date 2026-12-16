using DSPCore;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using static MoreMegaStructure.StarAssembly;

namespace MoreMegaStructure
{
    // 主机独占仓库，玩家独占自己的背包。每人同时只有一单，重发沿用订单号和主机凭证。
    internal static class AssemblyTransfer
    {
        private const string Request = MmsSync.Prefix + "transfer";
        private const string Grant = MmsSync.Prefix + "grant";
        private const string Receipt = MmsSync.Prefix + "receipt";
        private const string Complete = MmsSync.Prefix + "complete";
        private const int Interval = 120, Capacity = 10000, MaxInc = 10;
        private static readonly long Second = Stopwatch.Frequency;
        private enum Kind : byte { Withdraw, Deposit, Supply }

        private sealed class Order
        {
            internal long Id, WarehouseId, Ticket, Deadline, RetryAt;
            internal Kind Kind;
            internal int Star, Item, Count, Actual, Points;
            internal bool Submitted;
            internal Dictionary<int, int> Warehouse;
        }

        private static readonly Dictionary<ushort, Order> offers = new Dictionary<ushort, Order>();
        private static readonly Dictionary<ushort, Order> completed = new Dictionary<ushort, Order>();
        private static readonly Dictionary<ushort, long> lastSupply = new Dictionary<ushort, long>();
        private static readonly List<ushort> waiting = new List<ushort>();
        private static readonly List<ushort> expired = new List<ushort>();
        private static Order local, manual, unresolved;
        private static long nextId, priorityUntil;

        internal static void Register(ModContext mod)
        {
            mod.Text("MMS.TransferTimeout", "组装厂交易超时，未提交。", "Assembly transfer timed out before submission.");
            mod.Text("MMS.TransferUnknown", "组装厂交易结果未确认，请与主机核对库存。", "Transfer unconfirmed. Check stock with the host.");
            MmsSync.Relay(mod, Request, 45, (r, player) => Accept(player, new Order
            {
                Id = r.ReadInt64(), Kind = (Kind)r.ReadByte(), Star = r.ReadInt32(), Item = r.ReadInt32(),
                Count = r.ReadInt32(), WarehouseId = r.ReadInt64()
            }));
            MmsSync.Packet(mod, Grant, r => Prepare(r.ReadInt64(), r.ReadInt64(), r.ReadInt32(), r.ReadInt32()));
            MmsSync.Relay(mod, Receipt, 40, (r, player) => Settle(player, r.ReadInt64(), r.ReadInt64(), r.ReadInt32(), r.ReadInt32()));
            MmsSync.Packet(mod, Complete, r => Close(r.ReadInt64(), r.ReadInt64(), r.ReadInt32(), r.ReadInt32()), ordered: false);
        }

        internal static void Reset()
        {
            if (local?.Submitted == true && local.Actual > 0) WarnUnknown(local);
            offers.Clear();
            completed.Clear();
            lastSupply.Clear();
            waiting.Clear();
            expired.Clear();
            local = manual = unresolved = null;
            nextId = priorityUntil = 0;
        }

        internal static void PlayerLeft(ushort player)
        {
            // 未提交的额度没有动过库存。已提交的结果可能已入包，离线不反向记账。
            offers.Remove(player);
            waiting.Remove(player);
            completed.Remove(player);
            lastSupply.Remove(player);
        }

        internal static void RemoveWarehouse(int star)
        {
            if (manual?.Star == star) manual = null;
            if (!Multiplayer.IsHost || offers.Count == 0) return;
            expired.Clear();
            foreach (var pair in offers)
                if (pair.Value.Star == star) expired.Add(pair.Key);
            foreach (ushort player in expired) Finish(player, offers[player]);
        }

        private static void WarnUnknown(Order order) => Diagnostics.Warn(MoreMegaStructure.GUID, "assembly.transfer",
            $"交易结果未确认，未自动补发。订单 {order.Id}，{order.Kind}，恒星 {order.Star}，物品 {order.Item}，数量 {order.Actual}，增产点数 {order.Points}。");

        // 单调时钟独立于游戏倍速和暂停。重发只改变下一次发送时间，不延长额度或等待期限。
        internal static void Update()
        {
            long now = Stopwatch.GetTimestamp();
            if (Multiplayer.IsHost && offers.Count > 0)
            {
                expired.Clear();
                foreach (var pair in offers)
                    if (now >= pair.Value.Deadline) expired.Add(pair.Key);
                foreach (ushort player in expired)
                    if (offers.TryGetValue(player, out var offer)) Finish(player, offer);
            }
            if (local == null || !Multiplayer.IsClient) return;
            if (now >= local.Deadline)
            {
                var order = local;
                local = null;
                if (order.Submitted && order.Actual > 0)
                {
                    // 可能已在主机结单。仅允许匹配的迟到结单再处理一次，禁止猜测退款。
                    unresolved = order;
                    WarnUnknown(order);
                    UIRealtimeTip.Popup("MMS.TransferUnknown".Translate());
                }
                else if (order.Kind != Kind.Supply) UIRealtimeTip.Popup("MMS.TransferTimeout".Translate());
            }
            else if (now >= local.RetryAt) Submit(local);
        }

        private static int Demand()
        {
            int limit = MoreMegaStructure.maxAutoReceiveGear;
            var package = GameMain.mainPlayer?.package;
            if (package == null || limit <= 0) return 0;
            return limit >= 3000 ? Capacity : Math.Max(0, limit - package.GetItemCount(MMSProtos.IntegratedComponentId));
        }

        private static int Fits(int item, int count)
        {
            var package = GameMain.mainPlayer?.package;
            if (package == null) return 0;
            int space = 0;
            for (int i = 0; i < package.size && space < count; i++)
            {
                var grid = package.grids[i];
                if (grid.itemId == item) space += Math.Max(0, grid.stackSize - grid.count);
                else if (grid.itemId == 0 && grid.filter == 0) space += StorageComponent.itemStackCount[item];
            }
            return Math.Min(count, space);
        }

        internal static void Tick(long time)
        {
            if (local == null && manual != null)
            {
                var next = manual;
                manual = null;
                if (MmsSync.AssemblyExists(next.Star) && next.WarehouseId == AssemblySync.WarehouseId(next.Star)) Begin(next);
            }
            if (time % Interval == 0 && local == null && MegaStructures.GetStarsWith(MoreMegaStructure.AssemblyKey).Count > 0)
            {
                int item = MMSProtos.IntegratedComponentId;
                int demand = Fits(item, Demand());
                if (demand > 0) Begin(new Order { Kind = Kind.Supply, Star = -1, Item = item, Count = demand });
            }
            if (Multiplayer.IsHost) MoreMegaStructure.isRemoteReceiveingGear = waiting.Count > 0 || time < priorityUntil;
        }

        internal static void Click(int slot, bool deposit)
        {
            int star = MoreMegaStructure.curStar?.index ?? -1;
            if (!Multiplayer.IsMultiplayerActive || manual != null || !MmsSync.AssemblyExists(star) || (uint)slot >= slotCount) return;
            if (slot != 0 && (recipeIds[star][slot] == 0 || products[star][slot].Count == 0)) return;
            int item = slot == 0 ? MMSProtos.IntegratedComponentId : products[star][slot][0];
            int count = LDB.items.Select(item).StackSize;
            count = deposit ? Math.Min(count, GameMain.mainPlayer.package.GetItemCount(item)) : Fits(item, count);
            if (count <= 0) return;
            var order = new Order { Kind = deposit ? Kind.Deposit : Kind.Withdraw, Star = star, Item = item,
                Count = count, WarehouseId = AssemblySync.WarehouseId(star) };
            if (local == null) Begin(order);
            else manual = order;
        }

        private static void Begin(Order order)
        {
            if (nextId == 0) nextId = (long)BitConverter.ToUInt32(Guid.NewGuid().ToByteArray(), 0) << 30;
            order.Id = ++nextId;
            order.Deadline = Stopwatch.GetTimestamp() + 15 * Second;
            local = order;
            if (Multiplayer.IsClient) Submit(order);
            else Accept(0, new Order { Id = order.Id, Star = order.Star, Item = order.Item, Kind = order.Kind,
                Count = order.Count, WarehouseId = order.WarehouseId });
        }

        private static void Submit(Order order)
        {
            order.RetryAt = Stopwatch.GetTimestamp() + 2 * Second;
            if (order.Ticket == 0)
            {
                MmsSync.Request(Request, w =>
                {
                    w.Write(order.Id); w.Write((byte)order.Kind); w.Write(order.Star); w.Write(order.Item);
                    w.Write(order.Count); w.Write(order.WarehouseId);
                });
                return;
            }
            bool previous = order.Submitted;
            order.Submitted = true;
            bool sent;
            try
            {
                sent = MmsSync.Request(Receipt, w =>
                {
                    w.Write(order.Id); w.Write(order.Ticket); w.Write(order.Actual); w.Write(order.Points);
                });
            }
            catch (Exception ex)
            {
                // 传输抛错时无法确定对端是否收到，保留原凭证重试。
                Diagnostics.Warn(MoreMegaStructure.GUID, Receipt, $"订单 {order.Id} 发送回执时出错。{ex}");
                return;
            }
            // 仅首次回执明确未发出时可以直接退款。
            if (!sent && !previous) Close(order.Id, order.Ticket, 0, 0);
        }

        private static void Accept(ushort player, Order order)
        {
            if (order.Id <= 0) return;
            if (completed.TryGetValue(player, out var done) && order.Id <= done.Id)
            {
                if (order.Id == done.Id) Confirm(player, done);
                return;
            }
            if (offers.TryGetValue(player, out var previous))
            {
                if (Stopwatch.GetTimestamp() >= previous.Deadline) Finish(player, previous);
                else if (order.Id == previous.Id && previous.Ticket != 0) Deliver(player, previous);
                return;
            }
            if (order.Count <= 0 || order.Count > Capacity || order.Item <= 0 || order.Item >= StorageComponent.itemStackCount.Length)
            { Finish(player, order); return; }
            if (order.Kind == Kind.Supply)
            {
                if (order.Star != -1 || order.Item != MMSProtos.IntegratedComponentId || order.WarehouseId != 0
                    || lastSupply.TryGetValue(player, out long tick) && GameMain.gameTick - tick < Interval / 2)
                { Finish(player, order); return; }
                lastSupply[player] = GameMain.gameTick;
                priorityUntil = GameMain.gameTick + Interval;
                order.Deadline = Stopwatch.GetTimestamp() + Second;
                offers.Add(player, order);
                waiting.Add(player);
                return;
            }
            if ((order.Kind != Kind.Withdraw && order.Kind != Kind.Deposit) || !MmsSync.AssemblyExists(order.Star)
                || order.WarehouseId != AssemblySync.WarehouseId(order.Star) || !IsOutput(order.Star, order.Item)
                || LDB.items.Select(order.Item) == null || order.Count > LDB.items.Select(order.Item).StackSize)
            { Finish(player, order); return; }
            Reserve(player, order);
        }

        private static bool IsOutput(int star, int item)
        {
            if (item == MMSProtos.IntegratedComponentId) return true;
            for (int i = 1; i < slotCount; i++)
                if (recipeIds[star][i] > 0 && products[star][i].Count > 0 && products[star][i][0] == item) return true;
            return false;
        }

        internal static void SupplyFrom(int star)
        {
            if (waiting.Count == 0 || !MoreMegaStructure.isRemoteReceiveingGear) return;
            int item = MMSProtos.IntegratedComponentId;
            while (waiting.Count > 0 && Available(star, item, productStorage[star][item]) > 0)
            {
                ushort player = waiting[0];
                waiting.RemoveAt(0);
                var order = offers[player];
                if (Stopwatch.GetTimestamp() >= order.Deadline) { Finish(player, order); continue; }
                order.Star = star;
                order.WarehouseId = AssemblySync.WarehouseId(star);
                Reserve(player, order);
            }
        }

        // 存入只占容量，取货只占可发数量。预留期间仓内实物及增产点数仍随仓保存。
        internal static int StockLimit(int star, int item, int maximum)
        {
            foreach (var order in offers.Values)
                if (order.Kind == Kind.Deposit && order.Star == star && order.Item == item
                    && ReferenceEquals(order.Warehouse, productStorage[star])) maximum -= order.Count;
            return Math.Max(0, maximum);
        }

        internal static int Available(int star, int item, int stock)
        {
            foreach (var order in offers.Values)
                if (order.Kind != Kind.Deposit && order.Star == star && order.Item == item
                    && ReferenceEquals(order.Warehouse, productStorage[star])) stock -= order.Count;
            return Math.Max(0, stock);
        }

        private static void Reserve(ushort player, Order order)
        {
            int star = order.Star, item = order.Item;
            if (!productStorage.TryGetValue(star, out var warehouse) || !warehouse.TryGetValue(item, out int stock) || stock < 0)
            { Finish(player, order); return; }
            int limit = order.Kind == Kind.Deposit ? StockLimit(star, item, Capacity) - stock : Available(star, item, stock);
            if (limit <= 0) { Finish(player, order); return; }
            order.Count = Math.Min(order.Count, limit);
            order.Warehouse = warehouse;
            order.Deadline = Stopwatch.GetTimestamp() + 10 * Second;
            order.Ticket = BitConverter.ToInt64(Guid.NewGuid().ToByteArray(), 0) | 1;
            offers[player] = order;
            if (player == 0) Prepare(order.Id, order.Ticket, item, order.Count);
            else if (!Deliver(player, order)) Finish(player, order);
        }

        private static bool Deliver(ushort player, Order order) => MmsSync.Send(Grant, w =>
        {
            w.Write(order.Id); w.Write(order.Ticket); w.Write(order.Item); w.Write(order.Count);
        }, player);

        private static void Prepare(long id, long ticket, int item, int count)
        {
            var order = local;
            if (order == null || order.Id != id || ticket == 0 || item != order.Item || count <= 0 || count > order.Count
                || Stopwatch.GetTimestamp() >= order.Deadline) return;
            if (order.Ticket != 0)
            {
                if (ticket == order.Ticket && order.Submitted) Submit(order);
                return;
            }
            order.Ticket = ticket;
            order.Deadline = Stopwatch.GetTimestamp() + 25 * Second;
            // 额度只允许扣包一次。取货回执只报告能接收的数量，结单之前不入包。
            var package = GameMain.mainPlayer?.package;
            bool valid = order.Kind == Kind.Supply || MmsSync.AssemblyExists(order.Star)
                && order.WarehouseId == AssemblySync.WarehouseId(order.Star) && IsOutput(order.Star, item);
            if (valid && package != null && order.Kind == Kind.Deposit)
            {
                int before = package.GetItemCount(item, out int beforePoints);
                try { order.Actual = package.TakeItem(item, count, out order.Points); }
                catch (Exception ex)
                {
                    // 背包变更通知可能在扣款后抛错。按可核实的差额退回，未知结果留给玩家核对。
                    int removed = before - package.GetItemCount(item, out int remainingPoints);
                    int points = beforePoints - remainingPoints;
                    Diagnostics.Warn(MoreMegaStructure.GUID, "assembly.deposit", $"订单 {id} 扣包异常，数量差 {removed}，增产点数差 {points}。{ex}");
                    if ((uint)removed <= count && (uint)points <= removed * MaxInc)
                    {
                        order.Actual = removed;
                        order.Points = points;
                    }
                    else UIRealtimeTip.Popup("MMS.TransferUnknown".Translate());
                    Close(id, ticket, 0, 0);
                    return;
                }
            }
            else if (valid && package != null)
                order.Actual = Fits(item, order.Kind == Kind.Supply ? Math.Min(count, Demand()) : count);
            if (Multiplayer.IsHost) Settle(0, id, ticket, order.Actual, order.Points);
            else Submit(order);
        }

        private static void Settle(ushort player, long id, long ticket, int actual, int points)
        {
            if (completed.TryGetValue(player, out var done) && done.Id == id && done.Ticket == ticket)
            { Confirm(player, done); return; }
            if (!offers.TryGetValue(player, out var order) || order.Id != id || ticket == 0 || order.Ticket != ticket) return;
            int star = order.Star, item = order.Item;
            bool deposit = order.Kind == Kind.Deposit;
            // 重建后的同星仓库有新代号。结单时还要核对原字典、当前配方、库存和容量。
            if (Stopwatch.GetTimestamp() >= order.Deadline || actual <= 0 || actual > order.Count
                || (uint)points > actual * MaxInc || !deposit && points != 0 || !MmsSync.AssemblyExists(star)
                || order.WarehouseId != AssemblySync.WarehouseId(star) || !ReferenceEquals(order.Warehouse, productStorage[star])
                || !IsOutput(star, item) || !order.Warehouse.TryGetValue(item, out int stock) || stock < 0
                || deposit && stock > Capacity - actual)
            { Finish(player, order); return; }
            var increments = productStorageInc[star];
            increments.TryGetValue(item, out int inc);
            if (inc < 0 || inc > (long)stock * MaxInc) { Finish(player, order); return; }
            if (!deposit)
            {
                if (stock == 0) { Finish(player, order); return; }
                actual = Math.Min(actual, stock);
                points = (int)((long)inc * actual / stock);
            }
            order.Warehouse[item] = deposit ? stock + actual : stock - actual;
            increments[item] = deposit ? inc + points : inc - points;
            Finish(player, order, actual, points);
        }

        private static void Finish(ushort player, Order order, int actual = 0, int points = 0)
        {
            offers.Remove(player);
            waiting.Remove(player);
            order.Warehouse = null;
            order.Actual = actual;
            order.Points = points;
            // 先记结果再发送。结单丢失时只重发该结果，永远不再改仓。
            completed[player] = order;
            Confirm(player, order);
        }

        private static void Confirm(ushort player, Order order)
        {
            if (player == 0) Close(order.Id, order.Ticket, order.Actual, order.Points);
            else MmsSync.Send(Complete, w =>
            {
                w.Write(order.Id); w.Write(order.Ticket); w.Write(order.Actual); w.Write(order.Points);
            }, player);
        }

        private static void Close(long id, long ticket, int actual, int points)
        {
            var order = local?.Id == id ? local : unresolved;
            if (order == null || order.Id != id || order.Ticket != 0 && order.Ticket != ticket
                || (uint)actual > order.Actual || (uint)points > actual * MaxInc) return;
            bool deposit = order.Kind == Kind.Deposit;
            if (actual > 0 && (ticket == 0 || deposit && (actual != order.Actual || points != order.Points))) return;
            if (order == local) local = null;
            else unresolved = null;
            if (deposit)
            {
                if (actual != 0) return;
                actual = order.Actual;
                points = order.Points;
            }
            if (actual <= 0) return;
            // 消费结单后再调用背包 API。等待期间背包被填满时由游戏转入物流背包或掉落。
            try
            {
                int added = GameMain.mainPlayer.TryAddItemToPackage(order.Item, actual, points, true);
                if (added > 0 && !VFInput.inFullscreenGUI) UIItemup.Up(order.Item, added);
            }
            catch (Exception ex)
            {
                Diagnostics.Warn(MoreMegaStructure.GUID, "assembly.transfer", $"订单 {id} 入包异常，物品 {order.Item}，数量 {actual}，增产点数 {points}。{ex}");
                UIRealtimeTip.Popup("MMS.TransferUnknown".Translate());
            }
        }
    }
}
