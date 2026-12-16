using DSPCore;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using static MoreMegaStructure.StarAssembly;

namespace MoreMegaStructure
{
    // 主机按凭证结算，客户端只授权本次交易。重发请求或回执都不能再次扣包或发货。
    internal static class AssemblyTransfer
    {
        private const string Request = MmsSync.Prefix + "transfer";
        private const string Grant = MmsSync.Prefix + "grant";
        private const string Authorize = MmsSync.Prefix + "authorize";
        private const string Complete = MmsSync.Prefix + "complete";
        private const int Interval = 120, Capacity = 10000, MaxInc = 10;
        private static readonly long Second = Stopwatch.Frequency;
        private enum Kind : byte { Withdraw, Deposit, Supply }
        private enum Phase { Offered, Taking, Giving }

        private sealed class Order
        {
            internal long Id, WarehouseId, Ticket, Deadline, RetryAt;
            internal Kind Kind;
            internal Phase Phase;
            internal int Star, Item, Count, Added;
            internal string DeliveryKey;
            internal bool Unknown;
            internal Dictionary<int, int> Warehouse;
        }

        private static readonly Dictionary<ushort, Order> offers = new Dictionary<ushort, Order>();
        private static readonly Dictionary<ushort, Order> completed = new Dictionary<ushort, Order>();
        // 空值表示上次补给已转待领或结果未知，离房前暂停自动申请，避免按同一缺口反复扣仓。
        private static readonly Dictionary<ushort, long?> lastSupply = new Dictionary<ushort, long?>();
        private static readonly List<ushort> waiting = new List<ushort>();
        private static readonly List<ushort> expired = new List<ushort>();
        private static Order local, manual;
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
            MmsSync.Relay(mod, Authorize, 36, (r, player) => Settle(player, r.ReadInt64(), r.ReadInt64(), r.ReadInt32()));
            MmsSync.Packet(mod, Complete, r => Close(r.ReadInt64(), r.ReadInt64(), r.ReadInt32(), r.ReadBoolean()), ordered: false);
        }

        internal static void Reset()
        {
            if (local != null && local.Ticket != 0 && local.Count > 0) WarnUnknown(local);
            offers.Clear();
            completed.Clear();
            lastSupply.Clear();
            waiting.Clear();
            expired.Clear();
            local = manual = null;
            nextId = priorityUntil = 0;
        }

        internal static void PlayerLeft(ushort player)
        {
            // 在途发货和待领记录由 DSPCore 管理，离房只释放本模组的预留。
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
                if (pair.Value.Star == star && pair.Value.Phase == Phase.Offered) expired.Add(pair.Key);
            foreach (ushort player in expired) Finish(player, offers[player]);
        }

        private static void WarnUnknown(Order order) => Diagnostics.Warn(MoreMegaStructure.GUID, "assembly.transfer",
            $"交易结果未确认。订单 {order.Id}，{order.Kind}，恒星 {order.Star}，物品 {order.Item}，请求数量 {order.Count}。");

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
                {
                    if (!offers.TryGetValue(player, out var offer)) continue;
                    // DSPCore 通常在 10 秒内回调。异常中断时只释放预留，绝不重试背包写入。
                    bool unknown = offer.Phase != Phase.Offered;
                    if (unknown) WarnUnknown(offer);
                    Finish(player, offer, unknown: unknown);
                }
            }
            if (local == null || !Multiplayer.IsClient) return;
            if (now >= local.Deadline)
            {
                var order = local;
                local = null;
                if (order.Ticket != 0 && order.Count > 0)
                {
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

        private static int Fits(int item, int count) => count > 0 && Multiplayer.TryGetPlayerInventory(0, out var snapshot)
            ? Math.Min(count, snapshot.EstimateFreeSpace(item)) : 0;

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
            try
            {
                MmsSync.Request(Authorize, w =>
                {
                    w.Write(order.Id); w.Write(order.Ticket); w.Write(order.Count);
                });
            }
            catch (Exception ex)
            {
                Diagnostics.Warn(MoreMegaStructure.GUID, Authorize, $"订单 {order.Id} 发送授权时出错。{ex}");
            }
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
                if (previous.Phase != Phase.Offered) return;
                if (Stopwatch.GetTimestamp() >= previous.Deadline) Finish(player, previous);
                else if (order.Id == previous.Id && previous.Ticket != 0) Deliver(player, previous);
                return;
            }
            if (order.Count <= 0 || order.Count > Capacity || order.Item <= 0 || order.Item >= StorageComponent.itemStackCount.Length)
            { Finish(player, order); return; }
            if (order.Kind == Kind.Supply)
            {
                if (order.Star != -1 || order.Item != MMSProtos.IntegratedComponentId || order.WarehouseId != 0
                    || lastSupply.TryGetValue(player, out var tick) && (!tick.HasValue || GameMain.gameTick - tick.Value < Interval / 2))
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
                if (ticket == order.Ticket && Multiplayer.IsClient) Submit(order);
                return;
            }
            order.Ticket = ticket;
            order.Deadline = Stopwatch.GetTimestamp() + 35 * Second;
            // 回执只授权数量。断线或额度失效时，客户端尚未自行扣包。
            bool valid = order.Kind == Kind.Supply || MmsSync.AssemblyExists(order.Star)
                && order.WarehouseId == AssemblySync.WarehouseId(order.Star) && IsOutput(order.Star, item);
            if (!valid || GameMain.mainPlayer?.package == null) order.Count = 0;
            else if (order.Kind == Kind.Deposit) order.Count = Math.Min(count, GameMain.mainPlayer.package.GetItemCount(item));
            else order.Count = Fits(item, order.Kind == Kind.Supply ? Math.Min(count, Demand()) : count);
            if (Multiplayer.IsHost) Settle(0, id, ticket, order.Count);
            else Submit(order);
        }

        private static bool TryGetStock(Order order, out int stock, out int inc)
        {
            stock = inc = 0;
            int star = order.Star, item = order.Item;
            if (!MmsSync.AssemblyExists(star) || order.WarehouseId != AssemblySync.WarehouseId(star)
                || !productStorage.TryGetValue(star, out var warehouse) || !ReferenceEquals(order.Warehouse, warehouse)
                || !IsOutput(star, item) || !warehouse.TryGetValue(item, out stock) || stock < 0
                || !productStorageInc.TryGetValue(star, out var increments)) return false;
            increments.TryGetValue(item, out inc);
            return inc >= 0 && inc <= (long)stock * MaxInc;
        }

        private static void Settle(ushort player, long id, long ticket, int count)
        {
            if (completed.TryGetValue(player, out var done) && done.Id == id && done.Ticket == ticket)
            { Confirm(player, done); return; }
            if (!offers.TryGetValue(player, out var order) || order.Id != id || ticket == 0 || order.Ticket != ticket
                || order.Phase != Phase.Offered) return;
            if (Stopwatch.GetTimestamp() >= order.Deadline || count <= 0 || count > order.Count
                || !TryGetStock(order, out int stock, out int inc))
            { Finish(player, order); return; }
            if (player != 0)
            {
                // DSPCore 入队会去除首尾空白，重连按原名精确匹配。先确认身份能用于补发。
                if (!Multiplayer.TryGetPlayerInventory(player, out var snapshot) || !snapshot.IsConnected
                    || snapshot.PlayerId != player || string.IsNullOrWhiteSpace(snapshot.Username)
                    || snapshot.Username != snapshot.Username.Trim())
                { Finish(player, order); return; }
                order.DeliveryKey = snapshot.Username;
            }
            order.Count = count;
            if (order.Kind == Kind.Deposit)
            {
                if (stock > Capacity - count) { Finish(player, order); return; }
                order.Phase = Phase.Taking;
                order.Deadline = Stopwatch.GetTimestamp() + 15 * Second;
                if (player == 0) TakeLocal(order);
                else Multiplayer.RequestTakePlayerItem(player, order.Item, count, result => Taken(player, order, result));
                return;
            }
            if (stock == 0) { Finish(player, order); return; }
            count = Math.Min(count, stock);
            int points = (int)((long)inc * count / stock);
            order.Warehouse[order.Item] = stock - count;
            productStorageInc[order.Star][order.Item] = inc - points;
            Give(player, order, count, points);
        }

        private static void TakeLocal(Order order)
        {
            var package = GameMain.mainPlayer.package;
            int before = package.GetItemCount(order.Item, out int beforePoints);
            int count, points;
            try { count = package.TakeItem(order.Item, order.Count, out points); }
            catch (Exception ex)
            {
                // 背包变更通知可能在扣款后抛错，只退回可核实的差额。
                count = before - package.GetItemCount(order.Item, out int remainingPoints);
                points = beforePoints - remainingPoints;
                Diagnostics.Warn(MoreMegaStructure.GUID, "assembly.deposit", $"订单 {order.Id} 扣包异常，数量差 {count}，增产点数差 {points}。{ex}");
                if (count > 0 && count <= order.Count && (uint)points <= count * MaxInc) Give(0, order, count, points);
                else Finish(0, order, unknown: count != 0 || points != 0);
                return;
            }
            Deposit(0, order, count, points);
        }

        private static void Taken(ushort player, Order order, PlayerInventoryResult result)
        {
            if (!offers.TryGetValue(player, out var current) || current != order || order.Phase != Phase.Taking) return;
            int count = result.ActualCount;
            if ((result.Status == PlayerInventoryResultStatus.Succeeded && count == order.Count
                || result.Status == PlayerInventoryResultStatus.Partial && count > 0 && count < order.Count)
                && result.RemainingCount == order.Count - count
                && (uint)result.ActualInc <= count * MaxInc)
            {
                Deposit(player, order, count, result.ActualInc);
                return;
            }
            // 丢失扣包回执时无法推断是否已扣款，禁止再扣、入仓或猜测退款。
            bool unknown = result.Status != PlayerInventoryResultStatus.Rejected || count != 0 || result.ActualInc != 0;
            if (unknown) Diagnostics.Warn(MoreMegaStructure.GUID, Authorize, $"玩家 {player} 订单 {order.Id} 扣包未确认，物品 {order.Item}，请求数量 {order.Count}，{result.Status}。{result.Message}");
            Finish(player, order, unknown: unknown);
        }

        private static void Deposit(ushort player, Order order, int count, int points)
        {
            if (count <= 0) { Finish(player, order); return; }
            // 扣包期间可能拆仓、换配方或满仓。只退已经扣走的物品和增产点数。
            if (!TryGetStock(order, out int stock, out int inc) || stock > Capacity - count)
            { Give(player, order, count, points); return; }
            order.Warehouse[order.Item] = stock + count;
            productStorageInc[order.Star][order.Item] = inc + points;
            Finish(player, order);
        }

        private static void Give(ushort player, Order order, int count, int points)
        {
            // 先退出预留阶段。远端入包、离线待领和重连补发只交给 DSPCore。
            order.Phase = Phase.Giving;
            order.Deadline = Stopwatch.GetTimestamp() + 15 * Second;
            order.Warehouse = null;
            if (player == 0)
            {
                int added;
                try { added = GameMain.mainPlayer.TryAddItemToPackage(order.Item, count, points, true); }
                catch (Exception ex)
                {
                    Diagnostics.Warn(MoreMegaStructure.GUID, "assembly.transfer", $"订单 {order.Id} 入包异常，物品 {order.Item}，数量 {count}，增产点数 {points}。{ex}");
                    Finish(player, order, unknown: true);
                    return;
                }
                Finish(player, order, added);
                return;
            }
            Multiplayer.RequestGivePlayerItem(player, order.Item, count, points, result =>
            {
                if (!offers.TryGetValue(player, out var current) || current != order || order.Phase != Phase.Giving) return;
                if (result.Status == PlayerInventoryResultStatus.QueuedForReconnect)
                {
                    if (order.Kind == Kind.Supply) lastSupply[player] = null;
                    Finish(player, order);
                    return;
                }
                // 原版只返回主背包新增量，余量可能已进物流背包或掉落，不能再次发放。
                if ((result.Status == PlayerInventoryResultStatus.Succeeded || result.Status == PlayerInventoryResultStatus.Partial
                    || result.Status == PlayerInventoryResultStatus.Rejected) && (uint)result.ActualCount <= count)
                { Finish(player, order, result.ActualCount); return; }
                Diagnostics.Warn(MoreMegaStructure.GUID, Complete, $"玩家 {player} 订单 {order.Id} 发货未确认，物品 {order.Item}，数量 {count}，增产点数 {points}，{result.Status}。{result.Message}");
                Finish(player, order, unknown: true);
            }, reconnectDeliveryKey: order.DeliveryKey);
        }

        private static void Finish(ushort player, Order order, int added = 0, bool unknown = false)
        {
            if (unknown && player != 0 && order.Kind == Kind.Supply) lastSupply[player] = null;
            offers.Remove(player);
            waiting.Remove(player);
            order.Warehouse = null;
            order.Added = added;
            order.Unknown = unknown;
            completed[player] = order;
            Confirm(player, order);
        }

        private static void Confirm(ushort player, Order order)
        {
            if (player == 0) Close(order.Id, order.Ticket, order.Added, order.Unknown);
            else MmsSync.Send(Complete, w =>
            {
                w.Write(order.Id); w.Write(order.Ticket); w.Write(order.Added); w.Write(order.Unknown);
            }, player);
        }

        // 结单只关闭订单、显示提示，重发和迟到都不会再改动背包。
        private static void Close(long id, long ticket, int added, bool unknown)
        {
            var order = local;
            if (order == null || order.Id != id || order.Ticket != 0 && order.Ticket != ticket
                || (uint)added > order.Count || added > 0 && ticket == 0) return;
            local = null;
            if (unknown) UIRealtimeTip.Popup("MMS.TransferUnknown".Translate());
            else if (added > 0 && !VFInput.inFullscreenGUI) UIItemup.Up(order.Item, added);
        }
    }
}
