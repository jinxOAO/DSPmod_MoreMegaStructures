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
            AddTranslations(mod);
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

        private static void AddTranslations(ModContext mod)
        {
            mod.Text("恒星炮功能文本", "选中其他恒星系或黑雾巢穴，按 R 开火。", "Select another star system or hive and press R to fire.");
            mod.Text("恒星炮设计说明文本", "各壳层北极会对准目标。建议第一层均匀布置不超过 36 个节点。随着建造阶段提升，伤害、目标数和充能速度会提高。建成后在星图中选中其他恒星系或黑雾巢穴，按 R 开火。", "All layers point their north poles at the target. For a symmetrical beam, place up to 36 nodes evenly on the first layer. Construction stages increase damage, target capacity and recharge speed. Select a different star system or hive on the star map and press R to fire.");
            mod.Text("星际组装厂生产机器图标专用", "星际组装厂", "Interstellar Assembly");
            mod.Text("阶段", "阶段", "Stage");
            mod.Text("巨构建筑", "巨构建筑", "Megastructure");
            mod.Text("规划巨构建筑类型", "规划巨构建筑类型", "Plan Megastructure");
            mod.Text("自由组件", "自由组件", "Floating components ");
            mod.Text("工作效率", "工作效率", "Capacity");
            mod.Text("自由组件数量", "自由组件数量", "Floating components in total");
            mod.Text("自由组件云", "自由组件云", "Components Swarm");
            mod.Text("组件云蓝图", "组件云蓝图", "Swarm Blueprint");
            mod.Text("锚定结构", "锚定结构", "Anchored Structure");
            mod.Text("结构层级", "结构层级", "Structure Layers");
            mod.Text("锚定结构蓝图", "锚定结构蓝图", "Anchored Structure Blueprint");
            mod.Text("恒星功效系数", "恒星功效系数", "Star Efficiency");
            mod.Text("最大工作效率", "最大工作效率", "Capacity");
            mod.Text("巨构建筑蓝图", "巨构建筑蓝图", "Structure Blueprint");
            mod.Text("自由组件寿命分布", "自由组件寿命分布", "Life Distribution of Floating Components");
            mod.Text("自由组件状态统计", "自由组件状态统计", "Floating Components Status Statistics");
            mod.Text("自由组件工作效率", "自由组件工作效率", "Generation of Floating Components");
            mod.Text("锚定结构工作效率", "锚定结构工作效率", "Generation of Anchored Structure");
            mod.Text("研究效率", "研究效率", "Research Capacity");
            mod.Text("折跃场加速", "折跃场加速", "Warp Acceleration");
            mod.Text("规划", "规划", "Plan ");
            mod.Text("戴森球jinx", "戴森球", "Dyson Sphere");
            mod.Text("物质解压器", "物质解压器", "Matter Decompressor");
            mod.Text("科学枢纽", "科学枢纽", "Science Nexus");
            mod.Text("折跃场广播阵列", "折跃场广播阵列", "Warp Field Broadcast Array");
            mod.Text("星际组装厂", "星际组装厂", "Interstellar Assembly");
            mod.Text("晶体重构器", "晶体重构器", "Crystal Reconstructor");
            mod.Text("警告先拆除", "你必须先拆除所有锚定结构（节点）再规划不同的巨构建筑。", "You have to remove all anchor structures (nodes) before planning different megastructures.");
            mod.Text("警告仅黑洞", "物质解压器只能在黑洞上建造。", "Matter decompressors can only be built on black holes.");
            mod.Text("警告仅中子星白矮星", "晶体重构器只能在中子星或白矮星上建造。", "Crystal reconstructors can only be built on neutron stars or white drawf.");
            mod.Text("当前", "当前", "Currently");
            mod.Text("警告未知错误", "设置异常失败，请像mod作者反馈该问题。", "The setting fails abnormally, please report this problem.");
            mod.Text("MegaStructures", "巨构", "Megastructures");
            mod.Text("物质合成", "物质合成", "Substance Generation");
            mod.Text("原矿模式", "原矿输出", "Ore Generation");
            mod.Text("原矿模式提示", "在原矿输出模式下，产物将直接重构为原矿。", "In Ore Generation mode, the receiver will receive product delivered by the megastructure and directly convert it into the raw ore.");
            mod.Text("恒星炮", "恒星炮", "Star cannon");
            mod.Text("警告最多一个恒星炮", "恒星炮最多建造一个，请检查星系:", "You can only build one Star cannon, please check:");
            mod.Text("引力发生装置", "引力发生装置", "Gravity generator");
            mod.Text("引力发生装置描述", "引导临界光子轰击奇异物质即可激发引力波。恒星附近能够获取大量的临界光子，从而能够使引力发生装置高效地运行。", "Gravitational waves can be excited by directing critical photons to hit strange matter. A large number of critical photons can be obtained near the star, allowing the gravitational generator to operate efficiently.");
            mod.Text("位面约束环", "位面约束环", "Plane constraint ring");
            mod.Text("位面约束环描述", "位面约束环能够协同引力透镜引导并操纵引力，也是构建科学枢纽所需的恒星级粒子加速器的必要组件。", "Plane constraint ring can guide and manipulate gravity with graviton lens, and it is also an essential component of the stellar-scale particle accelerators which are needed to build science nexus.");
            mod.Text("引力钻头", "引力钻头", "Graviton drill");
            mod.Text("引力钻头描述", "借助黑洞本身的引力，引力钻头能够将物质从黑洞中取出，这还包括吸积盘中大量的单极磁石。借助谐振盘，黑洞原质将能够被解压并在星系内输送。", "The graviton drill can pull matter out of the black hole using the gravity of the black hole itself, which also includes the unipolar magnets in the accretion disk. With the help of the resonant disc, the matter from the black hole will be able to be decompressed and transported within the galaxy.");
            mod.Text("隧穿激发装置", "隧穿激发装置", "Tunneling exciter");
            mod.Text("隧穿激发装置描述", "隧穿激发装置可以完美地掌控量子隧穿效应，常被用来强化量子芯片的处理能力和纠错能力。通过量子隧穿效应还能够轻易突破弯曲空间的能量势垒，使得在任意远的空间打开裂口成为可能。", "Tunneling exciters can perfectly control the quantum tunneling effect, and are often used to enhance the processing and error correction capabilities of quantum chips. The quantum tunneling effect can also easily break through the energy barrier of the curved space, making it possible to open the warp crack in any space far away.");
            mod.Text("谐振盘", "谐振盘", "Resonant disc");
            mod.Text("谐振盘描述", "谐振盘仅通过恒星级别的能量就可以产生跨越恒星系的空间波动能量束。如果将谐振盘组成阵列，理论上可以形成覆盖全宇宙的折跃能量场。", "The resonant disc can generate interstellar-scale space-wave energy beams from only stellar-scale energy. If the resonant discs are formed into an array, a warp field covering the entire universe can theoretically be formed.");
            mod.Text("光子探针", "光子探针", "Photon probe");
            mod.Text("光子探针描述", "将临界光子变频后发射并引导晶体重构，发射的光子还能被回收。", "The critical photons are frequency-converted and emitted, thereby guiding the crystal reconstruction. The photons can also be recovered.");
            mod.Text("量子计算机", "量子计算机", "Quantum computer");
            mod.Text("量子计算机描述", "只要供给足够的能量，量子计算机的运算时钟能够无限逼近普朗克时间。通过量子比特协同，其潜在的单线程运算速率还能突破物理极限，并可以无限提升。现在，限制其计算速度的将只有能量输入水平。", "As long as enough energy is supplied, the computing clock of a quantum computer can approach Planck time indefinitely. Through the cooperation of qubits, its potential single-threaded operation rate can also break through the physical limit and can be infinitely improved. Now, it will only be the level of energy input that will limit its computational speed.");
            mod.Text("星际组装厂组件", "星际组装厂组件", "Interstellar assembly component");
            mod.Text("星际组装厂组件描述", "使用微型火箭将组件运载到恒星附近并构建星际组装厂的节点和框架。", "Use a small carrier rocket to the planned Interstellar assembly to form the nodes and frames of Interstellar assembly.");
            mod.Text("物质解压器运载火箭", "物质解压器运载火箭", "Matter decompressor carrier rocket");
            mod.Text("物质解压器运载火箭描述", "物质解压器相关组件的运载工具。", "The delivery vehicle for the components of the Matter decompressor.");
            mod.Text("科学枢纽运载火箭", "科学枢纽运载火箭", "Science nexus carrier rocket");
            mod.Text("科学枢纽运载火箭描述", "科学枢纽相关组件的运载工具。", "The delivery vehicle for the components of the Science nexus.");
            mod.Text("谐振发射器运载火箭", "谐振发射器运载火箭", "Resonant generator carrier rocket");
            mod.Text("谐振发射器运载火箭描述", "大量谐振发射器将组成阵列并向全星系广播折跃能量场。", "A large number of resonant generators will form an array and broadcast the warp energy field to the entire galaxy.");
            mod.Text("星际组装厂运载火箭", "星际组装厂运载火箭", "Interstellar assembly carrier rocket");
            mod.Text("星际组装厂运载火箭描述", "星际组装厂组件的运载工具。", "The delivery vehicle of Interstellar assembly components.");
            mod.Text("晶体重构器运载火箭", "晶体重构器运载火箭", "Crystal reconstructor carrier rocket");
            mod.Text("晶体重构器运载火箭描述", "晶体重构器相关组件的运载工具。", "The delivery vehicle for the components of the Crystal reconstructor.");
            mod.Text("铁金属重构装置", "铁金属重构装置", "Iron reconstruct receiver");
            mod.Text("铜金属重构装置", "铜金属重构装置", "Copper reconstruct receiver");
            mod.Text("高纯硅重构装置", "高纯硅重构装置", "Silicon reconstruct receiver");
            mod.Text("钛金属重构装置", "钛金属重构装置", "Titanium reconstruct receiver");
            mod.Text("单极磁石重构装置", "单极磁石重构装置", "Unipolar magnet receiver");
            mod.Text("接收重构装置描述", "从黑洞中解压出的亚稳态物质被接收后经过处理，重构为可直接使用的稳定材料。", "The metastable matter decompressed from the black hole is received, processed, and reconstructed into stable material that can be used directly.");
            mod.Text("晶体接收器", "晶体接收器", "Crystal receiver");
            mod.Text("晶体接收器描述", "从晶体重构器中合成的卡西米尔晶体前导微晶流将在此经过自发β衰变并形成完美的卡西米尔晶体。接收器也可以转而富集该过程的副产物——光栅石。", "The Casimir crystal precursor crystallite flow synthesized from the Crystal reconstructor will undergo spontaneous β decay here and form perfect casimir crystals. The receivers can also in turn enrich for optical grating crystals, the by-product of the process.");
            mod.Text("组件集成装置", "组件集成装置", "Component integration station");
            mod.Text("组件集成装置描述", "将星际组装厂的高集成配件进行预解压，形成可被快速组装的多功能集成组件。", "Pre-decompress the high-integration parts from the Interstellar assembly, to form multi-functional integrated components that can be quickly assembled.");
            mod.Text("多功能集成组件", "多功能集成组件", "Multi-functional integrated components");
            mod.Text("多功能集成组件描述", "超高集成度使其可以迅速地组装成多种生产建筑和物流组件，却仅占用极小的空间。", "The high level of integration makes it possible to quickly assemble a variety of production building and logistics components, while occupying very little space.");
            mod.Text("光栅晶体接收器", "光栅晶体接收器", "Optical crystal receiver");
            mod.Text("石墨提炼装置", "石墨提炼装置", "Graphite extraction receiver");
            mod.Text("传送带 快速组装", "传送带 快速组装", "Conveyor belt - quick assembly");
            mod.Text("分拣器 快速组装", "分拣器 快速组装", "Sorter - quick assembly");
            mod.Text("配电站 快速组装", "配电站 快速组装", "Substation - quick assembly");
            mod.Text("制造台 快速组装", "制造台 快速组装", "Assembling machine - quick assembly");
            mod.Text("位面熔炉 快速组装", "位面熔炉 快速组装", "Plane smelter - quick assembly");
            mod.Text("化工厂 快速组装", "化工厂 快速组装", "Chemical plant - quick assembly");
            mod.Text("精炼厂 快速组装", "精炼厂 快速组装", "Refinery - quick assembly");
            mod.Text("对撞机 快速组装", "对撞机 快速组装", "Collider - quick assembly");
            mod.Text("研究站 快速组装", "研究站 快速组装", "Lab - quick assembly");
            mod.Text("人造恒星 快速组装", "人造恒星 快速组装", "Artificial star - quick assembly");
            mod.Text("行星内物流 快速组装", "行星内物流 快速组装", "Planetary logistics - quick assembly");
            mod.Text("星际物流 快速组装", "星际物流 快速组装", "Interstellar logistics - quick assembly");
            mod.Text("快速组装描述", "使用多功能集成组件快速递组装成目标物品。", "Quickly assemble target items using multi-functional integrated components.");
            mod.Text("光子生成", "物质合成", "Substance Generation");
            mod.Text("光子生成描述", "在物质合成模式下，接收站将允许接收巨构建筑的输出，并将其转换为对应物质。", "In Substance Generation mode, the receiver will receive product delivered by the megastructure and convert it into the corresponding item.");
            mod.Text("戴森球统计页签", "巨构建筑", "Megastructure");
            mod.Text("戴森球类", "巨构建筑 (8)", "Megastructure (8)");
            mod.Text("戴森球面板提示", "打开巨构建筑面板，制定巨构建筑的建造规划。", "Turn on the Megastructure editor, and make a build plan.");
            mod.Text("戴森球面板", "巨构建筑 (Y)", "Megastructure (Y)");
            mod.Text("修建节点标题", "巨构节点", "Megastructure Node");
            mod.Text("修建节点描述", "规划修建巨构建筑节点，点击该按钮可以选择节点的样式。", "Plan and build the Megastructure Node, click this button to choose the node style.");
            mod.Text("修建壳面标题", "巨构壳面", "Megastructure Shell");
            mod.Text("修建壳面描述", "若要规划一个巨构壳面，需要将相应的壳面用节点和框架规划成一个闭合的多边形。\n点击该按钮可以选择巨构壳面的样式进行修建规划。", "In order to Plan a Megastructure Shell, it is necessary to plan the corresponding shell as a closed polygon with nodes and frames.\nClick this button to choose the Megastructure Shell style.");
            mod.Text("戴森球节点号", "巨构节点 # {0}-{1}", "Structure Node # {0}-{1}");
            mod.Text("戴森球框架号", "巨构框架 # {0}-{1}", "Structure Frame # {0}-{1}");
            mod.Text("戴森球壳面号", "巨构壳面 # {0}-{1}", "Structure Shell # {0}-{1}");
            mod.Text("射线接收站", "射线重构站", "Ray reconstructor");
            mod.Text("射线接收站描述", "接收巨构上传输回来的高能射线或粒子流，将其能量输出到电网或重构为对应物质。", "Receive high-energy rays or particle streams transmitted back from the mega structure, output their energy to the power grid or reconstruct them into corresponding substances.");
            mod.Text("每秒伤害gm", "基础伤害", "Base Damage");
            mod.Text("最大生产速度gm", "生产速度", "Production speed");
            mod.Text("连续开火次数", "射击目标数", "Aim targets");
            mod.Text("最大射程", "最大射程", "Maximum fire range");
            mod.Text("伤害削减", "伤害削减", "Damage reduction");
            mod.Text("当前能量水平", "当前能量水平", "Current capacity");
            mod.Text("请拆除接收站", "请拆除本星系的接收站", "Please remove all receivers");
            mod.Text("下一阶段所需能量水平", "下一阶段所需能量水平", "Next stage required capacity");
            mod.Text("冷却及充能时间", "充能时间", "Charge duration");
            mod.Text("修建进度", "修建进度", "\nProgress to\nnext stage");
            mod.Text("最终阶段", "最终阶段", "Final stage");
            mod.Text("节点总数（已规划）gm", "节点总数（已规划）", "Nodes in total(Planned)");
            mod.Text("请求功率gm", "请求功率", "Requested power");
            mod.Text("无限制gm", "无限制", "Infinite");
            mod.Text("警告巨构科技未解锁", "你必须先解锁通关游戏才能解锁科学枢纽", "You must unlock the Mission complete technology to unlock the science nexus");
            mod.Text("游戏提示mms", "游戏提示", "Message");
            mod.Text("力场发生器", "力场发生器", "Force field generator");
            mod.Text("力场发生器描述", "借助引力发生装置，力场发生器可以将引力在固定的谐振场域成倍放大，并赋予其高度可控的指向性。如果能量供应足够，力场发生器快速偏折甚至掉转力场方向，这使得对力场谐振频率进行编码成为可能。", "With the help of the gravity generator, the force field generator can multiply the gravitational force in a fixed resonance field and give it a highly controllable directivity. If the energy supply is sufficient, the force field generator is able to deflects or even reverses the direction of the force field, making it possible to encode the resonant frequency of the force field.");
            mod.Text("复合态晶体", "复合态晶体", "Compound cyrstal");
            mod.Text("复合态晶体描述", "这种单分子晶体像普通物质一样拥有正常的密度，但能够在强相互作用力的束缚下，被重塑为硬度极高的物质，因此这种物质又被称为强相互作用力材料（SIM）。", "This single-molecule crystal has a normal density like ordinary matter, but can be reshaped into a material with extremely high hardness under the constraints of strong interaction force, so this material is also called strong interaction material (SIM).");
            mod.Text("电磁力抑制器", "电磁力抑制器", "Electromagnetic force suppressor");
            mod.Text("电磁力抑制器描述", "通过消除原子核之间的电磁力，允许强相互作用力的范围溢出原子核，并扩展到原子大小，为精确控制强力提供了条件。被抑制的电磁力还可以被引导至特定方向用以产生真空瓦尔塞克斯电场涡环。", "By eliminating the electromagnetic force between atomic nucleus, it allows the range of the strong interaction force to overflow the nucleus and expand to atom scope, providing the conditions for precise control of the strong interaction force. The suppressed electromagnetic force can also be redirected to create a vacuum Valsex field vortex ring.");
            mod.Text("胶子发生器", "胶子发生器", "Gluon generator");
            mod.Text("胶子发生器描述", "产生可控胶子，以此限制或扩大强相互作用力的强度和作用范围。胶子发生器必须在量子计算机的协助下才能提高控制的精准程度，从而在量子尺度上精确控制原子排布。", "Generate controllable gluons to limit or expand the strength and scope of the strong interaction. The gluon generator must be controlled by quantum computers, so as to precisely control the arrangement of atoms on the quantum scale.");
            mod.Text("强力过载装置", "强力过载装置", "Strong interaction overload device");
            mod.Text("强力过载装置描述", "强力过载装置可以使强力的排斥力峰值和吸引力峰值在特定的点精准重合，因而原子核的任何偏离都会被强力拉回。如果剔除了电磁力干扰，原子核将被完全锚定。", "The SIO device can make the repulsive and the attractive force peak to coincide precisely at a specific point, so that any deviation of the nucleus will be pulled back by the strong interaction force. If electromagnetic interference is removed, the nucleus will be fully anchored.");
            mod.Text("导流框架", "导流框架", "Flow guide frame");
            mod.Text("导流框架描述", "将恒星的能量存储并引导、集中至特定方向，创造极高功率的定向能量谐振。", "Storing, directing and guiding the energy of stars in a specific direction, creating high power directional energy resonance.");
            mod.Text("恒星炮组件", "恒星炮组件", "Star cannon component");
            mod.Text("恒星炮组件描述", "恒星炮能够储存恒星的能量，用以激发另一个恒星的能量涌动，引导其自身的能量攻击其所在星系的黑雾巢穴。恒星炮每次开火的时间有限，开火后需要重新充能。", "The star cannon can store the energy of the star to stimulate another star's energy surge, guiding its own energy to attack the dark fog. The time for the star cannon to fire is limited, and it needs to be recharged after firing.");
            mod.Text("恒星炮运载火箭", "恒星炮运载火箭", "Star cannon carrier rocket");
            mod.Text("恒星炮运载火箭描述", "恒星炮相关组件的运载工具。", "The delivery vehicle for the components of the Star cannon.");
            mod.Text("水滴gm", "水滴", "Droplet");
            mod.Text("水滴描述gm", "水滴可以作为伊卡洛斯的空中舰队进行作战，并使用极其坚硬的表面撞击敌人的关键结构。精确地控制水滴的推进和转向需要强大的远端运算能力，且发射水滴和操控也需要机甲能量的远程供给。如果主动发射水滴，其还可以消耗10倍的能量来攻击整个星系内的敌人，而不仅仅是1AU以内的敌人。虽然水滴的输出效率受其攻击方式限制，但其由强相互作用力材料组成的结构可以使其承受无限的伤害。你需要将太空编队的类型设置为水滴编队，以此放入水滴。", "Droplets can fight as Icarus' space fleet. It uses extremely solid surface to hit key structures. Precise control of the droplet's propulsion and steering requires powerful remote computing power, as well as a remote supply of Mecha energy to control it. If the launch them manually, they will use 10 times as much energy to attack all enemies in the entire star system, not just those within 1 AU. Although the damage efficiency of the droplet is limited by its attack mode, its structure of strongly interacting materials allows it to withstand unlimited damage. You neet to set the space fleet type to droplet type to use the droplet.");
            mod.Text("恒星炮设计说明题目", "恒星炮设计说明", "Design Instructions");
            mod.Text("恒星炮开火按钮文本", " 启动恒星炮 (R)", "Launch Star Cannon (R)");
            mod.Text("恒星炮开火标题", "启动恒星炮", "Launch Star Cannon");
            mod.Text("恒星炮开火描述", "使用恒星炮射击该星系内的太空黑雾巢穴。", "Attack the space dark fog hive in the selected star system by the Star Cannon.");
            mod.Text("选中黑雾巢穴时的恒星炮开火描述", "使用恒星炮向该黑雾巢穴开火，而后继续射击该星系的其他太空黑雾巢穴。", "Attack the selected dark fog hive in the selected star system by the Star Cannon. Then attack other hives in that star system.");
            mod.Text("优先射击按钮文本", " 优先射击 (R)", "Prioritize attack (R)");
            mod.Text("优先射击标题", "优先射击", "Prioritize attack");
            mod.Text("优先射击描述", "恒星炮将立刻开始转而攻击选中的黑雾巢穴结构。", "Star Cannon will turn to attack structures of this selected hive immediately.");
            mod.Text("恒星炮未规划按钮文本", "恒星炮未规划", "Star Cannon not planned");
            mod.Text("恒星炮建设中按钮文本", "恒星炮建设中", "Star Cannon Construction in Progress");
            mod.Text("恒星炮正在瞄准按钮文本", "瞄准中", "Aiming");
            mod.Text("恒星炮预热中按钮文本", "引导中", "Guiding");
            mod.Text("恒星炮开火中按钮文本", "开火中", "Firing");
            mod.Text("恒星炮冷却中按钮文本", "冷却中", "Cooling down");
            mod.Text("恒星炮充能中按钮文本", "充能中", "Charging");
            mod.Text("恒星炮已就绪", "恒星炮已就绪", "Star Cannon is Ready");
            mod.Text("恒星炮正在瞄准", "恒星炮正在瞄准", "Star Cannon Aiming");
            mod.Text("恒星炮预热中", "恒星炮引导中", "Star Cannon Guiding");
            mod.Text("恒星炮开火中", "恒星炮开火中", "Star Cannon Firing");
            mod.Text("恒星炮冷却中", "恒星炮冷却中", "Star Cannon Cooling Down");
            mod.Text("恒星炮充能中", "恒星炮充能中", "Star Cannon Charging");
            mod.Text("没有规划的恒星炮！", "没有规划的恒星炮！", "Star Cannon not planned!");
            mod.Text("恒星炮尚未规划", "恒星炮尚未规划", "Star Cannon Not Planned");
            mod.Text("恒星炮修建中警告", "恒星炮需要至少修建至第一阶段才能够开火！", "Star cannon needs to be built to at least the first stage before it can fire!");
            mod.Text("恒星炮冷却中警告", "恒星炮正在冷却中，无法开火！", "Unable to fire because the star cannon is cooling down.");
            mod.Text("恒星炮充能中警告", "恒星炮正在充能中，无法开火！", "Unable to fire because the star cannon is charging.");
            mod.Text("目标无法定位警告", "无法定位任何目标！请确认至少进入过该星系一次，且该星系有存活的黑雾巢穴。", "Unable to locate any targets! Please check that you've visited that star system before, and that star system has surviving DF hive.");
            mod.Text("恒星炮不能向自身所在星系开火！", "恒星炮无法向自身所在星系开火！", "Star cannon cannot fire at its own star system!");
            mod.Text("无法更改目标星系警告", "恒星炮正在开火时无法更换目标星系！", "Unable to change the target star system when firing.");
            mod.Text("恒星级武器检测警告", "检测到恒星级武器启动！", "Star level weapon activation detected!");
            mod.Text("尼科尔戴森光束", "尼科尔-戴森光束", "Nicoll-Dyson beam");
            mod.Text("尼科尔戴森光束描述", "从黑雾矩阵中解码引导恒星级能量的方法，并利用其攻击太空黑雾巢穴。\n建造恒星炮后，在星图模式中选择一个恒星系或太空黑雾巢穴进行开火。\n<color=#FD965ECC>警告：</color>该科技的相关技术已被COSMO技术伦理委员会禁用，<color=#FD965ECC>请手动研究。</color>", "Decoding a method to guide stellar energy from dark fog matrix, then use it to attack space dark fog hive.\nAfter built the star cannon, select a star system or a space dark fog hive in starmap mode, then launch the star cannon.\n<color=#FD965ECC>Warning:</color> This technology has been prohibited by the COSMO Technology Ethics Committee. <color=#FD965ECC>Please initiate such research manually.</color>");
            mod.Text("尼科尔戴森光束结论", "你解锁了建造恒星炮的能力。", "You have unlocked the star cannon.");
            mod.Text("先解锁恒星炮科技警告", "你需要先解锁尼科尔-戴森光束的科技。", "You have to unlocked the Nicoll-Dyson beam tech first.");
            mod.Text("功能说明题目", "功能", "Function");
            mod.Text("物质解压器功能文本", "产出单极磁石和一些基础资源（例如铁块），可被对应的物质重构器接收。", "Produce unipolar magnet and some basic resources such as iron ingot, which can be received by corresponding receivers.");
            mod.Text("科学枢纽功能文本", "无需矩阵即可上传hash点数进行研究。", "Upload hash points for research without requiring any matrix.");
            mod.Text("折跃场广播阵列功能文本", "场内曲速可达 250 光年/秒。巨构能量越高，覆盖范围越大，场内起飞的物流船耗能越少。", "Vessels can travel at 250 ly/s in the field. More power increases the radius and reduces energy costs for departures inside it.");
            mod.Text("星际组装厂功能文本", "通过物资交换站收发货物，最多运行 15 个配方。剩余能量用于生产多功能集成组件。", "Exchange stations supply up to 15 recipes. Surplus power produces integrated components.");
            mod.Text("晶体重构器功能文本", "产出卡西米尔晶体和光栅石，可被对应的接收器接收。", "Produce Casimir crystals and optical grating crystals, which can be received by corresponding receivers.");
            mod.Text("远程折跃多功能组件限制", "远程输送多功能组件限制", "Remote receive [Multifunc-Compo] Upper Limit");
            mod.Text("远程接收关闭gm", "关闭", "Off");
            mod.Text("上限1000", "上限1000", "Max 1000");
            mod.Text("上限2000", "上限2000", "Max 2000");
            mod.Text("组件无限制", "无限制", "No limit");
            mod.Text("已开启优先传输至机甲", "已开启优先输送至机甲", "Remote-Teleport To Mecha Enabled");
            mod.Text("物资交换器", "物资交换物流站", "Exchange Logistic Station");
            mod.Text("物资交换器描述", "物资交换物流站可以像星际物流站一样运输物资，除此之外，星际组装厂还需要此建筑来从地面获取原材料，或将产物输送至地表。<color=#FD965ECC>如果将第五个栏位设置成增产剂，它将自动被用于喷涂整个交换站的物资。</color>该效果只在该星系是星际组装厂时生效。", "Exchange Logistic Station can transport materials like Interstellar Logistics Station. In addition, the interstellar assembly also needs this building to obtain raw materials from the ground, or to transport the product to the ground.<color=#FD965ECC> If the fifth slot is set to proliferator, it will be automatically used to spray the entire exchange station's items.</color> This function only works when its star system has an interstellar assembly.");
            mod.Text("理论最大速度", "最大", "max");
            mod.Text("可承载速度", "可承载", "capable");
            mod.Text("理想速度", "理想速度", "ideal");
            mod.Text("受限理论最大速度", "<color=#ff1010c0>(受限)</color>最大", "<color=#ff1010c0>(limited)</color> max");
            mod.Text("能量分配", "能量分配", "Energy Allocation");
            mod.Text("剩余能量", "剩余能量", "Residual Energy");
            mod.Text("警告mms", "警告", "Warning");
            mod.Text("我明白", "我明白", "Understood");
            mod.Text("警告选择了重复的配方", "请不要选择重复的配方。", "Please don't select repeated recipes.");
            mod.Text("主产物巨构内部仓储", "主产物内部仓储", "Internal Storage (Primary Product)");
            mod.Text("巨构内部仓储", "内部仓储", "Internal Storage");
            mod.Text("显示/隐藏星际组装厂配置", "显示/隐藏 星际组装厂配置", "Show/Hide Star Assembly Recipes");
            mod.Text("配置最大生产速度限制", "配置生产速度限制", "Configure production speed limit");
            mod.Text("最大生产速度限制", "目标生产速度(/min)", "Expected Speed (/min)");
            mod.Text("最大生产速度限制题目", "目标生产速度", "Expected Speed");
            mod.Text("最大生产速度限制描述", "当星际组装厂的能量足以使得所有配方的<color=#FD965ECC>基础生产速度</color>达到设定的目标生产速度需求时，多余的能量将被用于制造多功能集成组件。当星际组装厂能量不足时，将按照各配方的速度配比去分配能量，保持他们的基础速度比例与目标生产速度的比例一致。\n注意，此设置仅作用于<color=#FD965ECC>第一位置产物的基础生产速度</color>，<color=#FD965ECC>不会考虑增产或特化的影响</color>，因此实际产量可能会由于增产或特化超出设定值。", "When the energy of the interstellar assembly is sufficient to let all recipes' <color=#FD965ECC>basic production speed</color> achieve the expected speed, the excess energy will be used to make multifunctional integrated components. When the energy is insufficient, it will allocate energy according to the proportions of the requested speeds of each recipe, keeping their <color=#FD965ECC>basic production speeds' proportion</color> consistent with the expected speeds' proportion.\nNote that this setting only applies to the <color=#FD965ECC>basic production speed of the first product</color>, and <color=#FD965ECC>does not consider the effects of proliferator or specialization</color>. Therefore, the actual production speed may exceed the set value due to proliferator or specialization.");
            mod.Text("星际组装厂逻辑更新警告", "由于更多巨构版本更新，星际组装厂的能量分配逻辑已重构，\n请确认每个星际组装厂的速度设置，以防星际组装厂停摆。", "Due to the updates to the More Megastructure, the energy allocation logic of the interstellar assembly has been changed. Please confirm the speed settings of each recipe in each interstellar assembly to prevent them from shutting down.");
            mod.Text("加倍所有速度设置", "加倍所有速度设置", "Double All Expected Spd.");
            mod.Text("减半所有速度设置", "减半所有速度设置", "Halve All Expected Spd.");
            mod.Text("有过大数值警告", "配方{0}的目标速度过大，无法加倍，请检查。", "The requested speed of recipe {0} is too high to double, please check.");
            mod.Text("组装厂槽位解锁于", "已锁定，解锁于 {0}x 速度", "Locked. Unlock at {0}x speed");
            mod.Text("星际组装厂槽位未解锁警告", "此栏位尚未解锁！", "This slot is locked!");
            mod.Text("警告巨构不支持此类配方", "星际组装厂无法处理此配方。", "Interstellar Assembly is not able to process this recipe.");
            mod.Text("钨重构装置", "钨重构装置", "Tungsten Reconstructor");
            mod.Text("巨建快速组装描述", "使用多功能集成组件快速递组装成目标巨建。", "Quickly assemble constructions using multi-functional integrated components");
            mod.Text("折跃场半径", "折跃场半径", "Warp Field Radius");
            mod.Text("折跃场内曲速速率", "折跃场内曲速速率", "Warp Speed In Warp Field");
            mod.Text("折跃场内能量消耗", "折跃场内能量消耗", "Energy Cost In Warp Field");
            mod.Text("折跃场已覆盖信息", "已被来自{0}的折跃场覆盖\n物流船消耗 -{1:N0}% ", "Covered By Warp Field From {0}\nLogistic Vessel Energy Consumption -{1:N0}% ");
            mod.Text("折跃场未覆盖信息", "折跃场未覆盖 ", "Warp Field Not Covered ");
            mod.Text("折跃场范围显示", "折跃场范围显示", "Show warp fields");
            mod.Text("折跃场范围显示描述", "点击以开启/关闭星图界面的折跃场范围显示。", "Click to switch on/off the display of the warp field area in the starmap.");
            mod.Text("巨构状态", "巨构状态", "Mega structure status");
            mod.Text("巨构类型不符", "巨构不符", "type not match");
            mod.Text("模式错误", "模式错误", "wrong mode");
            mod.Text("星际组装厂特化名称0", "星际组装厂 - 特化", "Interstellar Assembly Specilization");
            mod.Text("星际组装厂特化名称1", "恒星熔炉", "Stellar Forge");
            mod.Text("星际组装厂特化名称2", "恒星反应釜", "Stellar reactor");
            mod.Text("星际组装厂特化名称3", "星环粒子加速器", "Ring-star Particle Accelerator");
            mod.Text("星际组装厂特化名称4", "超精密装配厂", "Hyper-precision Assembly");
            mod.Text("星际组装厂特化名称5", "赛博勒克斯战争工厂", "Cybrex War Forge");
            mod.Text("特化0介绍标题", "星际组装厂 - 特化", "Interstellar Assembly Specilization");
            mod.Text("特化1介绍标题", "恒星熔炉", "Stellar Forge");
            mod.Text("特化2介绍标题", "恒星反应釜", "Stellar Reactor");
            mod.Text("特化3介绍标题", "星环粒子加速器", "Ring-star Particle Accelerator");
            mod.Text("特化4介绍标题", "超精密装配厂", "Hyper-precision Assembly");
            mod.Text("特化5介绍标题", "赛博勒克斯战争工厂", "Cybrex War Forge");
            mod.Text("特化0介绍内容", "一旦满足某种特化的<color=#30bb30>要求</color>，星际组装厂的特化进程将开始，<color=#30bb30>保持要求10-120分钟</color>后可以将星际组装厂转化为该<color=#61d8ffc0>特化模式</color>。星际组装厂的当前规模越大，转化过程所需时间越长。\n不同的特化模式将对不同的配方提供<color=#61d8ffc0>加成效果</color>。\n一旦特化进程完成，你可以<color=#30bb30>不再保持特化的要求</color>，<color=#30bb30><i>除非你转而开始满足另一种不同特化的转化要求</i></color>，这将使你的星际组装厂向新的特化开始转变。", "\"Once certain specialization <color=#30bb30>requirements</color> are met, the specialization process of the Interstellar Assembly will begin. After <color=#30bb30>maintaining the requirements for 10-120 minutes</color>, the interstellar Assembly can be converted to this <color=#61d8ffc0>Specialization Mode</color>. The larger the current scale of the Interstellar Assembly, the longer the specialization process will take.\nDifferent specialization modes will provide different  <color=#61d8ffc0>bonus effects</color> on different recipes.\nOnce the specialization process is completed, you can <color=#30bb30>no longer maintain the specialization requirements</color>,<color=#30bb30><i>Unless you start meeting the requirements for a different specialization mode</i></color>, which will cause it to start converting to the new specialization.");
            mod.Text("特化1介绍内容", "要求：分配了至少5个<color=#30bb30>冶炼</color>配方，且无其他类型的配方。\n\n特化效果：所有<color=#30bb30>冶炼</color>配方<color=#61d8ffc0>允许增产</color>，且<color=#61d8ffc0>速度+200%</color>。但无法产出多功能集成组件。\n\n<color=#61d8ffc0>允许增产</color>：配方的原料喷涂增产剂后，在星际组装厂中生产的产物一定可以获得<color=#61d8ffc0>额外产出</color>效果，无论该配方是否禁止额外产出效果。", "Requirement: At least 5 <color=#30bb30>smelting</color> recipes are assigned, and no other types of recipes assigned. \n\nSpecialized effect: All <color=#30bb30>smelting</color> recipes have <color=#61d8ffc0>extra-output-enabled</color>, and <color=#61d8ffc0>production speed +200%</color>. But it cannot produce multi-functional integrated components. \n\n<color=#61d8ffc0>Extra-output-enabled</color>: After all raw materials of the recipe are sprayed with proliferators, this recipe will definitely gain the <color=#61d8ffc0>extra product</color> effect in the Interstellar Assembly, regardless of whether the recipe prohibits extra output effects. ");
            mod.Text("特化2介绍内容", "要求：分配了至少3个<color=#30bb30>化工</color>、<color=#30bb30>石油</color>或<color=#30bb30>增产剂</color>配方，且无其他类型的配方。\n\n特化效果：为所有<color=#30bb30>化工</color>、<color=#30bb30>石油</color>和<color=#30bb30>增产剂</color>配方的原料和产物<color=#61d8ffc0>免费喷涂增产剂</color>，并<color=#61d8ffc0>允许增产</color>，且他们的<color=#61d8ffc0>速度+100%</color>。\n\n<color=#61d8ffc0>允许增产</color>：配方的原料喷涂增产剂后，在星际组装厂中生产的产物一定可以获得<color=#61d8ffc0>额外产出</color>效果，无论该配方是否禁止额外产出效果。", "Requirements: At least 3 <color=#30bb30>Chemical</color>, <color=#30bb30>Petroleum</color> or <color=#30bb30>Production Enhancer</color> recipes are assigned, and no other types of recipes assigned.\n\nSpecialized effect: raw materials and products for all <color=#30bb30>chemical</color>, <color=#30bb30>petroleum</color> and <color=#30bb30>proliferator</color> recipes will be automatically <color=#61d8ffc0>sprayed with proliferator for free</color>, and have <color=#61d8ffc0>extra-output-enabled</color>, besides, their <color=#61d8ffc0>production speed +100%</color>.\n\n<color=#61d8ffc0>Extra-output-enabled</color>: After all raw materials of the recipe are sprayed with proliferators, this recipe will definitely gain the <color=#61d8ffc0>extra product</color> effect in the Interstellar Assembly, regardless of whether the recipe prohibits extra output effects. ");
            mod.Text("特化3介绍内容", "要求：分配了至少3个<color=#30bb30><i>包含</i></color><color=#30bb30>反物质</color>或<color=#30bb30>重氢</color>的配方，且没有不<color=#30bb30><i>包含</i></color>的配方。\n\n特化效果：所有<color=#30bb30><i>包含</i></color><color=#30bb30>反物质</color>或<color=#30bb30>重氢</color>的配方<color=#61d8ffc0>允许增产</color>，并获得<color=#61d8ffc0>+25%额外产出</color>。\n\n<color=#30bb30><i>包含</i></color>：配方需要指定物品作为原材料输入，或者产物之一是指定物品。\n\n<color=#61d8ffc0>允许增产</color>：配方的原料喷涂增产剂后，在星际组装厂中生产的产物一定可以获得<color=#61d8ffc0>额外产出</color>效果，无论该配方是否禁止额外产出效果。", "Requirements: At least 3 recipes <color=#30bb30><i>containing</i></color> <color=#30bb30>Antimatter</color> or <color=#30bb30>Deuterium</color> are assigned, and no other types of recipes assigned. \n\nSpecialization effects: All recipes <color=#30bb30><i>containing</i></color> <color=#30bb30>antimatter</color> or <color=#30bb30>deuterium</color> have <color=#61d8ffc0>extra-output-enabled</color> and gain <color=#61d8ffc0>+25% additional output</color>. \n\n<color=#30bb30><i>Containing</i></color> : The recipe requires specifying item as raw material inputs, or one of the products is that item.\n\n<color=#61d8ffc0>Extra-output-enabled</color>: After all raw materials of the recipe are sprayed with proliferators, this recipe will definitely gain the <color=#61d8ffc0>extra product</color> effect in the Interstellar Assembly, regardless of whether the recipe prohibits extra output effects.");
            mod.Text("特化4介绍内容", "要求：分配了至少5个<color=#30bb30><i>包含</i></color><color=#30bb30>处理器</color>或<color=#30bb30>量子芯片</color>或<color=#30bb30>量子计算机</color>的配方，且没有不<color=#30bb30><i>包含</i></color>的配方\n\n特化效果：所有<color=#30bb30>使用处理器</color>、<color=#30bb30>量子芯片</color>、<color=#30bb30>量子计算机</color>作为输入的配方<color=#61d8ffc0>允许增产</color>，并获得<color=#61d8ffc0>+25%额外产出</color>；\n<color=#30bb30>生产处理器</color>、<color=#30bb30>量子芯片</color>、<color=#30bb30>量子计算机</color>的配方则转而<color=#61d8ffc0>+50%额外产出</color>。\n\n<color=#30bb30><i>包含</i></color>：配方需要指定物品作为原材料输入，或者产物之一是指定物品。\n\n<color=#61d8ffc0>允许增产</color>：配方的原料喷涂增产剂后，在星际组装厂中生产的产物一定可以获得<color=#61d8ffc0>额外产出</color>效果，无论该配方是否禁止额外产出效果。", "Requirements: At least 5 recipes <color=#30bb30><i>containing</i></color> <color=#30bb30>processor</color>, <color=#30bb30>quantum chip</color> or <color=#30bb30>quantum computer</color> are assigned, and no other types of recipes assigned.\n\nSpecialized effects: All recipes that <color=#30bb30>use processors</color>, <color=#30bb30>quantum chips</color> or <color=#30bb30>quantum computers</color> as inputs have <color=#61d8ffc0>extra-output-enabled</color>, and gain <color=#61d8ffc0>+25% additional output</color>; \n<color=#30bb30>Production processor</color>, <color=#30bb30>Quantum chip</color> and <color=#30bb30>Quantum Computer</color>'s recipe itself will gain <color=#61d8ffc0>+50% additional output</color> instead.\n\n<color=#30bb30><i>Containing</i></color> : The recipe requires specifying item as raw material inputs, or one of the products is that item.\n\n<color=#61d8ffc0>Extra-output-enabled</color>: After all raw materials of the recipe are sprayed with proliferators, this recipe will definitely gain the <color=#61d8ffc0>extra product</color> effect in the Interstellar Assembly, regardless of whether the recipe prohibits extra output effects.");
            mod.Text("特化5介绍内容", "要求：分配了至少5个<color=#30bb30>攻击型无人机</color>、<color=#30bb30>战舰</color>、<color=#30bb30>弹药</color>或<color=#30bb30>防御设施</color>的配方，且无其他类型的配方。\n\n特化效果：各类<color=#30bb30>攻击型无人机</color>、<color=#30bb30>战舰</color>和<color=#30bb30>防御设施</color>的配方<color=#61d8ffc0>允许增产</color>，并获得<color=#61d8ffc0>+50%额外产出</color>；<color=#30bb30>弹药</color>的配方则转而获得<color=#61d8ffc0>+100%额外产出</color>。\n\n<color=#61d8ffc0>允许增产</color>：配方的原料喷涂增产剂后，在星际组装厂中生产的产物一定可以获得<color=#61d8ffc0>额外产出</color>效果，无论该配方是否禁止额外产出效果。", "Requirements: At least 5 recipes that produce <color=#30bb30>combat drones</color>, <color=#30bb30>warships</color>, <color=#30bb30>ammo</color> or <color=#30bb30>defense facilities</color> are assigned, and no other types of recipes assigned.\n\nSpecialized effects: All recipes of <color=#30bb30>attack drones</color>, <color=#30bb30>warships</color> and <color=#30bb30>defense facilities</color> have <color=#61d8ffc0>extra-output-enabled</color> and gain <color=#61d8ffc0>+50% additional output</color>; the recipes of <color=#30bb30>ammo</color> gain <color=#61d8ffc0>+100% additional output</color> instead.\n\n<color=#61d8ffc0>Extra-output-enabled</color>: After all raw materials of the recipe are sprayed with proliferators, this recipe will definitely gain the <color=#61d8ffc0>extra product</color> effect in the Interstellar Assembly, regardless of whether the recipe prohibits extra output effects.");
            mod.Text("特化已激活", "特化已激活", "Specialization Activated");
            mod.Text("特化即将被取代", "特化即将被取代", "Specialization is about to be replaced");
            mod.Text("特化进程", "特化进程 {0}%", "Specialize in progress {0}%");
            mod.Text("特化进程消退中", "特化进程消退中 {0}%", "Progress fading {0}%");
            mod.Text("等待其他特化进程消退", "等待进程开始", "Stand by");
            mod.Text("特化条件未满足", "特化条件未满足", "Requirements not satisfied");
            mod.Text("应用到全部", "应用到整个行星", "Apply to the whole planet");
            mod.Text("成功应用数量提示", "成功应用到{0}个建筑。", "Successfully applied to {0} buildings.");
            mod.Text("mms自动喷涂", "自动喷涂", "Auto Spray");
            mod.Text("玩家自行禁用了巨构警告", "无法设置巨构类型，因为玩家在config文件中禁用了此巨构。", "Can't set megastructure type because you've disabled this megastructure type in config file.");
            mod.Text("组装厂速度规范化1标题", "规范化为最终速度(按当前状态)", "Normalize to final speed (based on current state)");
            mod.Text("组装厂速度规范化1描述", "计算并修改目标生产速度，使得考虑了<color=#FD965ECC>当前的特化和增产效果</color>后的生产速度等于原先输入的目标生产速度。\n<color=#FD965ECC>注意：此效果只在点击按钮时修改一次</color>，如果后续的特化或增产效果发生改变，不会自动重新计算并修改。", "Calculate and modify the expected speed so that the final production speed, <color=#FD965ECC>considering the current specialization and proliferator effect</color>, is equal to the original input expected speed.\n<color=#FD965ECC>Note: This effect is only modified once when the button is clicked.</color> If there are changes in the specialization or proliferator effect later, it will not be recalculated and modified.");
            mod.Text("组装厂速度规范化2标题", "规范化为最终速度(按满级喷涂计)", "Normalize to final speed (based on fully proliferated state)");
            mod.Text("组装厂速度规范化2描述", "计算并修改目标生产速度，使得考虑了<color=#FD965ECC>当前的特化和满级增产效果</color>后的生产速度等于原先输入的目标生产速度。\n<color=#FD965ECC>注意：此效果只在点击按钮时修改一次</color>，如果后续的特化或增产效果发生改变，不会自动重新计算并修改。", "Calculate and modify the expected speed so that the final production speed, <color=#FD965ECC>considering the current specialization and full-level proliferator effect</color>, is equal to the original input expected speed.\n<color=#FD965ECC>Note: This effect is only modified once when the button is clicked.</color> If there are changes in the specialization or proliferator effect later, it will not be recalculated and modified.");
            mod.Text("PF巨构总览", "更多巨构", "MoreMegaStructure");
            mod.Text("PF主要逻辑", "主要逻辑（巨构）", "MainLogic (MMS)");
            mod.Text("PF接收器", "接收器", "Receivers");
            mod.Text("PF星际组装厂", "星际组装厂", "Interstellar Assembly");
            mod.Text("PF货物生产", "生产", "Produce");
            mod.Text("PF货物输送", "货物输送", "Cargo Transport");
            mod.Text("PF恒星炮", "恒星炮", "Star Cannon");
            mod.Text("PF攻击逻辑", "攻击逻辑", "Attack Logic");
            mod.Text("PF寻敌逻辑", "寻敌逻辑", "Enemy Search");
            mod.Text("PF绘制调用", "渲染调用", "Render Call");
            mod.Text("PF折跃场", "折跃场", "Warp Array");
            mod.Text("PF巨构数据统计", "生产数据统计", "Produce Statistics");
            mod.Text("PF其他补丁", "其他补丁", "Other Patch");
        }
    }
}
