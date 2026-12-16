using System;
using System.Threading;
using DSPCore;

namespace MoreMegaStructure
{
    public partial class MoreMegaStructure
    {
        internal const string AssemblyKey = GUID + ":interstellar_assembly";
        internal static bool loading;
        private static long hashGenByAllSN;
        private static long lastEditorTick, lastRefreshSecond;

        private static MegaStructureReceiverProduct Product(int id, long heat) =>
            new MegaStructureReceiverProduct(id, heat, AllowAutoPile: true, ResolveItemId: () => id);

        private static void RegisterStructures(ModContext mod)
        {
            void Register(EMegaType type, string key, string name, int rocket, string icon,
                EStarType[] stars = null, params MegaStructureReceiverProduct[] products)
            {
                mod.RegisterMegaStructure(new MegaStructureDescriptor(key, mod.Guid, name)
                {
                    LegacyTypeId = (int)type,
                    Order = (int)type,
                    IconPath = MMSProtos.Icon(icon),
                    DescriptionKey = name + "功能文本",
                    AllowedStarTypes = stars,
                    MaxPerGalaxy = type == EMegaType.StarCannon ? 1 : 0,
                    RequireEmptySphere = true,
                    CanAssign = star => CanAssign(type, star),
                    CountSwarmEnergy = false,
                    AllowPowerMode = false,
                    ReceiverProducts = products,
                    ResolveRocketItemId = () => MMSProtos.Item(rocket),
                    ResolveSailItemId = () => type == EMegaType.ScienceNexus ? 6006 : 1501,
                    OnAssigned = sphere => Assigned(mod, type, sphere),
                    OnRemoved = sphere => Removed(type, sphere.starData.index),
                    OnReset = index => ResetStructure(type, index),
                    OnBeforeGameTick = type == EMegaType.StarCannon ? PrepareCannon : null,
                    OnGameTick = type switch
                    {
                        EMegaType.ScienceNexus => Research,
                        EMegaType.InterstellarAssembly => Assemble,
                        EMegaType.StarCannon => TickCannon,
                        _ => null
                    },
                    OnGalaxyTick = type switch
                    {
                        EMegaType.ScienceNexus => UpdateMetadata,
                        EMegaType.InterstellarAssembly => UpdateRemoteLimit,
                        EMegaType.WarpArray => WarpArray.OnGalaxyTick,
                        _ => null
                    },
                    FormatOverview = sphere => Overview(type, sphere),
                    FormatSphereInfo = sphere => SphereInfo(type, sphere),
                    FormatPowerDesc = sphere => "工作效率".Translate() + "  " + Capacity2Str(NetEnergy(sphere) * 60) + "W",
                    FormatPowerLabels = sphere => PowerLabels(type, sphere)
                });
            }

            Register(EMegaType.MatterDecompressor, "matter_decompressor", "物质解压器", 9488, "rocketMatter",
                new[] { EStarType.BlackHole }, Product(1001, 5000000), Product(1002, 5000000), Product(1003, 5000000),
                Product(1004, 5000000), Product(1006, 5000000), Product(1016, 6000000), Product(1101, 6000000),
                Product(1102, 6000000), Product(1104, 6000000), Product(1105, 12000000), Product(1106, 12000000), Product(1109, 12000000));
            Register(EMegaType.ScienceNexus, "science_nexus", "科学枢纽", 9489, "rocketScience");
            Register(EMegaType.WarpArray, "warp_array", "折跃场广播阵列", 9490, "rocketWarp");
            Register(EMegaType.InterstellarAssembly, AssemblyKey, "星际组装厂", 9491, "rocketAssembly");
            Register(EMegaType.CrystalReconstructor, "crystal_reconstructor", "晶体重构器", 9492, "rocketCrystal",
                new[] { EStarType.NeutronStar, EStarType.WhiteDwarf }, Product(1126, 120000000), Product(1014, 12000000));
            Register(EMegaType.StarCannon, "star_cannon", "恒星炮", 9510, "rocketStarcannon");
            MegaStructures.OnEditorStarChanged += EditorChanged;
            MegaStructures.OnAssigned += RefreshAssignedStar;
        }

        private void OnDestroy()
        {
            MmsSync.Unregister();
            MegaStructures.OnEditorStarChanged -= EditorChanged;
            MegaStructures.OnAssigned -= RefreshAssignedStar;
        }

        private static void RefreshAssignedStar(DysonSphere sphere)
        {
            if (!loading && curStar == sphere.starData) EditorChanged(curStar, true);
        }

        private static MegaStructureValidationResult CanAssign(EMegaType type, StarData star)
        {
            if (type != EMegaType.StarCannon && StarCannonOnly.Value)
                return new MegaStructureValidationResult(false, "玩家自行禁用了巨构警告".Translate());
            var history = GameMain.history;
            if (type == EMegaType.ScienceNexus && !history.TechUnlocked(1508) && !history.ItemUnlocked(MMSProtos.ScienceRocketId))
                return new MegaStructureValidationResult(false, "警告巨构科技未解锁".Translate());
            if (type == EMegaType.StarCannon && !history.TechUnlocked(MMSProtos.CannonTechId))
                return new MegaStructureValidationResult(false, "先解锁恒星炮科技警告".Translate());
            return BattleService.Validate(type, star);
        }

        private static void Assigned(ModContext mod, EMegaType type, DysonSphere sphere)
        {
            int index = sphere.starData.index;
            if (type == EMegaType.ScienceNexus || type == EMegaType.InterstellarAssembly)
                MmsStats.Register(mod, type, index);
            if (type == EMegaType.InterstellarAssembly && !loading)
            {
                if (Multiplayer.IsClient && StarAssembly.products.ContainsKey(index)) MmsStats.RefreshItems(index);
                else StarAssembly.CalcInGameDataByStarIndex(index);
            }
            if (type == EMegaType.ScienceNexus && !loading && !Multiplayer.IsClient)
                sphere.swarm?.RemoveSailsByOrbit(-1);
            if (type == EMegaType.WarpArray && !loading) WarpArray.CheckSectorWarpArrays();
            if (type == EMegaType.StarCannon) StarCannon.starCannonStarIndex = index;
        }

        private static void Removed(EMegaType type, int index)
        {
            ResetStructure(type, index);
            if (type == EMegaType.InterstellarAssembly)
            {
                StarAssembly.ResetArchiveDataByStarIndex(index);
                StarAssembly.ResetInGameDataByStarIndex(index);
                StarAssembly.ForceResetIncDataCache(index);
            }
            if (type == EMegaType.StarCannon) StarCannon.IntoOtherSave();
        }

        private static void ResetStructure(EMegaType type, int index)
        {
            if (Multiplayer.IsMultiplayerActive)
            {
                if (type == EMegaType.InterstellarAssembly) AssemblyTransfer.RemoveWarehouse(index);
                AssemblySync.ResetStar(index);
            }
            if (type == EMegaType.InterstellarAssembly || type == EMegaType.ScienceNexus) MmsStats.Unregister(index);
            if (type == EMegaType.WarpArray) WarpArray.Remove(index);
            if (type == EMegaType.StarCannon)
            {
                StarCannon.starCannonStarIndex = -1;
                StarCannonLaserRenderer.Clear();
            }
        }

        private static long NetEnergy(DysonSphere sphere) => Math.Max(0L, sphere.energyGenCurrentTick - sphere.energyReqCurrentTick);
        private static long HashRate(DysonSphere sphere) => NetEnergy(sphere) * (99L + GameMain.history.techSpeed) / 40000000L;

        private static void Research(DysonSphere sphere, long time)
        {
            if (Multiplayer.IsClient) return;
            using var sample = MmsProfiler.Sample(MmsProfiler.Science);
            var history = GameMain.history;
            int id = history.currentTech;
            if (id <= 0) return;
            var tech = LDB.techs.Select(id);
            if (tech == null || Array.IndexOf(tech.Items, 5201) >= 0) return;
            long hashes = HashRate(sphere);
            history.AddTechHash(hashes);
            Interlocked.Add(ref hashGenByAllSN, hashes);
            if (Multiplayer.IsHost) AssemblySync.Record(sphere.starData.index, 0, hashes);
            if (MmsStats.TryGet(sphere.starData.index, out var stat)) stat.hashRegister += hashes;
        }

        private static void UpdateMetadata(long time)
        {
            if (Multiplayer.IsClient) return;
            long hashes = Interlocked.Exchange(ref hashGenByAllSN, 0) * 60;
            var logic = GameMain.gameScenario?.propertyLogic;
            if (hashes <= 0 || logic == null) return;
            double output = Math.Pow(hashes, 0.65) + 0.001 * hashes * GameMain.data.gameDesc.propertyMultiplier;
            int amount = (int)Math.Min(int.MaxValue, output);
            var cluster = logic.propertySystem.GetClusterData(logic.gameData.GetClusterSeedKey());
            var properties = logic.gameData.history.propertyData;
            foreach (int item in PropertySystem.productIds)
            {
                if (amount > properties.GetItemProduction(item)) properties.SetItemProduction(item, amount);
                if (amount > cluster.GetItemProduction(item)) cluster.SetItemProduction(item, amount);
            }
        }

        private static void UpdateRemoteLimit(long time)
        {
            if (DSPGame.IsMenuDemo || !MMSProtos.IsReady) return;
            if (Multiplayer.IsMultiplayerActive)
            {
                MmsSync.Tick(time);
                return;
            }
            if (!GameMain.isRunning) return;
            var package = GameMain.mainPlayer?.package;
            isRemoteReceiveingGear = package != null && (maxAutoReceiveGear >= 3000 || package.GetItemCount(MMSProtos.IntegratedComponentId) < maxAutoReceiveGear);
        }

        private static void Assemble(DysonSphere sphere, long time)
        {
            if (Multiplayer.IsClient) return;
            using var sample = MmsProfiler.Sample(MmsProfiler.Assembly);
            StarAssembly.InternalUpdate(sphere);
            if (!Multiplayer.IsHost || AssemblySync.BuildEnabled(sphere.starData.index))
                StarAssembly.TryUseRocketInStorageToBuildIA(sphere);
        }

        private static void PrepareCannon(DysonSphere sphere)
        {
            if (!Multiplayer.IsClient) StarCannon.starCannonStarIndex = sphere.starData.index;
        }

        private static void TickCannon(DysonSphere sphere, long time)
        {
            if (Multiplayer.IsClient) return;
            using var sample = MmsProfiler.Sample(MmsProfiler.Cannon);
            StarCannon.OnGameTick(sphere, time);
        }

        private static string Overview(EMegaType type, DysonSphere sphere)
        {
            switch (type)
            {
                case EMegaType.ScienceNexus: return "研究效率".Translate() + "  " + Capacity2Str(HashRate(sphere) * 60) + "H/s";
                case EMegaType.WarpArray: return "折跃场半径".Translate() + $"  {(WarpArray.RemoteField(sphere)?.radius ?? WarpArray.GetRadiusByEnergyPerFrame(NetEnergy(sphere))) / 2400000:N1} ly";
                case EMegaType.InterstellarAssembly: return "最大生产速度gm".Translate() + "  " + Capacity2Str(Math.Max(0, AssemblySync.Speed(sphere))) + "x";
                case EMegaType.StarCannon:
                    int[] values = StarCannon.GetStarCannonProperties(sphere);
                    return $"{"阶段".Translate()} {values[0]}   {"每秒伤害gm".Translate()} {values[1] * 0.6:N0}";
                default: return sphere.starData.displayName;
            }
        }

        private static string SphereInfo(EMegaType type, DysonSphere sphere)
        {
            if (type == EMegaType.WarpArray)
                return $"{WarpArray.warpSpeedInWarpField / 2400000} ly/s   {"折跃场内能量消耗".Translate()} -{1 - (WarpArray.RemoteField(sphere)?.tripEnergyCostRatio ?? WarpArray.GetTripEnergyCostRatioByEnergyPerFrame(sphere.energyGenCurrentTick)):P0}";
            if (type == EMegaType.StarCannon)
            {
                int[] values = StarCannon.GetStarCannonProperties(sphere);
                return $"{"连续开火次数".Translate()} {values[2]}   {"伤害削减".Translate()} {values[5]}% / ly";
            }
            return "锚定结构".Translate() + "  " + sphere.totalNodeCount;
        }

        private static void EditorChanged(StarData star, bool visible)
        {
            curStar = visible ? star : null;
            curDysonSphere = curStar == null ? null : GameMain.data.dysonSpheres[curStar.index];
            if (curStar == null)
            {
                UIStarCannon.StarCannonStateUIObj?.SetActive(false);
                return;
            }
            StarAssembly.RefreshUI(ShowIAUIWhenOpenDE.Value);
            if (GetMegaType(curStar.index) == (int)EMegaType.InterstellarAssembly) UIStarAssemblyTodoList.RefreshTodoListUI();
            else UIStarAssemblyTodoList.todoListObj?.SetActive(false);
        }

        private static MegaStructurePowerLabels PowerLabels(EMegaType type, DysonSphere sphere)
        {
            if (type != EMegaType.StarCannon)
                return new MegaStructurePowerLabels("请求功率gm".Translate(), "自由组件工作效率".Translate(),
                    "锚定结构工作效率".Translate(), "供电率".Translate(), ShowLegend4: true);

            return new MegaStructurePowerLabels(
                Label2: (sphere.energyGenCurrentTick < sphere.energyReqCurrentTick ? "请拆除接收站" : "当前能量水平").Translate(),
                Label3: "下一阶段所需能量水平".Translate(),
                Label4: "冷却及充能时间".Translate(),
                CircleLabel: "修建进度".Translate(),
                ShowLegend4: false);
        }
    }
}
