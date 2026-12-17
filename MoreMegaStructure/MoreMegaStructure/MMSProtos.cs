using DSPCore;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoreMegaStructure
{
    internal static class MMSProtos
    {
        internal const string Assets = "Assets/MegaStructureTab/";
        internal const string CannonTech = "nicoll_dyson_beam";
        private static readonly Dictionary<int, ItemProto> items = new Dictionary<int, ItemProto>();
        private static readonly Dictionary<int, RecipeProto> recipes = new Dictionary<int, RecipeProto>();
        private static readonly Dictionary<int, string> keys = new Dictionary<int, string>
        {
            [9480] = "gravity_generator",
            [9481] = "constraint_ring",
            [9482] = "gravity_drill",
            [9483] = "tunneling_exciter",
            [9484] = "resonance_disc",
            [9485] = "photon_probe",
            [9486] = "quantum_computer",
            [9487] = "assembly_component",
            [9488] = "matter_rocket",
            [9489] = "science_rocket",
            [9490] = "warp_rocket",
            [9491] = "assembly_rocket",
            [9492] = "crystal_rocket",
            [9493] = "iron_receiver",
            [9494] = "copper_receiver",
            [9495] = "silicon_receiver",
            [9496] = "titanium_receiver",
            [9497] = "monopole_receiver",
            [9498] = "casimir_receiver",
            [9499] = "component_receiver",
            [9500] = "integrated_component",
            [9501] = "graphite_receiver",
            [9502] = "grating_receiver",
            [9503] = "force_generator",
            [9504] = "sim",
            [9505] = "electromagnetic_inhibitor",
            [9506] = "gluon_generator",
            [9507] = "interaction_overloader",
            [9508] = "guiding_frame",
            [9509] = "cannon_component",
            [9510] = "cannon_rocket",
            [9511] = "droplet",
            [9512] = "exchange_station",
        };

        // Unity 将包内地址转为小写。保留原始 IconPath 供其他模组识别，绑定时使用挂载表的精确路径。
        internal static string Icon(string name) => Assets + name.ToLowerInvariant();
        internal static bool IsReady => items.ContainsKey(9500);
        internal static int Item(int preferredId)
        {
            if (items.TryGetValue(preferredId, out var proto)) return proto.ID;
            return keys.TryGetValue(preferredId, out var key)
                && Protos.TryResolveItemId(MoreMegaStructure.GUID + ":" + key, out int id) ? id : 0;
        }
        internal static int IntegratedComponentId => Item(9500);
        internal static int ExchangeStationId => Item(9512);
        internal static int AssemblyRocketId => Item(9491);
        internal static int ScienceRocketId => Item(9489);
        internal static int QuantumComputerId => Item(9486);
        internal static bool IsRocket(int id) => id == Item(9488) || id == ScienceRocketId || id == Item(9490)
            || id == AssemblyRocketId || id == Item(9492) || id == Item(9510);
        internal static int ComponentRecipeId => recipes[550].ID;
        internal static int CannonTechId { get; private set; }

        internal static void Register(ModContext mod, TabSlot tab)
        {
            mod.Data(data => AddItems(data, tab.Value * 1000));
            mod.DataUpdates(data => AddRecipes(data, tab.Value * 1000));
            mod.DataFinalFixes(FinalizeBuildings);
        }

        private static IconToolNew.IconDesc TransparentIcon(Color face, Color side, float alpha) => new IconToolNew.IconDesc
        {
            faceColor = face, sideColor = side, faceEmission = Color.black, sideEmission = Color.black,
            iconEmission = new Color(0.2f, 0.2f, 0.2f), metallic = 0.8f, smoothness = 0.5f,
            solidAlpha = alpha, iconAlpha = 1f
        };

        private static void AddItems(ProtoPhaseContext data, int page)
        {
            items.Clear();
            ItemProtoBuilder Component(int id, string name, string icon, int cell, int stack, bool productive = true, bool product = false)
            {
                var builder = data.CreateItem(keys[id], preferredId: id).StackSize(stack)
                    .Type(product ? EItemType.Product : EItemType.Component).Productive(productive).Icon(Icon(icon));
                SetItem(builder.Proto, id, name, name + "描述", Assets + icon, page + cell);
                return builder;
            }

            Component(9480, "引力发生装置", "gravitygenerator", 101, 100).CargoColors(Color.white, new Color(0.2f, 0.9f, 0.3f));
            Component(9481, "位面约束环", "constrainring", 102, 100).CargoColors(Color.white, new Color(0.4f, 0.08f, 0.4f));
            Component(9482, "引力钻头", "gravitydrill2", 103, 50).CargoColors(Color.black, new Color(0.3f, 0.9f, 0.3f));
            Component(9483, "隧穿激发装置", "tunnelingexciter2", 104, 200).CargoColors(Color.white, new Color(0.2f, 0.1f, 0.0f));
            Component(9484, "谐振盘", "resonancedisc", 105, 200).CargoColors(Color.gray, new Color(0.4f, 0.4f, 0.8f));
            Component(9485, "光子探针", "photonprobeflipsmall", 106, 200).CargoIconDesc(TransparentIcon(Color.gray, new Color(0.6f, 0.6f, 0.9f), 0.1f));
            Component(9486, "量子计算机", "quantumcomputer3", 107, 200).CargoIconDesc(TransparentIcon(Color.white, new Color(0f, 0.7f, 1f), 0f));
            Component(9487, "星际组装厂组件", "iacomponent", 108, 200).CargoColors(Color.white, new Color(0.7f, 0.2f, 0.7f));
            Component(9488, "物质解压器运载火箭", "rocketMatter", 301, 20, false, true).CargoColors(new Color(1f, 0.9f, 0.9f), new Color(0.7f, 0.2f, 0.2f));
            Component(9489, "科学枢纽运载火箭", "rocketScience", 302, 20, false, true).CargoColors(new Color(1f, 1f, 0.9f), new Color(0.7f, 0.7f, 0.2f));
            Component(9490, "谐振发射器运载火箭", "rocketWarp", 303, 20, false, true).CargoColors(new Color(0.9f, 1f, 0.9f), new Color(0.2f, 0.7f, 0.2f));
            Component(9491, "星际组装厂运载火箭", "rocketAssembly", 304, 20, false, true).CargoColors(new Color(0.9f, 0.9f, 1f), new Color(0.1f, 0.5f, 0.7f));
            Component(9492, "晶体重构器运载火箭", "rocketCrystal", 305, 20, false, true).CargoColors(new Color(1f, 0.9f, 1f), new Color(0.7f, 0.2f, 0.7f));
            Component(9500, "多功能集成组件", "integratedcomponents", 109, 1000, false).CargoColors(Color.white, Color.white);
            Component(9503, "力场发生器", "forceGen", 201, 20).CargoColors(Color.white, new Color(0.2f, 0.7f, 0.7f));
            Component(9504, "复合态晶体", "compoCrystal", 202, 100, false).CargoColors(Color.white, new Color(0.2f, 0.7f, 0.7f));
            Component(9505, "电磁力抑制器", "elemaginhibitor2", 203, 50).CargoColors(Color.white, new Color(0.2f, 0.7f, 0.7f));
            Component(9506, "胶子发生器", "gluonGen", 204, 50).CargoColors(Color.white, new Color(0.2f, 0.7f, 0.7f));
            Component(9507, "强力过载装置", "strIntOverloader", 205, 20).CargoColors(Color.white, new Color(0.2f, 0.7f, 0.7f));
            Component(9508, "导流框架", "starcannonframe", 206, 20).CargoColors(Color.white, new Color(0.2f, 0.7f, 0.7f));
            Component(9509, "恒星炮组件", "starcannoncompo", 207, 20).CargoColors(Color.white, new Color(0.3f, 0.3f, 0.9f));
            Component(9510, "恒星炮运载火箭", "rocketStarcannon", 306, 20, false, true).CargoColors(Color.white, new Color(0.3f, 0.9f, 0.9f));
            Component(9511, "水滴gm", "drop1", 707, 10, false, true).CargoColors(Color.white, Color.white);
            items[9511].Description = "水滴描述gm";

            void Building(int id, int original, string name, string description, string icon, int grid)
            {
                string key = keys[id];
                var builder = data.CloneBuilding(key, original, preferredId: id);
                if (id == 9493) SetItem(builder.Proto, id, name, description, "ui/textures/sprites/starmap/planets-icon", grid);
                else SetItem(builder.Icon(Icon(icon)).Proto, id, name, description, Assets + icon, grid);
                builder.Proto.BuildIndex = id == 9512 ? 609 : 0;
                builder.Proto.HeatValue = 0;
                if (original == 2208)
                {
                    var (product, heat) = ReceiverProduct(id);
                    builder.ConfigurePrefab(prefab =>
                    {
                        prefab.powerProductId = product;
                        prefab.powerProductHeat = heat;
                    });
                }
                data.RegisterLegacyBuildingModel(key, key, data.FindItem(original).ModelIndex, "moddsv");
            }

            Building(9493, 2208, "星际组装厂生产机器图标专用", "", "Ciron", 9999);
            Building(9494, 2208, "铜金属重构装置", "接收重构装置描述", "Ccopper", 9999);
            Building(9495, 2208, "高纯硅重构装置", "接收重构装置描述", "Csilicon", 9999);
            Building(9496, 2208, "钛金属重构装置", "接收重构装置描述", "Ctitanium", 9999);
            Building(9497, 2208, "单极磁石重构装置", "接收重构装置描述", "Cmagore", 9999);
            Building(9501, 2208, "石墨提炼装置", "接收重构装置描述", "Ccoal", 9999);
            Building(9498, 2208, "晶体接收器", "晶体接收器描述", "Ccrystal", 9999);
            Building(9502, 2208, "光栅晶体接收器", "晶体接收器描述", "Cgrating", 9999);
            Building(9499, 2208, "组件集成装置", "组件集成装置描述", "Cic", 9999);
            Building(9512, 2104, "物资交换器", "物资交换器描述", "exchangeLS", page + 409);
            foreach (var pair in keys) data.RegisterLegacyId(ProtoKind.Item, pair.Value, pair.Key, "moddsv");

            var tech = data.CreateTech(CannonTech, hashNeeded: 36000, preferredId: 1918)
                .Position(65, -3).Hidden().PreTechImplicit(1522).PreItem(5201).Matrix(5201, 200)
                .Icon(Assets + "starcannontech").Build();
            tech.Name = "尼科尔戴森光束";
            tech.Desc = "尼科尔戴森光束描述";
            tech.Conclusion = "尼科尔戴森光束结论";
            tech.IconPath = Assets + "starcannontech";
            tech.IconTag = "tstarcannon";
            CannonTechId = tech.ID;
            data.RegisterLegacyId(ProtoKind.Tech, CannonTech, 1918, "moddsv");
        }

        private static (int, long) ReceiverProduct(int id) => id switch
        {
            9493 => (1101, 6000000), 9494 => (1104, 6000000), 9495 => (1105, 12000000),
            9496 => (1106, 12000000), 9497 => (1016, 6000000), 9501 => (1109, 12000000),
            9498 => (1126, 120000000), 9502 => (1014, 12000000),
            9499 => (Item(9500), MoreMegaStructure.multifunctionComponentHeat),
            _ => throw new ArgumentOutOfRangeException(nameof(id))
        };

        private static void SetItem(ItemProto item, int id, string name, string description, string path, int grid)
        {
            item.Name = name;
            item.Description = description;
            item.IconPath = path;
            item.IconTag = id == 9511 ? "droplet" : "i" + id;
            item.GridIndex = grid;
            items.Add(id, item);
        }

        private static void AddRecipes(ProtoPhaseContext data, int page)
        {
            recipes.Clear();
            RecipeProtoBuilder Create(int id, string key, int ticks, int tech, ERecipeType type = ERecipeType.Assemble)
            {
                var builder = data.CreateRecipe(key, type, ticks, preferredId: id).Handcraft();
                builder.Proto.IconTag = "r" + id;
                recipes.Add(id, builder.Proto);
                data.RegisterLegacyId(ProtoKind.Recipe, key, id, "moddsv");
                if (tech > 0) builder.UnlockByTech(tech);
                return builder;
            }

            RecipeProtoBuilder Craft(int id, int result, int ticks, int tech, int count = 1, ERecipeType type = ERecipeType.Assemble)
            {
                var item = items[result];
                var builder = Create(id, "craft_" + keys[result], ticks, tech, type).Output(item.ID, count);
                var recipe = builder.Proto;
                recipe.Name = item.Name;
                recipe.Description = item.Description;
                recipe.GridIndex = result == 9500 ? page + 199 : item.GridIndex;
                string path = Icon(result == 9493 ? "Ciron" : item.IconPath.Substring(Assets.Length));
                builder.Icon(path);
                recipe.IconPath = result == 9493 ? Assets + "Ciron" : item.IconPath;
                return builder;
            }

            Craft(530, 9480, 180, 1704).Input(1107, 1).Input(1127, 1);
            Craft(531, 9481, 180, 1141, 2).Input(1205, 2).Input(1304, 1);
            Craft(532, 9482, 180, 1704).Input(Item(9480), 1).Input(Item(9481), 1).Input(1209, 1);
            Craft(533, 9483, 360, 1703, 6).Input(1303, 1).Input(1014, 2);
            Craft(534, 9484, 240, 1303).Input(Item(9483), 3).Input(1113, 2).Input(1305, 1);
            Craft(535, 9485, 240, 1504).Input(1404, 2).Input(1208, 1);
            Craft(536, 9486, 720, 1303).Input(1305, 3).Input(1402, 2).Input(Item(9483), 1);
            Craft(537, 9487, 480, 1303).Input(1125, 3).Input(2305, 3).Input(1143, 1);
            Craft(538, 9488, 480, 1522).Input(Item(9482), 2).Input(Item(9484), 1).Input(1802, 2);
            Craft(539, 9489, 480, 1522).Input(Item(9481), 3).Input(Item(9486), 1).Input(1802, 2).Productive(false);
            Craft(540, 9490, 480, 1522).Input(Item(9480), 1).Input(Item(9484), 4).Input(1802, 2);
            Craft(541, 9491, 480, 1522).Input(Item(9487), 2).Input(1802, 2);
            Craft(542, 9492, 480, 1522).Input(Item(9485), 1).Input(1802, 2).Input(1305, 2);
            Craft(550, 9500, 60, 1203).Input(Item(9500), 1);
            Craft(565, 9503, 240, CannonTechId).Input(Item(9480), 1).Input(Item(9484), 2);

            // 战斗模组可在数据阶段前提供共享配方的解锁科技。
            int battleTech = BattleService.SharedTechId ?? CannonTechId;
            Craft(566, 9504, 600, battleTech, 1, ERecipeType.Particle).Input(5203, 1).Input(1126, 1).Input(1124, 1).Input(1118, 1).Input(1120, 1).Handcraft(false);
            Craft(567, 9505, 360, battleTech).Input(1305, 1).Input(1205, 2);
            Craft(568, 9506, 360, battleTech).Input(Item(9483), 1).Input(1402, 1).Input(1122, 2).Handcraft(false);
            Craft(569, 9507, 1200, battleTech).Input(Item(9506), 2).Input(Item(9486), 2).Handcraft(false);
            Craft(570, 9508, 180, CannonTechId).Input(1125, 3).Input(Item(9481), 2).Input(Item(9503), 3);
            Craft(571, 9509, 480, CannonTechId).Input(1209, 3).Input(Item(9508), 2);
            Craft(572, 9510, 360, CannonTechId).Input(Item(9509), 2).Input(1802, 2).Input(1305, 2);
            Craft(573, 9511, 3600, battleTech).Input(Item(9505), 20).Input(Item(9507), 20).Input(Item(9504), 100).Handcraft(false);
            Craft(575, 9512, 480, 1504).Input(2104, 1).Input(2208, 1);
            foreach (var (id, result) in new[] { (543, 9493), (544, 9494), (545, 9495), (546, 9496), (547, 9497), (563, 9501) })
                Craft(id, result, 480, 0).Input(1103, 20).Input(1404, 10).Input(1303, 5).Input(Item(9481), 2);
            Craft(548, 9498, 480, 0).Input(1107, 10).Input(1404, 10).Input(1303, 5).Input(1206, 5);
            Craft(564, 9502, 480, 0).Input(1107, 10).Input(1404, 10).Input(1303, 5).Input(1206, 5);
            Craft(549, 9499, 480, 0).Input(1125, 10).Input(1404, 10).Input(1303, 5).Input(1206, 5);

            RecipeProtoBuilder Quick(int id, string key, string name, string icon, int cell, int amount, int tech)
            {
                var builder = Create(id, "quick_" + key, 6, tech)
                    .Input(Item(9500), amount).Icon(Icon(icon));
                builder.Proto.Name = name;
                builder.Proto.Description = "快速组装描述";
                builder.Proto.GridIndex = page + cell;
                builder.Proto.IconPath = Assets + icon;
                return builder;
            }

            var original = data.FindRecipe(47);
            int baseTech = original.preTech?.ID ?? Array.Find(LDB.techs.dataArray,
                tech => tech.UnlockRecipes != null && Array.IndexOf(tech.UnlockRecipes, original.ID) >= 0)?.ID ?? 0;
            Quick(551, "belt", "传送带 快速组装", "Rbelt", 501, 1, baseTech).Output(2003, 60);
            Quick(552, "sorter", "分拣器 快速组装", "Rsorter", 502, 1, baseTech).Output(2013, 10);
            Quick(553, "power", "配电站 快速组装", "Rpower", 503, 1, baseTech).Output(2212, 5);
            Quick(554, "assembly", "制造台 快速组装", "Rassembly", 504, 1, baseTech).Output(2305, 1);
            Quick(555, "smelter", "位面熔炉 快速组装", "Rsmelter", 505, 1, baseTech).Output(2315, 1);
            Quick(556, "chemical2", "化工厂 快速组装", "Rchemical2", 506, 2, 1305).Output(2317, 1);
            Quick(557, "refinery", "精炼厂 快速组装", "Rrefinery", 507, 2, baseTech).Output(2307, 1).Output(2308, 4);
            Quick(558, "collider", "对撞机 快速组装", "Rcollider", 508, 2, baseTech).Output(2310, 1);
            Quick(559, "lab", "研究站 快速组装", "Rlab", 509, 1, baseTech).Output(2901, 2);
            Quick(560, "reactor", "人造恒星 快速组装", "Rreactor", 510, 5, 1144).Output(2210, 1);
            Quick(561, "logistic", "行星内物流 快速组装", "Rlogistic", 511, 3, 1604).Output(2103, 1).Output(5001, 30);
            Quick(562, "stellalogistic", "星际物流 快速组装", "Rstellalogistic", 512, 5, 1605).Output(2104, 1).Output(5002, 10);
            Quick(352, "sorter4", "集装分拣器 快速组装", "Rsorter4", 601, 1, 1607).Output(2014, 4);
            Quick(353, "assembly4", "制造台4 快速组装", "Rassembly4", 602, 2, 1902).Output(2318, 1);
            Quick(354, "smelter3", "熔炉3 快速组装", "Rsmelter3", 603, 2, 1903).Output(2319, 1);
            Quick(355, "lab2", "实验室2 快速组装", "Rlab2", 604, 1, 1901).Output(2902, 1);
            Quick(356, "mining2", "大矿机 快速组装", "Rmining2", 605, 2, 1304).Output(2316, 1);
            Quick(357, "pump", "抽水泵 快速组装", "Rpump", 606, 1, 1120).Output(2306, 5);
        }

        private static void FinalizeBuildings(ProtoPhaseContext data)
        {
            BuildBar.BindQuickBar(6, 1, 9, Item(9512));
            if (MoreMegaStructure.StarCannonOnly.Value)
                for (int id = 538; id <= 542; id++) recipes[id].GridIndex = 9999;

            var chain = new[] { 2208, Item(9493), Item(9494), Item(9495), Item(9496), Item(9497), Item(9501), Item(9498), Item(9502) };
            for (int i = 1; i < chain.Length; i++)
            {
                var receiver = data.FindItem(chain[i]);
                receiver.Grade = i + 1;
                receiver.Upgrades = chain;
            }
        }
    }
}
