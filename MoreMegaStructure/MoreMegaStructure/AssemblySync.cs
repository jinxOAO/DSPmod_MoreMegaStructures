using DSPCore;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static MoreMegaStructure.StarAssembly;
using Todo = MoreMegaStructure.UIStarAssemblyTodoList;

namespace MoreMegaStructure
{
    internal enum AssemblyEdit : byte { Recipe, Speed, Double, Halve, Build, Spray, Specialize }

    internal static class AssemblySync
    {
        private const string State = MmsSync.Prefix + "assembly";
        private const string Command = MmsSync.Prefix + "edit";
        private const string Memo = MmsSync.Prefix + "todo";
        private const string Statistics = MmsSync.Prefix + "stats";

        private sealed class Settings
        {
            internal int Revision, Preference, EnergyPerUnit;
            internal long Energy;
            internal long WarehouseId = Multiplayer.IsHost ? BitConverter.ToInt64(Guid.NewGuid().ToByteArray(), 0) | 1 : 0;
            internal bool Build = true, Spray = true;
            internal readonly SnapshotPublisher Publisher;

            internal Settings(int star)
            {
                Publisher = new SnapshotPublisher(w => WriteStar(w, star), write => MmsSync.Send(State, write));
            }
        }

        private static readonly Dictionary<int, Settings> settings = new Dictionary<int, Settings>();
        private static readonly Dictionary<int, int> todoRevisions = new Dictionary<int, int>();
        private static readonly Dictionary<(int Star, int Item), long> totals = new Dictionary<(int, int), long>();
        private static Text build, spray, preference, hint;
        private static bool lastPriority;
        private static readonly List<Button> controls = new List<Button>();

        internal static void Register(ModContext mod)
        {
            mod.Text("MMS.Build", "自建", "Build");
            mod.Text("MMS.Spray", "自动喷涂", "Spray");
            mod.Text("MMS.Spec", "特化", "Specialize");
            mod.Text("MMS.Auto", "自动", "Auto");
            mod.Text("MMS.Storage", "点击库存取一组，按住 Shift 点击存一组", "Click stock to take a stack. Shift-click to deposit.");
            mod.Text("MMS.Conflict", "设置已变更，请核对后重试。", "Settings changed. Check the current values and retry.");
            MmsSync.Packet(mod, State, r => ReadStar(r, joining: false));
            MmsSync.Packet(mod, MmsSync.Prefix + "priority", r => MoreMegaStructure.isRemoteReceiveingGear = r.ReadBoolean());
            MmsSync.Packet(mod, MmsSync.Prefix + "conflict", r => UIRealtimeTip.Popup("MMS.Conflict".Translate()));
            MmsSync.Packet(mod, Statistics, ReadStats);
            MmsSync.Packet(mod, Memo, r => SetTodo(r.ReadInt32(), r.ReadInt32(), ReadTodo(r)));
            MmsSync.Relay(mod, Command, 41, (r, player) => Apply(r.ReadInt32(), r.ReadInt64(), r.ReadInt32(), (AssemblyEdit)r.ReadByte(), r.ReadInt32(), r.ReadInt32(), player));
            MmsSync.Relay(mod, Memo, 328000, (r, player) => ApplyTodo(r.ReadInt32(), r.ReadInt32(), ReadTodo(r), player));
        }

        private static Settings For(int star)
        {
            if (!settings.TryGetValue(star, out var value)) settings.Add(star, value = new Settings(star));
            return value;
        }

        internal static long WarehouseId(int star) => For(star).WarehouseId;
        internal static bool BuildEnabled(int star) => For(star).Build;
        internal static bool SprayEnabled(int star) => For(star).Spray;
        internal static int Preference(int star) => For(star).Preference;
        internal static long Energy(DysonSphere sphere) => Multiplayer.IsClient && settings.TryGetValue(sphere.starData.index, out var options)
            ? options.Energy : sphere.energyGenCurrentTick - sphere.energyReqCurrentTick;
        internal static double Speed(DysonSphere sphere)
        {
            if (Multiplayer.IsClient && settings.TryGetValue(sphere.starData.index, out var options) && options.EnergyPerUnit > 0)
                return (double)options.Energy / options.EnergyPerUnit;
            return (double)Energy(sphere) / tickEnergyForFullSpeed;
        }

        internal static int TodoRevision(int star) => todoRevisions.TryGetValue(star, out int revision) ? revision : 0;

        internal static void ResetStar(int star)
        {
            settings.Remove(star);
            lock (totals)
                foreach (var key in totals.Keys.Where(k => k.Star == star).ToArray()) totals.Remove(key);
        }

        internal static void Reset()
        {
            settings.Clear();
            lastPriority = false;
            if (hint != null) hint.gameObject.SetActive(false);
            todoRevisions.Clear();
            lock (totals) totals.Clear();
            foreach (var button in controls) if (button != null) button.gameObject.SetActive(false);
        }

        internal static void RefreshControls(int star)
        {
            if (build == null)
            {
                controls.Clear();
                Text Add(int x, AssemblyEdit action)
                {
                    var button = UnityEngine.Object.Instantiate(doubleAllBtnText.transform.parent.GetComponent<Button>(), GigaFactoryUIObj.transform);
                    button.transform.localPosition = new Vector3(x, -150, 0);
                    button.onClick = new Button.ButtonClickedEvent();
                    button.onClick.AddListener(() =>
                    {
                        if (MoreMegaStructure.curStar == null) return;
                        var current = For(MoreMegaStructure.curStar.index);
                        int value = action == AssemblyEdit.Specialize ? (current.Preference + 1) % 6
                            : (action == AssemblyEdit.Build ? current.Build : current.Spray) ? 0 : 1;
                        Edit(action, 0, value);
                    });
                    controls.Add(button);
                    return button.transform.Find("Text").GetComponent<Text>();
                }
                build = Add(560, AssemblyEdit.Build);
                spray = Add(720, AssemblyEdit.Spray);
                preference = Add(880, AssemblyEdit.Specialize);
                hint = UnityEngine.Object.Instantiate(doubleAllBtnText, GigaFactoryUIObj.transform);
                hint.rectTransform.anchorMin = hint.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                hint.rectTransform.sizeDelta = new Vector2(320, 42);
                hint.transform.localPosition = new Vector3(1120, -150, 0);
                hint.fontSize = 13;
                hint.raycastTarget = false;
                for (int i = 0; i < storageTxts.Count; i++)
                {
                    int slot = i;
                    var text = storageTxts[i];
                    var area = new GameObject("MMS.Transfer", typeof(RectTransform), typeof(Image), typeof(Button));
                    var rect = area.GetComponent<RectTransform>();
                    rect.SetParent(text.transform, false);
                    rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
                    rect.sizeDelta = new Vector2(110, 38);
                    rect.anchoredPosition = Vector2.zero;
                    var button = area.GetComponent<Button>();
                    var image = area.GetComponent<Image>();
                    image.color = Color.clear;
                    button.targetGraphic = image;
                    button.onClick.AddListener(() => AssemblyTransfer.Click(slot, Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)));
                    controls.Add(button);
                }
            }
            foreach (var button in controls) if (!button.gameObject.activeSelf) button.gameObject.SetActive(true);
            if (!hint.gameObject.activeSelf) hint.gameObject.SetActive(true);
            hint.text = "MMS.Storage".Translate();
            var options = For(star);
            build.text = "MMS.Build".Translate() + (options.Build ? " ✓" : " –");
            spray.text = "MMS.Spray".Translate() + (options.Spray ? " ✓" : " –");
            preference.text = "MMS.Spec".Translate() + " " + (options.Preference == 0 ? "MMS.Auto".Translate() : $"星际组装厂特化名称{options.Preference}".Translate());
        }

        internal static void Edit(AssemblyEdit action, int slot, int value)
        {
            int star = MoreMegaStructure.curStar?.index ?? -1;
            if (!MmsSync.AssemblyExists(star)) return;
            var options = For(star);
            if (Multiplayer.IsHost) Apply(star, options.WarehouseId, options.Revision, action, slot, value, 0);
            else MmsSync.Request(Command, w =>
            {
                w.Write(star); w.Write(options.WarehouseId); w.Write(options.Revision);
                w.Write((byte)action); w.Write(slot); w.Write(value);
            });
        }

        private static void Apply(int star, long warehouseId, int revision, AssemblyEdit action, int slot, int value, ushort player)
        {
            if (!MmsSync.AssemblyExists(star)) return;
            var sphere = GameMain.data.dysonSpheres[star];
            if (sphere == null) return;
            var options = For(star);
            if (warehouseId != options.WarehouseId || revision != options.Revision)
            {
                if (player != 0)
                {
                    MmsSync.Send(State, w => WriteStar(w, star), player);
                    MmsSync.Send(MmsSync.Prefix + "conflict", _ => { }, player);
                }
                return;
            }
            int max = CalcMaxSlotIndex(sphere);
            var recipes = recipeIds[star];
            var speeds = productSpeedRequest[star];
            switch (action)
            {
                case AssemblyEdit.Recipe:
                    if (slot < 1 || slot > max || value < 0 || recipes[slot] == value) return;
                    if (value != 0)
                    {
                        var recipe = LDB.recipes.Select(value);
                        if (!HasProducts(recipe) || value == MMSProtos.ComponentRecipeId || !GameMain.history.RecipeUnlocked(value)) return;
                        int duplicate = recipes.IndexOf(value);
                        if (duplicate >= 0 && duplicate <= max) return;
                        if (duplicate > max) ClearSlot(duplicate);
                    }
                    ClearSlot(slot);
                    recipes[slot] = value;
                    if (value != 0 && !LDB.recipes.Select(value).productive) incProgress[star][slot] = -1;
                    CalcInGameDataByStarIndex(star);
                    break;
                case AssemblyEdit.Speed:
                    if (slot < 1 || slot > max || recipes[slot] <= 0 || value < 0 || value > 999999999) return;
                    speeds[slot] = value;
                    break;
                case AssemblyEdit.Double:
                    if (speeds.Any(n => n >= 499999999)) return;
                    for (int i = 1; i < slotCount; i++) if (recipes[i] > 0) speeds[i] *= 2;
                    break;
                case AssemblyEdit.Halve:
                    for (int i = 1; i < slotCount; i++) speeds[i] /= 2;
                    break;
                case AssemblyEdit.Build when (uint)value <= 1: options.Build = value == 1; break;
                case AssemblyEdit.Spray when (uint)value <= 1: options.Spray = value == 1; break;
                case AssemblyEdit.Specialize when (uint)value <= 5: options.Preference = value; break;
                default: return;
            }
            // 指定的特化仍须满足配方要求并走完原有进度。
            CheckSpecializeState(sphere);
            CalculateWeights(star);
            options.Revision++;
            if (MoreMegaStructure.curStar?.index == star) RefreshUI();
            Publish(star);

            void ClearSlot(int i)
            {
                recipes[i] = speeds[i] = recipeIncs[star][i] = 0;
                weights[star][i] = progress[star][i] = incProgress[star][i] = recipeAssemblerFactor[star][i] = 0;
            }
        }

        private static void WriteStar(BinaryWriter w, int star)
        {
            var options = For(star);
            w.Write(star);
            w.Write(options.WarehouseId);
            w.Write(options.Revision);
            w.Write(options.Build);
            w.Write(options.Spray);
            w.Write(options.Preference);
            w.Write(Energy(GameMain.data.dysonSpheres[star]));
            w.Write(tickEnergyForFullSpeed);
            w.Write(specProgress[star]);
            w.Write(curSpecType[star]);
            w.Write(inProgressSpecType[star]);
            w.Write(satisfiedSpecType[star]);
            for (int i = 0; i < slotCount; i++)
            {
                int recipe = recipeIds[star][i];
                w.Write(recipe);
                if (i != 0 && recipe == 0) continue;
                w.Write(productSpeedRequest[star][i]);
                w.Write(recipeAssemblerFactor[star][i]);
                w.Write(weights[star][i]);
                w.Write(progress[star][i]);
                w.Write(incProgress[star][i]);
                w.Write(recipeIncs[star][i]);
                w.Write(specBuffLevel[star][i]);
            }
            var stock = productStorage[star];
            var points = productStorageInc[star];
            w.Write(stock.Count);
            foreach (var item in stock)
            {
                w.Write(item.Key);
                w.Write(item.Value);
                w.Write(points.TryGetValue(item.Key, out int inc) ? inc : 0);
            }
        }

        private static void ReadStar(BinaryReader r, bool joining)
        {
            int star = r.ReadInt32();
            // 初始快照先按恒星下标建表。首帧恢复巨构分配后，增量只接受仍在运行的组装厂。
            if ((uint)star >= recipeIds.Count || !joining && !MmsSync.AssemblyExists(star)) return;
            var options = For(star);
            long warehouseId = r.ReadInt64();
            int revision = r.ReadInt32();
            bool rebuild = warehouseId != options.WarehouseId || revision != options.Revision || !products.ContainsKey(star);
            options.WarehouseId = warehouseId;
            options.Revision = revision;
            options.Build = r.ReadBoolean();
            options.Spray = r.ReadBoolean();
            options.Preference = r.ReadInt32();
            options.Energy = r.ReadInt64();
            options.EnergyPerUnit = r.ReadInt32();
            specProgress[star] = r.ReadInt32();
            curSpecType[star] = r.ReadInt32();
            inProgressSpecType[star] = r.ReadInt32();
            satisfiedSpecType[star] = r.ReadInt32();
            var buffs = new List<int>(slotCount);
            for (int i = 0; i < slotCount; i++)
            {
                int recipe = r.ReadInt32();
                rebuild |= recipeIds[star][i] != recipe;
                recipeIds[star][i] = recipe;
                bool present = i == 0 || recipe != 0;
                productSpeedRequest[star][i] = present ? r.ReadInt32() : 0;
                recipeAssemblerFactor[star][i] = present ? r.ReadDouble() : 0;
                weights[star][i] = present ? r.ReadDouble() : 0;
                progress[star][i] = present ? r.ReadDouble() : 0;
                incProgress[star][i] = present ? r.ReadDouble() : 0;
                recipeIncs[star][i] = present ? r.ReadInt32() : 0;
                buffs.Add(present ? r.ReadInt32() : 0);
            }
            var stock = new Dictionary<int, int>();
            var points = new Dictionary<int, int>();
            int count = r.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                int id = r.ReadInt32();
                stock[id] = r.ReadInt32();
                points[id] = r.ReadInt32();
            }
            productStorage[star] = stock;
            productStorageInc[star] = points;
            if (rebuild) CalcInGameDataByStarIndex(star);
            else MmsStats.RefreshItems(star);
            specBuffLevel[star] = buffs;
            if (rebuild && MoreMegaStructure.curStar?.index == star) RefreshUI();
        }

        private static void Publish(int star) => For(star).Publisher.Publish();

        // 正数物品 ID 表示产出，负数表示消耗，0 表示科研哈希。只回放统计，不写科技进度。
        internal static void Record(int star, int item, long amount)
        {
            if (amount == 0 || !MmsSync.HasWorld) return;
            lock (totals)
            {
                totals.TryGetValue((star, item), out long previous);
                totals[(star, item)] = previous + amount;
            }
        }

        internal static void Broadcast()
        {
            bool priority = MoreMegaStructure.isRemoteReceiveingGear;
            if (lastPriority != priority && MmsSync.Send(MmsSync.Prefix + "priority", w => w.Write(priority))) lastPriority = priority;
            var assemblyStars = MegaStructures.GetStarsWith(MoreMegaStructure.AssemblyKey);
            for (int i = 0; i < assemblyStars.Count; i++) Publish(assemblyStars[i]);
            lock (totals)
            {
                if (totals.Count == 0) return;
                if (MmsSync.Send(Statistics, w =>
                {
                    w.Write(totals.Count);
                    foreach (var pair in totals)
                    {
                        w.Write(pair.Key.Star);
                        w.Write(pair.Key.Item);
                        w.Write(pair.Value);
                    }
                })) totals.Clear();
            }
        }

        private static void ReadStats(BinaryReader r)
        {
            int count = r.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                int star = r.ReadInt32(), item = r.ReadInt32();
                Record(star, item, r.ReadInt64());
            }
        }

        // 网络回调可能早于 ProductionStatistics.PrepareTick。等游戏进入本帧模拟再写入寄存器。
        internal static void FlushStats()
        {
            lock (totals)
            {
                foreach (var pair in totals)
                {
                    if (!MmsStats.TryGet(pair.Key.Star, out var stat)) continue;
                    int item = pair.Key.Item;
                    if (item == 0) stat.hashRegister += pair.Value;
                    else if (item > 0 && item < stat.productRegister.Length) stat.productRegister[item] += (int)pair.Value;
                    else if (item < 0 && item > -stat.consumeRegister.Length) stat.consumeRegister[-item] += (int)pair.Value;
                }
                totals.Clear();
            }
        }

        internal static void WriteJoin(BinaryWriter w)
        {
            w.Write(MoreMegaStructure.isRemoteReceiveingGear);
            var stars = MegaStructures.GetStarsWith(MoreMegaStructure.AssemblyKey);
            w.Write(stars.Count);
            for (int i = 0; i < stars.Count; i++)
            {
                int star = stars[i];
                byte[] data = Multiplayer.Write(writer => WriteStar(writer, star));
                w.Write(data.Length);
                w.Write(data);
            }
            var keys = Todo.todos.Keys.Union(todoRevisions.Keys).ToArray();
            w.Write(keys.Length);
            foreach (int star in keys) WriteTodo(w, star, TodoRevision(star), Todo.todos.TryGetValue(star, out var entry) ? entry : default);
        }

        internal static void ReadJoin(BinaryReader r, bool joining)
        {
            if (recipeIds.Count != GameMain.galaxy.starCount) IntoOtherSave();
            MoreMegaStructure.isRemoteReceiveingGear = r.ReadBoolean();
            int count = r.ReadInt32();
            for (int i = 0; i < count; i++) Multiplayer.Read(r.ReadBytes(r.ReadInt32()), star => ReadStar(star, joining));
            Todo.todos.Clear();
            todoRevisions.Clear();
            count = r.ReadInt32();
            for (int i = 0; i < count; i++) SetTodo(r.ReadInt32(), r.ReadInt32(), ReadTodo(r));
        }

        internal static void EditTodo(int star, Todo.TodoEntry entry, int revision)
        {
            if (!MmsSync.AssemblyExists(star)) return;
            if (Multiplayer.IsHost) ApplyTodo(star, revision, entry, 0);
            else MmsSync.Request(Memo, w => WriteTodo(w, star, revision, entry));
        }

        private static void ApplyTodo(int star, int revision, Todo.TodoEntry entry, ushort player)
        {
            if (!MmsSync.AssemblyExists(star)) return;
            if (TodoRevision(star) != revision)
            {
                if (player == 0)
                {
                    Todo.RefreshRemote(star);
                    UIRealtimeTip.Popup("MMS.Conflict".Translate());
                }
                else
                {
                    MmsSync.Send(Memo, w => WriteTodo(w, star, TodoRevision(star), Todo.todos.TryGetValue(star, out var current) ? current : default), player);
                    MmsSync.Send(MmsSync.Prefix + "conflict", _ => { }, player);
                }
                return;
            }
            SetTodo(star, ++revision, entry);
            MmsSync.Send(Memo, w => WriteTodo(w, star, revision, entry));
        }

        private static void SetTodo(int star, int revision, Todo.TodoEntry entry)
        {
            todoRevisions[star] = revision;
            if (string.IsNullOrEmpty(entry.content)) Todo.todos.Remove(star);
            else Todo.todos[star] = entry;
            Todo.RefreshRemote(star);
        }

        private static void WriteTodo(BinaryWriter w, int star, int revision, Todo.TodoEntry entry)
        {
            w.Write(star);
            w.Write(revision);
            w.Write(entry.content ?? string.Empty);
            int count = Math.Min(entry.content?.Length ?? 0, entry.colors?.Length ?? 0);
            w.Write(count);
            for (int i = 0; i < count; i++) w.Write(entry.colors[i]);
        }

        private static Todo.TodoEntry ReadTodo(BinaryReader r)
        {
            string text = r.ReadString();
            int count = r.ReadInt32();
            if (text.Length > 65536 || (uint)count > text.Length) throw new InvalidDataException("Invalid memo length");
            short[] colors = count == 0 ? null : new short[count];
            for (int i = 0; i < count; i++)
            {
                short color = r.ReadInt16();
                colors[i] = color < 0 || color >= 64 ? (short)-1 : color;
            }
            return new Todo.TodoEntry { content = text, colors = colors };
        }
    }
}
