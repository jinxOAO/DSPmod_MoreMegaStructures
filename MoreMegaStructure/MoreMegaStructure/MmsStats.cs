using DSPCore;
using System.Collections.Generic;
using System.IO;

namespace MoreMegaStructure
{
    internal static class MmsStats
    {
        // 只缓存来源键。读档和统计池重建都可能替换实际统计对象。
        private static readonly Dictionary<int, string> sources = new Dictionary<int, string>();

        private static readonly Dictionary<int, List<int>> assemblyItems = new Dictionary<int, List<int>>();

        // 未开工的配方也需要出现在库存和参考速度中。只在配方变化或读档时重建。
        internal static void RefreshItems(int index)
        {
            if (!assemblyItems.TryGetValue(index, out var ids)) return;
            ids.Clear();
            ids.Add(MMSProtos.IntegratedComponentId);
            if (StarAssembly.productStorage.TryGetValue(index, out var stored))
                foreach (var pair in stored) if (pair.Value > 0 && !ids.Contains(pair.Key)) ids.Add(pair.Key);
            for (int slot = 1; slot < StarAssembly.slotCount; slot++)
            {
                if (StarAssembly.recipeIds[index][slot] <= 0) continue;
                foreach (int item in StarAssembly.items[index][slot]) if (!ids.Contains(item)) ids.Add(item);
                foreach (int item in StarAssembly.products[index][slot]) if (!ids.Contains(item)) ids.Add(item);
            }
        }

        internal static void Register(ModContext mod, EMegaType type, int index)
        {
            bool assembly = type == EMegaType.InterstellarAssembly;
            string key = MegaStructures.GetAssignedKey(index) + "." + index;
            var ids = assembly ? new List<int> { MMSProtos.IntegratedComponentId } : null;
            var source = new VirtualStatSourceDescriptor(key, mod.Guid, index, assembly ? "星际组装厂" : "科学枢纽")
            {
                ItemIds = ids,
                FacilityItemId = MMSProtos.Item(assembly ? 9493 : 9489),
                GetStorageCount = assembly ? id => StarAssembly.GetStorageCount(index, id) : null,
                GetReferenceSpeed = assembly ? id => StarAssembly.GetReferenceSpeed(index, id, false) : null,
                GetConsumeReferenceSpeed = assembly ? id => StarAssembly.GetReferenceSpeed(index, id, true) : null
            };
            mod.RegisterVirtualStatSource(source);
            sources.Add(index, key);
            if (assembly) assemblyItems.Add(index, ids);
        }

        internal static void Clear()
        {
            foreach (string key in sources.Values) VirtualStats.Unregister(key);
            sources.Clear();
            assemblyItems.Clear();
        }

        internal static void Unregister(int index)
        {
            if (!sources.TryGetValue(index, out string key)) return;
            VirtualStats.Unregister(key);
            sources.Remove(index);
            assemblyItems.Remove(index);
        }

        internal static bool TryGet(int index, out FactoryProductionStat stat)
        {
            stat = null;
            return sources.TryGetValue(index, out string key) && VirtualStats.TryGetFactoryStat(key, out stat);
        }

        internal static void ImportLegacy(BinaryReader reader)
        {
            // 旧版从统计池尾部倒序分配，每颗恒星都占一槽，包括没有巨构的恒星。
            if (reader.BaseStream.Position == reader.BaseStream.Length) return;
            if (reader.ReadInt32() != 0) throw new InvalidDataException("Unknown MMS statistics format");
            int count = reader.ReadInt32();
            if (count < 0) throw new InvalidDataException("Invalid MMS statistics count");
            for (int index = count - 1; index >= 0; index--)
            {
                bool active = TryGet(index, out var stat);
                if (!active)
                {
                    stat = new FactoryProductionStat();
                    stat.InitRegister();
                }
                stat.Import(reader.BaseStream, reader);
                if (!active) stat.Free();
            }
        }
    }
}
